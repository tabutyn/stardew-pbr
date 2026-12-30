using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

namespace StardewPBR;

internal sealed partial class ReviewYard
{
    sealed record Home(GameLocation Place,Vector2 Position,int Facing);
    Home? home;
    List<ReviewDestination>? catalog;
    List<Section>? fixedPages;
    ReviewDestination[] route=Array.Empty<ReviewDestination>();
    int routeIndex=-1;
    readonly List<ReviewDestination> history=new();
    int historyIndex=-1;
    ReviewDestination? requested,framing,current;
    GameLocation? destination;
    bool returningHome;
    bool OnLandmark=>!Active && current?.Map is { } point && point.Region==Game1.currentLocation.Name;
    Station? LandmarkStation(System.Numerics.Vector3 hit)
    {
        if(live.ReviewFrame is not { } frame || Game1.currentLocation is not { } place)return null;
        var source=OnLandmark?current!.Map!.Source:CliffVisit.ForAsset(place.mapPath.Value)?.Source??place.Name;
        int x=(int)hit.X,y=(int)(hit.Y-hit.Z);
        string? id=place.Name=="Town"?TownStreet.Target(frame,x,y):null;
        if(id==null && GroundSprite.At(live.ReviewScene,hit.X,hit.Y,hit.Z) &&
            editor.ReadTile(new(){X=hit.X,Y=hit.Y,Z=hit.Z}) is { } tile)
        {
            string family=ShoreCatalog.Family(tile.Sheet);
            if(CliffVisit.Target(source,family,tile.Layer,x/16,y/16,tile.Number))
                id=CliffVisit.Id(family,tile.Number);
            else if(ShoreCatalog.Known(family,tile.Number))id=$"shore:{family}:{tile.Number}";
        }
        return id!=null && entries.TryGetValue(id,out var entry)?
            new(new Model(id,entry.Name,entry.Category),x/16,1,y,entry.GeometryRevision):null;
    }
    int waiting;
    internal bool CanReturn=>home!=null || InStudy || Active;
    internal bool ActiveRoom=>InRoom;
    internal IEnumerable<ReviewDestination> NearbyExhibits()
    {
        if(!Active || InRoom || sections[section].Slots.Length==0)yield break;
        foreach(var station in stations)
        {
            var model=station.Exhibit;
            yield return new(model.Id,"Developer yard",model.Category,model.Name,Page:sections[section].Key,Model:model.Id);
        }
    }
    internal IEnumerable<WorldNote> UnplacedNotes()=>notes.Load().Where(n=>IsQueueMap(n.Map) && n.ModelId==null);
    internal bool HasRoute=>route.Length>0 || history.Count>0;
    internal IReadOnlyList<ReviewDestination> Destinations=>catalog??=Index();
    internal void BackToAisle(){if(live.CloseOrbitForReview())LeaveRoom();}
    internal void RoomFeedback(){if(live.CloseOrbitForReview())JumpToNotes();}

