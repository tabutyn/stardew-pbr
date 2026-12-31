namespace StardewPBR;

// Text indices are shared by editing, wrapping, hit testing and the caret.
// A wrapped line keeps its trailing space so every character remains editable.
internal sealed class NoteText
{
    internal const int Limit=1000;
    internal readonly record struct Line(int Start,int Length)
    {
        internal int End=>Start+Length;
    }
    public string Text { get; private set; }
    public int Caret { get; private set; }
    int anchor;
    public int Start=>Math.Min(anchor,Caret);
    public int End=>Math.Max(anchor,Caret);
    public NoteText(string text)
    {
        Text=text.Length>Limit?text[..Limit]:text;
        Caret=anchor=Text.Length;
    }
    public void Move(int position,bool select=false)
    {
        Caret=Math.Clamp(position,0,Text.Length);
        if(!select)anchor=Caret;
    }
    public void SelectAll(){anchor=0;Caret=Text.Length;}
    public void Insert(string value)
    {
        int a=Start,b=End;
        value=value.Replace("\r\n","\n").Replace('\r','\n');
        if(value.Length>Limit-(Text.Length-(b-a)))value=value[..(Limit-Text.Length+b-a)];
        Text=Text[..a]+value+Text[b..];
        Caret=anchor=a+value.Length;
    }
    public void Backspace(bool word=false)
    {
        if(Start==End)
        {
            if(Caret==0)return;
            var starts=System.Globalization.StringInfo.ParseCombiningCharacters(Text[..Caret]);
            int span=starts.Length-1;
            if(word)
            {
                // Skip the separator before the caret, then remove one word.
                while(span>=0 && !Word(span))span--;
                while(span>=0 && Word(span))span--;
                span++;
            }
            anchor=starts[span];

            bool Word(int i)=>char.IsLetterOrDigit(Text,starts[i]) || Text[starts[i]]=='_';
        }
        Insert("");
    }
    public void Delete()
    {
        if(Start==End && Caret<Text.Length)anchor=Caret+1;
        Insert("");
    }
    public List<Line> Lines(float width,Func<string,float> measure)
    {
        var lines=new List<Line>();
        int start=0;
        while(start<Text.Length)
        {
            int end=start,space=-1;
            while(end<Text.Length && Text[end]!='\n')
            {
                if(end>start && measure(Text[start..(end+1)])>width)break;
                if(char.IsWhiteSpace(Text[end]))space=end+1;
                end++;
            }
            if(end<Text.Length && Text[end]!='\n' && space>start)end=space;
            lines.Add(new(start,end-start));
            start=end;
            if(start<Text.Length && Text[start]=='\n')start++;
        }
        if(Text.Length==0 || Text[^1]=='\n')lines.Add(new(Text.Length,0));
        return lines;
    }
    public int Row(List<Line> lines,int position)
    {
        for(int i=0;i<lines.Count-1;i++)
            if(position<lines[i].End || position==lines[i].End && lines[i+1].Start>position)return i;
        return lines.Count-1;
    }
    public int At(Line line,float x,Func<string,float> measure)
    {
        for(int i=line.Start;i<line.End;i++)
            if(x<(measure(Text[line.Start..i])+measure(Text[line.Start..(i+1)]))*.5f)return i;
        return line.End;
    }
}

// SMAPI reports a press, while the physical keyboard state supplies the hold.
internal struct NoteBackspaceRepeat
{
    const long Delay=350,Interval=45;
    long? next;
    internal bool Press(long now)
    {
        if(next.HasValue)return false;
        next=now+Delay;
        return true;
    }
    internal bool Update(bool held,long now)
    {
        if(!held)next=null;
        if(next is not long due || now<due)return false;
        next=now+Interval;
        return true;
    }
}
