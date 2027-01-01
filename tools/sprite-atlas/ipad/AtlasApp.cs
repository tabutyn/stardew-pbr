using Foundation;
using WebKit;
using UIKit;
using System.Net;
using System.Text;
using System.Text.Json;

[Register("AtlasApp")]
sealed class AtlasApp : UIApplicationDelegate
{
    static void Main(string[] args)=>UIApplication.Main(args,null,typeof(AtlasApp));
}

[Register("AtlasScene")]
sealed class AtlasScene : UIWindowSceneDelegate
{
    public override UIWindow? Window {get;set;}
    Workspace? workspace;

    public override void WillConnect(UIScene scene,UISceneSession session,UISceneConnectionOptions options)
    {
        var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"..","Library");
        string edits=Path.GetFullPath(Path.Combine(root,"Application Support","SpriteAtlas"));
        Directory.CreateDirectory(edits);
        Environment.SetEnvironmentVariable("PBR_SPRITE_ASSIGNMENTS",Path.Combine(edits,"terrain-roles.json"));
        workspace=new Workspace(Path.Combine(root,"Caches"),edits);
        Window=new UIWindow((UIWindowScene)scene){RootViewController=workspace};
        Window.MakeKeyAndVisible();
    }

    public override void DidBecomeActive(UIScene scene)=>workspace?.Resume();
    public override void DidEnterBackground(UIScene scene)=>workspace?.Pause();
}

sealed class Workspace(string cache,string edits) : UIViewController
{
    readonly UILabel status=new();
    readonly Dialogs dialogs=new();
    readonly LocalOnly navigation=new();
    readonly string assets=Path.Combine(NSBundle.MainBundle.BundlePath,"Atlas");
    WKWebView page=null!;
    string? receipt;
    public void SetStatus(string text)=>BeginInvokeOnMainThread(()=>status.Text="   "+text);
    Survey.Sync? sync;
    public void Resume()=>sync?.Resume();
    public void Pause()=>sync?.Pause();
    void CloudChanged()=>BeginInvokeOnMainThread(()=>page.EvaluateJavaScript("window.refreshAtlas?.()",(_,_)=>{}));
    void SyncNow()
    {
        if(sync?.Current is not { } conflict){sync?.Notify();return;}
        var alert=UIAlertController.Create("Resolve this edit",conflict.Description+"\nChoose the version for this item only. Other edits sync independently.",UIAlertControllerStyle.Alert);
        alert.AddAction(UIAlertAction.Create("Keep iPad changes",UIAlertActionStyle.Default,_=>sync.Resolve(conflict.Id,true)));
        alert.AddAction(UIAlertAction.Create("Keep cloud changes",UIAlertActionStyle.Default,_=>sync.Resolve(conflict.Id,false)));
        alert.AddAction(UIAlertAction.Create("Later",UIAlertActionStyle.Cancel,null));
        PresentViewController(alert,true,null);
    }
    void Saved()
    {
        if(sync==null)return;
        SetStatus("Saved on iPad · syncing…");
        sync.Notify();
    }

    public override async void ViewDidLoad()
    {
        base.ViewDidLoad();
        var view=View!;
        view.BackgroundColor=UIColor.FromRGB(18,59,52);
        status.TextColor=UIColor.White;
        status.Font=UIFont.SystemFontOfSize(15,UIFontWeight.Medium);
        status.Text="   Opening local maps…";
        status.UserInteractionEnabled=true;
        status.AddGestureRecognizer(new UITapGestureRecognizer(SyncNow));
        var config=new WKWebViewConfiguration();
        var frames=new FrameDelivery();
        config.SetUrlSchemeHandler(frames,"atlas-frame");
        config.UserContentController.AddScriptMessageHandler(new Engine(Saved,frames),WKContentWorld.Page,"atlas");
        page=new WKWebView(CoreGraphics.CGRect.Empty,config){UIDelegate=dialogs,NavigationDelegate=navigation};
        page.ScrollView.Bounces=false;
        Survey.SetupMotion(page.Handle);
        view.AddSubviews(status,page);
        page.TranslatesAutoresizingMaskIntoConstraints=status.TranslatesAutoresizingMaskIntoConstraints=false;
        var safe=view.SafeAreaLayoutGuide;
        NSLayoutConstraint.ActivateConstraints([
            status.LeftAnchor.ConstraintEqualTo(safe.LeftAnchor),status.RightAnchor.ConstraintEqualTo(safe.RightAnchor),
            status.TopAnchor.ConstraintEqualTo(safe.TopAnchor),status.HeightAnchor.ConstraintEqualTo(32),
            page.TopAnchor.ConstraintEqualTo(status.BottomAnchor),page.BottomAnchor.ConstraintEqualTo(safe.BottomAnchor),
            page.LeftAnchor.ConstraintEqualTo(safe.LeftAnchor),page.RightAnchor.ConstraintEqualTo(safe.RightAnchor)
        ]);
        try
        {
            await Task.Run(()=>Survey.LoadMaps(assets));
            SetStatus("On this iPad");
            try
            {
                if(Pairing.Open(cache) is {} pairing)
                {
                    receipt=pairing.RequestId;
                    sync=new(pairing.Endpoint,pairing.Token,edits,SetStatus,CloudChanged);
                    _=Task.Run(sync.Run);
                }
            }
            catch(Exception e){Console.WriteLine(e);SetStatus("Pairing failed · saving on this iPad");}
            page.LoadFileUrl(NSUrl.FromFilename(Path.Combine(assets,"index.html")),NSUrl.FromFilename(assets));
            for(int i=0;i<240;i++)
            {
                await Task.Delay(250);
                var check=await page.EvaluateJavaScriptAsync("window.atlasReady ? document.querySelector('#map').value : ''");
                if(check is NSString name && name.Length>0)
                {
                    Console.WriteLine("Local Atlas ready "+name);
                    var checkMode=Environment.GetEnvironmentVariable("ATLAS_CHECK");
                    if(checkMode is "orbit" or "workshop")
                        await MotionCheck.Run(page,cache,checkMode=="workshop");
#if DEBUG
                    if(Environment.GetEnvironmentVariable("ATLAS_CHECK") is string mode &&
                        mode is "save" or "verify" && ObjCRuntime.Runtime.Arch==ObjCRuntime.Arch.SIMULATOR &&
                        Pairing.Open(cache) is {} test && new Uri(test.Endpoint).IsLoopback)
                        await OfflineCheck.Run(page,mode);
#endif
                    if(receipt!=null)File.WriteAllText(Path.Combine(cache,"AtlasReady"),receipt);
                    return;
                }
            }
            SetStatus("Unable to open the local Atlas");
        }
        catch(Exception e){Console.WriteLine(e);SetStatus(e.GetBaseException().Message);}
    }

