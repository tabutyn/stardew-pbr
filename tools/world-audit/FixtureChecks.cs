using StardewPBR;

// Look for shared physical space in the assembled scene. Sprite rectangles
// routinely overlap in the native view, so compare occupied depth columns
// and their vertical intervals, not source bounds or projected owner IDs.
internal static class FixtureChecks
{
    internal static int Inspected,Pixels,Underpaint,WallHits,FixtureHits;
    internal static void Inspect(string name,Scene scene,bool details)
    {
        var frame=scene.Frame;
        var world=frame.World;
        var selectable=world.RoomTiles.Values.Where(p=>p.Role=="Fixture").Select(p=>p.Fixture!.Value).ToHashSet();
        if(!selectable.SetEquals(world.RoomFixtures.Keys))
            throw new InvalidDataException($"Fixture selection differs from placed objects: {string.Join(", ",
                world.RoomFixtures.Keys.Except(selectable).Concat(selectable.Except(world.RoomFixtures.Keys)))}");
        if(world.RoomFixtures.Count==0)return;
        var solids=new Dictionary<(int X,int Y),List<(int Owner,int X,int Row,int Lift)>>();
        foreach(int owner in world.RoomParts.Keys.Concat(world.RoomFixtures.Values.Distinct()))
        {
            var p=scene.Proxies[owner];
            if(p.Mesh is not { } mesh)continue;
            var at=WorldPrimitives.Placement(p,p.Lift+scene.Support(p));
            for(int row=0;row<mesh.Depth;row++)
            for(int x=0;x<mesh.Width;x++)
            {
                if(mesh.Column(x,row)<=0)continue;
                var cell=((int)at.X+x,(int)at.Y-mesh.RearDepth+row);
                if(!solids.TryGetValue(cell,out var list))solids[cell]=list=new();
                list.Add((owner,x,row,(int)at.Z));
            }
        }
        foreach(var (site,id) in world.RoomFixtures)
        {
            var p=scene.Proxies[id];
            var s=p.Art;
            if(p.Mesh is not { } mesh || mesh.WorldFaces.Length==0)
                throw new InvalidDataException($"Missing solid for {site}");
            var at=WorldPrimitives.Placement(p,p.Lift+scene.Support(p));
            int extra=0,missing=0,painted=0,area=0,contact=0;
            if(!world.Paint.TryGetValue(id,out var ink))throw new InvalidDataException($"Missing ink for {site}");
            for(int row=0;row<s.Height;row++)
            for(int x=0;x<s.Width;x++)
            {
                int u=s.X+x,v=s.Y+row;
                bool color=ink.Pixel(u,v)>>24>=128,hit=mesh.Hit(x,row,out _,out _);
                if(color)painted++;
                if(color && !hit)
                {
                    // The atlas may include visible floor paint on a
                    // compound stamp. It must actually have a floor owner.
                    if((uint)u<frame.Width && (uint)v<frame.Height &&
                        frame.Sprites[frame.Owner[v*frame.Width+u]].Kind==Kind.Ground)Underpaint++;
                    else missing++;
                }
                if(!color && hit)extra++;
            }
            Inspected++;
            Pixels+=painted;
            if(extra+missing>0)throw new InvalidDataException($"{site}: {missing} missing pixels, {extra} outside alpha");
            var blockers=new Dictionary<int,int>();
            for(int row=0;row<mesh.Depth;row++)
            for(int x=0;x<mesh.Width;x++)
            {
                if(mesh.Column(x,row)<=0)continue;
                area++;
                var cell=((int)at.X+x,(int)at.Y-mesh.RearDepth+row);
                float top=at.Z+mesh.Column(x,row),foot=at.Z+mesh.Underside(x,row);
                bool supported=foot<=.05f;
                foreach(var (other,u,v,z) in solids[cell])
                {
                    if(other==id)continue;
                    var b=scene.Proxies[other].Mesh!;
                    float high=b.Column(u,v)+z;
                    if(Math.Abs(high-foot)<.1f)supported=true;
                    float start=Math.Max(foot,z+b.Underside(u,v)),end=Math.Min(top,high);
                    if(end-start<.5f)continue;
                    for(float h=start+.25f;h<end;h++)
                    {
                        if(!mesh.BlocksColumn(x,row,h-at.Z,h-at.Z) || !b.BlocksColumn(u,v,h-z,h-z))continue;
                        blockers[other]=blockers.GetValueOrDefault(other)+1;
                        break;
                    }
                }
                if(supported)contact++;
            }
            if(contact==0 && Builder.Room(s.Design)?.Tabletop==true)
                throw new InvalidDataException($"No supporting surface for {site}");
            string Describe(int owner)=>world.RoomParts.TryGetValue(owner,out var part)
                ?$"{part.Role}#{part.Asset.Key.Tile}@{part.X},{part.Y}"
                :scene.Proxies[owner].Art.Design.ToString();
            foreach(var other in blockers.Keys)
                if(world.RoomParts.ContainsKey(other))WallHits++;
                else if(other<id)FixtureHits++;
            if(details || blockers.Count!=0)Console.Error.WriteLine($"FIT\t{name}\t{site.Model}\t{site.Left/16},{site.Top/16}\t{s.Width}x{s.Height}\t{at.Y-mesh.RearDepth}:{at.Y}:{at.Z}\t{painted}\t{extra}\t{missing}\t{area}\t{contact}\t"+
                string.Join(" ",blockers.Select(pair=>$"{Describe(pair.Key)}:{pair.Value}")));
        }
    }
}
