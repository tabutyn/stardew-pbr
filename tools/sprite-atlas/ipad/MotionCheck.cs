using WebKit;

// Read-only launch diagnostic. Measure completed Metal submissions and
// wait for the exact CPU pick frame on release. Never change an assignment.
static class MotionCheck
{
    internal static async Task Run(WKWebView page,string cache,bool workshop)
    {
        const string script="""
        window.checkResult='';
        (async()=>{
            const sleep=ms=>new Promise(resolve=>setTimeout(resolve,ms));
            const el=id=>document.getElementById(id),studio=window.checkWorkshop;
            if(studio){
              el('layer').value='back';
              el('layer').dispatchEvent(new Event('change'));
              el('filter').value='Floor';
              el('filter').dispatchEvent(new Event('change'));
              el('items').scrollTop=0;
              await sleep(250);
              const tile=[...el('items').querySelectorAll('button')].find(b=>b.textContent.startsWith('#106'));
              if(!tile)throw Error('Missing floor sample');
              tile.click();el('editFloor').click();
            }else el('tablet3D').click();
            const canvas=el(studio?'depthView':'orbit');
            const pending=()=>studio?!canvas.dataset.ready:canvas.hidden||canvas.hasAttribute('aria-busy');
            while(pending())await sleep(50);
            if(studio){
              const tap={pointerId:1,button:0,captured:true,clientX:0,clientY:0,
                offsetX:canvas.clientWidth/2,offsetY:canvas.clientHeight/2};
              canvas.onpointerdown(tap);canvas.onpointerup(tap);
              if(el('orientation').hidden||el('workContext').getAttribute('aria-pressed')!=='true'||
                el('workLights').getAttribute('aria-pressed')!=='true')throw Error('Missing in-place face');
              el('nextStep').click();
            }
            const rect=canvas.getBoundingClientRect();
            const pointer=(dx)=>({pointerId:1,button:0,clientX:dx,clientY:0,offsetX:rect.width/2+dx,offsetY:rect.height/2});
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
            while(pending()||canvas.dataset.presenting||canvas.width!==width)await sleep(30);
            window.fetch=originalFetch;
            if(canvas.hidden||intervals.length<2)throw Error('Camera stalled');
            if(!binary)throw Error('Binary frame delivery failed');
            intervals.sort((a,b)=>a-b);
            const settled=Math.round(performance.now()-end);
            if(studio){
              if(el('notice').textContent==='Not saved')throw Error('Selecting a face changed the drawing');
              el('leaveWorkshop').click();
            }
            window.checkResult=(studio?'PASS workshop ':'PASS orbit ')+JSON.stringify({map:document.querySelector('#map').value,
              fps:Math.round(10000*intervals.length/(end-start))/10,ms95:intervals[Math.floor(intervals.length*.95)],
              settled,width,moving,binary,metal:canvas.dataset.gpuFrames});
        })().catch(e=>window.checkResult='FAIL '+e.message);
        """;
        await page.EvaluateJavaScriptAsync("window.checkWorkshop="+(workshop?"true;":"false;")+script+"void 0;");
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
