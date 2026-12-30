using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;
using StardewModdingAPI;
using V2=System.Numerics.Vector2;
using V3=System.Numerics.Vector3;

namespace StardewPBR;

internal sealed partial class OrbitMenu
{
    readonly List<(WorldNote Note,V3 Point)> markers=new();
    string noteError="";
    internal bool Editing=>noteEditor.Editing;
    string Map=>ReviewYard.SavedMapName(Game1.currentLocation.NameOrUniqueName);
    string SaveId=>Game1.uniqueIDForThisGame.ToString(System.Globalization.CultureInfo.InvariantCulture);

    internal void ReloadNotes()
    {
        markers.Clear();
        try
        {
            var saved=notes.Load();
            foreach(var note in saved)
            {
                if(note.Save!=SaveId && !ReviewYard.IsCliffMap(note.Map) && (reviewNotePosition==null || note.Positional))continue;
                V3? point=reviewNotePosition!=null?reviewNotePosition(note):
                    note.Map==Map?new V3(note.X,note.Y,note.Z):null;
                if(point is V3 p && float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z))
                    markers.Add((note,p));
            }
            noteError="";
        }
        catch(Exception ex)
        {
            log.Log($"Could not read world notes. {ex.Message}",LogLevel.Warn);
            noteError="Could not read the notes file.";
        }
    }

    Vector2 NoteScreen(V3 point)
    {
        var projected=visible!.Project(point-new V3(visibleArea.X,visibleArea.Y,0));
        return new Vector2(projected.X+inset.X,projected.Y+inset.Y)*Scale;
    }

    WorldNote? Nearby(int x,int y)
    {
        WorldNote? closest=null;
        float distance=18*18;
        foreach(var (note,point) in markers)
        {
            float d=Vector2.DistanceSquared(NoteScreen(point),new Vector2(x,y));
            if(d<distance){distance=d;closest=note;}
        }
        return closest;
    }

    void EditNoteAt(int x,int y)
    {
        if(returning || ElevationReview || current.Elevation)return;
        if(drag!=null || press!=null)return;
        ReloadNotes();
        var existing=visible==null?null:Nearby(x,y);
        var hit=NoteHit(x,y);
        if(existing!=null || hit is V3)OpenNote(hit.GetValueOrDefault(),existing,x,y);
    }

    void OpenNote(V3 point,WorldNote? existing,int x,int y)
    {
        if(noteError.Length!=0 || visible==null)return;
        var pixel=Pixel(x,y);
        int u=(int)MathF.Floor(pixel.X),v=(int)MathF.Floor(pixel.Y);
        var owner=existing==null?visible.SurfaceOwner(u,v):null;
        var note=existing??reviewNote?.Invoke(point,owner);
        if(note==null)
        {
            if(ReviewYard.IsQueueMap(Map))return;
            note=new WorldNote {Map=Map,Save=SaveId,X=point.X,Y=point.Y,Z=point.Z};
        }
        noteEditor.Open(note,existing!=null,scene);
        if(existing==null)
        {
            var channel=InspectionViews.Current(current.Channel,GpuComposite.Device?.Inspect??LightInspection.Combined);
            noteEditor.Observe(owner,"Orbit",channel.ToString(),(u+.5f)/screen.Width,(v+.5f)/screen.Height,
                current.View.Yaw,current.View.Elevation,current.Lens.Zoom);
            noteEditor.ReadFrame(comparison.Presented??screen,underneath:comparison.Underneath,amount:comparison.Amount);
        }
        drag=null;press=null;pan=null;
    }

    internal void EndNote()=>noteEditor.Close();
    void NoteClick(int x,int y)=>noteEditor.Click(x,y);
    void NoteWheel(int direction)=>noteEditor.Wheel(direction);
    void NoteKey(Keys key)=>noteEditor.Key(key);

    void DrawNotes(SpriteBatch b)
    {
        if(visible!=null)
            foreach(var (note,point) in markers)WorldNoteEditor.Marker(b,NoteScreen(point),note.Resolved);
        if(noteError.Length!=0)b.DrawString(Game1.smallFont,noteError,new Vector2(16,16),Color.OrangeRed);
        noteEditor.Draw(b);
    }
}
