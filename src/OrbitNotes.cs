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
    bool noteFrameReady;
    List<WorldNote> markers=new();
    string noteError="";
    internal bool Editing=>noteEditor.Editing;
    string Map=>Game1.currentLocation.NameOrUniqueName;
    string SaveId=>Game1.uniqueIDForThisGame.ToString(System.Globalization.CultureInfo.InvariantCulture);

    void ReloadNotes()
    {
        try
        {
            markers=notes.Load().Where(n=>n.Map==Map && n.Save==SaveId &&
                float.IsFinite(n.X) && float.IsFinite(n.Y) && float.IsFinite(n.Z)).ToList();
            noteError="";
        }
        catch(Exception ex)
        {
            log.Log($"Could not read world notes. {ex.Message}",LogLevel.Warn);
            noteError="Could not read the notes file.";
        }
    }

    Vector2 NoteScreen(WorldNote note)
    {
        var projected=visible!.Project(new V3(note.X-visibleArea.X,note.Y-visibleArea.Y,note.Z));
        return new Vector2(projected.X+inset.X,projected.Y+inset.Y)*Scale;
    }

    WorldNote? Nearby(int x,int y)
    {
        WorldNote? closest=null;
        float distance=18*18;
        foreach(var note in markers)
        {
            float d=Vector2.DistanceSquared(NoteScreen(note),new Vector2(x,y));
            if(d<distance){distance=d;closest=note;}
        }
        return closest;
    }

    public override void receiveRightClick(int x,int y,bool playSound=true)
    {
        if(Editing){EndNote();return;}
        if(returning || ElevationReview || current.Elevation || visible==null || !noteFrameReady || drag!=null)return;
        ReloadNotes();
        if(noteError.Length!=0)return;
        var existing=Nearby(x,y);
        var p=Pixel(x,y);
        var hit=visible.SurfaceAt((int)MathF.Floor(p.X),(int)MathF.Floor(p.Y));
        if(existing==null && hit==null)return;
        var area=scene.Frame.Area;
        var point=hit.GetValueOrDefault()+new V3(area.X,area.Y,0);
        var note=existing??(reviewNote?.Invoke(point)??new WorldNote {
            Map=Map,Save=SaveId,X=point.X,Y=point.Y,Z=point.Z
        });
        noteEditor.Open(note,existing!=null,ReloadNotes);
        pan=null;
    }

    void EndNote()=>noteEditor.Close();
    void NoteClick(int x,int y)=>noteEditor.Click(x,y);
    void NoteWheel(int direction)=>noteEditor.Wheel(direction);
    void NoteKey(Keys key)=>noteEditor.Key(key);

    void DrawNotes(SpriteBatch b)
    {
        if(visible==null || !noteFrameReady)return;
        foreach(var note in markers)WorldNoteEditor.Marker(b,NoteScreen(note),note.Resolved);
        if(noteError.Length!=0)b.DrawString(Game1.smallFont,noteError,new Vector2(16,16),Color.OrangeRed);
        noteEditor.Draw(b);
    }
}
