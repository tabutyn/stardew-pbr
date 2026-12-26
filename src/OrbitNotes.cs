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
    WorldNote? editing;
    TextBox? input;
    string noteError="";
    internal bool Editing=>editing!=null;
    string Map=>Game1.currentLocation.NameOrUniqueName;
    string SaveId=>Game1.uniqueIDForThisGame.ToString(System.Globalization.CultureInfo.InvariantCulture);
    Rectangle Panel=>new(Game1.uiViewport.Width/2-260,Game1.uiViewport.Height/2-100,520,200);
    Rectangle InputRect=>new(Panel.X+20,Panel.Y+52,480,48);
    Rectangle SaveRect=>new(Panel.X+20,Panel.Bottom-52,120,36);
    Rectangle CancelRect=>new(Panel.X+155,Panel.Bottom-52,120,36);
    Rectangle DeleteRect=>new(Panel.X+290,Panel.Bottom-52,120,36);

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
        editing=existing!=null?new WorldNote {
            Id=existing.Id,Map=existing.Map,Save=existing.Save,X=existing.X,Y=existing.Y,Z=existing.Z,
            Text=existing.Text,UpdatedUtc=existing.UpdatedUtc
        }:new WorldNote {
            Map=Map,Save=SaveId,X=hit!.Value.X+area.X,Y=hit.Value.Y+area.Y,Z=hit.Value.Z
        };
        var rect=InputRect;
        input=new TextBox(Game1.content.Load<Texture2D>("LooseSprites\\textBox"),null,Game1.smallFont,Game1.textColor) {
            X=rect.X,Y=rect.Y,Width=rect.Width,Height=rect.Height,Text=editing.Text,limitWidth=false
        };
        input.Selected=true;
        Game1.game1.Window.TextInput+=OnNoteTextInput;
        pan=null;
    }

    void OnNoteTextInput(object? sender,TextInputEventArgs e)
    {
        if(input==null)return;
        char character=e.Character;
        if(character=='\b')
        {
            if(input.Text.Length>0)input.Text=input.Text[..^1];
        }
        else if(!char.IsControl(character) && input.Text.Length<1000)
            input.Text+=character;
    }

    void EndNote()
    {
        if(input!=null)
        {
            Game1.game1.Window.TextInput-=OnNoteTextInput;
            input.Selected=false;
        }
        input=null;editing=null;noteError="";
    }

    void SaveNote(bool delete)
    {
        if(editing==null || input==null)return;
        string text=input.Text.Trim();
        if(!delete && text.Length==0){noteError="Enter a note before saving.";return;}
        editing.Text=text.Length>1000?text[..1000]:text;
        editing.UpdatedUtc=DateTime.UtcNow;
        try
        {
            notes.Save(editing,delete);
            EndNote();
            ReloadNotes();
        }
        catch(Exception ex)
        {
            noteError="Could not save. Check the notes file and permissions.";
            log.Log($"Could not save world notes. {ex.Message}",LogLevel.Warn);
        }
    }

    void NoteClick(int x,int y)
    {
        if(SaveRect.Contains(x,y))SaveNote(false);
        else if(CancelRect.Contains(x,y))EndNote();
        else if(DeleteRect.Contains(x,y) && markers.Any(n=>n.Id==editing?.Id))SaveNote(true);
    }

    void DrawNotes(SpriteBatch b)
    {
        if(visible==null || !noteFrameReady)return;
        foreach(var note in markers)
        {
            var p=NoteScreen(note);
            var box=new Rectangle((int)p.X-5,(int)p.Y-5,10,10);
            b.Draw(Game1.staminaRect,box,Color.Black);
            b.Draw(Game1.staminaRect,new Rectangle(box.X+2,box.Y+2,6,6),Color.Gold);
        }
        if(editing==null || input==null)
        {
            if(noteError.Length!=0)b.DrawString(Game1.smallFont,noteError,new Vector2(16,16),Color.OrangeRed);
            return;
        }
        var panel=Panel;
        b.Draw(Game1.staminaRect,panel,new Color(24,29,35));
        b.DrawString(Game1.smallFont,$"World note  ({editing.X:F1}, {editing.Y:F1}, {editing.Z:F1})",
            new Vector2(panel.X+20,panel.Y+12),Color.White);
        input.Draw(b);
        void Button(Rectangle rect,string label,Color color)
        {
            b.Draw(Game1.staminaRect,rect,color);
            b.DrawString(Game1.smallFont,label,new Vector2(rect.X+10,rect.Y+5),Color.White);
        }
        Button(SaveRect,"Save",new Color(40,100,65));
        Button(CancelRect,"Cancel",new Color(65,70,78));
        if(markers.Any(n=>n.Id==editing.Id))Button(DeleteRect,"Delete",new Color(130,55,45));
        if(noteError.Length!=0)b.DrawString(Game1.smallFont,noteError,new Vector2(panel.X+20,panel.Y+105),Color.Orange);
    }
}
