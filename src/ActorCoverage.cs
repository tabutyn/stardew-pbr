namespace StardewPBR;

// An immutable pose can be drawn at several scroll positions. Rasterize
// the visible part once per window. Zero means the static scene wins.
// Negative owners (including ties broken in draw order) match Scene.Pick.
internal sealed class ActorCoverage
{
    readonly Scene scene;
    Cutout[]? pose;
    View bounds;
    public int[] Owners {get;private set;}=Array.Empty<int>();
    public float[] Heights {get;private set;}=Array.Empty<float>();

    public ActorCoverage(Scene scene)=>this.scene=scene;

    public void Build(View view,Cutout[] actors)
    {
        if(ReferenceEquals(actors,pose) && bounds.X==view.X && bounds.Y==view.Y &&
            bounds.Width==view.Width && bounds.Height==view.Height)return;

        int size=view.Width*view.Height;
        if(Owners.Length<size)
        {
            Owners=new int[size];
            Heights=new float[size];
        }
        else Array.Clear(Owners,0,size);

        for(int j=0;j<actors.Length;j++)
        {
            var actor=actors[j];
            int x0=actor.X-actor.Width/2;
            int left=Math.Max(view.X,x0), right=Math.Min(view.X+view.Width,x0+actor.Width);
            int top=Math.Max(view.Y,actor.Y-actor.Top), bottom=Math.Min(view.Y+view.Height,actor.Y);
            if(left>=right || top>=bottom)continue;
            float floor=scene.Terrain?.Support(actor.AnchorX,actor.AnchorY)??0;
            for(int y=top;y<bottom;y++)
            {
                int k=(y-view.Y)*view.Width+left-view.X;
                int i=y*scene.W+left;
                for(int x=left;x<right;x++,k++,i++)
                {
                    if(!actor.Covers(x,y))continue;
                    float z=actor.LocalHeight(x,y)+floor;
                    if(z<=(Owners[k]<0?Heights[k]:scene.Height[i]))continue;
                    Owners[k]=-1-j;
                    Heights[k]=z;
                }
            }
        }
        bounds=view;
        pose=actors;
    }
}
