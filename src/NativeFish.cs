using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace StardewPBR;

// The game thread owns the asset reads and queries. Workers only see a
// published school of immutable meshes and paths. Never roll an actual catch.
internal sealed class NativeFish
{
    readonly Dictionary<int,SwimMesh> meshes=new();
    uint[]? atlas;
    int width,height;
    bool disabled;
    int generation;
    public void Refresh(){generation++;meshes.Clear();atlas=null;}

    internal void Update(Scene scene,GameLocation location,IModHelper helper,IMonitor log,float seconds)
    {
        if(disabled || !RenderSettings.Current.On(RenderFeature.Fish) || scene.Water is not { } water)return;
        water.SwimTime=seconds;
        bool yard=ReviewYard.IsReviewMap(location.Name);
        int time=yard?Sky.ReviewTime:Game1.timeOfDay;
        if(water.FishTime==time && water.FishAssets==generation)return;
        try
        {
            if(helper.ModRegistry.IsLoaded("shekurika.WaterFish"))
            {
                disabled=true;
                log.Log("Visible Fish is active. Skipping the PBR school to avoid duplicate fish.",LogLevel.Info);
                return;
            }
            water.FishTime=time;
            water.FishAssets=generation;
            var here=yard?Game1.getLocationFromName(ReviewYard.IsShoreMap(location.Name)?"Beach":"Mountain"):location;
            if(here?.GetData()?.Fish is not {Count:>0} pool || !here.IsOutdoors)
            {
                water.Fish=Array.Empty<Swimmer>();
                return;
            }
            if(atlas==null)
            {
                var art=Game1.content.Load<Texture2D>("LooseSprites/AquariumFish");
                width=art.Width;height=art.Height;
                atlas=new uint[width*height];
                art.GetData(atlas);
            }
            var tanks=Game1.content.Load<Dictionary<string,string>>("Data/AquariumFish");
            var fish=Game1.content.Load<Dictionary<string,string>>("Data/Fish");
            var season=Game1.GetSeasonForLocation(here);
            bool rain=!yard && (here.IsRainingHere() || here.IsGreenRainingHere());
            var random=new Random((int)Game1.stats.DaysPlayed);
            var candidates=new List<(string? Area,SwimMesh Mesh)>();
            foreach(var entry in pool)
            {
                if(entry.IsBossFish || entry.Season is { } whenSeason && whenSeason!=season ||
                    entry.ItemId is not string item || !item.StartsWith("(O)",StringComparison.Ordinal))continue;
                string id=item[3..];
                if(!tanks.TryGetValue(id,out var record) || !fish.TryGetValue(id,out var data) ||
                    !FishHabitat.Active(data,time,rain) ||
                    !GameStateQuery.CheckConditions(entry.Condition,here,Game1.player,random:random))continue;
                var parts=record.Split('/');
                if(parts.Length<2 || parts[1] is not ("fish" or "float" or "eel") ||
                    !int.TryParse(parts[0],out int index) || index<0 || width<24 ||
                    index/(width/24)>(height-24)/48 || height<24)continue;
                if(!meshes.TryGetValue(index,out var mesh))
                    meshes[index]=mesh=new SwimMesh(atlas,width,index);
                if(mesh.Faces.Length>0)candidates.Add((entry.FishAreaId,mesh));
            }
            var areas=new Dictionary<string,SwimMesh[]>();
            SwimMesh? Pick(int x,int y,int seed)
            {
                var tile=new Vector2((x+scene.Frame.Area.X)/16,(y+scene.Frame.Area.Y)/16);
                if(!yard && !here.isTileFishable((int)tile.X,(int)tile.Y))return null;
                string area="";
                if(!yard && here.TryGetFishAreaForTile(tile,out var key,out _))area=key??"";
                if(!areas.TryGetValue(area,out var choices))
                    areas[area]=choices=candidates.Where(pair=>string.IsNullOrEmpty(pair.Area)||pair.Area==area)
                        .Select(pair=>pair.Mesh).Distinct().ToArray();
                return choices.Length==0?null:choices[seed%choices.Length];
            }
            water.Fish=candidates.Count==0?Array.Empty<Swimmer>():
                FishHabitat.Populate(scene,here.Name is "Beach" or "BeachNightMarket" or "IslandSouth" or "IslandWest",Pick);
        }
        catch(Exception ex)
        {
            disabled=true;
            water.Fish=Array.Empty<Swimmer>();
            log.Log("Underwater fish unavailable. Keeping ordinary water lighting. "+ex,LogLevel.Warn);
        }
    }
}
