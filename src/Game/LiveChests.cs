using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace StardewPBR;

// The chest owns its lid, hardware and dye. Read its native layer selection
// only when a pose first appears, even for a chest hidden behind a building.
// The copy never submits a draw, advances an animation or consumes game RNG.
internal static class ChestArt
{
    static AccessTools.FieldRef<Chest,int>? lid;
    static IMonitor? log;
    [ThreadStatic] static List<Layer>? capture;
    readonly record struct Layer(Rectangle Frame,Vector2 At,Color Tint,float Depth);
    internal readonly record struct Pose(string Id,int Index,int Start,int Lid,Color Base,Color Dye);

    internal static void Hook(Harmony harmony,IMonitor monitor)
    {
        try
        {
            var native=AccessTools.Method(typeof(Chest),nameof(Chest.draw),
                new[]{typeof(SpriteBatch),typeof(int),typeof(int),typeof(float)});
            var frame=AccessTools.FieldRefAccess<Chest,int>("currentLidFrame");
            Harmony.ReversePatch(native,new HarmonyMethod(typeof(ChestArt),nameof(Inspect)),
                AccessTools.Method(typeof(ChestArt),nameof(ReadLayers)));
            harmony.Patch(native,prefix:new HarmonyMethod(typeof(Capture),"KeepPlaced"),
                transpiler:new HarmonyMethod(typeof(Capture),nameof(Capture.RouteContacts)));
            log=monitor;
            lid=frame;
        }
        catch(Exception ex)
        {
            monitor.Log($"Chests will use the map capture. {ex.Message}",LogLevel.Warn);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Inspect(Chest chest,SpriteBatch batch,int x,int y,float alpha)=>throw new NotSupportedException();
    static int NoShake(Random random,int min,int max)=>0;
    static IEnumerable<CodeInstruction> ReadLayers(IEnumerable<CodeInstruction> instructions)
    {
        var draw=AccessTools.Method(typeof(SpriteBatch),nameof(SpriteBatch.Draw),new[]{typeof(Texture2D),typeof(Vector2),
            typeof(Rectangle?),typeof(Color),typeof(float),typeof(Vector2),typeof(float),typeof(SpriteEffects),typeof(float)});
        var next=AccessTools.Method(typeof(Random),nameof(Random.Next),new[]{typeof(int),typeof(int)});
        var read=AccessTools.Method(typeof(ChestArt),nameof(ReadLayer));
        var steady=AccessTools.Method(typeof(ChestArt),nameof(NoShake));
        int layers=0;
        foreach(var op in instructions)
        {
            if(Equals(op.operand,draw)){op.opcode=OpCodes.Call;op.operand=read;layers++;}
            else if(Equals(op.operand,next)){op.opcode=OpCodes.Call;op.operand=steady;}
            else if(op.operand is System.Reflection.MethodInfo m && (m.DeclaringType==typeof(SpriteBatch) || m.DeclaringType==typeof(Random)))
                throw new NotSupportedException("Unknown chest animation.");
            yield return op;
        }
        if(layers==0)throw new NotSupportedException("No chest layers.");
    }

    static void ReadLayer(SpriteBatch batch,Texture2D tex,Vector2 position,Rectangle? source,Color tint,
        float rotation,Vector2 origin,float scale,SpriteEffects effects,float depth)
    {
        if(tex==Game1.shadowTexture)return;
        if(tex!=Game1.bigCraftableSpriteSheet || source is not { } frame || !tex.Bounds.Contains(frame) ||
            scale!=4 || rotation!=0 || effects!=SpriteEffects.None)
            throw new NotSupportedException("Unrecognized chest sprite.");
        capture!.Add(new(frame,(position-origin*scale)/4,tint,depth));
    }

    internal static bool TryPose(Chest chest,out Pose pose)
    {
        pose=default;
        // Starter gifts use their own atlas and have no player chest lid.
        if(lid!=null && chest.GetType()==typeof(Chest) && chest.giftbox.Value && chest.Items.Count>0)
        {
            pose=new("giftbox",chest.giftboxIndex.Value,0,0,chest.tint.Value,Color.Black);
            return true;
        }
        if(lid==null || chest.GetType()!=typeof(Chest) || !chest.playerChest.Value || chest.giftbox.Value)return false;
        string id=chest.QualifiedItemId;
        if(id is not ("(BC)130" or "(BC)232" or "(BC)BigChest" or "(BC)BigStoneChest" or "(BC)216" or "(BC)256" or "(BC)248"))
            return false;
        if(chest.fridge.Value!=(id=="(BC)216"))return false;
        var kind=chest.specialChestType.Value;
        if(kind is not (Chest.SpecialChestTypes.None or Chest.SpecialChestTypes.BigChest) &&
            !(id=="(BC)256" && kind==Chest.SpecialChestTypes.JunimoChest) &&
            !(id=="(BC)248" && kind==Chest.SpecialChestTypes.MiniShippingBin))return false;
        pose=new(chest.QualifiedItemId,chest.ParentSheetIndex,chest.startingLidFrame.Value,lid(chest),chest.tint.Value,chest.playerChoiceColor.Value);
        return true;
    }

    internal static PropShape? Read(Chest chest,Vector2 tile,Color[] atlas,PropShape? template)
    {
        capture??=new(4);
        try
        {
            Inspect(chest,null!,(int)tile.X,(int)tile.Y,1);
            if(capture.Count==0)return null;
            var origin=capture[0].At;
            if(capture[0].Frame is not {Width:16,Height:32})return null;
            // The tinted latch is submitted before the lid but lies above
            // it. Preserve submission order among equal layer depths.
            for(int i=1;i<capture.Count;i++)
            {
                var part=capture[i];
                int j=i;
                while(j>0 && capture[j-1].Depth>part.Depth){capture[j]=capture[j-1];j--;}
                capture[j]=part;
            }
            int stride=Game1.bigCraftableSpriteSheet.Width;
            var design=Designs.Craft(chest.ParentSheetIndex,chest.Name,true,chest.QualifiedItemId);
            bool storage=NativeStorage.Model(design);
            Span<uint> ink=stackalloc uint[512];
            ink.Clear();
            foreach(var layer in capture)
            {
                var d=layer.At-origin;
                int x=(int)MathF.Round(d.X),y=(int)MathF.Round(d.Y);
                var r=layer.Frame;
                if(x<0 || y<0 || x+r.Width>16 || y+r.Height>32)return null;
                for(int v=0;v<r.Height;v++)
                for(int u=0;u<r.Width;u++)
                {
                    int k=(v+y)*16+x+u;
                    uint pixel=atlas[(r.Y+v)*stride+r.X+u].PackedValue;
                    // Only the opaque base and lid define the volume. The
                    // native shadow must never become an extra part of the body.
                    if(pixel>>24==255 || storage && NativeStorage.SolidColor(pixel) || ink[k]!=0)
                        ink[k]=WorldGeometry.IconInk(ink[k],pixel,layer.Tint.PackedValue);
                }
            }
            if(template?.Repaint(ink,16,32) is { } recolored)return recolored;
            if(storage)
                return NativeStorage.Fit(design,NativeStorage.Opening(design,chest.startingLidFrame.Value,lid!(chest)),ink);
            return PlacedShape.Fit(Kind.Chest,design,0,0,16,32,false,ink);
        }
        catch(Exception ex)
        {
            log?.LogOnce($"Using map capture for unsupported chest art. {ex.Message}",LogLevel.Trace);
            return null;
        }
        finally{capture.Clear();}
    }
}

internal sealed partial class LiveObjects
{
    sealed class LiveChest
    {
        internal readonly Chest Source;
        internal ChestArt.Pose Pose;
        internal PropShape Model;
        internal Cutout? Body;
        internal LiveChest(Chest source,ChestArt.Pose pose,PropShape model)
        {Source=source;Pose=pose;Model=model;}
    }

    readonly Dictionary<Vector2,LiveChest> chests=new();
    readonly Dictionary<ChestArt.Pose,PropShape> chestFrames=new();
    readonly Dictionary<(string Id,int Index,int Start,int Lid,bool Dyed),PropShape> chestMeshes=new();

    PropShape? ChestFrame(Chest source,Vector2 tile,ChestArt.Pose pose)
    {
        if(chestFrames.TryGetValue(pose,out var shape))return shape;
        if(pose.Id=="giftbox")
        {
            var gift=Game1.giftboxTexture;
            if(gift==null || gift.IsDisposed || gift.Width<16 || (uint)pose.Index>=gift.Height/32 ||
                Atlas(gift) is not { } pixels)return null;
            var ink=new uint[16*32];
            for(int i=0;i<ink.Length;i++)
            {
                uint color=pixels[(pose.Index*32+i/16)*gift.Width+i%16].PackedValue;
                if(color>>24>=224)ink[i]=WorldGeometry.IconInk(0,color,pose.Base.PackedValue);
            }
            var body=PlacedShape.Fit(Kind.Chest,Design.StarterParcel,0,0,16,32,false,ink);
            if(body!=null)
            {
                machineArt.Track(gift.Name);
                if(chestFrames.Count<128)chestFrames.Add(pose,body);
            }
            return body;
        }
        var texture=Game1.bigCraftableSpriteSheet;
        if(ItemRegistry.GetData(pose.Id)?.GetTexture()!=texture || Atlas(texture) is not { } atlas)return null;
        var key=(pose.Id,pose.Index,pose.Start,pose.Lid,pose.Dye!=Color.Black);
        chestMeshes.TryGetValue(key,out var template);
        shape=ChestArt.Read(source,tile,atlas,template);
        if(shape==null)return null;
        if(template==null && chestMeshes.Count<64)chestMeshes.Add(key,shape);
        machineArt.Track(texture.Name);
        // Arbitrary dye colors are possible. Keep current poses on their
        // objects independently of this bounded cache of reusable artwork.
        if(chestFrames.Count>=128)chestFrames.Clear();
        chestFrames.Add(pose,shape);
        return shape;
    }

    bool AddChest(Vector2 tile,Chest source)
    {
        if(!ChestArt.TryPose(source,out var pose) || ChestFrame(source,tile,pose) is not { } shape)return false;
        var chest=new LiveChest(source,pose,shape);
        chests.Add(tile,chest);
        PlaceChest(tile,chest);
        return true;
    }

    bool PlaceChest(Vector2 tile,LiveChest chest)
    {
        var obj=chest.Source;
        if(obj.isTemporarilyInvisible)return pickups.Remove(tile);
        Vector2 at=tile;
        float hop=0;
        if(obj.localKickStartTile is { } start)
        {
            at=Vector2.Lerp(start,tile,obj.kickProgress);
            hop=(float)Math.Sin(obj.kickProgress*Math.PI)*8;
        }
        // Project before rounding. Independently rounding travel and lift
        // makes a vertical kick slide by one pixel against the native art.
        int x=(int)MathF.Round(at.X*16),y=(int)MathF.Round(at.Y*16-hop);
        int rise=(int)MathF.Round(at.Y*16)-y;
        var sheet=chest.Model.Place(x-area.X,y-area.Y-(chest.Pose.Id=="giftbox"?13:16),chest.Body,rise);
        if(pickups.TryGetValue(tile,out var existing) && existing==sheet)return false;
        sheet.ReviewId=obj.QualifiedItemId;
        chest.Body=pickups[tile]=sheet;
        return true;
    }

    bool SyncChests(ref bool changed,bool reload=false)
    {
        if(reload){chestFrames.Clear();chestMeshes.Clear();}
        bool structural=false;
        foreach(var (tile,chest) in chests)
        {
            if(!ChestArt.TryPose(chest.Source,out var pose) || ((reload || pose!=chest.Pose) && !Refresh()))
            {
                changed|=pickups.Remove(tile);
                chests.Remove(tile);
                structural=true;
                continue;
            }
            changed|=PlaceChest(tile,chest);

            bool Refresh()
            {
                var model=ChestFrame(chest.Source,tile,pose);
                if(model==null)return false;
                chest.Model=model;
                chest.Pose=pose;
                return true;
            }
        }
        return structural;
    }
}