    sealed class LocalOnly : WKNavigationDelegate
    {
        public override void DecidePolicy(WKWebView view,WKNavigationAction action,Action<WKNavigationActionPolicy> decide)
            =>decide(action.Request.Url?.IsFileUrl==true?WKNavigationActionPolicy.Allow:WKNavigationActionPolicy.Cancel);
    }

    sealed class Dialogs : WKUIDelegate
    {
        public override void RunJavaScriptConfirmPanel(WKWebView view,string message,WKFrameInfo frame,Action<bool> reply)
        {
            var alert=UIAlertController.Create(null,message,UIAlertControllerStyle.Alert);
            alert.AddAction(UIAlertAction.Create("Cancel",UIAlertActionStyle.Cancel,_=>reply(false)));
            alert.AddAction(UIAlertAction.Create("Confirm",UIAlertActionStyle.Destructive,_=>reply(true)));
            view.Window!.RootViewController!.PresentViewController(alert,true,null);
        }
    }

    // Keep the script bridge for commands and metadata. WebKit reads pixel
    // and pick planes as bytes, without JSON, Base64 or a local HTTP server.
    // Only one-time frame IDs from this view can be read. A cancelled fetch
    // cannot retain an unbounded queue of native images.
    sealed class FrameDelivery : NSObject,IWKUrlSchemeHandler
    {
        readonly Dictionary<string,NSData> pending=new();
        internal string Publish(byte[] data)
        {
            string url="atlas-frame://local/"+Guid.NewGuid().ToString("N");
            var copy=NSData.FromArray(data);
            lock(pending)
            {
                while(pending.Count>=4)
                {
                    string oldest=pending.Keys.First();
                    pending.Remove(oldest,out var stale);
                    stale!.Dispose();
                }
                pending.Add(url,copy);
            }
            return url;
        }

        [Export("webView:startURLSchemeTask:")]
        public void StartUrlSchemeTask(WKWebView webView,IWKUrlSchemeTask task)
        {
            var url=task.Request.Url!;
            NSData? bytes;
            lock(pending)pending.Remove(url.AbsoluteString!,out bytes);
            using(bytes)
            using(var headers=NSDictionary.FromObjectsAndKeys(
                new[]{"application/octet-stream","no-store","*"},
                new[]{"Content-Type","Cache-Control","Access-Control-Allow-Origin"}))
            using(var response=new NSHttpUrlResponse(url,bytes==null?404:200,"HTTP/1.1",headers))
            {
                task.DidReceiveResponse(response);
                if(bytes!=null)task.DidReceiveData(bytes);
                task.DidFinish();
            }
        }

        [Export("webView:stopURLSchemeTask:")]
        public void StopUrlSchemeTask(WKWebView webView,IWKUrlSchemeTask task)
        {
            // Start delivers the complete buffer synchronously on the UI thread.
        }
    }

    sealed class Engine(Action saved,FrameDelivery frames) : NSObject,IWKScriptMessageHandlerWithReply
    {
        readonly Survey.Builder builder=new();
        readonly SemaphoreSlim queue=new(1);
        [Export("userContentController:didReceiveScriptMessage:replyHandler:")]
        public async void DidReceiveScriptMessage(WKUserContentController controller,WKScriptMessage message,Action<NSObject,NSString> reply)
        {
            if(!message.FrameInfo.MainFrame || message.Body is not NSString input)
            {reply(null!,new NSString("Invalid source"));return;}
            var parts=input.ToString().Split('\n',2);
            await queue.WaitAsync();
            try
            {
                if(parts[0]=="/motion" || parts[0]=="/settled")
                {
                    reply(new NSString(builder.Motion(parts[0],parts[1])?"1":"0"),null!);
                    return;
                }
                var result=await Task.Run(()=>{
                    var headers=new WebHeaderCollection();
                    using var body=new MemoryStream(Encoding.UTF8.GetBytes(parts[1]));
                    bool binary=parts[0]=="/frame";
                    var data=builder.Run(binary?"/render":parts[0],body,headers);
                    var metadata=headers.AllKeys.ToDictionary(k=>k,k=>headers[k]);
                    if(binary)return JsonSerializer.Serialize(new {headers=metadata,frame=frames.Publish(data)});
                    return JsonSerializer.Serialize(new {headers=metadata,data});
                });
                if(parts[0] is "/role" or "/save-lights" or "/save-meshes" or "/save-patterns")saved();
                reply(new NSString(result),null!);
            }
            catch(Exception e){Console.WriteLine(e);reply(null!,new NSString(e.Message));}
            finally{queue.Release();}
        }
    }
}
