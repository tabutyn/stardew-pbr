using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

internal sealed partial class DeveloperPanel
{
    static readonly string[] Compass={"East","West","South","North","Up","Down"};
    readonly Rectangle[] faces=new Rectangle[6],gridButtons=new Rectangle[12];
    Rectangle sliceTrack;
    Texture2D? cubeTexture;
    CubePicture? cubeImage;
    int enlarged=-1,cubeGain;
    void ClearCube()
    {
        cubeTexture?.Dispose();cubeTexture=null;cubeImage=null;enlarged=-1;
    }
    void PickCube(Point p,ShadowDevice gpu)
    {
        int level=gpu.GridLevel;
        var pos=gpu.GridPick;
        if(sliceTrack.Contains(p) && gpu.Lattice is { } volume)
        {
            var l=volume.Layers[level];
            int target=l.Slice((p.X-sliceTrack.Left)/(float)Math.Max(1,sliceTrack.Width-1));
            pos.Z=target/(float)(l.Z-1);
            gpu.SelectCube(level,pos);
            live.RefreshControls();
            return;
        }
        for(int i=0;i<gridButtons.Length;i++)
            if(gridButtons[i].Contains(p))
            {
                if(i>=10)
                {
                    gpu.ShowMergedRays(i==11);
                    live.RefreshControls();
                    return;
                }
                if(i<8)level=i;
                else if(gpu.Lattice is { } grid)
                {
                    var layer=grid.Layers[level];
                    int n=layer.Z;
                    pos.Z=((layer.Slice(pos.Z)+(i==8?-1:1)+n)%n)/(float)(n-1);
                }
                gpu.SelectCube(level,pos);enlarged=-1;live.RefreshControls();return;
            }
        if(gpu.CubeView==null)return;
        if(mapRect.Contains(p))
        {
            pos.X=(p.X-mapRect.Left+.5f)/mapRect.Width;
            pos.Y=(p.Y-mapRect.Top+.5f)/mapRect.Height;
            gpu.SelectCube(level,pos);enlarged=-1;live.RefreshControls();return;
        }
        for(int i=0;i<6;i++)
            if(faces[i].Contains(p) && gpu.CubeView.Faces[i]!=null)
            {
                enlarged=enlarged<0?i:-1;
                return;
            }
    }
    void UploadCube(GraphicsDevice device,CubePicture image)
    {
        if(cubeImage==image && cubeGain==imageGain)return;
        int size=image.Size;
        int width=Math.Max(3*size,image.Width),height=2*size+image.Height;
        if(cubeTexture==null || cubeTexture.GraphicsDevice!=device || cubeTexture.Width!=width || cubeTexture.Height!=height)
        {
            cubeTexture?.Dispose();cubeTexture=new(device,width,height);
        }
        var colors=new Color[width*height];
        for(int i=0;i<6;i++)
            if(image.Faces[i] is { } rays)
                for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                    colors[x+i%3*size+width*(y+i/3*size)]=Display(rays[x+size*y],imageGain);
        for(int i=0;i<image.Slice.Length;i++)
            colors[i%image.Width+width*(2*size+i/image.Width)]=Display(image.Slice[i],imageGain);
        cubeTexture.SetData(colors);
        cubeImage=image;cubeGain=imageGain;
    }
    void DrawCube(SpriteBatch batch,ShadowDevice gpu,Point mouse)
    {
        var b=imageBounds;
        int left=b.Left+14,width=b.Width-28;
        Array.Clear(faces,0,faces.Length);
        void Fill(Rectangle r,Color c)=>batch.Draw(Game1.staminaRect,r,c);
        void Label(string text,int x,int y,int span,Color c,bool center=false)
        {
            var font=Game1.smallFont;
            float scale=Math.Min(.84f,span/Math.Max(1,font.MeasureString(text).X));
            if(center)x+=(int)((span-font.MeasureString(text).X*scale)/2);
            batch.DrawString(font,text,new(x,y),c,0,Vector2.Zero,scale,SpriteEffects.None,0);
        }
        void Button(int i,Rectangle r,string name,bool selected=false)
        {
            gridButtons[i]=r;
            Fill(r,selected?Active:r.Contains(mouse)?Hover:Slate);
            Label(name,r.Left+2,r.Top+3,r.Width-4,selected?Mint:Paper,true);
        }
        int top=b.Top+43;
        int toggle=Math.Min(100,Math.Max(1,(width-210)/2));
        int row=b.Top+9;
        if(toggle<60){toggle=width/2;row=top;top+=30;}
        Button(10,new(left+(width-2*toggle)/2,row,toggle-1,26),"First hit",!gpu.MergedRays);
        Button(11,new(left+width/2,row,toggle-1,26),"Merged",gpu.MergedRays);
        int levels=gpu.Quality.Levels;
        Array.Clear(gridButtons,0,8);
        for(int i=0;i<levels;i++)
            Button(i,new(left+width*i/levels,top,width/levels-2,27),$"L{i}",gpu.GridLevel==i);
        top+=34;
        Button(8,new(left,top,32,26),"-");
        Button(9,new(left+width-34,top,32,26),"+");
        sliceTrack=default;
        if(gpu.Lattice is not { } lattice)
        {
            Label(gpu.PendingLights?"Reading the grid...":"No active light grid",left+38,top+3,width-76,Quiet,true);
            return;
        }
        var selected=lattice.Layers[gpu.GridLevel];
        int slice=selected.Slice(gpu.GridPick.Z);
        string title=$"Z slice {slice+1} / {selected.Z}     {selected.X} x {selected.Y} probes     {selected.Size} x {selected.Size} per face";
        Label(title,left+38,top+3,width-76,Mint,true);
        sliceTrack=new(left+6,top+27,width-12,18);
        int trackY=sliceTrack.Center.Y;
        int Tick(int z)=>sliceTrack.X+z*(sliceTrack.Width-1)/(selected.Z-1);
        Fill(new(sliceTrack.X,trackY-1,sliceTrack.Width,2),Slate);
        Fill(new(sliceTrack.X,trackY-1,Tick(slice)-sliceTrack.X+1,2),Mint);
        for(int z=0;z<selected.Z;z++)Fill(new(Tick(z),trackY-3,1,7),z<=slice?Mint:Quiet);
        if(sliceTrack.Contains(mouse))
        {
            int hover=selected.Slice((mouse.X-sliceTrack.X)/(float)(sliceTrack.Width-1));
            Fill(new(Tick(hover)-1,trackY-5,3,11),Paper);
        }
        Fill(new(Tick(slice)-3,trackY-6,7,13),Gold);
        top+=52;
        if(gpu.CubeView is not { } c)
        {
            Label($"Reading slice {slice+1}    •    Grid {gpu.GridProgress} / {gpu.GridSteps}",left,top+14,width,Quiet,true);
            return;
        }
        UploadCube(batch.GraphicsDevice,c);
        int height=Math.Max(32,(b.Height-204)/3);
        float fit=Math.Min(width*.49f/c.Width,(float)height/c.Height);
        int w=Math.Max(1,(int)(c.Width*fit)),h=Math.Max(1,(int)(c.Height*fit));
        mapRect=new(left+(width/2-w)/2,top+(height-h)/2,w,h);
        Fill(new(mapRect.Left-1,mapRect.Top-1,w+2,h+2),Slate);
        batch.Draw(cubeTexture!,mapRect,new Rectangle(0,c.Size*2,c.Width,c.Height),Color.White);
        int px=mapRect.Left+(2*c.X+1)*w/(2*c.Width),py=mapRect.Top+(2*c.Y+1)*h/(2*c.Height);
        for(int i=-1;i<=1;i+=2)
        {
            Fill(new(px-5,py+i*5,11,1),Gold);Fill(new(px+i*5,py-5,1,11),Gold);
        }
        int side=left+width/2+12,span=width/2-16;
        var v=c.Position;var avg=c.Slice[c.X+c.Width*c.Y];
        int a=top+Math.Max(0,(height-110)/2);
        Label(gpu.CeilingOnly?"Ceiling only":"Integrated light",side,a,span,Paper);
        Label("Click a cell to move the probe",side,a+23,span,Quiet);
        Label($"Cell  {c.X+1}, {c.Y+1}, {c.Z+1}",side,a+51,span,Gold);
        Label($"World  {v.X:0.#}, {v.Y:0.#}, {v.Z:0.#}",side,a+74,span,Paper);
        Label($"RGB  {avg.X:0.000}  {avg.Y:0.000}  {avg.Z:0.000}",side,a+97,span,Mint);
        if(height>=145)
        {
            string end=float.IsFinite(selected.Far)?$"{selected.Far:0.##}":"boundary";
            string range=$"{selected.Near:0.##} to {end} units";
            Label(c.Merged?(c.Level<c.LastLevel?$"{range} + farther":range):$"*  {range}",side,a+121,span,Quiet);
        }
        top+=Math.Max(116,height)+9;
        string hint=enlarged<0?"Click a face to enlarge it":"Click to return to all faces";
        int count=enlarged<0?3:1,nrows=enlarged<0?2:1;
        int s=Math.Min(width/count-6,(b.Bottom-top-32)/nrows-27);
        if(s<1)return;
        for(int i=0;i<6;i++)
        {
            if(enlarged>=0 && enlarged!=i)continue;
            int x=left+(i%count)*width/count+(width/count-s)/2;
            int y=top+(enlarged<0?i/3:0)*(s+27);
            var r=faces[i]=new(x,y+22,s,s);
            bool hit=r.Contains(mouse);
            Label(Compass[i],x,y,s,hit?Gold:Paper,true);
            Fill(new(x-1,y+21,s+2,s+2),hit?Gold:Slate);
            if(c.Faces[i] is not { } pixels)
            {
                Label("Skipped",x,y+13+s/2,s,Quiet,true);
                continue;
            }
            batch.Draw(cubeTexture!,r,new Rectangle(i%3*c.Size,i/3*c.Size,c.Size,c.Size),Color.White);
            if(hit)
            {
                int u=(mouse.X-r.X)*c.Size/s,t=(mouse.Y-r.Y)*c.Size/s;
                var sample=pixels[u+c.Size*t];
                hint=$"{Compass[i]}   ({u}, {t})   {c.Label(i,u+c.Size*t)}    RGB  {sample.X:0.000}   {sample.Y:0.000}   {sample.Z:0.000}";
            }
        }
        Label(hint,left,b.Bottom-27,width,Quiet,true);
    }
}
