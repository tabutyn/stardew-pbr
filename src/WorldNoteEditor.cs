using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace StardewPBR;

internal sealed class WorldNoteEditor
{
    readonly WorldNotes notes;
    readonly IMonitor log;
    WorldNote? draft;
    TextBox? input;
    Action? saved;
    string error="";
    bool existing;
    internal bool Editing=>draft!=null;
    Rectangle Panel=>new(Game1.uiViewport.Width/2-260,Game1.uiViewport.Height/2-100,520,200);
    Rectangle SaveButton=>new(Panel.X+20,Panel.Bottom-52,120,36);
    Rectangle CancelButton=>new(Panel.X+155,Panel.Bottom-52,120,36);
    Rectangle DeleteButton=>new(Panel.X+290,Panel.Bottom-52,120,36);

    internal WorldNoteEditor(WorldNotes notes,IMonitor log)
    {
        this.notes=notes;
        this.log=log;
    }

    internal void Open(WorldNote note,bool existing,Action saved)
    {
        Close();
        draft=note.Copy();
        this.existing=existing;
        this.saved=saved;
        input=new TextBox(Game1.content.Load<Texture2D>("LooseSprites\\textBox"),null,Game1.smallFont,Game1.textColor) {
            X=Panel.X+20,Y=Panel.Y+52,Width=480,Height=48,Text=note.Text,limitWidth=false
        };
        input.Selected=true;
        Game1.game1.Window.TextInput+=TextInput;
    }

    void TextInput(object? sender,TextInputEventArgs e)
    {
        if(input==null)return;
        char character=e.Character;
        if(character=='\b')
        {
            if(input.Text.Length>0)input.Text=input.Text[..^1];
        }
        else if(!char.IsControl(character) && input.Text.Length<1000)input.Text+=character;
    }

    internal void Close()
    {
        if(input!=null)
        {
            Game1.game1.Window.TextInput-=TextInput;
            input.Selected=false;
        }
        input=null;
        draft=null;
        saved=null;
        error="";
    }

    internal void Save(bool delete=false)
    {
        if(draft==null || input==null)return;
        string text=input.Text.Trim();
        if(!delete && text.Length==0){error="Enter a note before saving.";return;}
        draft.Text=text.Length>1000?text[..1000]:text;
        draft.UpdatedUtc=DateTime.UtcNow;
        try
        {
            notes.Save(draft,delete);
            var notify=saved;
            Close();
            notify?.Invoke();
        }
        catch(Exception ex)
        {
            error="Could not save. Check the notes file and permissions.";
            log.Log($"Could not save world notes. {ex.Message}",LogLevel.Warn);
        }
    }

    internal void Click(int x,int y)
    {
        if(SaveButton.Contains(x,y))Save();
        else if(CancelButton.Contains(x,y))Close();
        else if(existing && DeleteButton.Contains(x,y))Save(true);
    }

    internal static void Marker(SpriteBatch batch,Vector2 point)
    {
        var box=new Rectangle((int)point.X-5,(int)point.Y-5,10,10);
        batch.Draw(Game1.staminaRect,box,Color.Black);
        batch.Draw(Game1.staminaRect,new Rectangle(box.X+2,box.Y+2,6,6),Color.Gold);
    }

    internal void Draw(SpriteBatch batch)
    {
        if(draft==null || input==null)return;
        var panel=Panel;
        batch.Draw(Game1.staminaRect,panel,new Color(24,29,35));
        string label=draft.ModelName??"World note";
        batch.DrawString(Game1.smallFont,
            $"{label}  ({draft.ModelX??draft.X:F1}, {draft.ModelY??draft.Y:F1}, {draft.ModelZ??draft.Z:F1})",
            new Vector2(panel.X+20,panel.Y+12),Color.White);
        input.Draw(batch);
        void Button(Rectangle rect,string text,Color color)
        {
            batch.Draw(Game1.staminaRect,rect,color);
            batch.DrawString(Game1.smallFont,text,new Vector2(rect.X+10,rect.Y+5),Color.White);
        }
        Button(SaveButton,"Save",new Color(40,100,65));
        Button(CancelButton,"Cancel",new Color(65,70,78));
        if(existing)Button(DeleteButton,"Delete",new Color(130,55,45));
        if(error.Length!=0)batch.DrawString(Game1.smallFont,error,new Vector2(panel.X+20,panel.Y+105),Color.Orange);
    }
}
