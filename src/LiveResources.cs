using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;

namespace StardewPBR;

internal sealed partial class Capture
{
    static bool KeepClump(ResourceClump __instance)=>
        !backgroundOnly || detached?.Resources.Owns(__instance)!=true;
}

// Resource clumps have their own native collection. They may cover many
// tiles, share a position with ordinary objects, or appear as a giant crop
// after a group of plants has been removed. Track identity, not just a tile.
internal sealed class LiveResources
{
    static bool available;
    static IMonitor? log;

    public static void Hook(Harmony harmony,IMonitor monitor)
    {
        try
        {
            foreach(var type in new[]{typeof(ResourceClump),typeof(GiantCrop)})
                harmony.Patch(AccessTools.DeclaredMethod(type,"draw",new[]{typeof(SpriteBatch)}),
                    prefix:new HarmonyMethod(typeof(Capture),"KeepClump"));
            available=true;
            log=monitor;
        }
        catch(Exception ex)
        {
            monitor.Log($"Large resources will use map capture. {ex.Message}",LogLevel.Warn);
        }
    }

    readonly record struct State(Vector2 Tile,int Index,int Width,int Height,string? Texture,string? Crop)
    {
        public static State From(ResourceClump item)=>new(item.Tile,item.parentSheetIndex.Value,
            item.width.Value,item.height.Value,item.textureName.Value,(item as GiantCrop)?.Id);
    }

    sealed class Entry
    {
        public State Pose;
        public Cutout? Body;
        public bool Seen;
        public bool Captured;
    }

    readonly GameLocation location;
    readonly MapWindow area;
    readonly LiveObjects objects;
    readonly Dictionary<ResourceClump,Entry> entries=new(ReferenceEqualityComparer.Instance);
    readonly record struct FrameKey(Texture2D Texture,Rectangle Source,Kind Kind);
    sealed record FrameShape(uint[] Pixels,PropShape? Model);
    readonly Dictionary<FrameKey,FrameShape> shapes=new();
    readonly ObjectSheets sheets=new();
    internal readonly SceneArt Art=new();

    public LiveResources(GameLocation location,MapWindow area,LiveObjects objects)
    {
        this.location=location;
        this.area=area;
        this.objects=objects;
        Sync(initial:true);
    }

    internal Cutout? Body(ResourceClump source)=>entries.GetValueOrDefault(source)?.Body;
    internal bool Owns(ResourceClump source)=>entries.TryGetValue(source,out var entry) && entry.Body!=null;
    internal Cutout[] Include(Cutout[] actors,View view)=>sheets.Include(actors,view);

    internal bool MembershipChanged;
    internal bool Sync(bool initial=false,bool reload=false)
    {
        // A content notification can coincide with an add or removal.
        // Reconcile both in one pass. Only fallback art affects the map.
        Dictionary<(Rectangle,Kind),FrameShape>? previous=null;
        if(reload)
        {
            previous=new();
            foreach(var (key,frame) in shapes)previous[(key.Source,key.Kind)]=frame;
            shapes.Clear();
        }
        bool publish=false,rebuild=false;
        if(initial || MembershipChanged)
        {
            MembershipChanged=false;
            foreach(var pair in entries)pair.Value.Seen=false;
            foreach(var source in location.resourceClumps)
            {
                if(!entries.TryGetValue(source,out var entry))
                {
                    entry=new Entry{Pose=State.From(source)};
                    entries.Add(source,entry);
                    if(!reload)Update(source,entry);
                }
                entry.Seen=true;
            }
            foreach(var (source,entry) in entries)
            {
                if(entry.Seen)continue;
                entries.Remove(source);
                publish|=entry.Body!=null;
                rebuild|=entry.Captured;
            }
        }
        // Net fields can change on the same instance without a list edit.
        foreach(var (source,entry) in entries)
        {
            var current=State.From(source);
            if(!reload && current==entry.Pose)continue;
            entry.Pose=current;
            Update(source,entry);
        }
        if(publish)sheets.Replace(entries.Values.Where(e=>e.Body!=null).Select(e=>e.Body!));
        return rebuild;

        void Update(ResourceClump source,Entry entry)
        {
            publish|=entry.Body!=null;
            rebuild|=entry.Captured;
            var last=entry.Body;
            entry.Body=null;
            var pose=entry.Pose;
            int x=(int)pose.Tile.X*16-area.X,y=(int)pose.Tile.Y*16-area.Y;
            bool inside=x<area.Width && y<area.Height+(source is GiantCrop?16:0) &&
                x+pose.Width*16>0 && y+pose.Height*16>0;
            // Never layer a live mesh over a previously captured fallback.
            if(inside && !entry.Captured && available)
                entry.Body=Read(source,pose,x,y,last,previous);
            entry.Captured=inside && entry.Body==null;
            rebuild|=entry.Captured;
            publish|=entry.Body!=null;
        }
    }

