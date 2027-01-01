#if DEBUG
using WebKit;

// Explicit simulator smoke test. Always uses a disposable simulator container
// and loopback Worker. Stop the Worker between the save and verify launches.
static class OfflineCheck
{
    internal static async Task Run(WKWebView page,string mode)
    {
        string script="""
        window.checkResult='';
        (async()=>{
          if(MODE==='orbit'){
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
            let last=start,frame=canvas.dataset.frame,intervals=[];
            while(performance.now()-start<4800){
              await new Promise(requestAnimationFrame);
              const now=performance.now();
              if(frame!==canvas.dataset.frame){
                moving=canvas.width;frame=canvas.dataset.frame;intervals.push(now-last);last=now;
              }
              canvas.onpointermove(pointer(Math.sin((now-start)/800)*180));
            }
            const end=performance.now();
            canvas.onpointerup(pointer(0));
            while(canvas.hasAttribute('aria-busy')||canvas.width!==width)await sleep(30);
            window.fetch=originalFetch;
            if(canvas.hidden||intervals.length<2)throw Error('Camera stalled');
            if(!binary)throw Error('Binary frame delivery failed');
            intervals.sort((a,b)=>a-b);
            window.checkResult='PASS orbit '+JSON.stringify({map:document.querySelector('#map').value,
              fps:Math.round(10000*intervals.length/(end-start))/10,ms95:intervals[Math.floor(intervals.length*.95)],
              settled:Math.round(performance.now()-end),width,moving,binary});
            return;
          }
          const request=async(path,body={})=>{
            const raw=await webkit.messageHandlers.atlas.postMessage('/'+path+'\n'+JSON.stringify(body));
            const {headers,data}=JSON.parse(raw);
            return path==='render'?headers:JSON.parse(atob(data));
          };
          const key='room/16/Back/jojaruins_tilesheet#102',map='AbandonedJojaMart';
          const view={map,changes:{},width:96,height:96,x:40,y:40,anchorX:48,anchorY:48,season:0,zoom:4,pitch:32,yaw:30,layer:'Back',tileX:2,tileY:2,rebuild:true};
          const base=await request('render',view);
          if(!base['X-Room'])throw Error('No room');
          let library=await request('patterns');
          if(MODE==='save'){
            if(Object.keys(await request('roles')).length||library.drawings.length)throw Error('Expected disposable empty storage');
            await request('role',{sprite:key,before:null,after:'Floor'});
            library=await request('save-patterns',{version:library.version,drawings:[{id:'pad-check',name:'Test',map,floor:true,repeat:true,
              members:[{x:6,y:10,sheet:'jojaruins_tilesheet',layer:'Back',tile:106,columns:16}],
              steps:[{shape:'Line',action:'Inset',width:1,points:[3.5,.5,3.5,15.5],amount:.5,angle:90,bevel:0}]}]});
          }
          const changes=await request('roles');
          if(changes[key]!=='Floor'||library.drawings[0]?.id!=='pad-check')throw Error('Local edit missing');
          const next=await request('render',{...view,changes,tileX:6,tileY:10});
          if(next['X-Pattern']!=='pad-check'||Number(next['X-Triangles'])<=512||base['X-Room']===next['X-Room'])throw Error(JSON.stringify(next));
          window.checkResult='PASS '+MODE+' '+next['X-Room']+' '+next['X-Triangles'];
        })().catch(e=>window.checkResult='FAIL '+String(e));
        true
        """;
        await page.EvaluateJavaScriptAsync(script.Replace("MODE","'"+mode+"'"));
        for(int i=0;i<180;i++)
        {
            await Task.Delay(500);
            var result=(await page.EvaluateJavaScriptAsync("window.checkResult"))?.ToString();
            if(!string.IsNullOrEmpty(result)){Console.WriteLine(result);return;}
        }
        Console.WriteLine("FAIL timeout");
    }
}
#endif
