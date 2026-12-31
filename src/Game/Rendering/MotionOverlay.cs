using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using System.Runtime.CompilerServices;

namespace StardewPBR;

internal sealed partial class LiveObjects
{
    // All diagnostic state is frame-local. No GPU downloads, no history
    // keyed to a screen coordinate after a pan, warp or zoom.
    internal bool InspectMotion;
    readonly Dictionary<Cutout,string> drawLabels=new();
    readonly List<(Rectangle Bounds,string Label)> unmatched=new();
    void BeginInspection()
    {
        unmatched.Clear();
        drawLabels.Clear();
    }
    static string Label(object owner,Rectangle r)
    {
        string name=owner is Item item?item.QualifiedItemId:owner.GetType().Name;
        return $"{name} #{RuntimeHelpers.GetHashCode(owner):x} [{r.X},{r.Y} {r.Width}x{r.Height}]";
    }
    void Missing(object owner,DrawPose draw,Rectangle r)
    {
        if(!InspectMotion)return;
        unmatched.Add((new(DrawPose.Pixel(draw.Origin.X),DrawPose.Pixel(draw.Origin.Y),r.Width,r.Height),Label(owner,r)));
    }

    internal string Inspect(SpriteBatch batch,View view,Point aim,Cutout[] bodies,ActorCoverage coverage,GpuFrame frame)
    {
        int x0=area.X*4-Game1.viewport.X,y0=area.Y*4-Game1.viewport.Y;
        void Fill(int x,int y,int width,int height,Color color)=>
            batch.Draw(Game1.staminaRect,new Rectangle(x0+x*4,y0+y*4,width*4,height*4),color);
        string label="";
        int errors=0;
        var owners=coverage.Owners;
        for(int y=0;y<view.Height;y++)
        {
            int j=y*view.Width;
            for(int x=0;x<view.Width;)
            {
                int owner=owners[j+x];
                bool mismatch=frame.Mismatch(j+x,owner);
                int start=x++;
                while(x<view.Width && owners[j+x]==owner && frame.Mismatch(j+x,owner)==mismatch)x++;
                if(owner>=0 && !mismatch)continue;
                if(mismatch)errors+=x-start;
                Fill(view.X+start,view.Y+y,x-start,1,mismatch?Color.Magenta:Color.Cyan*.26f);
                if(owner<0 && aim.Y==view.Y+y && aim.X>=view.X+start && aim.X<view.X+x)
                {
                    var pose=bodies[-1-owner];
                    label=drawLabels.GetValueOrDefault(pose)??$"{(pose.IsFarmer?"Farmer":pose.Prop?.Kind.ToString()??"Actor")} #{-owner}";
                }
            }
        }
        foreach(var (rect,name) in unmatched)
        {
            Fill(rect.Left,rect.Top,rect.Width,1,Color.Orange);
            Fill(rect.Left,rect.Bottom-1,rect.Width,1,Color.Orange);
            Fill(rect.Left,rect.Top,1,rect.Height,Color.Orange);
            Fill(rect.Right-1,rect.Top,1,rect.Height,Color.Orange);
            if(rect.Contains(aim))label=name;
        }
        if(label.Length==0)label=$"tile {(aim.X+area.X)/16},{(aim.Y+area.Y)/16}";
        return $"r{frame.Revision}  {label}   {errors} mismatched px";
    }
}