    List<ReviewDestination> Index()
    {
        var sites=ReviewDestination.Landmarks().ToList();
        var buildings=DataLoader.Buildings(Game1.content);
        fixedPages=BuildSections();
        foreach(var page in fixedPages)
        {
            if(page.Cliff?.Visit!=null)continue;
            var visible=page.Slots.Where(s=>s.Visible).Select(s=>s.Exhibit).ToArray();
            if(page.Coast!=null || page.Cliff!=null)
                sites.Add(new("yard/"+page.Key,"Developer yard",page.Coast!=null?"Shoreline":"Cliffs",page.Label,Page:page.Key));
            else if(visible.Length>0)
            {
                var topic=visible[0].Category;
                string title=page.Key.All(char.IsDigit)?$"{page.Label} · {visible[0].Name}":page.Label;
                sites.Add(new("yard/"+page.Key,"Developer yard",topic,title,Page:page.Key));
                foreach(var item in visible)
                {
                    if(!item.Id.StartsWith("building:",StringComparison.Ordinal) ||
                        !buildings.TryGetValue(item.Id[9..],out var data) || data.HumanDoor.X<0 ||
                        string.IsNullOrEmpty(data.IndoorMap) && string.IsNullOrEmpty(data.NonInstancedIndoorLocation))continue;
                    sites.Add(new("room/"+item.Id,"Developer yard","Interiors",item.Name,Page:page.Key,Model:item.Id));
                }
            }
        }
        foreach(var name in new[]{"FarmHouse","Saloon","Hospital","SeedShop","ScienceHouse","Blacksmith","FishShop",
            "ArchaeologyHouse","AdventureGuild","CommunityCenter","AnimalShop","HarveyRoom","JojaMart","WizardHouse"})
        {
            if(Game1.getLocationFromName(name) is not { } room)continue;
            var exit=room.warps.OrderByDescending(w=>w.Y).FirstOrDefault();
            if(exit!=null)sites.Add(new("inside/"+name,name,"Interiors",name,new(name,name,exit.X,exit.Y-1)));
        }
        return sites;
    }

    // Approval order is an itinerary. Never derive the section, slot or note
    // coordinate from a model's rank in that itinerary.
    IEnumerable<ReviewDestination> Queue()
    {
        var sites=Destinations;
        Reload();
        if(!reviewLoaded)yield break;
        var models=new List<ReviewDestination>();
        foreach(var page in fixedPages!.Concat(CliffAssemblies()))
        {
            foreach(var (item,visible) in page.Slots)
                if(visible)models.Add(new(item.Id,"Developer yard",item.Category,item.Name,Page:page.Key,Model:item.Id));
            var ids=page.Coast?.Models??page.Cliff?.Models;
            if(ids is not {Length:>0})continue;
            var leader=ids.MinBy(Status)!;
            models.Add(new("assembly/"+page.Key,"Developer yard",page.Label,page.Label,page.Cliff?.Visit,page.Key,leader));
        }
        models.AddRange(sites.Where(site=>site.Id.StartsWith("town:",StringComparison.Ordinal)));
        foreach(var site in SpriteInventory.Queue(models,d=>d.Model!,entries,comments))yield return site;
    }

    internal void NextReview()
    {
        if(!Ready())return;
        route=Array.Empty<ReviewDestination>();
        routeIndex=-1;
        if(historyIndex+1<history.Count){Go(history[++historyIndex]);return;}
        var visited=history.Select(d=>d.Id).ToHashSet(StringComparer.Ordinal);
        var queue=Queue().ToArray();
        if(queue.Length==0){Hint("No review entries available.");return;}
        var next=queue.FirstOrDefault(d=>!visited.Contains(d.Id));
        if(next==null){history.Clear();historyIndex=-1;next=queue[0];}
        history.Add(next);historyIndex++;
        Go(next);
    }
    internal void StepReview(int step)
    {
        if(!Ready())return;
        if(route.Length>0)
        {
            routeIndex=(routeIndex+step+route.Length)%route.Length;
            Go(route[routeIndex]);
        }
        else if(step<0 && historyIndex>0)Go(history[--historyIndex]);
        else if(step>0)NextReview();
        else
        {
            // Going back from the first review wraps within the itinerary,
            // never into an unrelated physical aisle.
            var visited=history.Select(d=>d.Id).ToHashSet(StringComparer.Ordinal);
            var prior=Queue().LastOrDefault(d=>!visited.Contains(d.Id));
            if(prior==null)
            {
                if(history.Count>0)Go(history[historyIndex=history.Count-1]);
                return;
            }
            history.Insert(0,prior);
            historyIndex=0;
            Go(prior);
        }
    }
    internal void Navigate(ReviewDestination[] choices,ReviewDestination site)
    {
        if(!Ready())return;
        route=choices;
        routeIndex=Array.IndexOf(route,site);
        Go(site);
    }

