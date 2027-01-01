using System.Numerics;

namespace StardewPBR;

// Some murals paint the cap, upright and floor in a single drawing.
// Each section gives the two fold lines in source pixels. Varying the
// foot turns the wall in plan. Varying the distance to the cap changes
// the height. Each 16-pixel source keeps its own immutable triangles.
internal sealed class RoomFold
{
    internal readonly record struct Point(float X,float Rim,float Foot);
    // Between two offset wall seats a narrow strip of the drawing
    // runs along the top of the connecting side. Its depth is the
    // difference between the two seats, measured on the source.
    internal readonly record struct Rail(int Left,int Right,int Depth);
    internal sealed record Panel(Structure Solid,int Thickness,(int X,int Step)? Edge,Rail? Return);
    readonly Dictionary<int,Panel> panels=new();

    internal readonly record struct Riser(int Top,int Bottom)
    {
        public int Height=>Bottom-Top;
    }
    internal RoomFold(RoomDrawing image,int thickness,params Point[] profile):this(image,thickness,null,profile){}
    RoomFold(RoomDrawing image,int thickness,Riser? riser,Point[] profile,RoomKey? source=null,Rail? rail=null)
    {
        if(thickness<=0 || profile.Length<2 || profile[0].X<0 || profile[^1].X>image.Columns*16 ||
            riser is { } step && (step.Height<=0 || step.Bottom>16*image.Rows) ||
            profile.Any(p=>p.Rim<0 || p.Foot<p.Rim+thickness || p.Foot>(riser?.Top??16*image.Rows)))
            throw new ArgumentException("Invalid wall section");
        for(int i=0;i<image.Tiles.Length;i++)
        {
            if(image.Tiles[i]<0)continue;
            int x=i%image.Columns*16,y=i/image.Columns*16;
            var asset=source is { } key?RoomSprite.Get(key with {Tile=image.Tiles[i]}):null;
            if(Build(x,y,thickness,profile,riser,asset,rail) is { } mesh)
            {
                int first=(int)profile[0].X-x,last=(int)profile[^1].X-1-x;
                Rail? side=rail is { } strip && strip.Right>x && strip.Left<x+16?
                    strip with {Left=strip.Left-x,Right=strip.Right-x}:null;
                var panel=new Panel(mesh,thickness,(uint)first<16?(first,1):(uint)last<16?(last,-1):null,side);
                if(!panels.TryAdd(image.Tiles[i],panel) && !panels[image.Tiles[i]].Solid.WorldFaces.SequenceEqual(mesh.WorldFaces))
                    throw new ArgumentException("The same source cannot turn at two different wall sections");
            }
        }
    }

    // The painter supplies the crown. Only the ground plan and the
    // depth of its cap need to be measured on the full-size drawing.
    // Sample the rim at texel centres and keep a shared vertex on
    // every turn, including those which fall between two sprites.
    internal static RoomFold Trace(RoomDrawing image,RoomKey source,int thickness,Riser? riser,
        params (int X,int Foot)[] plan)=>Trace(image,source,thickness,riser,null,plan);

    internal static RoomFold Trace(RoomDrawing image,RoomKey source,int thickness,Riser? riser,
        Rail? rail,params (int X,int Foot)[] plan)
    {
        int start=plan[0].X,end=plan[^1].X;
        int Top(int x)
        {
            for(int row=0;row<image.Rows;row++)
            {
                int tile=image.Tiles[row*image.Columns+x/16];
                if(tile<0)continue;
                int y=RoomSprite.Get(source with {Tile=tile}).Crown[x%16];
                if(y<16)return row*16+y;
            }
            return image.Rows*16;
        }
        var rim=Enumerable.Range(start,end-start).Select(Top).ToArray();
        var outline=new List<Point>();
        int segment=1;
        void Section(float x,float top)
        {
            while(plan[segment].X<x)segment++;
            var a=plan[segment-1];var b=plan[segment];
            float foot=a.Foot+(x-a.X)*(b.Foot-a.Foot)/(b.X-a.X);
            var next=new Point(x,top,foot);
            if(outline.Count>=2)
            {
                var p=outline[^2];var q=outline[^1];
                if((x-q.X)*(q.Rim-p.Rim)==(top-q.Rim)*(q.X-p.X) &&
                    (x-q.X)*(q.Foot-p.Foot)==(foot-q.Foot)*(q.X-p.X))outline.RemoveAt(outline.Count-1);
            }
            outline.Add(next);
        }
        Section(start,rim[0]);
        for(int i=0;i<rim.Length;i++)
        {
            // A single dark line dividing adjacent panels is part of
            // the frame. Keep the larger openings clear.
            int y=rim[i];
            if(i>0 && i+1<rim.Length && y-Math.Max(rim[i-1],rim[i+1])>=8)
                y=Math.Max(rim[i-1],rim[i+1]);
            int x=start+i;
            if(x>start && rail is { } side && (x==side.Left || x==side.Right))
            {
                // Keep independent end heights either side of the corner.
                float previous=outline[^1].Rim;
                Section(x,previous);
                Section(x,y);
            }
            else if(x==plan[segment].X)Section(x,(outline[^1].Rim+y)/2);
            Section(x+.5f,y);
        }
        Section(end,rim[^1]);
        return new(image,thickness,riser,outline.ToArray(),source,rail);
    }

