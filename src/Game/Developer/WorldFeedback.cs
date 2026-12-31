using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Buildings;
using V3=System.Numerics.Vector3;

namespace StardewPBR;

internal sealed partial class WorldFeedback
{
    readonly IModHelper helper;
    readonly IMonitor log;
    readonly LiveLighting live;
    readonly WorldNotes notes;
    readonly SpriteInventory inventory;
    readonly WorldNoteEditor editor;
    Dictionary<string,SpriteEntry> entries=new(StringComparer.Ordinal);
    Dictionary<string,bool> comments=new(StringComparer.Ordinal);
    bool reviewLoaded;
    List<WorldNote> markers=new();
    string SaveId=>Game1.uniqueIDForThisGame.ToString(System.Globalization.CultureInfo.InvariantCulture);
    internal bool Editing=>editor.Editing;
    internal WorldFeedback(IModHelper helper,IMonitor log,LiveLighting live,WorldNotes notes,WorldNotesConfig config)
    {
        this.helper=helper;
        this.log=log;
        this.live=live;
        this.notes=notes;
        inventory=SpriteInventory.Open(helper.DirectoryPath,config.NotesFile,config.SpriteInventoryFile);
        editor=new(notes,log,enterSaves:true);
        notes.Changed+=()=>{if(Context.IsWorldReady)Reload();};
        helper.Events.Input.ButtonPressed+=Input;
        helper.Events.Input.MouseWheelScrolled+=(_,e)=>editor.Wheel(e.Delta);
        // The game can blit its UI buffer over the world after Rendered.
        // Paint note buttons and pins on the HUD before the surface cursor.
        bool onHud=false;
        helper.Events.Display.Rendering+=(_,_)=>onHud=false;
        helper.Events.Display.RenderedHud+=(_,e)=>{
            Draw(e.SpriteBatch);
            onHud=true;
        };
        helper.Events.Display.Rendered+=(_,e)=>{
            if(!onHud)Draw(e.SpriteBatch);
        };
        helper.Events.Player.Warped+=(_,e)=>{if(e.IsLocalPlayer){editor.Close();Reload();}};
        helper.Events.GameLoop.SaveLoaded+=(_,_)=>Reload();
        helper.Events.GameLoop.UpdateTicked+=(_,_)=>{if(editor.Editing)editor.Update();};
        helper.Events.GameLoop.ReturnedToTitle+=(_,_)=>{
            editor.Close();markers.Clear();lastWorld=null;lastPlace=null;
            RenderSettings.Current=RenderSettings.Current.WithTime(null);
        };
    }
    bool LightingInput(ButtonPressedEventArgs e)
    {
        if(!LiveLighting.Available() || live.EditingNote ||
            Game1.activeClickableMenu!=null || Game1.keyboardDispatcher?.Subscriber?.Selected==true ||
            Game1.dialogueUp || !(live.Orbiting || Context.IsPlayerFree))return false;
        bool shift=helper.Input.IsDown(SButton.LeftShift) || helper.Input.IsDown(SButton.RightShift);
        if(e.Button is SButton.OemComma or SButton.OemPeriod && RenderSettings.Current.Geometry3D)
        {
            helper.Input.Suppress(e.Button);
            int now=(int)Sky.Minutes(Game1.timeOfDay);
            RenderSettings.Current=RenderSettings.Current.ReviewStep(LocalSky.Seconds,e.Button==SButton.OemComma,
                shift,now,!Game1.currentLocation.IsOutdoors);
            return true;
        }
        return false;
    }

