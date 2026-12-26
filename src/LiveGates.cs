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
        if(recording!=null || actorPass?.Objects is not { } objects || !fence.isGate.Value ||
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

    void TrackGate(GameLocation location,Vector2 tile,Fence fence)
    {
        if(fence.GetType()!=typeof(Fence) || !fence.isGate.Value || fence.health.Value<=0 ||
            fence.heldObject.Value!=null)return;
        int x=(int)tile.X*16-area.X,y=(int)tile.Y*16-area.Y;
        var cell=Capture.PlacedFence(location,tile,fence,-1,x,y);
        bool across=(cell.Links&(Links.East|Links.West))!=0;
        bool vertical=(cell.Links&(Links.North|Links.South))!=0;
        if(across==vertical)return;
        bool Partner(Vector2 p)=>location.objects.TryGetValue(p,out var o) &&
            o is Fence neighbour && neighbour.isGate.Value && neighbour.health.Value>0;
        var d=across?Vector2.UnitX:Vector2.UnitY;
        gates[tile]=new(fence,cell,Partner(tile-d),Partner(tile+d));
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
            int pose=gate.Source.gatePosition.Value==Fence.gateOpenedPosition?1:0;
            var draw=gate.Draw;
            gate.Draw=null;
            ref var state=ref gate.Shapes[pose];
            if(state==null || draw!=null && state.Value.Native!=draw)
            {
                var cell=gate.Cell with {Open=pose==1};
                var body=new GateBody(cell,gate.PairedStart,gate.PairedEnd);
                state=(draw,Picture(body,cell,draw));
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

    Cutout Picture(GateBody body,FenceCell cell,Layers? native)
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
            atlas=new Color[tex.Width*tex.Height];
            tex.GetData(atlas);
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
