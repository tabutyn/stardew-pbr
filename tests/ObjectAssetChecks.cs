using System.Numerics;
using StardewPBR;

internal static class ObjectAssetChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const string sheet="outdoorsTileSheet";
        var parts=new ObjectPart[]{new("Buildings",4,7,126),new("Front",3,4,50),
            new("Front2",4,3,26),new("AlwaysFront2",5,2,2)};
        var oak=new MapTree(3,2,3,6,0,0);
        check(parts.All(p=>ObjectAsset.Plant(sheet,25,p)==oak) && ObjectAsset.Rooted(oak,parts,20),
            "trunk and crown on four numbered draw layers resolve to one rooted asset");
        check(ObjectAsset.Plant(sheet,25,parts[2] with {X=7})!=oak &&
            ObjectAsset.Plant("town",25,parts[1])==null &&
            ObjectAsset.Plant(sheet,32,parts[1])==null &&
            new[]{"Paths","Back","Frontage","Front0"}.All(l=>ObjectAsset.Plant(sheet,25,parts[0] with {Layer=l})==null),
            "different origin, sheet, width and unrelated layer names cannot absorb a tree");
        check(!ObjectAsset.Rooted(oak,parts.Skip(1),20) &&
            ObjectAsset.Rooted(oak,parts.Skip(1),5) &&
            ObjectAsset.Slots(oak).Count()==14 && !ObjectAsset.Slots(oak).Any(p=>p.Tile is 125 or 127),
            "an isolated crown is not extended through a gap, and narrow trunks exclude adjacent art");
        var art=new Cutout(72,128,48,96){CompleteArt=true};
        foreach(var p in ObjectAsset.Slots(oak))
            ObjectAsset.PaintFrame(art,p.X*16,p.Y*16,16,16,(u,v)=>u==1?0x0000ffff:0xff004c41);
        check(art.Covers(48,32) && !art.Covers(49,32) && !art.Covers(48,127) && art.Covers(64,127) &&
            ObjectAsset.Bounds(art)==(48,32,48,96),"full tree paint keeps natural transparency");
        var owners=new int[160*160];
        var profile=new SpriteProfiles(160,160);
        var sprite=new Sprite(Kind.Canopy,64,120,16,8);
        check(profile.CaptureTree(1,ref sprite,art,owners) && sprite.X==48 && sprite.Y==32 &&
            sprite.Width==48 && sprite.Height==96 && owners.All(x=>x==0),
            "even fully obscured trees keep the complete frame without changing visible pixels");

        var logs=new ObjectPart[]{new("Front",2,1,358),new("Buildings",2,2,383),
            new("Buildings",3,2,384),new("Buildings",4,2,385),new("AlwaysFront",5,1,360),new("Buildings",5,2,385)};
        check(ObjectAsset.HiddenRails(logs.Reverse()).Select(c=>c.Tile).SequenceEqual(new[]{359,360}) &&
            !ObjectAsset.HiddenRails(logs.Where(p=>p.X!=3)).Any() &&
            !ObjectAsset.HiddenRails(logs.Skip(1)).Any(),
            "only a continuous row of foot sprites between posts can restore hidden caps");
        const int w=128,h=96;
        var world=new WorldGeometry();
        var kinds=new List<Kind>{Kind.Ground};
        var owner=new int[w*h];
        for(int i=1;i<=4;i++)
        {
            kinds.Add(Kind.Fence);
            var links=i==1?Links.East:i==4?Links.West:Links.West|Links.East;
            world.Fence(new(i,i*16+8,40,links,false,false,0xff449955,NativeWood:true,MapWood:true,MapFrame:359));
            for(int y=16;y<48;y++)Array.Fill(owner,i,y*w+i*16,16);
        }
        var scene=new Scene(new Frame(w,h,new byte[w*h*3],owner,WorldGeometry.Bounds(w,h,owner,kinds),
            Array.Empty<Vector2>()){World=world});
        var models=scene.World.Landscape.Value.Where(i=>i.Owner>0).OrderBy(i=>i.Owner).ToArray();
        check(models.Length==4 && ReferenceEquals(models[1].Model,models[2].Model) &&
            models[1].Model.Indices.Length>0,"middle log posts share one indexed model and retain separate owners");
        if(models.Length==4)
        {
            Vector3[] Joint(ModelInstance i)=>i.Model.Vertices.Select(v=>v+i.Offset)
                .Where(v=>Math.Abs(v.X-48)<.0001f).OrderBy(v=>v.Z).ThenBy(v=>v.Y).ToArray();
            check(Joint(models[1]).Length==8 && Joint(models[1]).SequenceEqual(Joint(models[2])),
                "both real log rails have identical four-corner sockets at the tile seam");
        }

        foreach(var key in BuildingKey.All())
        {
            var faces=Builder.BuildingAsset(key);
            var authored=Builder.AuthorBuilding(key);
            // The silo's 64-segment turn uses platform math. Windows and Linux
            // differ by up to 2^-20 source pixels in the same ordered facets.
            static bool Near(Vector3 a,Vector3 b)=>MathF.Abs(a.X-b.X)<=1e-6f &&
                MathF.Abs(a.Y-b.Y)<=1e-6f && MathF.Abs(a.Z-b.Z)<=1e-6f;
            bool matches=faces.Length>0 && faces.Length==authored.Length;
            for(int i=0;matches && i<faces.Length;i++)
            {
                var a=faces[i];var b=authored[i];
                matches=a==b || key.Design==Design.Silo && a.CastsShadow==b.CastsShadow &&
                    Near(a.A,b.A) && Near(a.B,b.B) && Near(a.C,b.C) && Near(a.Normal,b.Normal);
            }
            check(matches,
                $"indexed building asset agrees with authored positions and transmissive surfaces for {key}");
        }
        var mask=new Cutout(80,144,160,144){CompleteArt=true};
        ObjectAsset.PaintFrame(mask,0,0,160,144,(u,v)=>u<16?0:0xff225544);
        var house=new Sprite(Kind.House,16,0,144,144,144,80,Design.Cottage);
        var frames=new[]{new Sprite(Kind.Ground,0,0,160,160),house};
        var building=new WorldGeometry();
        building.Objects.Add(1,new("building:Cottage",1,4,new("Buildings/houses",0,144,160,144),
            Array.Empty<ObjectPart>(),mask));
        building.Paint.Add(1,mask);
        Structure Body(bool covered)
        {
            var pixels=Enumerable.Repeat(1,160*160).ToArray();
            if(covered)Array.Fill(pixels,0,80*160,40*160);
            var proxies=Proxy.Build(frames);
            SpriteSkin.Fit(new Frame(160,160,new byte[160*160*3],pixels,frames,Array.Empty<Vector2>()){World=building},proxies);
            return proxies[1].Mesh!;
        }
        var clear=Body(false);var hidden=Body(true);
        check(clear.Faces.Length>0 && clear.Faces.SequenceEqual(hidden.Faces) &&
            clear.WorldFaces.SequenceEqual(hidden.WorldFaces),"a foreground coop cannot cut the house facade or shadow mesh");
    }
}