    void Input(object? sender,ButtonPressedEventArgs e)
    {
        if(DeveloperPanel.Consumed==e.Button)return;
        if(editor.Editing)
        {
            helper.Input.Suppress(e.Button);
            if(e.Button==SButton.MouseRight)editor.Close();
            else if(e.Button==SButton.MouseLeft)editor.Click(Game1.getMouseX(true),Game1.getMouseY(true));
            else if(e.Button.TryGetKeyboard(out var key))editor.Key(key);
            return;
        }
        if(LightingInput(e) || !Context.IsWorldReady || live.EditingNote ||
            Game1.activeClickableMenu!=null || Game1.keyboardDispatcher?.Subscriber?.Selected==true)return;

        if(!Context.IsPlayerFree || live.Orbiting || !LiveLighting.Available() || e.Button is not (SButton.Z or SButton.P))return;
        helper.Input.Suppress(e.Button);
        Reload();
        if(!live.GeometryEnabled){Hint("Enable 3D geometry to pick a surface.");return;}
        var p=LiveLighting.OrbitPointer(e.Cursor).ToVector2();
        var nearest=markers.LastOrDefault(n=>TryScreen(n,out var a) && Vector2.DistanceSquared(a,p)<144);
        if(e.Button==SButton.Z && nearest!=null){editor.Open(nearest,true,live.ReviewScene);return;}
        if(live.ReviewPick((e.Cursor.AbsolutePixels/4f).ToPoint(),true) is V3 hit)
        {
            if(e.Button==SButton.P)Approve(hit);
            else EditWorld(CreateNote(hit),e.Cursor);
        }
    }

    static void Hint(string message)=>DeveloperPanel.Message(message);
    WorldNote CreateNote(V3 hit)=>new(){Map=Game1.currentLocation.NameOrUniqueName,Save=SaveId,X=hit.X,Y=hit.Y,Z=hit.Z};
    internal V3? NotePosition(WorldNote note)=>
        note.Map==Game1.currentLocation.NameOrUniqueName && (note.Save==SaveId || !note.Positional) &&
        float.IsFinite(note.X) && float.IsFinite(note.Y) && float.IsFinite(note.Z)?new V3(note.X,note.Y,note.Z):null;

    internal void Approve(V3 hit)
    {
        Reload();
        if(!reviewLoaded){Hint("The sprite inventory could not be read.");return;}
        var surface=live.ReviewOwner(new((int)hit.X,(int)(hit.Y-hit.Z)));
        var pin=CreateOrbitNote(hit,surface);
        if(pin?.ModelId is not string id || !entries.TryGetValue(id,out var entry))
        {Hint("Point at a catalogued model to approve it.");return;}
        bool revoke=SpriteInventory.Status(id,entries,comments)==SpriteReview.Approved;
        if(!revoke && comments.GetValueOrDefault(id)){Hint("This model has open feedback. Resolve it before approving.");return;}
        if(entry.GeometryRevision is not { } revision){Hint("This model still needs a geometry revision.");return;}
        try
        {
            if(!(revoke?inventory.Revoke(id,revision):inventory.Approve(id,revision,DateTime.UtcNow)))
            {
                Hint("This revision is unavailable for approval.");
                return;
            }
            Reload();
            log.Log($"Saved {(revoke?"removal":"approval")} for {id} at {revision} in {inventory.FilePath}.",LogLevel.Trace);
            Hint(revoke?$"Approval removed for {entry.Name}":$"Approved {entry.Name}");
        }
        catch(Exception error)
        {
            log.Log($"Couldn't save sprite approval. {error.Message}",LogLevel.Warn);
            Hint("The sprite approval could not be saved.");
        }
    }

    void Reload()
    {
        reviewLoaded=false;
        markers.Clear();
        try
        {
            var saved=notes.Load();
            markers=saved.Where(n=>NotePosition(n)!=null).ToList();
            comments=SpriteInventory.Comments(saved);
            entries=inventory.Load();
            reviewLoaded=true;
        }
        catch(Exception error){log.Log($"Couldn't load the sprite inventory or review notes. {error.Message}",LogLevel.Warn);}
    }

    bool TryScreen(WorldNote n,out Vector2 screen)
    {
        screen=default;
        if(NotePosition(n) is not V3 p)return false;
        var v=Game1.viewport;
        screen=new Vector2(p.X*4-v.X,(p.Y-p.Z)*4-v.Y)*ReviewOverlay.WorldToUI(v.Width,v.Height);
        return true;
    }


    void Draw(SpriteBatch b)
    {
        if(Game1.game1.takingMapScreenshot || live.Orbiting || !Context.IsWorldReady || Game1.activeClickableMenu!=null)return;
        using var overlay=new ReviewOverlay(b);
        foreach(var note in markers)
            if(TryScreen(note,out var point))WorldNoteEditor.Marker(b,point,note.Resolved);
        editor.Draw(b);
    }
}
