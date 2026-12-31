
namespace StardewPBR;

internal sealed partial class Terrain
{
    void FitDungeonWalls(byte[] paint,Frame frame)
    {
        var native=frame.World.EntryRoom;
        var reference=native?.Paint??paint;
        int width=native?.Width??w,height=native?.Height??h;
        var bed=CavePerimeter.Build(reference,width,height,frame.World.CaveCourses,
            native==null?frame.Area.X:0,native==null?frame.Area.Y:0);
        if(native!=null)
        {
            var crop=new float[(w+1)*(h+1)];
            int x=Math.Max(0,-frame.Area.X),right=Math.Min(w,width-frame.Area.X);
            if(right>=x)
                for(int y=Math.Max(0,-frame.Area.Y);y<=Math.Min(h,height-frame.Area.Y);y++)
                    Array.Copy(bed,(y+frame.Area.Y)*(width+1)+x+frame.Area.X,crop,y*(w+1)+x,right-x+1);
            bed=crop;
        }
        chamber=paint;
        StoneSurface(frame,bed,paint);
        if(frame.World.CaveCourses is not { } courses)return;
        foreach(var fixture in courses.Fixtures(new(frame.Area.X,frame.Area.Y,w,h)))
        {
            CaveBulbs.Add(fixture.Face,fixture);
            // In orbit the metal and glass move off the wall. Restore
            // bare stone behind their original paint from the same row.
            var c=ArtCamera.Project(fixture.Center);
            for(int v=Math.Max(0,(int)c.Y-5);v<Math.Min(h,(int)c.Y+5);v++)
            for(int u=Math.Max(0,(int)c.X-3);u<Math.Min(w,(int)c.X+4);u++)
            {
                int index=v*w+u;
                int id=(frame.World.CaveSprite?[index]??0)-1;
                var mesh=courses.Mesh(u+frame.Area.X,v+frame.Area.Y,id);
                if(paint[index]!=MineLobbyArt.Rock || mesh?.Lantern is not { } mount ||
                    !mount.Painted((u+frame.Area.X)&15,(v+frame.Area.Y)&15))continue;
                int side=u<c.X?-1:1;
                int from=u+4*side;
                if((uint)from>=w || paint[v*w+from]!=MineLobbyArt.Rock)from=u-4*side;
                if((uint)from>=w || paint[v*w+from]!=MineLobbyArt.Rock)continue;
                int sample=v*w+from;
                uint stone=frame.Underlay?[sample]??0;
                lampBacking[index]=stone>>24==255?stone:OrbitArt.Rgb(frame,sample);
            }
        }
    }

    internal readonly Dictionary<LampFace,CaveLantern> CaveBulbs=new();
    readonly Dictionary<int,uint> lampBacking=new();
    internal uint LampBacking(int i)=>lampBacking.GetValueOrDefault(i);

    // Displace shared vertices along the original camera rays. A broad lobe
    // follows each painted boulder and the finer band lifts its smaller facets.
    // Neither floor material nor a lantern's white core shapes the rock.
    float[]? caveMass;
    void StoneSurface(Frame frame,float[] bed,byte[] paint)
    {
        var courses=frame.World.CaveCourses;
        int left=frame.Area.X,top=frame.Area.Y;
        var ink=frame.Underlay;
        var relief=new CliffReliefField(w,h,(x,y)=>{
            int i=y*w+x;
            if(paint[i]!=MineLobbyArt.Rock || courses?.Mesh(x+left,y+top)!=null)return (0u,false);
            // The Back layer can be plain floor underneath a Buildings
            // wall. Use the detached wall stamp before composited light,
            // foreground props or the backing layer can hide its stones.
            byte tone=frame.Profiles?.CaveEntryInk?.Sample(x+frame.Area.X,y+frame.Area.Y)
                ??frame.Profiles?.Sample(x,y)??0;
            if(tone is >0 and <185)return (0xff000000u|tone*0x10101u,false);
            uint c=ink?[i]??0;
            if(c==0)c=0xff000000u | (uint)frame.Rgb[3*i] | (uint)frame.Rgb[3*i+1]<<8 | (uint)frame.Rgb[3*i+2]<<16;
            return ((c&255)>215 && (c>>8&255)>150?0u:c,false);
        },new());
        int stride=w+1;
        var seams=frame.World.CaveCourses?.Seams(paint,w,h,frame.Area.X,frame.Area.Y);
        var z=CaveBoulders.Shape(bed,paint,relief,w,h,seams,out caveMass);
        // Only unrecognized fixture layouts need the old fallback clearance.
        foreach(var art in frame.Sprites)
        {
            if(art.Design is not (Design.MapDungeonElevator or Design.MapDungeonLadder))continue;
            int toe=art.Y+art.Height;
            int rear=toe-Designs.Depth(art.Design,art.Width,art.Height,art.Depth);
            for(int v=Math.Max(art.Y,0);v<=Math.Min(h,toe);v++)
            for(int u=Math.Max(0,art.X);u<=Math.Min(w,art.X+art.Width);u++)
            {
                int j=v*stride+u;
                z[j]=Math.Min(z[j],Math.Max(0,rear-v));
            }
        }
        // Bound both directions after composing the two relief scales.
        // Enforce projection order only along an actual stone edge. A
        // floor seen through the outline must not pull down the next cap.
        bool Joined(int j)
        {
            int x=j%stride,i=j-j/stride;
            return x>0 && paint[i-1]==MineLobbyArt.Rock || x<w && paint[i]==MineLobbyArt.Rock;
        }
        for(int j=0;j<z.Length-stride;j++)
            if(Joined(j))z[j+stride]=Math.Min(z[j+stride],z[j]+.98f);
        for(int j=z.Length-stride-1;j>=0;j--)
            if(Joined(j))z[j]=Math.Min(z[j],z[j+stride]+.98f);
        float Vertex(int j,int interior)=>seams?[j]==true?z[j+interior]:z[j];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x;
            BankCell grade=default;
            if(paint[i]==MineLobbyArt.Rock)
            {
                int j=y*stride+x;
                if(courses?.Mesh(x+left,y+top,(frame.World.CaveSprite?[i]??0)-1) is { } tile)
                {
                    grade=tile.Cell(x+left,y+top);
                    tile.Detail(x+left,y+top,caveMass,j,stride);
                }
                else grade=new BankCell(Vertex(j,1),Vertex(j+1,-1),Vertex(j+stride+1,-1),Vertex(j+stride,1));
                Constrain(i,grade,true);
            }
        }
    }
}
