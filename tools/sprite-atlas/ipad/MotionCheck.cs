using WebKit;

// Read-only launch diagnostic. Measure completed Metal submissions and
// wait for the exact CPU pick frame on release. Never change an assignment.
static class MotionCheck
{
    internal static async Task Run(WKWebView page,string cache)
    {
        const string script="""
        window.checkResult='';
        (async()=>{
            const sleep=ms=>new Promise(resolve=>setTimeout(resolve,ms));
            const canvas=document.querySelector('#orbit');
            document.querySelector('#tablet3D').click();
            while(canvas.hidden||canvas.hasAttribute('aria-busy'))await sleep(50);
            const rect=canvas.getBoundingClientRect();
            const pointer=(dx)=>({pointerId:1,button:0,offsetX:rect.width/2+dx,offsetY:rect.height/2});
            const capture=canvas.setPointerCapture;
            canvas.setPointerCapture=()=>{};
            canvas.onpointerdown(pointer(0));
            canvas.setPointerCapture=capture;
            const width=canvas.width,start=performance.now();
            let moving=width,binary=0;
            const originalFetch=window.fetch;
            window.fetch=async(...args)=>{
              const result=await originalFetch(...args);
              if(String(args[0]).startsWith('atlas-frame:')&&result.ok)binary++;
              return result;
            };
            let last=start,frame=canvas.dataset.gpuFrames,intervals=[];
            while(performance.now()-start<4800){
              await new Promise(requestAnimationFrame);
              const now=performance.now();
              if(frame!==canvas.dataset.gpuFrames){
                moving=canvas.width;frame=canvas.dataset.gpuFrames;intervals.push(now-last);last=now;
              }
              canvas.onpointermove(pointer(Math.sin((now-start)/800)*180));
            }
            const end=performance.now();
            canvas.onpointerup(pointer(0));
            while(canvas.hasAttribute('aria-busy')||canvas.dataset.presenting||canvas.width!==width)await sleep(30);
            window.fetch=originalFetch;
            if(canvas.hidden||intervals.length<2)throw Error('Camera stalled');
            if(!binary)throw Error('Binary frame delivery failed');
            intervals.sort((a,b)=>a-b);
            window.checkResult='PASS orbit '+JSON.stringify({map:document.querySelector('#map').value,
              fps:Math.round(10000*intervals.length/(end-start))/10,ms95:intervals[Math.floor(intervals.length*.95)],
              settled:Math.round(performance.now()-end),width,moving,binary,metal:canvas.dataset.gpuFrames});
        })().catch(e=>window.checkResult='FAIL '+e.message);
        """;
        await page.EvaluateJavaScriptAsync(script+"void 0;");
        for(int i=0;i<120;i++)
        {
            await Task.Delay(250);
            string result=(await page.EvaluateJavaScriptAsync("window.checkResult"))?.ToString()??"";
            if(result.Length==0)continue;
            Console.WriteLine(result);
            File.WriteAllText(Path.Combine(cache,"AtlasMotionTest"),result);
            return;
        }
        Console.WriteLine("FAIL camera timed out");
    }
}
