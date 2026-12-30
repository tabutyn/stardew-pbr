using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.GameData.Machines;
using ItemObject=StardewValley.Object;

namespace StardewPBR;

internal sealed partial class LiveObjects
{
    readonly Dictionary<(Design Design,Rectangle Source),PropShape?> machineFrames=new();

    // The base game's craftable draw uses an explicit effect frame in
    // preference to showNextIndex. On builds without those fields leave
    // the object on the ordinary captured path. Never advance game state.
    static class MachinePose
    {
        static AccessTools.FieldRef<ItemObject,T>? Reader<T>(string name)
        {
            var field=AccessTools.Field(typeof(ItemObject),name);
            return field?.FieldType==typeof(T)?AccessTools.FieldRefAccess<ItemObject,T>(field):null;
        }
        static readonly AccessTools.FieldRef<ItemObject,int>? frame=Reader<int>("_machineAnimationFrame");
        static readonly AccessTools.FieldRef<ItemObject,MachineEffects>? effect=Reader<MachineEffects>("_machineAnimation");
        public static bool Supported=>frame!=null && effect!=null;
        public static int Offset(ItemObject obj)
        {
            int current=frame!(obj);
            return current>=0 && effect!(obj)!=null?current:obj.showNextIndex.Value?1:0;
        }
    }

    // Only single-sprite processors on the native sheet. Lamps, subclass
    // draws, attachments, incubators and machines with additional moving
    // pieces (such as the loom) keep their own draw and capture rules.
    bool AddMachine(Vector2 tile,ItemObject obj)
    {
        var machine=new Machine(obj);
        machines[tile]=machine;
        if(obj.GetType()!=typeof(ItemObject) || obj.isLamp.Value || !MachinePose.Supported)return false;
        var design=Designs.Craft(obj.ParentSheetIndex,obj.Name,false,obj.QualifiedItemId);
        if(design==Design.AutoPetter)return AddPetter(tile,machine);
        // Select by the native draw contract. A newly modelled single-frame
        // craftable automatically gets live placement, even before review.
        if(design is Design.FarmTapper or Design.Textile or Design.Cask or Design.WoodChipper or Design.MiniForge ||
            obj.Name=="Incubator")return false;
        if(design==Design.None)design=Design.Machine;
        var data=ItemRegistry.GetData(obj.QualifiedItemId);
        if(data==null || data.GetTexture()!=Game1.bigCraftableSpriteSheet)return false;
        machine.Design=design;
        if(!SetBody(tile,machine,MachinePose.Offset(obj)))
        {
            machine.Design=Design.None;
            return false;
        }
        return true;
    }

    bool SetBody(Vector2 tile,Machine machine,int offset)
    {
        var obj=machine.Source;
        int index=obj.ParentSheetIndex;
        if(machine.Design==Design.AutoGrabber && (index!=165 || offset is <0 or >1) ||
            machine.Design==Design.MushroomLog && (index!=283 || offset is <0 or >1) ||
            machine.Design==Design.Crystalarium && (index!=21 || offset!=0) ||
            machine.Design==Design.CoffeeMaker && (index!=246 || offset!=0))return false;
        var data=ItemRegistry.GetData(obj.QualifiedItemId);
        var texture=Game1.bigCraftableSpriteSheet;
        if(data==null || texture==null || data.GetTexture()!=texture)return false;
        var rect=data.GetSourceRect(offset,index);
        if(rect.Width!=16 || rect.Height!=32 || !texture.Bounds.Contains(rect))return false;
        var design=machine.Design==Design.MushroomLog && offset==1?Design.RipeMushroomLog:machine.Design;
        if(CapsuleArt.Model(design))
        {
            design=CapsuleArt.Frame(rect.Y/32*(texture.Width/16)+rect.X/16);
            if(design==Design.None)return false;
        }
        if(design==Design.Kiln)
        {
            design=NativeUtilityFixtures.KilnFrame(texture.Width/16,rect.X,rect.Y);
            if(design==Design.None)return false;
        }
        var key=(design,rect);
        if(!machineFrames.TryGetValue(key,out var model))
        {
            if(Atlas(texture) is not { } atlas)return false;
            machineArt.Track(texture.Name);
            Span<uint> samples=stackalloc uint[16*32];
            for(int y=0;y<32;y++)
            for(int x=0;x<16;x++)
                samples[16*y+x]=atlas[(rect.Y+y)*texture.Width+rect.X+x].PackedValue;
            model=PlacedShape.Machine(design,samples) ??
                PropShape.Fit(Kind.Machine,16,32,samples.ToArray(),false);
            machineFrames[key]=model;
        }
        if(model==null)return false;
        int left=(int)tile.X*16-area.X,top=(int)tile.Y*16-area.Y;
        machine.Index=index;
        machine.Offset=offset;
        machine.Body=model.Place(left,top-16,machine.Body);
        machine.Body.ReviewId=obj.QualifiedItemId;
        machine.Hidden=obj.isTemporarilyInvisible;
        if(machine.Hidden)pickups.Remove(tile);
        else pickups[tile]=machine.Body;
        return true;
    }

    bool Narrow(Vector2 tile)=>machines.ContainsKey(tile-Vector2.UnitX) || machines.ContainsKey(tile+Vector2.UnitX);

    // The list event owns creation and removal. Sample in-place changes
    // just before drawing, including an item collected while a section
    // was building. Publish arrays only if something actually changed.
    public bool SyncMachines()
    {
        bool bodies=false,products=false,structural=false;
        foreach(var (tile,machine) in machines)
        {
            var obj=machine.Source;
            if(machine.Body!=null)
            {
                int offset=machine.Design==Design.AutoPetter?1:MachinePose.Offset(obj);
                if(machine.Offset!=offset || machine.Index!=obj.ParentSheetIndex)
                {
                    if(!SetBody(tile,machine,offset))
                    {
                        machine.Body=null;
                        pickups.Remove(tile);
                        structural=true;
                    }
                    bodies=true;
                    pettersDirty|=machine.Design==Design.AutoPetter;
                }
                else if(machine.Hidden!=obj.isTemporarilyInvisible)
                {
                    machine.Hidden=obj.isTemporarilyInvisible;
                    if(machine.Hidden)pickups.Remove(tile);
                    else pickups[tile]=machine.Body;
                    bodies=true;
                    pettersDirty|=machine.Design==Design.AutoPetter;
                }
            }
            var placard=PlacardState.Read(obj);
            if(placard!=machine.Placard)
            {
                machine.Placard=placard;
                structural=true;
            }
            var product=Ready(obj);
            bool narrow=product!=null && Narrow(tile);
            if(product==machine.Product && (product==null || machine.Narrow==narrow && machine.Initialized))continue;
            machine.Product=product;
            machine.Narrow=narrow;
            machine.Initialized=true;
            MakeSign(tile,machine);
            products=true;
        }
        structural|=SyncChests(ref bodies) | SyncPetters(ref bodies);
        if(bodies)sheets.Replace(pickups.Values);
        if(products || signsDirty)PublishSigns();
        return structural;
    }
}
