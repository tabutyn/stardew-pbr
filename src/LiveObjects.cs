using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI.Events;
using StardewValley;
using ItemObject=StardewValley.Object;

namespace StardewPBR;

// Owned by the game thread, paired with one capture window. Workers get
// immutable arrays of cutouts, never game objects or mutable dictionaries.
internal sealed class LiveObjects
{
    readonly MapWindow area;
    readonly Dictionary<Vector2,Cutout> pickups=new();
    readonly Dictionary<Vector2,Machine> machines=new();
    readonly Dictionary<string,Color[]> art=new();
    readonly List<(Fence Fence,bool Gate,bool Open,bool Intact)> fences=new();
    readonly ObjectSheets sheets=new();
    Cutout[]? signs;
    sealed class Machine
    {
        public readonly ItemObject Source;
        public string? Product;
        public Machine(ItemObject source){Source=source;Product=Ready(source);}
        public Cutout[] Layers=Array.Empty<Cutout>();
    }

    static string? Ready(ItemObject obj)=>obj.readyForHarvest.Value?obj.heldObject.Value?.QualifiedItemId:null;
    public static bool Loose(ItemObject obj)=>!obj.bigCraftable.Value && obj is not Fence &&
        (obj.isSpawnedObject.Value || obj.QualifiedItemId=="(O)430") && !obj.IsBreakableStone();

    public LiveObjects(GameLocation location,Frame frame)
    {
        area=frame.Area;
        foreach(var (tile,obj) in location.objects.Pairs)
        {
            if(!Inside(tile))continue;
            if(obj is Fence fence)
                fences.Add((fence,fence.isGate.Value,fence.gatePosition.Value==Fence.gateOpenedPosition,fence.health.Value>0));
            else if(obj.bigCraftable.Value)machines[tile]=new(obj);
            else if(Loose(obj))Add(tile,obj);
        }
        sheets.Replace(pickups.Values);
        // Keep the original layered tint for already finished products.
        foreach(var group in frame.World.Signs.Values.GroupBy(s=>new Vector2(
            (area.X+s.AnchorX)/16,(area.Y+s.AnchorY)/16)))
            if(machines.TryGetValue(group.Key,out var machine))machine.Layers=group.ToArray();
        foreach(var (tile,machine) in machines)
            if(machine.Product!=null && machine.Layers.Length==0)MakeSign(tile,machine);
        PublishSigns();
    }

    bool Inside(Vector2 tile)=> (uint)((int)tile.X*16-area.X)<area.Width &&
        (uint)((int)tile.Y*16-area.Y)<area.Height;

    // Never read back a whole atlas when an item spawns. Cache the local
    // source rectangle once per item type and per location.
    Cutout? Picture(string id,int x,int bottom,bool bubble=false)
    {
        int w=bubble?20:16,h=bubble?24:16;
        if(!art.TryGetValue(id,out var pixels))
        {
            Texture2D texture;
            Rectangle rect;
            if(bubble){texture=Game1.mouseCursors;rect=new(141,465,20,24);}
            else
            {
                var data=ItemRegistry.GetData(id);
                if(data==null)return null;
                texture=data.GetTexture();rect=data.GetSourceRect();
            }
            if(texture.IsDisposed || texture.Format!=SurfaceFormat.Color || !texture.Bounds.Contains(rect) ||
                rect.Width!=w || rect.Height!=h)return null;
            pixels=new Color[w*h];
            texture.GetData(0,rect,pixels,0,pixels.Length);
            art[id]=pixels;
        }
        var layer=new Cutout(x,bottom,w,h);
        for(int j=0;j<h;j++)
        for(int i=0;i<w;i++)
        {
            var pixel=pixels[j*w+i];
            if(pixel.A>=128)layer.Paint(x-w/2+i,bottom-h+j,pixel.PackedValue);
        }
        return layer;
    }

    void Add(Vector2 tile,ItemObject obj)
    {
        if(Picture(obj.QualifiedItemId,(int)tile.X*16+8-area.X,(int)tile.Y*16+16-area.Y) is { } sheet)
            pickups[tile]=sheet;
    }

    public bool Apply(ObjectListChangedEventArgs e)
    {
        bool structural=false;
        foreach(var (tile,obj) in e.Removed)
            if(Inside(tile) && !pickups.Remove(tile) && !Loose(obj))structural=true;
        foreach(var (tile,obj) in e.Added)
        {
            if(!Inside(tile))continue;
            if(Loose(obj))Add(tile,obj);
            else structural=true;
        }
        sheets.Replace(pickups.Values);
        return structural;
    }

    void MakeSign(Vector2 tile,Machine machine)
    {
        machine.Layers=Array.Empty<Cutout>();
        if(machine.Product==null)return;
        int cx=(int)tile.X*16+8-area.X,top=(int)tile.Y*16-area.Y;
        if(Picture(machine.Product,cx,top-11) is not { } item ||
            Picture("#bubble",cx,top-5,true) is not { } back)return;
        var pair=new WorldGeometry();
        pair.Sign(0,back,cx,top+12,false);
        pair.Sign(1,item,cx,top+12,true);
        if(machines.ContainsKey(tile-Vector2.UnitX) || machines.ContainsKey(tile+Vector2.UnitX))
            pair.FitBackdrop(0);
        machine.Layers=new[]{pair.Signs[0],item};
    }

    void PublishSigns()=>signs=machines.Values.SelectMany(m=>m.Layers).ToArray();

    // Machines change their held item in place, without a map list event.
    // Check just the subscribed objects, even during a pickup animation.
    public bool Poll()
    {
        bool dirty=false;
        foreach(var (tile,machine) in machines)
        {
            var id=Ready(machine.Source);
            if(id==machine.Product)continue;
            machine.Product=id;
            MakeSign(tile,machine);
            dirty=true;
        }
        if(dirty)PublishSigns();
        foreach(var (f,gate,open,intact) in fences)
            if(gate!=f.isGate.Value || open!=(f.gatePosition.Value==Fence.gateOpenedPosition) ||
                intact!=(f.health.Value>0))return true;
        return false;
    }

    public Cutout[] Compose(Scene scene,Cutout[] actors,View view,out bool indicatorsChanged)
    {
        indicatorsChanged=signs!=null;
        if(signs!=null){scene.Signs=signs;signs=null;}
        return sheets.Include(actors,view);
    }
}
