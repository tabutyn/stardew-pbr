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
    string Map=>Game1.currentLocation.NameOrUniqueName;
    string SaveId=>Game1.uniqueIDForThisGame.ToString(System.Globalization.CultureInfo.InvariantCulture);

    void ReloadNotes()
    {
        try
        {
            var saved=notes.Load();
            markers.Clear();
            foreach(var note in saved)
            {
                if(note.Save!=SaveId && (reviewNotePosition==null || note.ModelId==null))continue;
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

    public override void receiveRightClick(int x,int y,bool playSound=true)
    {
        if(Editing){EndNote();return;}
        if(returning || ElevationReview || current.Elevation)return;
        if(drag!=null || press!=null)return;
        ReloadNotes();
        var existing=visible==null?null:Nearby(x,y);
        var hit=NoteHit(x,y);
        if(existing!=null || hit is V3)OpenNote(hit.GetValueOrDefault(),existing);
    }

    internal void NoteAtGamePixel(Point hit)
    {
        var area=scene.Frame.Area;
        int x=hit.X-area.X,y=hit.Y-area.Y;
        if((uint)x>=scene.W || (uint)y>=scene.H)return;
        OpenNote(scene.Pick(x,y,actors).Point+new V3(area.X,area.Y,0));
    }

    void OpenNote(V3 point,WorldNote? existing=null)
    {
        if(noteError.Length!=0)return;
        var note=existing??reviewNote?.Invoke(point);
        if(note==null)
        {
            if(ReviewYard.IsQueueMap(Map))return;
            note=new WorldNote {Map=Map,Save=SaveId,X=point.X,Y=point.Y,Z=point.Z};
        }
        noteEditor.Open(note,existing!=null,ReloadNotes);
        drag=null;press=null;pan=null;
    }

    void EndNote()=>noteEditor.Close();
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
