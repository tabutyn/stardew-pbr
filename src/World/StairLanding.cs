namespace StardewPBR;

// A landing is measured from the whole top step. Its two sides may have
// different extents and turns. Coordinates are relative to the board.
// All callers supply the shelf and board elevations of their own course.
internal readonly record struct StairLanding(float Shelf,float Board,float Radius)
{
    internal readonly record struct Side(float Width,float Lip=0,float SouthRun=0,float Outside=0)
    {
        internal bool Closed=>SouthRun>0;
    }

    const float K=2.5f;
    static readonly float tail=MathF.Exp(-K);
    static readonly float scale=1/(1-(1+K)*tail);
    static float Ease(float t)=>(MathF.Exp(-K*t)-tail*(1+K*(1-t)))*scale;

    float Weight(float dx,float fromHead)
    {
        float dy=fromHead/Radius;
        float t=dx*dx+dy*dy;
        return t>=1?0:Math.Clamp(Ease(t),0,1);
    }

    // Along the lip, keep a share of the descent for the remaining
    // length around the turn. A cubic eases to level at the last port.
    // Limit the rise to half the available run, so its steepest part
    // (1.5 times the average) still projects in the original row order.
    float Lowering(float fromHead,float d,Side side)
    {
        if(d<=0)return Weight(0,fromHead);
        if(!side.Closed)
        {
            if(d>=side.Width)return 0;
            // A short open shoulder meets flat grass in one sprite.
            // Spread the change over that whole width, with level tangents.
            float q=d/side.Width;
            return side.Width<=16 ? Weight(0,fromHead)*(1-q)*(1-q)*(1+2*q) : Weight(q,fromHead);
        }
        float across=side.Width,south=side.SouthRun;
        float depth=Math.Abs(Shelf-Board);
        float share=south/Math.Max(across+south,2*depth);
        float turn=side.Lip+(Shelf-Board);
        // Farther uphill the same easing has less room before it
        // meets level ground. Bound its depth by the squared remaining
        // reach (the falloff is quadratic at the rim). Otherwise a long
        // side can pull the corner below the middle of the approach.
        float reach=Math.Clamp((Radius+turn)/Radius,0,1);
        share=Math.Min(share,.5f*reach*reach);
        float along=fromHead-turn;
        if(d>=across+side.Outside)return 0;
        float tip;
        if(along<=0)
        {
            // Reach the same northern boundary as the open path.
            float v=along/Math.Max(1,Radius+turn);
            tip=v<=-1?0:Math.Clamp(Ease(v*v),0,1);
        }
        else
        {
            float v=Math.Min(1,along/south);
            tip=(1-v)*(1-v)*(1+2*v);
        }
        tip*=share;

        // Interpolate through the corner with a common tangent on
        // both sides. The grass beyond the apron stays level.
        float slope=2*tip/(across+side.Outside);
        if(d>=across)
        {
            float u=(d-across)/side.Outside;
            return (1-u)*(1-u)*(tip*(1+2*u)-slope*(d-across));
        }
        float t=d/across;
        float center=Weight(0,fromHead);
        return center+(tip-center)*(t*t*(3-2*t))+slope*d*t*(1-t);
    }

    internal float Ground(float fromHead,float distance=0,Side side=default)=>
        Shelf+(Board-Shelf)*Lowering(fromHead,distance,side);

    // Sprite rows are Y minus Z. Intersect the same ground in world space
    // for a visible cell, a hidden floor strip or a cropped capture.
    internal float Height(float row,float distance=0,Side side=default)
    {
        float drop=Shelf-Board;
        if(drop==0 || row+drop<=-Radius || distance>0 && distance>=side.Width+side.Outside)return Shelf;
        if(row==0 && distance<=0)return Board;
        float lo=Math.Min(0,drop),hi=Math.Max(0,drop);
        for(int j=0;j<23;j++)
        {
            float z=(lo+hi)*.5f;
            if(z<drop*(1-Lowering(row+z,distance,side)))lo=z;
            else hi=z;
        }
        float result=Board+(lo+hi)*.5f;
        return MathF.Abs(result-Shelf)<.00001f?Shelf:result;
    }

    internal float Open(float row,float x,float left,float right,float margin)=>
        Height(row,Math.Max(left-x,x-right),new Side(margin));

    // In a cut bounded by rock, every column of the opening shares the
    // same two rails. Do not round the ends of a horizontal board.
    internal Terrain.BankCell Strip(int row)
    {
        float a=Height(row),b=Height(row+1);
        return new(a,a,b,b);
    }
}
