using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

internal sealed partial class Capture
{
    // Keep ownership from the game method. Gate artwork may span two
    // neighbouring tiles, or be hidden by a post after batch sorting.
    static IEnumerable<CodeInstruction> GateDraw(IEnumerable<CodeInstruction> instructions)
    {
        var draw=AccessTools.Method(typeof(SpriteBatch),nameof(SpriteBatch.Draw),new[]{typeof(Texture2D),
            typeof(Vector2),typeof(Rectangle?),typeof(Color),typeof(float),typeof(Vector2),typeof(float),
            typeof(SpriteEffects),typeof(float)});
        var observe=AccessTools.Method(typeof(Capture),nameof(GateLayer));
        foreach(var op in instructions)
        {
            if(op.opcode==OpCodes.Callvirt && Equals(op.operand,draw))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(op);
                op.opcode=OpCodes.Call;
                op.operand=observe;
            }
            yield return op;
        }
    }

    static void GateLayer(SpriteBatch batch,Texture2D texture,Vector2 pos,Rectangle? source,Color tint,
        float rotation,Vector2 origin,float scale,SpriteEffects effects,float depth,Fence fence)
    {
        batch.Draw(texture,pos,source,tint,rotation,origin,scale,effects,depth);
        if(recording!=null || actorPass?.Objects is not { } objects ||
            rotation!=0 || scale!=4 || source is not { } rect || Game1.game1.takingMapScreenshot)return;
        objects.Observe(fence,texture,pos-origin*scale,rect,effects);
    }
}

internal sealed partial class LiveObjects
{
    readonly Dictionary<Vector2,LiveGate> gates=new();
    readonly ObjectSheets gateLayer=new();
    bool gatesDirty;

    readonly record struct Artwork(Texture2D Texture,Rectangle Source,int Left,int Top,SpriteEffects Flip);

    // A north-south single gate draws its upper and lower halves in
    // separate calls. Snapshot them together, including their offsets.
    readonly record struct Layers(Artwork First,Artwork? Second)
    {
        internal Rectangle Bounds
        {
            get
            {
                static Rectangle Area(Artwork a)=>new(a.Left,a.Top,a.Source.Width,a.Source.Height);
                return Second is { } b?Rectangle.Union(Area(First),Area(b)):Area(First);
            }
        }
    }

    sealed class LiveGate
    {
        internal readonly Fence Source;
        internal readonly FenceCell Cell;
        internal readonly bool PairedStart,PairedEnd;
        internal Layers? Draw;
        internal readonly (Layers? Native,Cutout Art)?[] Shapes=new (Layers?,Cutout)?[2];
        internal Cutout? Active;
        internal LiveGate(Fence source,FenceCell cell,bool first,bool last)
        {
            Source=source;Cell=cell;PairedStart=first;PairedEnd=last;
        }
    }

    // The net collection reports replacement and removal. Repair, a new
    // attachment and conversion to a gate can also change a fence in place.
    readonly record struct FenceState(Fence Source,string Material,bool Gate,bool Intact,StardewValley.Object? Held,bool Open)
    {
        internal static FenceState Read(Fence f)=>new(f,f.ItemId,f.isGate.Value,f.health.Value>0,
            f.heldObject.Value,f.gatePosition.Value==Fence.gateOpenedPosition);
    }

    readonly Dictionary<Vector2,FenceState> fences=new();
    readonly HashSet<Vector2> fenceChanges=new();

    void MarkFence(Vector2 tile)
    {
        fenceChanges.Add(tile);
        fenceChanges.Add(tile-Vector2.UnitX);fenceChanges.Add(tile+Vector2.UnitX);
        fenceChanges.Add(tile-Vector2.UnitY);fenceChanges.Add(tile+Vector2.UnitY);
    }

    bool TrackFence(GameLocation location,Vector2 tile,Fence fence)
    {
        var state=FenceState.Read(fence);
        fences[tile]=state;
        if(fence.GetType()!=typeof(Fence) || !state.Intact || state.Held!=null ||
            !state.Gate && state.Material is not ("322" or "323" or "324" or "298"))
        {
            if(gates.Remove(tile))gatesDirty=true;
            return false;
        }
        int x=(int)tile.X*16-area.X,y=(int)tile.Y*16-area.Y;
        var cell=Capture.PlacedFence(location,tile,fence,-1,x,y) with {Open=false};
        bool Partner(Vector2 p)=>location.objects.TryGetValue(p,out var o) &&
            o is Fence neighbour && neighbour.isGate.Value && neighbour.health.Value>0;
        var d=(cell.Links&(Links.East|Links.West))!=0?Vector2.UnitX:Vector2.UnitY;
        bool first=state.Gate && Partner(tile-d),last=state.Gate && Partner(tile+d);
        if(!gates.TryGetValue(tile,out var old) || !ReferenceEquals(old.Source,fence) ||
            old.Cell!=cell || old.PairedStart!=first || old.PairedEnd!=last)
            gates[tile]=new(fence,cell,first,last);
        return true;
    }

