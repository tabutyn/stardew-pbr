namespace StardewPBR;

// Both menu indexes point at the same destination. The topic is part of
// the route, the asset and exact camera stop determine the world address.
internal sealed record ReviewDestination(string Id,string Place,string Topic,string Title,
    CliffVisit? Map=null,string? Page=null,string? Model=null,StairVisit? Stair=null,string? Camera=null)
{
    internal static IEnumerable<ReviewDestination> Landmarks()
    {
        foreach(var (topic,visits) in new[]{("Water",CliffVisit.WaterStops),("Cliffs",CliffVisit.Stops)})
            foreach(var visit in visits)
                yield return new($"{visit.Page}/{visit.X}/{visit.Y}",visit.Region,topic,visit.Label,visit);
        foreach(var stop in StairVisit.Stops)
            yield return new($"stairs/{stop.Map}/{stop.X}/{stop.Y}",stop.Map,"Stairs",stop.Name,
                new(stop.Name,stop.Map,stop.X,stop.Y),Stair:stop);
        foreach(var (id,label,x,y) in TownStreet.Stops)
            yield return new(id,"Town","Buildings and props",label,new(label,"Town",x,y),Model:id);
        foreach(var (view,place,name,x,y) in cameras)
            yield return new("terrain/"+view,place,"Terrain",name,new(name,place,x,y),Camera:view);
        yield return new("study","Developer yard","Interiors","Window study");
    }

    static readonly (string Key,string Map,string Name,int X,int Y)[] cameras={
        ("mountain-robin-orbit","Mountain","Robin’s house",12,10),
        ("mountain-north-orbit","Mountain","North timber stairs",10,5),
        ("farm-path-orbit","Farm","North path",41,5),("walkway","Farm","North walkway",41,5),
        ("north","Farm","North cliff",39,10),("west","Farm","West cliffs",9,34),
        ("northwest","Farm","Northwest corner",7,10),("backwoods","Backwoods","Trail art",14,30),
        ("backwoods-height","Backwoods","Trail elevation",14,30),
        ("backwoods-steps","Backwoods","South steps",14,30),
        ("forest-orbit","Forest","Cindersap overview",76,8),("forest","Forest","Forest art",69,2),
        ("forest-height","Forest","Forest elevation",69,2),("forest-steps-orbit","Forest","Southern steps",98,99),
        ("town-stairs-orbit","Town","West stairs",20,49),("town-landing-orbit","Town","West landing",20,49),
        ("town-approach-orbit","Town","West approach",20,49),("town-west-orbit","Town","West entrance",10,54),
        ("town-west-height","Town","West elevation",10,54),("town-river-height","Town","River elevation",88,8),
        ("town-river-orbit","Town","River cliffs",88,8),("town-east-orbit","Town","East cliff",120,70),
        ("town-bend-orbit","Town","Rock 324 bend",63,54)
    };
}
