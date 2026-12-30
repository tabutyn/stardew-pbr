using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace StardewPBR;

internal sealed partial class DeveloperPanel
{
    static readonly string[] Faces={"North","East","South","West","Up","Down"};
    static readonly Inspection[] GridViews={Inspection.Direct,Inspection.Send,Inspection.Bounce,Inspection.RGB};
    static readonly string[] GridNames={"Direct","Outgoing","Indirect","RGB"};
    bool gridOpen,markers=true,sliceFailed;
    ProbeImage image;
    int level,layer=1,face=5,gain=8;
    float column=.5f,row=.5f;
    Texture2D? atlas;
    ProbeSlice? captured;
    readonly List<(Rectangle Box,Action Press)> gridButtons=new();
    Rectangle chart;

    void OpenGrid()
    {
        gridOpen=true;
        if(live.ViewMode.Surface()!=DisplayMode.Lit)Select(Inspection.RGB);
    }
    void CloseGrid()
    {
        gridOpen=sliceFailed=false;
        captured=null;
        gridButtons.Clear();
        chart=default;
        atlas?.Dispose();
        atlas=null;
    }
    void StepLayer(int direction)=>layer=Math.Clamp(layer+direction,0,(8>>level)-1);
    void GridClick(Point p)
    {
        if(chart.Contains(p))
        {
            column=(p.X-chart.X)/(float)chart.Width;
            row=(p.Y-chart.Y)/(float)chart.Height;
            return;
        }
        foreach(var button in gridButtons)
            if(button.Box.Contains(p)){button.Press();return;}
    }
    bool UpdateSlice(ShadowDevice gpu,Scene scene,ProbeSlice request)
    {
        if(captured is { } old && old with {Sweep=request.Sweep}!=request)
            captured=null;
        if(captured!=request && gpu.SliceReady && !sliceFailed)
        {
            try
            {
                var box=request.Box;
                if(atlas==null || atlas.IsDisposed || atlas.Width!=box.Width || atlas.Height!=box.Height)
                {
                    atlas?.Dispose();
                    atlas=new(Game1.graphics.GraphicsDevice,box.Width,box.Height);
                }
                if(gpu.DrawSlice(scene,request,GameComposite.TextureName(atlas)))captured=request;
            }
            catch(Exception ex)
            {
                sliceFailed=true;
                captured=null;
                monitor.Log($"Probe inspector unavailable. {ex.Message}",LogLevel.Warn);
            }
        }
        return captured.HasValue;
    }
    void DrawGrid(SpriteBatch batch,Rectangle b,Point pointer)
    {
        gridButtons.Clear();
        chart=default;
        Rectangle Area(int x,int y,int width,int height)=>new(b.X+x,b.Y+y,width,height);
        void Fill(Rectangle r,Color color)=>batch.Draw(Game1.staminaRect,r,color);
        void Text(string text,int x,int y,Color color,float scale=.78f)=>
            batch.DrawString(Game1.smallFont,text,new Vector2(b.X+x,b.Y+y),color,0,Vector2.Zero,scale,SpriteEffects.None,0);
        void ButtonAt(int x,int y,int w,string label,Action click,bool active=false)
        {
            var rect=Area(x,y,w,34);
            gridButtons.Add((rect,click));
            bool hover=!worldPress && rect.Contains(pointer);
            Fill(rect,hover?Hover:active?Active:Slate);
            float size=Math.Min(.81f,(w-10)/Game1.smallFont.MeasureString(label).X);
            Text(label,x+(int)((w-Game1.smallFont.MeasureString(label).X*size)/2),y+5,active?Mint:Paper,size);
        }
        void Status(string text)=>Text(text,16,101,Quiet);
        ButtonAt(8,50,92,"Back",CloseGrid);
        Text("Probes",109,54,Mint,.91f);
        ButtonAt(b.Width-78,50,70,"Dots",()=>markers=!markers,markers);
        var gpu=GpuComposite.Device;
        if(gpu==null || !live.GeometryEnabled || live.TerrainEditorOpen)
        {
            captured=null;
            Status("Open in a lit 3D scene on the GPU.");
            return;
        }
        if(gpu.Grids!=ProbeMode.Volume || live.ViewMode.Surface()!=DisplayMode.Lit)
        {
            captured=null;
            ButtonAt(8,98,b.Width-16,"Use 3D volume probes in RGB",()=>{
                gpu.Grids=ProbeMode.Volume;Select(Inspection.RGB);live.RefreshControls();
            });
            return;
        }
        if(live.ReviewScene is not { } scene || gpu.CurrentGrid(scene) is not { } box)
        {
            captured=null;
            Status(gpu.SliceFallback?"Projected fallback. No 3D probes.":"Preparing the first 3D grid...");
            return;
        }
        bool paths=image==ProbeImage.Paths,surface=image==ProbeImage.Surface;
        var s=new ProbeSlice(box,gpu.VolumePasses,level,layer,face,image,gain);
        var g=s.Grid;
        bool ready=UpdateSlice(gpu,scene,s);
        Text(sliceFailed?"Error":gpu.SliceReady?"Live":"Updating",b.Width-178,56,gpu.SliceReady?Mint:Gold);
        void Cycle(int y,string label,Action<int> move)
        {
            ButtonAt(8,y,44,"-",()=>move(-1));
            Text(label,66,y+5,Paper,.82f);
            ButtonAt(b.Width-52,y,44,"+",()=>move(1));
        }
        Cycle(90,$"Grid {level}    {g.Columns} x {g.Rows} x {g.Layers}",delta=>{
            int next=(level+delta+ProbeVolume.Levels)%ProbeVolume.Levels;
            if(surface)image=ProbeImage.Light;
            layer=(int)((layer+.5f)*(1<<level)/(1<<next));
            level=next;
        });
        float z=g.Center(box.Corner,0,0,layer).Z;
        Cycle(128,$"Layer {layer}    Z {z:0.#} px",StepLayer);
        Cycle(166,surface?$"Normal   {Faces[face]}":$"{Faces[face]}    {g.Resolution} x {g.Resolution} rays",delta=>face=(face+delta+6)%6);
        int width=(b.Width-12)/4;
        ButtonAt(8,205,width-4,"Light",()=>image=ProbeImage.Light,!paths && !surface);
        ButtonAt(8+width,205,width-4,"Ray hits",()=>image=ProbeImage.Paths,paths);
        ButtonAt(8+2*width,205,width-4,"Surface",()=>{
            if(!surface)face=4;
            layer=(int)((layer+.5f)*(1<<level));level=0;
            image=ProbeImage.Surface;
        },surface);
        if(!paths)ButtonAt(8+3*width,205,width-4,$"Gain {gain}x",()=>gain=gain==1?4:gain==4?8:gain==8?32:1);
        int footer=b.Height-46;
        int details=footer-124;
        int scale=Math.Min(2,Math.Min((b.Width-20)/box.Width,(details-252)/box.Height));
        if(scale<1)
        {
            details=footer-90;
            scale=1;
        }
        int w=box.Width*scale,h=box.Height*scale;
        if(h>details-248){h=Math.Max(1,details-248);w=box.Width*h/box.Height;}
        int cx=Math.Clamp((int)(column*g.Columns),0,g.Columns-1);
        int cy=Math.Clamp((int)(row*g.Rows),0,g.Rows-1);
        var center=g.Center(box.Corner,cx,cy,layer);
        if(ready && atlas!=null)
        {
            chart=Area((b.Width-w)/2,245+(details-245-h)/2,w,h);
            batch.Draw(atlas,chart,Color.White);
            int x=chart.X+cx*w/g.Columns,y=chart.Y+cy*h/g.Rows;
            int dx=w/g.Columns,dy=h/g.Rows;
            Fill(new(x-2,y-2,dx+4,2),Ink);Fill(new(x-2,y+dy,dx+4,2),Ink);
            Fill(new(x-2,y,2,dy),Ink);Fill(new(x+dx,y,2,dy),Ink);
            Fill(new(x-1,y-1,dx+2,1),Gold);Fill(new(x-1,y+dy,dx+2,1),Gold);
            Fill(new(x-1,y,1,dy),Gold);Fill(new(x+dx,y,1,dy),Gold);
            int r=g.Resolution;
            batch.Draw(atlas,Area(12,details+2,80,80),new Rectangle(cx*r,cy*r,r,r),Color.White);
            if(markers)GridDots(batch,b,scene,g,box,center);
        }
        else Text(sliceFailed?"Could not open the GPU image.":"Waiting for a complete sweep...",16,255,Quiet);
        Text($"Probe {cx}, {cy}    Step {g.Pitch} px",104,details,Gold);
        if(paths)
        {
            Text("Gold  Resolved here",104,details+26,Gold);
            Text("Blue  From coarser grid",104,details+52,new Color(120,187,255));
            if(details+88<footer-24)Text("Dark  No hit within range",16,details+87,Quiet);
        }
        else
        {
            Text(surface?"From all six faces":$"Band {g.Start} to {g.End} px",104,details+26,Quiet);
            Text(surface?"Before surface shading":$"Merged to {g.Reach} px",104,details+52,Quiet);
            if(details+88<footer-24)Text("Pick a square. Wheel changes layer.",14,details+87,Mint,.73f);
        }
        for(int i=0;i<GridViews.Length;i++)
        {
            var view=GridViews[i];
            ButtonAt(8+i*width,footer,width-4,GridNames[i],()=>Select(view),live.ViewMode==view);
        }
    }

    void GridDots(SpriteBatch batch,Rectangle b,Scene scene,ProbeVolume grid,ProbeBox box,System.Numerics.Vector3 center)
    {
        // Slice plane overlay. The linked square is the same physical
        // probe in gameplay and orbit, even when it sits inside a wall.
        for(int y=0;y<grid.Rows;y++)
        for(int x=0;x<grid.Columns;x++)
        {
            var at=grid.Center(box.Corner,x,y,layer);
            if(live.ProbeScreen(scene,at) is not { } p || p.X>=b.Left-10 || p.X<0 || p.Y<0 || p.Y>=Game1.uiViewport.Height)continue;
            int a=(int)MathF.Round(p.X),c=(int)MathF.Round(p.Y);
            void Dot(int dx,int dy,int w,int h,Color color)=>batch.Draw(Game1.staminaRect,new Rectangle(a+dx,c+dy,w,h),color);
            Dot(-2,-2,5,5,Ink*.7f);
            if(at==center)
            {
                Dot(-9,-1,19,3,Gold);Dot(-1,-9,3,19,Gold);
            }
            else Dot(-1,-1,3,3,Mint*.78f);
        }
    }
}
