using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.GameData.Buildings;
using StardewValley.Objects;
using StardewValley.Locations;

namespace StardewPBR;

internal sealed partial class ReviewYard
{
    const string InteriorPrefix="StardewPBR_ReviewRoom_";
    internal static bool IsInteriorMap(string name)=>name.StartsWith(InteriorPrefix,StringComparison.Ordinal) ||
        name.StartsWith("Temp_"+InteriorPrefix,StringComparison.Ordinal);
    internal static bool IsObjectReviewMap(string name)=>IsReviewMap(name) || IsInteriorMap(name);

    RoomVisit? roomVisit;
    bool InRoom=>roomVisit!=null && ReferenceEquals(Game1.currentLocation,roomVisit.Room);
    sealed record RoomVisit(GameLocation Room,Station Station,Point Exit,Point Return);

    sealed class ReviewBuilding : Building
    {
        readonly ReviewYard review;
        readonly BuildingData data;
        GameLocation? instance;
        Point? exit;
        internal string ModelId {get;}
        internal Point Door=>new(tileX.Value+data.HumanDoor.X,tileY.Value+data.HumanDoor.Y);

        internal ReviewBuilding(ReviewYard review,string id,Vector2 tile,BuildingData data):base(id,tile)
        {
            this.review=review;
            this.data=data;
            ModelId="building:"+id;
            instance=indoors.Value;
        }

        public override bool doAction(Vector2 tile,Farmer who)
        {
            if(who.IsLocalPlayer && data.HumanDoor.X>=0 && data.HumanDoor.Y>=0 && tile.ToPoint()==Door &&
                (instance!=null || !string.IsNullOrEmpty(data.IndoorMap) ||
                 !string.IsNullOrEmpty(data.NonInstancedIndoorLocation)))
                return review.EnterRoom(this);
            return base.doAction(tile,who);
        }

        internal GameLocation? Room()
        {
            string name="Temp_"+InteriorPrefix+Uri.EscapeDataString(buildingType.Value);
            if(instance!=null)
            {
                instance.uniqueName.Value=name;
                return instance;
            }
            // A farmhouse or greenhouse may name a global interior. Use
            // its map with a new location, never the saved location itself.
            var original=string.IsNullOrEmpty(data.NonInstancedIndoorLocation)?null:
                Game1.getLocationFromName(data.NonInstancedIndoorLocation);
            string? map=!string.IsNullOrEmpty(data.IndoorMap)?"Maps/"+data.IndoorMap:original?.mapPath.Value;
            if(string.IsNullOrEmpty(map))return null;
            bool sameMap=original?.mapPath.Value is { } path && string.Equals(path.Replace('\\','/'),
                map.Replace('\\','/'),StringComparison.OrdinalIgnoreCase);
            instance=sameMap && original is DecoratableLocation
                ?new DecoratableLocation(map,name):new GameLocation(map,name);
            if(sameMap && original!=null)
            {
                if(original is DecoratableLocation home && instance is DecoratableLocation room)
                    foreach(var (id,tiles) in home.wallpaperTiles)
                        room.wallpaperTiles[id]=new(tiles);
                foreach(var furnishing in original.furniture)
                    if(furnishing.getOne() is Furniture copy)
                    {
                        copy.TileLocation=furnishing.TileLocation;
                        copy.updateDrawPosition();
                        // getOne copies the furniture frame, but leaves a
                        // display table empty. Never reparent the real item.
                        if(furnishing.IsTable() && furnishing.heldObject.Value?.getOne() is StardewValley.Object child)
                            copy.SetHeldObject(child);
                        instance.furniture.Add(copy);
                    }
            }
            return instance;
        }
        internal Point? Exit(GameLocation room)
        {
            if(exit.HasValue)return exit;
            var warp=room.warps.OrderByDescending(w=>w.Y).FirstOrDefault();
            if(warp!=null)exit=new Point(warp.X,warp.Y);
            return exit;
        }
    }

    bool EnterRoom(ReviewBuilding building)
    {
        if(!Active || crossing || InRoom || editor.Editing || live.Orbiting)return false;
        var station=stations.Find(s=>s.Exhibit.Id==building.ModelId);
        if(station==null)return false;
        try
        {
            var room=building.Room();
            var layer=room?.Map.GetLayer("Back");
            if(room==null || layer==null)return false;
            // Use the authored return door to choose the entry. Native
            // warp destinations point to the real farm, so remove them.
            if(building.Exit(room) is not Point door)return false;
            int x=Math.Clamp(door.X,0,layer.LayerWidth-1);
            int y=Math.Clamp(door.Y,0,layer.LayerHeight-1);
            int step=y>layer.LayerHeight/2?-1:1;
            var entry=new Point(x,y+step);
            if((uint)entry.Y>=layer.LayerHeight)return false;
            var exit=new Point(x,y);
            var outside=new Point(building.Door.X,FrontRow);
            roomVisit=new(room,station,exit,outside);
            crossing=true;
            Warp(room,entry,step<0?0:2);
            return true;
        }
        catch(Exception error)
        {
            roomVisit=null;
            crossing=false;
            log.Log($"Couldn't open the {station.Exhibit.Name} interior. {error.Message}",LogLevel.Warn);
            Hint("This building's interior could not open.");
            return true;
        }
    }

    void Arrived()
    {
        crossing=false;
        if(InRoom)roomVisit!.Room.warps.Clear();
        editor.Close();
        Reload();
    }

    void LeaveRoom()
    {
        if(crossing || roomVisit==null || yard==null)return;
        crossing=true;
        Warp(yard,roomVisit.Return,2);
    }
}
