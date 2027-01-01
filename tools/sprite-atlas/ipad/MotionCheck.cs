using WebKit;

// Read-only launch diagnostic. Exercise the drawing tools or measure Metal submissions and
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
              if(el('orientation').hidden||el('heightTool').hidden||el('bevelTool').hidden)
                throw Error('Missing face controls');
              for(const id of ['heightTool','bevelTool','peekCamera','keyLight','fillLight'])
                if(getComputedStyle(el(id)).touchAction!=='none')throw Error('Browser takes over drag on '+id);
              const waitFor=async(fn)=>{
                for(let i=0;i<200;i++){if(fn())return;await sleep(25)}
                throw Error('Missing frame '+el('loadState').textContent)
              };
              const ready=()=>waitFor(()=>!pending());
              const point=(x,y)=>({...tap,clientX:x,clientY:y,preventDefault(){}});
              // Selection is painted on the next animation frame.
              await new Promise(resolve=>requestAnimationFrame(resolve));
              const original=canvas.toDataURL();
              const start=performance.now();
              el('moreDepth').click();
              const zoomTime=Math.round(performance.now()-start);
              if(canvas.dataset.presenting||canvas.toDataURL()===original)throw Error('Zoom did not update inline');
              await ready();
              el('lessDepth').click();await ready();
              const fitTime=Math.round(performance.now()-start);
              if(canvas.toDataURL()!==original)throw Error('Zoom pair changed the drawing view');
              const camera=el('peekCamera'),peek=el('peek');
              camera.onpointerdown(point(10,400));
              camera.onpointermove(point(110,160));
              await waitFor(()=>!peek.hidden&&peek.width!==322);
              camera.onpointerup(point(110,160));
              if(!peek.hidden||canvas.toDataURL()!==original)throw Error('Failed to restore drawing view');
              const sun=el('keyLight'),capture=sun.setPointerCapture;
              sun.setPointerCapture=()=>{};
              sun.onpointerdown(point(20,240));
              sun.setPointerCapture=capture;
              sun.onpointermove(point(170,60));sun.onpointerup(point(170,60));await ready();
              if(canvas.toDataURL()===original)throw Error('Light did not move');
              const handle=el('heightTool');
              const t=performance.now();
              handle.onpointerdown(point(200,130));handle.onpointermove(point(200,65));
              await waitFor(()=>!peek.hidden&&peek.classList.contains('profile')&&+el('rise').value>0);
              const previewTime=Math.round(performance.now()-t);
              await sleep(100);
              handle.onpointerup(point(200,65));await ready();
              if(!peek.hidden||!(+el('rise').value>0))throw Error('Height not applied');
              el('stepUndo').click();await ready();
              if(!el('heightTool').hidden||el('notice').textContent==='Not saved')
                throw Error('Undo left a modified drawing');
              el('leaveWorkshop').click();
              window.checkResult='PASS workshop '+JSON.stringify({zoomTime,fitTime,previewTime,
                controls:!canvas.dataset.presenting,side:true,light:true,undo:true});
              return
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
            window.checkResult='PASS orbit '+JSON.stringify({map:document.querySelector('#map').value,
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