    // Resolve links only once the net collection has its final contents.
    // A gate opening affects just its pose. A post edit changes at most
    // four adjacent shapes, including those in a pending capture window.
    bool SyncFences(GameLocation location)
    {
        foreach(var (tile,old) in fences)
        {
            var now=FenceState.Read(old.Source);
            if(old.Material!=now.Material || old.Gate!=now.Gate || old.Intact!=now.Intact ||
                !ReferenceEquals(old.Held,now.Held) || old.Open!=now.Open && !gates.ContainsKey(tile))
                MarkFence(tile);
        }
        bool structural=false;
        foreach(var tile in fenceChanges)
        {
            if(!fences.TryGetValue(tile,out var state))continue;
            if(gates.ContainsKey(tile))structural|=!TrackFence(location,tile,state.Source);
            else structural=true; // retained by the background, e.g. a torch attached to a post
        }
        fenceChanges.Clear();
        return structural;
    }

    internal void Observe(Fence source,Texture2D texture,Vector2 position,Rectangle rect,SpriteEffects flip)
    {
        if(!gates.TryGetValue(source.TileLocation,out var gate) || gate.Source!=source ||
            rect.Width<=0 || rect.Height<=0 || rect.Width>64 || rect.Height>64)return;
        int left=(int)MathF.Round((position.X+Game1.viewport.X)*.25f)-area.X;
        int top=(int)MathF.Round((position.Y+Game1.viewport.Y)*.25f)-area.Y;
        var layer=new Artwork(texture,rect,left,top,flip);
        gate.Draw=gate.Draw is { } prior?prior with {Second=layer}:new(layer,null);
    }

    // One immutable pair per leaf. Reuse it as the gate opens and shuts.
    // The draw supplies the alpha mask only. The hinges and rails exist
    // before the first draw and remain ray-testable beyond the viewport.
    Cutout[] WithGates(Cutout[] actors,View view)
    {
        foreach(var gate in gates.Values)
        {
            int pose=gate.Cell.Gate && gate.Source.gatePosition.Value==Fence.gateOpenedPosition?1:0;
            var draw=gate.Draw;
            gate.Draw=null;
            ref var state=ref gate.Shapes[pose];
            if(state==null || draw!=null && state.Value.Native!=draw)
            {
                var cell=gate.Cell with {Open=pose==1};
                var body=new GateBody(cell,gate.PairedStart,gate.PairedEnd);
                state=(draw,Picture(body,cell,draw));
                state.Value.Art.ReviewId=gate.Source.QualifiedItemId;
            }
            if(ReferenceEquals(state.Value.Art,gate.Active))continue;
            gate.Active=state.Value.Art;
            gatesDirty=true;
        }
        if(gatesDirty)
        {
            gateLayer.Replace(gates.Values.Select(g=>g.Active!));
            gatesDirty=false;
        }
        return gateLayer.Include(actors,view);
    }

    readonly Dictionary<(Links Links,uint Ink,bool Wood,Artwork? Sprite),FenceStamp> postArt=new();

    Cutout Picture(GateBody body,FenceCell cell,Layers? native)
    {
        if(cell.Gate || native?.Second!=null)return DrawFence(body,cell,native);
        Artwork? frame=native?.First;
        if(frame is { } a)frame=a with {Left=a.Left-cell.X,Top=a.Top-cell.Y};
        var key=(cell.Links,cell.Ink,cell.NativeWood,frame);
        if(!postArt.TryGetValue(key,out var stamp))
        {
            stamp=new(DrawFence(body,cell,native));
            if(postArt.Count>=256)postArt.Clear();
            postArt.Add(key,stamp);
        }
        return stamp.Place(cell,body);
    }

    Cutout DrawFence(GateBody body,FenceCell cell,Layers? native)
    {
        if(native is { } layers)
        {
            var bounds=layers.Bounds;
            if(bounds.Width<=64 && bounds.Height<=64)
            {
                var sheet=new Cutout(bounds.Left+bounds.Width/2,bounds.Bottom,bounds.Width,bounds.Height)
                    {AnchorX=cell.X,AnchorY=cell.SupportY,Gate=body};
                if(PaintLayer(sheet,layers.First) && (layers.Second is not { } b || PaintLayer(sheet,b))
                    && sheet.Top!=0)return sheet;
            }
        }
        return body.Silhouette(cell);
    }

    bool PaintLayer(Cutout sheet,Artwork draw)
    {
        var tex=draw.Texture;
        var rect=draw.Source;
        if(tex.IsDisposed || tex.Format!=SurfaceFormat.Color || !tex.Bounds.Contains(rect) ||
            (long)tex.Width*tex.Height>262144)return false;
        if(!atlases.TryGetValue(tex,out var atlas))
        {
            atlas=ShadowTextures.Pixels(tex);
            gateArt.Track(tex.Name);
            atlases[tex]=atlas;
        }
        for(int y=0;y<rect.Height;y++)
        for(int x=0;x<rect.Width;x++)
        {
            int u=(draw.Flip&SpriteEffects.FlipHorizontally)!=0?rect.Right-1-x:rect.Left+x;
            int v=(draw.Flip&SpriteEffects.FlipVertically)!=0?rect.Bottom-1-y:rect.Top+y;
            var ink=atlas[v*tex.Width+u];
            if(ink.A>=128)sheet.Paint(draw.Left+x,draw.Top+y,ink.PackedValue);
        }
        return true;
    }
}
