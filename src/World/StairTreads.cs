namespace StardewPBR;

// Work in projected rows. Both ends of each repeat sit on the 45°
// grade, so an isolated step, a dirt gap and a repeated tile can share
// a socket. Hold the top level and recover the run on the dark riser.
// One row of hold needs at least two of riser to avoid a folded face.
internal static class StairTreads
{
    internal static float Row(SpriteKey key,int v)
    {
        if(key.Family=="town")
        {
            // The second stone frame begins one row further into a step.
            // The last riser is followed by eleven rows of level paving.
            return key.Id switch {
                932 when v<15=>Step(v,v%5,1,3,1),
                963 or 964 when v<15=>Step(v,v%5,0,2,1),
                998 or 999 when v<=5=>Step(v,v,2,3,1),
                _=>v
            };
        }
        if(key.Family=="outdoorsTileSheet2" && key.Id==790)
            return v<=12?v:Step(v,v-12,0,2,1);
        return v<0?v:Step(v,v%8,2,4,2);
    }

    static float Step(int row,int phase,int top,int front,int width)
    {
        float held=Math.Clamp(phase-top,0,width);
        return row-held+Math.Clamp(phase-front,0,width*2)*.5f;
    }
}