    // A lower course beyond the wall seat can use a band on the
    // preceding stamp as the start of a ledge. Only flat, full-width
    // paint may form that turn. Do not bridge cutouts or door jambs.
    static readonly Dictionary<RoomKey,RoomFold?> ledges=new();
    internal static RoomFold? Ledge(RoomSprite lip,RoomSprite toe)
    {
        var key=lip.Key;
        if(!toe.Full || toe.Key!=(key with {Tile=key.Tile+key.Columns}) ||
            lip.Inset!=0 || lip.Full || lip.Glazed || toe.Glazed)return null;
        lock(ledges)
        {
            if(ledges.TryGetValue(key,out var found))return found;
            return ledges[key]=Read();
        }
        RoomFold? Read()
        {
            int start=0;
            bool Ink(int x,int y)=>lip.Upright.Hit(x,y,out _,out _);
            while(start<16 && !Ink(0,start))start++;
            if(start==0 || start==16)return null;
            for(int y=0;y<16;y++)
            for(int x=0;x<16;x++)
                if(Ink(x,y)!=(y>=start))return null;
            return new(new RoomDrawing(Design.RoomWall,1,key.Tile,toe.Key.Tile),16,
                new Point(0,start,32),new Point(16,start,32));
        }
    }

    internal Panel? Find(int tile)=>panels.GetValueOrDefault(tile);

