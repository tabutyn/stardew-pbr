using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;

namespace StardewPBR;

internal sealed partial class WorldNoteEditor
{
    readonly WorldNotes notes;
    readonly IMonitor log;
    readonly bool enterSaves;
    WorldNote? editing;
    NoteText? input;
    NoteBackspaceRepeat backspace;
    bool existing,openingKeyHeld;
    int noteScroll;
    string noteError="";
    internal bool Editing=>editing!=null;

    internal WorldNoteEditor(WorldNotes notes,IMonitor log,bool enterSaves=false)
    {
        this.notes=notes;
        this.log=log;
        this.enterSaves=enterSaves;
    }

    // Resolve only on opening a pin, on the game thread. No texture reads
    // on pointer movement, and no map or graphics references in saved notes.
    internal GroundSprite? ReadTile(WorldNote note)
    {
        var map=Game1.currentLocation.Map;
        IEnumerable<GroundSprite> Layers(int x,int y)
        {
            foreach(var layer in map.Layers.Reverse())
            {
                if(layer.Id is not ("Back" or "Back2" or "Buildings" or "Buildings2" or "Front" or "AlwaysFront") ||
                    x>=layer.LayerWidth || y>=layer.LayerHeight || layer.Tiles[x,y] is not { } t)continue;
                yield return new(t.TileIndex,t.TileSheet.ImageSource,layer.Id);
            }
        }
        bool Painted(GroundSprite sprite,int u,int v)
        {
            var sheet=Game1.content.Load<Texture2D>(sprite.Sheet);
            int columns=sheet.Width/16;
            if(columns==0 || sprite.Number>=columns*(sheet.Height/16))return false;
            int sx=sprite.Number%columns*16+u,sy=sprite.Number/columns*16+v;
            if(ShadowTextures.Art(sheet) is { } pixels)return pixels[sy*sheet.Width+sx].A>=128;
            var pixel=new Color[1];
            sheet.GetData(0,new Rectangle(sx,sy,1,1),pixel,0,1);
            return pixel[0].A>=128;
        }
        try{return GroundSprite.Visible(note.X,note.Y,note.Z,Layers,Painted);}
        catch(Exception ex)
        {
            log.Log($"Could not identify the ground tile for this note. {ex.Message}",LogLevel.Trace);
            return null;
        }
    }

    internal void Open(WorldNote note,bool existing,Scene? scene)
    {
        Close();
        editing=note.Copy();
        if(editing.GroundSprite==null && editing.ModelId==null &&
            GroundSprite.At(scene,note.X,note.Y,note.Z))editing.GroundSprite=ReadTile(note);
        this.existing=existing;
        input=new NoteText(note.Text);
        openingKeyHeld=Keyboard.GetState().IsKeyDown(Keys.Z);
        KeepCaret(NoteLines());
        Game1.game1.Window.TextInput+=OnNoteTextInput;
    }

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

    void OnNoteTextInput(object? sender,TextInputEventArgs e)
    {
        if(input==null || char.IsControl(e.Character) || openingKeyHeld && e.Character is ('z' or 'Z'))return;
        input.Insert(e.Character.ToString());
        KeepCaret(NoteLines());
    }

    internal void Close()
    {
        if(input!=null)Game1.game1.Window.TextInput-=OnNoteTextInput;
        input=null;editing=null;noteError="";noteScroll=0;
        picture=null;AwaitingFrame=false;
        backspace=default;
    }

