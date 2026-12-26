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
        var area=scene.Frame.Area;
        var point=new V3(note.X-area.X,note.Y-area.Y,note.Z)-current.Lens.Pivot;
        float yaw=current.View.Yaw*MathF.PI/180, pitch=current.View.Elevation*MathF.PI/180;
        float sin=MathF.Sin(yaw),cos=MathF.Cos(yaw),up=MathF.Sin(pitch),forward=MathF.Cos(pitch);
        float d=point.X*sin+point.Y*cos,scale=current.Lens.Zoom;
        var anchor=current.Lens.Anchor;
        float x=anchor.X+scale*(point.X*cos-point.Y*sin);
        float y=anchor.Y+scale*MathF.Sqrt(2)*(d*up-point.Z*forward);
        return new Vector2(x+inset.X,y+inset.Y)*Scale;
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
        if(returning || visible==null || !noteFrameReady || drag!=null)return;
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