    static Structure? Build(int left,int row,int thickness,Point[] profile,Riser? riser,RoomSprite? asset,Rail? rail)
    {
        var surface=new List<Facet>();
        var solid=new List<Facet>();
        var rear=new Vector3(0,-thickness,0);
        int origin=row+16;
        float start=0,end=0;
        void Quad(List<Facet> faces,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outside)
        {
            void Triangle(Vector3 u,Vector3 v,Vector3 w)
            {
                var n=Vector3.Cross(v-u,w-u);
                if(n.LengthSquared()<1e-8f)return;
                n=Vector3.Normalize(n);
                faces.Add(new(u,v,w,Vector3.Dot(n,outside)<0?-n:n));
            }
            Triangle(a,b,c);
            Triangle(c,d,a);
        }

        // The baked triangles come in rectangle pairs. Intersect the
        // wall bands with each solid run before adding any return faces.
        // This keeps openings through the entire thickness of a wall.
        bool cut=asset is {Full:false};
        if(!cut)Patch(left,left+16,row,origin);
        else
        {
            for(int i=0;i<asset!.Faces.Length;i+=2)
            {
                var f=asset.Faces[i];
                Patch(left+(int)f.A.X,left+(int)f.C.X,origin+(int)f.A.Y,origin+(int)f.C.Y);
            }
        }
        void Patch(int west,int east,int top,int bottom)
        {
            // Use the same stations on both sides of every tile seam.
            // Clip the three bands independently so floor paint never
            // appears on the vertical surface or vice versa.
            for(int k=1;k<profile.Length;k++)
            {
                var a=profile[k-1];var b=profile[k];
                if(a.X==b.X && rail is { } join && (a.X==join.Left || a.X==join.Right))continue;
                if(a.X>=b.X)throw new ArgumentException("Unordered wall section");
                float l=Math.Max(west,a.X),r=Math.Min(east,b.X);
                if(l>=r)continue;
                bool side=rail is { } link && l>=link.Left && r<=link.Right;
                int depth=side?rail!.Value.Depth:thickness;
                var cuts=new SortedSet<float>{l,r};
                void Cut(float v,float w,int at)
                {
                    if(v==w)return;
                    float x=a.X+(at-v)*(b.X-a.X)/(float)(w-v);
                    if(x>l && x<r)cuts.Add(x);
                }
                foreach(int v in new[]{top,bottom})
                {
                    Cut(a.Rim,b.Rim,v);
                    Cut(a.Rim,b.Rim,v-depth);
                    Cut(a.Foot,b.Foot,v);
                }
                float Foot(float x)=>a.Foot+(x-a.X)/(b.X-a.X)*(b.Foot-a.Foot);
                Vector3 Edge(float x,int band)
                {
                    float t=(x-a.X)/(b.X-a.X);
                    float rim=a.Rim+t*(b.Rim-a.Rim),foot=Foot(x);
                    float seam=rim+depth;
                    float platform=riser?.Height??0;
                    float v=band switch
                    {
                        0=>Math.Max(top,rim),1=>Math.Min(bottom,seam),
                        2=>Math.Max(top,seam),3=>Math.Min(bottom,foot),
                        4=>Math.Max(top,foot),5=>Math.Min(bottom,riser?.Top??bottom),
                        6=>Math.Max(top,riser!.Value.Top),7=>Math.Min(bottom,riser!.Value.Bottom),
                        8=>Math.Max(top,riser!.Value.Bottom),_=>bottom
                    };
                    float z=band<2?foot-seam+platform:band<4?foot-v+platform:band<6?platform:
                        band<8?riser!.Value.Bottom-v:0;
                    return new(x-left,v-origin+z,z);
                }
                float x0=l;
                foreach(float x1 in cuts.Skip(1))
                {
                    for(int j=0;j<(riser==null?6:10);j+=2)
                    {
                        var p=Edge(x0,j);var q=Edge(x1,j);var s=Edge(x0,j+1);var t=Edge(x1,j+1);
                        if((s.Y-p.Y)+(t.Y-q.Y)+(p.Z-s.Z)+(q.Z-t.Z)<.0001f)continue;
                        var normal=j is 2 or 6?Vector3.UnitY:Vector3.UnitZ;
                        Quad(surface,p,q,t,s,normal);
                        // A raised floor folds down at the front of the
                        // dais. Close its underside and exposed ends
                        // against the same seat as the last wall course.
                        if(j==4 && riser!=null)
                        {
                            var down=Vector3.UnitZ*riser.Value.Height;
                            Quad(solid,p-down,s-down,t-down,q-down,-normal);
                            if(x0==profile[0].X)Quad(solid,p,s,s-down,p-down,-Vector3.UnitX);
                            if(x1==profile[^1].X)Quad(solid,q,t,t-down,q-down,Vector3.UnitX);
                            if(Foot((x0+x1)*.5f)>=top)
                                Quad(solid,p,q,q-down,p-down,-Vector3.UnitY);
                        }
                        if(j==0 && side)
                        {
                            // The side uses the same cap vertices as the
                            // front and rear, down to the common floor.
                            Vector3 Floor(Vector3 v)=>v with {Z=0};
                            if(x0==rail!.Value.Left)Quad(solid,p,s,Floor(s),Floor(p),-Vector3.UnitX);
                            if(x1==rail.Value.Right)Quad(solid,q,Floor(q),Floor(t),t,Vector3.UnitX);
                            if(Math.Abs(p.Y+origin-Foot(x0)+depth)<.0001f)
                                Quad(solid,p,Floor(p),Floor(q),q,-Vector3.UnitY);
                        }
                        if(j!=2 || side)continue;
                        Quad(solid,p+rear,s+rear,t+rear,q+rear,-normal);
                        // An interior cross section closes a tile only
                        // where another wall band continues directly above.
                        // Otherwise the painted lip owns the upper surface.
                        if(Math.Abs(p.Y-p.Z+origin-top)<.0001f && Math.Abs(q.Y-q.Z+origin-top)<.0001f)
                            Quad(solid,p+rear,q+rear,q,p,Vector3.UnitZ);
                        Quad(solid,s,t,t+rear,s+rear,-Vector3.UnitZ);
                        if(x0==profile[0].X || x0==rail?.Right || cut && x0==west)Quad(solid,p,s,s+rear,p+rear,-Vector3.UnitX);
                        if(x1==profile[^1].X || x1==rail?.Left || cut && x1==east)Quad(solid,q,q+rear,t+rear,t,Vector3.UnitX);
                    }
                    x0=x1;
                }
            }
        }
        if(surface.All(f=>f.A.Z==0 && f.B.Z==0 && f.C.Z==0))return null;
        solid.AddRange(surface);
        foreach(var f in solid)
        {
            start=MathF.Min(start,MathF.Min(f.A.Y,MathF.Min(f.B.Y,f.C.Y)));
            end=MathF.Max(end,MathF.Max(f.A.Y,MathF.Max(f.B.Y,f.C.Y)));
        }
        return new(surface.ToArray(),16,16,Math.Max(1,(int)MathF.Ceiling(-start)),true,
            forwardDepth:(int)MathF.Ceiling(end),physicalFaces:solid.ToArray()){NativeContacts=true};
    }
}
