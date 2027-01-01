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
