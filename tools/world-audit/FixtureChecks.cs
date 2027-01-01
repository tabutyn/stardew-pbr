using System.Numerics;
using StardewPBR;

// Look for shared physical space in the assembled scene. Sprite rectangles
// routinely overlap in the native view, so compare occupied depth columns
// and their vertical intervals, not source bounds or projected owner IDs.
internal static class FixtureChecks
{
    internal static int Inspected,Pixels,Underpaint,WallHits,FixtureHits,Rigid,Shifted;
    // Hit on a skinned mesh already incorporates the original alpha.
    // Reproject just the physical triangles, preserving any overhang
    // outside the sprite rectangle. Report differences at the installed
    // seat independently of exact painted contacts and occlusion.
    static void Outline(string name,RoomFixture site,Structure mesh,Cutout ink,bool details)
    {
        int w=ink.Width,h=ink.Height;
        var low=mesh.Center-mesh.Radius;
        var high=mesh.Center+mesh.Radius;
        int left=Math.Max(0,(int)MathF.Ceiling(-low.X));
        int top=Math.Max(0,(int)MathF.Ceiling(high.Z-low.Y)-h);
        int right=Math.Max(w,(int)MathF.Ceiling(high.X));
        int bottom=Math.Max(0,(int)MathF.Ceiling(high.Y-low.Z));
        var shift=new Vector3(left,-bottom,0);
        var faces=mesh.WorldFaces.Select(f=>new Facet(f.A+shift,f.B+shift,f.C+shift,f.Normal,false)).ToArray();
        var solid=new Structure(faces,left+right,h+top+bottom,1);
        // Loose pieces can move for clearance. Compare their actual
        // solid to source alpha after undoing only a rigid translation.
        bool rigid=RigidOutline(site.Model);
        int move=(int)mesh.FixtureUV.W;
        if(rigid && mesh.FixtureUV!=default && mesh.FixtureUV!=new Vector4(1,1,0,move))
            throw new InvalidDataException($"Distorted loose object {site}");
        int extra=0,missing=0,common=0,aligned=0;
        for(int y=-top;y<h+bottom;y++)
        for(int x=-left;x<right;x++)
        {
            bool color=(uint)x<w && (uint)y<h && ink.Pixel(ink.Left+x,ink.Y-h+y)>>24>=128;
            bool hit=solid.Hit(x+left,y+top,out _,out _);
            if(rigid && color && solid.Hit(x+left,y+top-move,out _,out _))aligned++;
            if(color && hit)common++;
            else if(color)missing++;
            else if(hit)extra++;
        }
        if(Exact(site.Model) && extra+missing!=0)
            throw new InvalidDataException($"{site}: physical outline has {extra} stray and {missing} missing pixels");
        if(rigid)
        {
            if(common+extra!=aligned || common+missing!=aligned)
                throw new InvalidDataException($"{site}: rigid outline has {common+extra-aligned} stray and {common+missing-aligned} missing pixels");
            Rigid++;
            if(move!=0)Shifted++;
        }
        if(details)Console.Error.WriteLine($"OUTLINE\t{name}\t{site.Model}\t{site.Left/16},{site.Top/16}\t{w}x{h}\t{common}\t{extra}\t{missing}");
    }

    static bool RigidOutline(Design id)=>Builder.Room(id)?.Freestanding==true ||
        id is Design.RoomCupboard or Design.RoomDrawers or Design.RoomRange or Design.RoomSink or
            Design.RoomFridge or Design.RoomDishRack or Design.RoomNightstand or Design.RoomPlate or
            Design.RoomCanisters or Design.RoomBlueSetting or Design.RoomRoseSetting or Design.RoomBlueRoll or Design.RoomRoseRoll or
            Design.RoomServingBowl or Design.RoomMug or Design.RoomRedPlanter or Design.RoomFlask or
            Design.RoomLedger or Design.RoomDeskPlant or Design.RoomRadio or Design.RoomLamp or
            Design.RoomSprout or Design.RoomLetter;

    static bool Exact(Design id)=>Builder.Room(id)?.Mounted==true || FarmKitchen.Model(id) ||
        id!=Design.MapFieldCanvas && FieldOfficeArt.Drawings.Any(d=>d.Model==id);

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
            if(details || RigidOutline(site.Model) || Exact(site.Model))Outline(name,site,mesh,ink,details);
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
