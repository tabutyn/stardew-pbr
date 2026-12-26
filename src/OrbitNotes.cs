using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewModdingAPI;
using V3=System.Numerics.Vector3;

namespace StardewPBR;

internal sealed partial class OrbitMenu
{
    bool noteFrameReady;
    List<WorldNote> markers=new();
    WorldNote? editing;
    NoteText? input;
    int noteScroll;
    string noteError="";
    internal bool Editing=>editing!=null;
    string Map=>Game1.currentLocation.NameOrUniqueName;
    string SaveId=>Game1.uniqueIDForThisGame.ToString(System.Globalization.CultureInfo.InvariantCulture);
    int PanelWidth=>Math.Min(780,Math.Max(200,Game1.uiViewport.Width-24));
    int InputHeight=>Math.Min(336,Math.Max(72,Game1.uiViewport.Height-170));
    Rectangle Panel=>new((Game1.uiViewport.Width-PanelWidth)/2,
        (Game1.uiViewport.Height-InputHeight-142)/2,PanelWidth,InputHeight+142);
    Rectangle InputRect=>new(Panel.X+20,Panel.Y+42,Panel.Width-40,InputHeight);
    Rectangle ButtonRect(int slot)
    {
        int width=(Panel.Width-48)/4;
        return new(Panel.X+12+slot*(width+8),Panel.Bottom-40,width,30);
    }
    float MeasureNote(string text)=>Game1.smallFont.MeasureString(text).X;
    int LineHeight=>Game1.smallFont.LineSpacing;
    int LineCapacity=>Math.Max(1,(InputRect.Height-12)/LineHeight);
    List<NoteText.Line> NoteLines()=>input!.Lines(InputRect.Width-16,MeasureNote);
    void KeepCaret(List<NoteText.Line> lines)
    {
        int row=input!.Row(lines,input.Caret);
        noteScroll=Math.Clamp(noteScroll,0,Math.Max(0,lines.Count-LineCapacity));
        if(row<noteScroll)noteScroll=row;
        if(row>=noteScroll+LineCapacity)noteScroll=row-LineCapacity+1;
    }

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
            Text=existing.Text,UpdatedUtc=existing.UpdatedUtc,Resolved=existing.Resolved,
            Resolution=existing.Resolution,ResolutionCommit=existing.ResolutionCommit,ResolvedUtc=existing.ResolvedUtc
        }:new WorldNote {
            Map=Map,Save=SaveId,X=hit!.Value.X+area.X,Y=hit.Value.Y+area.Y,Z=hit.Value.Z
        };
        input=new NoteText(editing.Text);
        noteScroll=0;KeepCaret(NoteLines());
        Game1.game1.Window.TextInput+=OnNoteTextInput;
        pan=null;
    }

    void OnNoteTextInput(object? sender,TextInputEventArgs e)
    {
        if(input==null || char.IsControl(e.Character))return;
        input.Insert(e.Character.ToString());
        KeepCaret(NoteLines());
    }

    void EndNote()
    {
        if(input!=null)Game1.game1.Window.TextInput-=OnNoteTextInput;
        input=null;editing=null;noteError="";noteScroll=0;
    }

    void SaveNote(bool delete,bool? resolved=null)
    {
        if(editing==null || input==null)return;
        string text=input.Text.Trim();
        if(!delete && text.Length==0){noteError="Enter a note before saving.";return;}
        editing.Text=text;
        editing.UpdatedUtc=DateTime.UtcNow;
        if(resolved.HasValue)
        {
            editing.Resolved=resolved.Value;
            editing.ResolvedUtc=resolved.Value?DateTime.UtcNow:null;
            editing.Resolution=resolved.Value?"Marked fixed in the viewer.":"";
            editing.ResolutionCommit="";
        }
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

    void NoteKey(Keys key)
    {
        if(input==null)return;
        var keys=Keyboard.GetState();
        bool ctrl=keys.IsKeyDown(Keys.LeftControl) || keys.IsKeyDown(Keys.RightControl);
        bool shift=keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift);
        var lines=NoteLines();
        int row=input.Row(lines,input.Caret);
        switch(key)
        {
            case Keys.Escape: EndNote();return;
            case Keys.Enter:
                if(ctrl){SaveNote(false);return;}
                input.Insert("\n");break;
            case Keys.A when ctrl: input.SelectAll();break;
            case Keys.Back: input.Backspace();break;
            case Keys.Delete: input.Delete();break;
            case Keys.Left:
                input.Move(!shift && input.Start!=input.End?input.Start:ctrl?0:input.Caret-1,shift);break;
            case Keys.Right:
                input.Move(!shift && input.Start!=input.End?input.End:ctrl?input.Text.Length:input.Caret+1,shift);break;
            case Keys.Home: input.Move(ctrl?0:lines[row].Start,shift);break;
            case Keys.End: input.Move(ctrl?input.Text.Length:lines[row].End,shift);break;
            case Keys.Up:
            case Keys.Down:
                int next=Math.Clamp(row+(key==Keys.Up?-1:1),0,lines.Count-1);
                float x=MeasureNote(input.Text[lines[row].Start..Math.Clamp(input.Caret,lines[row].Start,lines[row].End)]);
                input.Move(input.At(lines[next],x,MeasureNote),shift);break;
            default:return;
        }
        KeepCaret(NoteLines());
    }

    void NoteWheel(int direction)
    {
        if(input==null)return;
        noteScroll=Math.Clamp(noteScroll-Math.Sign(direction)*3,0,Math.Max(0,NoteLines().Count-LineCapacity));
    }

    void NoteClick(int x,int y)
    {
        if(input==null || editing==null)return;
        if(InputRect.Contains(x,y))
        {
            var lines=NoteLines();
            int row=Math.Clamp(noteScroll+(y-InputRect.Y-6)/LineHeight,0,lines.Count-1);
            input.Move(input.At(lines[row],x-InputRect.X-8,MeasureNote));
            KeepCaret(lines);return;
        }
        if(ButtonRect(0).Contains(x,y))SaveNote(false);
        else if(ButtonRect(1).Contains(x,y))EndNote();
        else if(ButtonRect(2).Contains(x,y) && markers.Any(n=>n.Id==editing.Id))SaveNote(true);
        else if(ButtonRect(3).Contains(x,y) && markers.Any(n=>n.Id==editing.Id))SaveNote(false,!editing.Resolved);
    }

    void DrawNotes(SpriteBatch b)
    {
        if(visible==null || !noteFrameReady)return;
        foreach(var note in markers)
        {
            var p=NoteScreen(note);
            var box=new Rectangle((int)p.X-5,(int)p.Y-5,10,10);
            b.Draw(Game1.staminaRect,box,Color.Black);
            b.Draw(Game1.staminaRect,new Rectangle(box.X+2,box.Y+2,6,6),note.Resolved?Color.LimeGreen:Color.Gold);
        }
        if(editing==null || input==null)
        {
            if(noteError.Length!=0)b.DrawString(Game1.smallFont,noteError,new Vector2(16,16),Color.OrangeRed);
            return;
        }
        var panel=Panel;var boxRect=InputRect;
        b.Draw(Game1.staminaRect,panel,new Color(24,29,35));
        string status=editing.Resolved?"Fixed":"Open";
        b.DrawString(Game1.smallFont,$"World note · {status}  ({editing.X:F1}, {editing.Y:F1}, {editing.Z:F1})",
            new Vector2(panel.X+20,panel.Y+10),Color.White);
        b.Draw(Game1.staminaRect,boxRect,new Color(12,16,21));
        var lines=NoteLines();
        noteScroll=Math.Clamp(noteScroll,0,Math.Max(0,lines.Count-LineCapacity));
        int caretRow=input.Row(lines,input.Caret);
        bool blink=(DateTime.UtcNow.Ticks/TimeSpan.TicksPerMillisecond/500)%2==0;
        for(int row=noteScroll;row<Math.Min(lines.Count,noteScroll+LineCapacity);row++)
        {
            var line=lines[row];
            int top=boxRect.Y+6+(row-noteScroll)*LineHeight;
            int a=Math.Clamp(input.Start,line.Start,line.End),z=Math.Clamp(input.End,line.Start,line.End);
            float left=boxRect.X+8;
            if(z>a)
            {
                int sx=(int)MeasureNote(input.Text[line.Start..a]);
                int sw=Math.Max(1,(int)MeasureNote(input.Text[a..z]));
                b.Draw(Game1.staminaRect,new Rectangle((int)left+sx,top,sw,LineHeight),new Color(49,78,112));
            }
            b.DrawString(Game1.smallFont,input.Text.Substring(line.Start,line.Length),new Vector2(left,top),Color.White);
            if(blink && row==caretRow)
            {
                int pos=Math.Clamp(input.Caret,line.Start,line.End);
                int cx=(int)(left+MeasureNote(input.Text[line.Start..pos]));
                b.Draw(Game1.staminaRect,new Rectangle(cx,top,2,LineHeight),Color.White);
            }
        }
        string hint=noteError.Length!=0?noteError:
            editing.Resolved && !string.IsNullOrWhiteSpace(editing.Resolution)?
                "Fixed: "+editing.Resolution+(string.IsNullOrEmpty(editing.ResolutionCommit)?"":" ("+
                    editing.ResolutionCommit[..Math.Min(7,editing.ResolutionCommit.Length)]+")"):
                "Enter adds a line · Ctrl+Enter saves · Scroll to read";
        var hintText=new NoteText(hint);
        var hintLines=hintText.Lines(panel.Width-40,MeasureNote);
        for(int j=0;j<Math.Min(2,hintLines.Count);j++)
        {
            var line=hintLines[j];
            b.DrawString(Game1.smallFont,hintText.Text.Substring(line.Start,line.Length),
                new Vector2(panel.X+20,boxRect.Bottom+3+j*LineHeight),noteError.Length!=0?Color.Orange:Color.LightGray);
        }
        void Button(int slot,string label,Color color)
        {
            var rect=ButtonRect(slot);
            b.Draw(Game1.staminaRect,rect,color);
            b.DrawString(Game1.smallFont,label,new Vector2(rect.X+8,rect.Y+3),Color.White);
        }
        Button(0,"Save",new Color(40,100,65));
        Button(1,"Cancel",new Color(65,70,78));
        if(markers.Any(n=>n.Id==editing.Id))
        {
            Button(2,"Delete",new Color(130,55,45));
            Button(3,editing.Resolved?"Reopen":"Mark fixed",new Color(47,94,119));
        }
    }
}
