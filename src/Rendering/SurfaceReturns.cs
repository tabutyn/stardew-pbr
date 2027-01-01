using System.Numerics;

namespace StardewPBR;

// Uploads track whole rows for the two persistent sheets. Reflected light
// has a different lifetime. Accumulate individual addresses until the next
// gather, even across multiple pose changes or a page swap.
internal sealed partial class ProbeSolids
{
    const int Words=Row/64;
    ulong[] returnBits=Array.Empty<ulong>(),movingBits=Array.Empty<ulong>();
    internal long WorkBytes=>8L*(returnBits.Length+movingBits.Length);
    void EnsureReturns(int row)
    {
        if(returnBits.Length>row*Words)return;
        Array.Resize(ref returnBits,(row+64)*Words);
        Array.Resize(ref movingBits,returnBits.Length);
    }
    void MarkReturn(int site)
    {
        int word=site>>6;
        ulong bit=1UL<<(site&63);
        returnBits[word]|=bit;
        if(PaintData[site*4].W is >0 and <3)movingBits[word]|=bit;
        else movingBits[word]&=~bit;
    }
    internal void FinishReturns()=>Array.Clear(returnBits);
    internal ulong ReturnMask(int row,int word,bool changed)
    {
        int i=row*Words+word;
        // A surviving live site sharing a dirty row may need a new
        // interpolation link even though its own paint did not change.
        return returnBits[i] | (changed?movingBits[i]:0);
    }
}

internal sealed unsafe partial class ShadowDevice
{
    // Each rectangle covers exactly two adjacent oriented texels per
    // selected site. The fragment shader, interpolation and destinations
    // are identical to the reference row draw.
    const string SpanVertex=@" vec2 position;
uniform vec3 spanSize;
void main(){
    if(spanSize.x>0.)gl_Position=vec4(position*spanSize.xy-1.,0.,1.);
    else gl_Position=vec4(gl_VertexID==1?3.0:-1.0,gl_VertexID==2?3.0:-1.0,0.,1.);
}";
    uint spanBuffer;
    readonly Vector2[] spanVertices=new Vector2[6*8192];
    internal long ReturnCandidates {get;private set;}
    internal long ReturnSubmitted {get;private set;}
    internal Action<Vector4[],Vector4[]>? AuditReturns {get;set;}
    readonly record struct ReturnRun(int First,int Count,int Mode);
    readonly List<ReturnRun> runs=new();

    // Noncontiguous surface addresses can share a single upload and draw.
    // Batch only rows with identical eligibility and history destinations.
    int ScheduledSites(ProbeSolids map)
    {
        int n=0;
        foreach(var run in runs)
        for(int row=run.First;row<run.First+run.Count;row++)
        for(int word=0;word<ProbeSolids.Row/64;word++)
            n+=BitOperations.PopCount(map.ReturnMask(row,word,run.Mode!=12));
        return n;
    }
    void GatherRuns(ProbeSolids map,int paired)
    {
        if(runs.Count==0)return;
        int mask=0;
        foreach(var run in runs)mask|=1<<((run.Mode-12)+(run.First<paired?3:0));
        for(int i=0;i<6;i++)
        {
            if((mask&(1<<i))==0)continue;
            int mode=12+i%3;
            number(V("stage"),mode);
            ReturnSpans(map,mode,paired,i>=3);
        }
    }

    void ReturnSpans(ProbeSolids map,int mode,int boundary,bool both)
    {
        int n=0,sites=0;
        int w=incomingSites.W,h=incomingSites.H;
        var paired=both?nextIncoming:null;
        void Flush()
        {
            if(n==0)return;
            if(spanBuffer==0)
            {
                uint id;
                generate(1,&id);
                spanBuffer=id;
            }
            bind(ArrayBuffer,spanBuffer);
            fixed(Vector2* p=spanVertices)upload(ArrayBuffer,n*8,p,0x88E0);
            ((delegate* unmanaged<uint,void>)gl.Get("EnableVertexAttribArray"))(0);
            attribute(0,2,Float,0,8,null);
            triple(V("spanSize"),2f/w,2f/h,0);
            DrawProbe(0,0,w,h,-1,incomingSites,paired,vertices:n);
            triple(V("spanSize"),0,0,0);
            if(!gl.Legacy)((delegate* unmanaged<uint,void>)gl.Get("DisableVertexAttribArray"))(0);
            n=0;
        }
        foreach(var run in runs)
        {
            if(run.Mode!=mode || (run.First<boundary)!=both)continue;
            ReturnCandidates+=run.Count*ProbeSolids.Row;
            for(int row=run.First;row<run.First+run.Count;row++)
            for(int word=0;word<ProbeSolids.Row/64;word++)
            {
                ulong bits=map.ReturnMask(row,word,mode!=12);
                while(bits!=0)
                {
                    int start=BitOperations.TrailingZeroCount(bits);
                    int end=start+BitOperations.TrailingZeroCount(~(bits>>start));
                    bits=end>=64?0:bits&(ulong.MaxValue<<end);
                    sites+=end-start;
                    int x=(word*64+start)*2,right=(word*64+end)*2;
                    if(n==spanVertices.Length)Flush();
                    spanVertices[n++]=new(x,row);
                    spanVertices[n++]=new(right,row);
                    spanVertices[n++]=new(x,row+1);
                    spanVertices[n++]=new(x,row+1);
                    spanVertices[n++]=new(right,row);
                    spanVertices[n++]=new(right,row+1);
                }
            }
        }
        Flush();
        ReturnSubmitted+=sites;
        if(AuditReturns is not {} verify)return;
        foreach(var run in runs)
        {
            if(run.Mode!=mode || (run.First<boundary)!=both)continue;
            var sparse=ReadLight(incomingSites,w,run.Count,run.First);
            DrawProbe(0,run.First,w,run.Count,-1,incomingSites,paired);
            verify(sparse,ReadLight(incomingSites,w,run.Count,run.First));
        }
    }
}