    internal void Save(bool delete=false,bool? resolved=null)
    {
        if(editing==null || input==null)return;
        string text=input.Text.Trim();
        if(!delete && AwaitingFrame){noteError="Waiting for the game image. Save again in a moment.";return;}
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
            if(!notes.Save(editing,delete,picture))
            {
                noteError="This note was deleted. Copy any new text before closing.";
                return;
            }
            Close();
        }
        catch(Exception ex)
        {
            if(picture!=null && !delete)
            {
                picture=null;
                noteError="Save failed. Save again to try without the screenshot.";
            }
            else noteError="Could not save. Check the notes file and permissions.";
            log.Log($"Could not save world notes. {ex.Message}",LogLevel.Warn);
        }
    }

    static bool Control(KeyboardState keys)=>keys.IsKeyDown(Keys.LeftControl) || keys.IsKeyDown(Keys.RightControl);
    static bool WordModifier(KeyboardState keys)=>Control(keys) ||
        OperatingSystem.IsMacOS() && (keys.IsKeyDown(Keys.LeftAlt) || keys.IsKeyDown(Keys.RightAlt));

    internal void Update()
    {
        if(input==null)return;
        var keys=Keyboard.GetState();
        if(backspace.Update(Game1.game1.IsActive && keys.IsKeyDown(Keys.Back),Environment.TickCount64))
            DeleteBackward(keys);
    }

    void DeleteBackward(KeyboardState keys)
    {
        if(input==null || input.End==0)return;
        input.Backspace(WordModifier(keys));
        KeepCaret(NoteLines());
    }

    internal void Key(Keys key)
    {
        if(input==null)return;
        var keys=Keyboard.GetState();
        if(key==Keys.Back)
        {
            if(backspace.Press(Environment.TickCount64))DeleteBackward(keys);
            return;
        }
        bool ctrl=Control(keys);
        bool shift=keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift);
        var lines=NoteLines();
        int row=input.Row(lines,input.Caret);
        switch(key)
        {
            case Keys.Escape: Close();return;
            case Keys.Enter:
                if(ctrl || enterSaves && !shift){Save();return;}
                input.Insert("\n");break;
            case Keys.A when ctrl: input.SelectAll();break;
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

    internal void Wheel(int direction)
    {
        if(input==null)return;
        noteScroll=Math.Clamp(noteScroll-Math.Sign(direction)*3,0,Math.Max(0,NoteLines().Count-LineCapacity));
    }

    internal void Click(int x,int y)
    {
        if(input==null || editing==null)return;
        if(InputRect.Contains(x,y))
        {
            var lines=NoteLines();
            int row=Math.Clamp(noteScroll+(y-InputRect.Y-6)/LineHeight,0,lines.Count-1);
            input.Move(input.At(lines[row],x-InputRect.X-8,MeasureNote));
            KeepCaret(lines);return;
        }
        if(ButtonRect(0).Contains(x,y))Save(false);
        else if(ButtonRect(1).Contains(x,y))Close();
        else if(ButtonRect(2).Contains(x,y) && existing)Save(true);
        else if(ButtonRect(3).Contains(x,y) && existing)Save(false,!editing.Resolved);
    }

    internal static void Marker(SpriteBatch b,Vector2 point,bool resolved)
    {
        var box=new Rectangle((int)point.X-5,(int)point.Y-5,10,10);
        b.Draw(Game1.staminaRect,box,Color.Black);
        b.Draw(Game1.staminaRect,new Rectangle(box.X+2,box.Y+2,6,6),resolved?Color.LimeGreen:Color.Gold);
    }

    internal void Draw(SpriteBatch b)
    {
        if(editing==null || input==null)return;
        if(openingKeyHeld && Keyboard.GetState().IsKeyUp(Keys.Z))openingKeyHeld=false;
        var panel=Panel;var boxRect=InputRect;
        b.Draw(Game1.staminaRect,panel,new Color(24,29,35));
        b.DrawString(Game1.smallFont,editing.Header(panel.Width-40,MeasureNote),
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
                (enterSaves?"Enter saves · Shift+Enter adds a line":"Ctrl+Enter saves · Enter adds a line")+
                (OperatingSystem.IsMacOS()?" · Option+Backspace deletes a word":" · Ctrl+Backspace deletes a word");
        if(noteError.Length==0 && !existing && picture!=null)
            hint="Screenshot ready · "+editing.ModelId+"   "+hint;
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
        if(existing)
        {
            Button(2,"Delete",new Color(130,55,45));
            Button(3,editing.Resolved?"Reopen":"Mark fixed",new Color(47,94,119));
        }
        // The editor owns the pointer in every location, including orbit.
        // Its buttons and pointer share the UI coordinates used for clicks.
        SurfaceCursor.DrawPointer(b,new(Game1.getMouseX(true),Game1.getMouseY(true)),3);
    }
}