    Cutout? Read(ResourceClump item,State state,int x,int y,Cutout? last,
        Dictionary<(Rectangle,Kind),FrameShape>? previous)
    {
        if(state.Width is <1 or >8 || state.Height is <1 or >8)return null;
        int w=state.Width*16,h=state.Height*16;
        try
        {
            Texture2D texture;
            Rectangle rect;
            Kind kind;
            if(item.GetType()==typeof(GiantCrop))
            {
                Art.Track("Data/GiantCrops");
                var data=((GiantCrop)item).GetData();
                if(data?.Texture is not {Length:>0} asset || state.Width!=data.TileSize.X ||
                    state.Height!=data.TileSize.Y || h>112)return null;
                Art.Track(asset);
                texture=Game1.content.Load<Texture2D>(asset);
                kind=Kind.GiantCrop;
                h+=16;
                y-=16;
                rect=new(data.TexturePosition.X,data.TexturePosition.Y,w,h);
            }
            else
            {
                if(item.GetType()!=typeof(ResourceClump))return null;
                switch(state.Index)
                {
                    case ResourceClump.stumpIndex:kind=Kind.Stump;break;
                    case ResourceClump.hollowLogIndex:kind=Kind.FallenLog;break;
                    case ResourceClump.meteoriteIndex:
                    case ResourceClump.boulderIndex:
                    case ResourceClump.mineRock1Index:
                    case ResourceClump.mineRock2Index:
                    case ResourceClump.mineRock3Index:
                    case ResourceClump.mineRock4Index:
                    case ResourceClump.quarryBoulderIndex:kind=Kind.Rock;break;
                    default:return null;
                }
                Art.Track(state.Texture);
                texture=state.Texture==null?Game1.objectSpriteSheet:Game1.content.Load<Texture2D>(state.Texture);
                rect=Game1.getSourceRectForStandardTileSheet(texture,state.Index,16,16);
                rect.Width=w;rect.Height=h;
            }
            if(texture.IsDisposed || texture.Format!=SurfaceFormat.Color || !texture.Bounds.Contains(rect))return null;
            var key=new FrameKey(texture,rect,kind);
            if(!shapes.TryGetValue(key,out var frame))
            {
                Art.Track(texture.Name);
                var pixels=new Color[w*h];
                if(objects.Atlas(texture) is { } atlas)
                {
                    for(int v=0;v<h;v++)Array.Copy(atlas,(rect.Y+v)*texture.Width+rect.X,pixels,v*w,w);
                }
                else ShadowTextures.Crop(texture,rect,pixels);
                var packed=Array.ConvertAll(pixels,p=>p.PackedValue);
                // Several clumps sit on one atlas. Reuse only when all
                // channels match, since the relief also depends on color.
                if(previous!=null && previous.TryGetValue((rect,kind),out var old) &&
                    old.Pixels.AsSpan().SequenceEqual(packed))frame=old;
                else frame=new(packed,PropShape.Resource(kind,w,h,packed,
                    FieldWood.Match(kind,texture==Game1.objectSpriteSheet,w,h),
                    kind==Kind.Rock && texture==Game1.objectSpriteSheet && w==h
                        ?FieldStone.Match(state.Index,w):Boulder.None));
                if(shapes.Count>=128)shapes.Clear();
                shapes.Add(key,frame);
            }
            var placed=frame.Model?.Place(x,y,last);
            if(placed!=null)
            {
                placed.ReviewId=state.Crop!=null?"giantcrop:"+state.Crop:"resource:"+state.Index;
                placed.ReviewAsset=texture.Name;
            }
            return placed;
        }
        catch(Exception ex)
        {
            log?.LogOnce($"Using map capture for unsupported resource art. {ex.Message}",LogLevel.Trace);
            return null;
        }
    }
}
