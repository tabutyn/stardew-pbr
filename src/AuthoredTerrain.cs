using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal sealed partial class Terrain
{
    internal readonly record struct AuthoredWall(Vector3 A,Vector3 B,Vector3 C,Vector3 D,Vector3 Normal);
    readonly record struct EditedSample(BankCell Heights,float Depth,bool Wall);
    bool[]? editedGround;
    ElevationField? editedField;
    MapWindow editedArea;
    internal readonly List<AuthoredWall> AuthoredWalls=new();
    internal bool HasElevationEdits=>editedField!=null;
    internal bool Edited(int i)=>editedGround?[i]==true;
    internal bool EditedWorld(float x,float y)=>editedField?.Changed(
        Grid(x+editedArea.X),Grid(y+editedArea.Y))==true;
    static int Grid(float value)=>(int)Floor(value/ElevationField.Cell);

    void ApplyElevationEdits(Frame frame)
    {
        if(frame.ElevationEdits is not {HasEdits:true} saved)return;
        var layout=CliffLayout.Fit(saved);
        var edits=layout.Edits;
        const int cell=ElevationField.Cell;
        var area=frame.Area;
        int x0=Grid(area.X),y0=Grid(area.Y),x1=Grid(area.X+w-1),y1=Grid(area.Y+h-1);
        // Additional plan rows allow an elevated far edge to retain its
        // higher Y coordinates even though its paint ends inside the capture.
        int columns=x1-x0+1,rows=y1-y0+1+256/cell;
        var stock=new float[columns*rows];
        var locked=new bool[stock.Length];
        var best=new float[stock.Length];
        var faceMin=new float[stock.Length];
        var faceMax=new float[stock.Length];
        Array.Fill(best,float.PositiveInfinity);
        Array.Fill(faceMin,float.PositiveInfinity);
        Array.Fill(faceMax,float.NegativeInfinity);
        bool Protected(int x,int y)
        {
            var tile=Tile(x,y);
            return tile.Water || tile.Deck || tile.SurfaceZ.HasValue || tile.OrbitBackdrop ||
                OrbitBackdropAt(x,y);
        }

        for(int col=0;col<columns;col++)
        {
            int x=Math.Clamp((col+x0)*cell+cell/2-area.X,0,w-1);
            for(int y=0;y<h;y++)
            {
                int i=y*w+x;
                float z=Height(i),worldY=y+.5f+z+area.Y;
                int row=Grid(worldY)-y0;
                if((uint)row>=rows)continue;
                int at=row*columns+col;
                if(IsFace(i))
                {
                    // The native face is already tied to the source outline.
                    // Use its vertical course around this plan boundary.
                    if(Protected(x,y) || frame.Profiles is { } art && art.Sample(x,y)==0)continue;
                    faceMin[at]=Min(faceMin[at],z-.5f);
                    faceMax[at]=Max(faceMax[at],z+.5f);
                    continue;
                }
                float error=Abs(worldY-((row+y0)*cell+cell*.5f));
                if(error>=best[at])continue;
                best[at]=error;
                stock[at]=z;
                locked[at]=Protected(x,y);
            }
            int last=-1;
            for(int row=0;row<rows;row++)
            {
                int i=row*columns+col;
                if(float.IsFinite(best[i])){last=i;continue;}
                // Fill short gaps under painted rock with the nearest
                // floor. Blank map margins are kept out of the solve.
                int next=i+columns;
                while(next<stock.Length && next-i<=columns*6 && !float.IsFinite(best[next]))next+=columns;
                int near=next<stock.Length && next-i<=columns*6 && (last<0 || next-i<i-last)?next:last;
                if(near>=0 && Abs(near-i)<=columns*6)
                {
                    stock[i]=stock[near];
                    locked[i]=locked[near];
                }
                else locked[i]=true;
            }
        }

        var fronts=new Dictionary<CliffEdge,CliffFront>();
        foreach(var mark in edits.Fronts)fronts[mark.Edge]=mark;
        var singles=edits.SingleEdges.ToHashSet();
        float? VisibleRise(CliffEdge edge)
        {
            if(fronts.TryGetValue(edge,out var front))return front.Rise;
            if(!edge.AlongX || singles.Contains(edge))return null;
            int row=edge.Y-y0,col=edge.X-x0;
            float rise=0;
            // Snap the face measurement to the nearest drawn row. The
            // radius is less than one tile and doesn't cross other courses.
            for(int v=Math.Max(0,row-2);v<=Math.Min(rows-1,row+1);v++)
            {
                int i=v*columns+col;
                rise=Max(rise,faceMax[i]-faceMin[i]);
            }
            return rise>=4?rise:null;
        }

        float? HeightAtGuide(CliffEdge edge,bool crest)
        {
            if(!fronts.TryGetValue(edge,out var front))return null;
            var row=crest?front.CrestGuide:front.ToeGuide;
            return row.HasValue?edge.Y*cell-row.Value:null;
        }

        var field=new ElevationField(x0,y0,columns,rows,stock,locked,edits,
            frame.Reconstruction.ZScale,VisibleRise,
            paintedToe:edge=>HeightAtGuide(edge,false),paintedCrest:edge=>HeightAtGuide(edge,true),returns:layout.Returns);
        if(!field.HasChanges)return;
        editedField=field;
        editedArea=area;
        editedGround=new bool[w*h];

        foreach(var edge in edits.Edges.Distinct())
        {
            if(!field.Cuts(edge) || !field.Changed(edge.X,edge.Y) ||
                !field.Changed(edge.Across.X,edge.Across.Y))continue;
            for(int step=0;step<cell;step++)
            {
                var a=Point(step/(float)cell,false);
                var b=Point((step+1f)/cell,false);
                var c=Point((step+1f)/cell,true);
                var d=Point(step/(float)cell,true);
                if(a.Z==d.Z && b.Z==c.Z)continue;
                var n=edge.AlongX?Vector3.UnitY:Vector3.UnitX;
                AuthoredWalls.Add(new(a,b,c,d,a.Z+b.Z>=c.Z+d.Z?n:-n));
            }

            Vector3 Point(float along,bool positive)
            {
                var coord=positive?(edge.X,edge.Y):edge.Across;
                float u=edge.AlongX?along:positive?0:1;
                float v=edge.AlongX?positive?0:1:along;
                return new((edge.X+(edge.AlongX?along:0))*cell-area.X,
                    (edge.Y+(edge.AlongX?0:along))*cell-area.Y,field.Sample(coord.Item1,coord.Item2,u,v));
            }
        }
        var front=AuthoredWalls.Where(wall=>wall.A.Y==wall.B.Y && wall.Normal.Y>0)
            .ToLookup(wall=>(int)wall.A.X);
        var samples=new EditedSample[h];
        for(int x=0;x<w;x++)
        {
            int col=Grid(area.X+x);
            float u=(area.X+x-col*cell)/(float)cell;
            Array.Fill(samples,new EditedSample(default,float.NegativeInfinity,false));
            bool changed=false;
            for(int row=y0;row<y0+rows;row++)
            {
                if(!field.Changed(col,row))continue;
                changed=true;
                for(int step=0;step<cell;step++)
                {
                    float v=step/(float)cell,next=(step+1f)/cell;
                    int worldY=row*cell+step-area.Y;
                    float a=field.Sample(col,row,u,v),b=field.Sample(col,row,u+1f/cell,v);
                    float c=field.Sample(col,row,u+1f/cell,next),d=field.Sample(col,row,u,next);
                    Raster(worldY,worldY+1,new(a,b,c,d),false);
                }
            }
            if(!changed)continue;
            foreach(var wall in front[x])
                Raster(wall.A.Y,wall.A.Y,new(wall.A.Z,wall.B.Z,wall.C.Z,wall.D.Z),true);

            for(int y=0;y<h;y++)
            {
                var sample=samples[y];
                if(!float.IsFinite(sample.Depth) || Protected(x,y))continue;
                int i=y*w+x;
                float old=Height(i);
                if(!field.Changed(col,Grid(y+.5f+old+area.Y)) && old>sample.Depth+.25f)continue;
                editedGround[i]=true;
                SetHilltopCell(x,y,sample.Heights,sample.Wall);
            }

            void Raster(float start,float end,BankCell z,bool wall)
            {
                float a=start-z.Top,b=end-z.Bottom;
                if(Abs(b-a)<.001f)return;
                int min=Math.Max(0,(int)Ceiling(Min(a,b)-.5f));
                int max=Math.Min(h-1,(int)Floor(Max(a,b)-.5f));
                for(int y=min;y<=max;y++)
                {
                    float t=(y+.5f-a)/(b-a);
                    float depth=z.Top+(z.Bottom-z.Top)*t;
                    if(samples[y].Depth>=depth)continue;
                    samples[y]=new(new BankCell(
                        At(y,start,end,z.A,z.D),At(y,start,end,z.B,z.C),
                        At(y+1,start,end,z.B,z.C),At(y+1,start,end,z.A,z.D)),depth,wall);
                }
            }
        }

        static float At(float screen,float start,float end,float a,float b)
        {
            float p=start-a,q=end-b;
            float t=Abs(q-p)>.04f?Math.Clamp((screen-p)/(q-p),-.5f,1.5f):.5f;
            return a+(b-a)*t;
        }
    }

    internal void ClearInferredBlockers(Scene scene)
    {
        if(editedField==null)return;
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int i=y*w+x,id=scene.BlockerOwner[i];
            if(scene.Blockers[i]==0 || (uint)id>=scene.Proxies.Length ||
                scene.Proxies[id].Form is not (Form.Cliff or Form.Plateau) || !EditedWorld(x+.5f,y+.5f))continue;
            scene.Blockers[i]=0;
            scene.BlockerOwner[i]=0;
        }
    }
}
