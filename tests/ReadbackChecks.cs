namespace StardewPBR;

internal static class ReadbackChecks
{
    internal static void Run(Action<bool,string> check)
    {
        bool Assemble(int w,int h,int edge)
        {
            var buffer=new MapReadback<int>(w,h);
            for(int y=0;y<h;y+=edge)
            for(int x=0;x<w;x+=edge)
            {
                int width=Math.Min(edge,w-x),height=Math.Min(edge,h-y);
                int[] piece=new int[width*height];
                for(int i=0;i<piece.Length;i++)piece[i]=(y+i/width)*w+x+i%width;
                if(buffer.Complete)return false;
                buffer.Copy(x,y,width,height,piece);
                piece[0]=-1;
            }
            return buffer.Complete && buffer.Pixels.SequenceEqual(Enumerable.Range(0,w*h));
        }
        check(Assemble(9,11,4) && Assemble(23,17,512) && Assemble(1536,1280,512),
            "map readback joins partial edges and owns its copy of every chunk");
        var incomplete=new MapReadback<int>(3,2);
        incomplete.Copy(0,0,2,2,new int[4]);
        check(!incomplete.Complete,"a partial image cannot replace the PNG fallback");
        incomplete.Copy(2,0,1,1,new int[1]);
        incomplete.Copy(2,0,1,2,new int[2]);
        check(!incomplete.Complete,"inconsistent row heights invalidate the entire raw capture");
        bool Rejected(int x,int y,int width,int height,int count)
        {
            var b=new MapReadback<byte>(2,3);
            b.Copy(x,y,width,height,new byte[count]);
            b.Copy(0,0,2,3,new byte[6]);
            return !b.Complete;
        }
        check(Rejected(1,0,1,3,3) && Rejected(-1,0,1,2,2) && Rejected(0,0,2,4,8)
            && Rejected(0,0,2,3,5) && Rejected(0,0,0,3,0),
            "misordered, clipped, empty and truncated chunks keep the original encoder");
    }
}