    bool Ready()=>!crossing && destination==null && !editor.Editing && !live.EditingNote &&
        LiveLighting.Available() && !Game1.eventUp && !Game1.player.UsingTool && live.CloseOrbitForReview();
    void Go(ReviewDestination site)
    {
        home??=new(origin??study?.Outside??Game1.currentLocation,
            origin!=null?originTile.ToVector2()*64:study!=null?study.Position.ToVector2()*64:Game1.player.Position,
            origin!=null?originDirection:study?.Facing??Game1.player.FacingDirection);
        requested=site;
        framing=null;
        waiting=0;
        pendingRoom=null;
        returningHome=false;
        live.RequestBareMap=false;
    }
    internal void ReturnHome()
    {
        if(!Ready())return;
        requested=framing=null;
        live.RequestBareMap=false;
        returningHome=true;
        waiting=0;
    }
    void ResetRoute()
    {
        catalog=null;fixedPages=null;
        home=null;requested=framing=current=null;destination=null;
        route=Array.Empty<ReviewDestination>();history.Clear();historyIndex=routeIndex=-1;
        returningHome=false;waiting=0;
        live.RequestBareMap=false;
    }
    static Point Landing(GameLocation map,Point wanted)
    {
        var floor=map.Map.GetLayer("Back");
        for(int radius=0;radius<16;radius++)
        for(int dy=-radius;dy<=radius;dy++)
        for(int dx=-radius;dx<=radius;dx++)
        {
            if(Math.Abs(dx)+Math.Abs(dy)!=radius)continue;
            var p=wanted+new Point(dx,dy);
            if((uint)p.X>=floor.LayerWidth || (uint)p.Y>=floor.LayerHeight ||
                floor.Tiles[p.X,p.Y]==null || map.isWaterTile(p.X,p.Y))continue;
            if(map.isTilePassable(p.ToVector2()) && map.isTileLocationOpen(p.ToVector2()) &&
                !map.warps.Any(w=>w.X==p.X && w.Y==p.Y))return p;
        }
        throw new InvalidOperationException("No walkable landing near "+wanted);
    }
    static GameLocation? WorldLocation(ReviewDestination site)
    {
        if(site.Map is not {Phase:0,Through:null} visit || visit.Dungeon)return null;
        var location=Game1.getLocationFromName(visit.Region);
        if(location==null)return null;
        if(site.Id.StartsWith("inside/",StringComparison.Ordinal) || site.Camera!=null || site.Stair!=null)return location;
        return TerrainMapKey.From(location.mapPath.Value,visit.Region)==TerrainMapKey.From(visit.Asset,visit.Region)?location:null;
    }
    void AdvanceRoute()
    {
        if(requested==null && !returningHome && destination==null && framing==null)return;
        if(!Context.IsWorldReady || Game1.activeClickableMenu!=null || Game1.eventUp)return;
        if(++waiting>1800)
        {
            CancelTrip("Timed out waiting for the destination.");
            return;
        }
        if(crossing || Game1.fadeToBlack || !Context.IsPlayerFree)return;
        if(destination!=null)
        {
            if(Game1.currentLocation!=destination)return;
            destination=null;
            Reload();
        }
        if(framing!=null)
        {
            if(!live.GeometryEnabled || Frame(framing))framing=null;
            return;
        }
        if(!returningHome && requested==null)return;
        if(InStudy){ToggleStudy();return;}
        if(returningHome)
        {
            if(Active){Leave();return;}
            if(home is { } back)
            {
                if(Game1.currentLocation!=back.Place)
                {
                    destination=back.Place;
                    Warp(back.Place,(back.Position/64).ToPoint(),back.Facing);
                    return;
                }
                Game1.player.Position=back.Position;
                Game1.player.FacingDirection=back.Facing;
                Game1.forceSnapOnNextViewportUpdate=true;
            }
            ResetRoute();
            return;
        }
        var site=requested!;
        var place=WorldLocation(site);
        if(Active && (place!=null || site.Id=="study")){Leave();return;}
        if(InRoom){LeaveRoom();return;}
        requested=null;
        current=site;
        if(site.Id=="study"){ToggleStudy();return;}
        if(place!=null)
        {
            var stop=site.Map!;
            var tile=Landing(place,new(stop.X,stop.Y));
            if(site.Camera!=null || site.Stair!=null)framing=site;
            if(place!=Game1.currentLocation)
            {
                destination=place;
                Warp(place,tile,2);
            }
            else Move(tile);
            Reload();
            return;
        }
        if(site.Map is { } variant)
        {
            bool water=site.Topic=="Water";
            Open(0,water:water,fromNativeMap:variant);
            return;
        }
        _=Destinations;
        var pages=fixedPages!;
        int index=pages.FindIndex(p=>p.Key==site.Page);
        if(index<0){Hint("This exhibit is unavailable.");return;}
        if(site.Id.StartsWith("room/",StringComparison.Ordinal))pendingRoom=site.Model;
        if(Active && sections[section].Key==site.Page)FocusStation();
        else Open(index);
    }
    void CancelTrip(string message)
    {
        requested=framing=null;
        live.RequestBareMap=false;
        destination=null;returningHome=crossing=false;
        if(!Active && !InStudy)Clear();
        Hint(message);
    }
    static void Move(Point tile)
    {
        Game1.player.setTileLocation(tile.ToVector2());
        Game1.forceSnapOnNextViewportUpdate=true;
    }
    void FocusStation()
    {
        if(InRoom || !Active || current?.Page!=sections[section].Key)return;
        if(current.Model is { } id && stations.FirstOrDefault(s=>s.Exhibit.Id==id) is { } station)
        {
            Point tile=sections[section].Coast!=null || sections[section].Cliff!=null?
                new(station.Left,station.FootY/16):new(station.Left+station.Width/2,FrontRow);
            try{Move(Landing(yard!,tile));}
            catch(InvalidOperationException){Hint("This model has no adjacent landing.");}
        }
        else if(current.Model==null && sections[section].Slots.Length!=0)Move(new(LeftStart,FrontRow));
    }
    bool Frame(ReviewDestination site)
    {
        if(!live.CanStartOrbit)return false;
        string? view=site.Camera;
        if(view=="walkway")return true;
        if(site.Stair==null && view?.EndsWith("-orbit",StringComparison.Ordinal)!=true)
        {
            live.RequestBareMap=true;
            if(!live.OpenSceneTerrain(view))return false;
            live.RequestBareMap=false;
            return true;
        }
        Point? focus=view switch {
            "mountain-robin-orbit"=>new(14*16,16*16),
            "mountain-north-orbit"=>new(10*16,2*16),
            "farm-path-orbit"=>new(41*16,6*16),"town-stairs-orbit"=>new(20*16+8,45*16+8),
            "town-landing-orbit"=>new(24*16+13,40*16+CliffBoundary.Lip),"town-approach-orbit"=>new(323,656),
            "town-west-orbit"=>new(18*16+8,46*16+8),"town-east-orbit"=>new(2023,1294),
            "town-bend-orbit"=>new(59*16+12,49*16+8),_=>null};
        if(site.Stair is { } stair && live.ReviewScene?.Terrain?.Landscape is { } land && stair.Flight(land) is { } run)
            focus=new(run.X+run.Width/2,run.Top);
        Orbit? angle=site.Stair!=null?new(35,43):view switch {
            "mountain-robin-orbit"=>new Orbit(32,46),
            "mountain-north-orbit"=>new Orbit(12,46),
            "town-approach-orbit"=>new Orbit(165,68),"town-landing-orbit"=>new Orbit(140,36),_=>null};
        float zoom=site.Stair!=null?1.65f:view switch {
            "town-landing-orbit"=>3.5f,"mountain-north-orbit"=>2.25f,_=>1.5f};
        return live.OpenSceneOrbit(focus,angle,zoom);
    }
}
