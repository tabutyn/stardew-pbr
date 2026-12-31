using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

internal sealed partial class DeveloperPanel
{
    Texture2D? previewTexture;
    LightPicture? uploaded;
    Rectangle imageBounds,mapRect,sourceRect;
    int imageGain=1;
    bool closeUp=true;
    void ShowImage(LightImage source)
    {
        if(source!=LightImage.Off && !live.SelectView(Inspection.RGB))return;
        if(uploaded is { } previous && (previous.Mode.Surface() || previous.Mode==LightImage.Ceiling)
            && (source.Surface() || source==LightImage.Ceiling))
            GpuComposite.Device?.Watch(source,previous.X,previous.Y);
        else GpuComposite.Device?.Watch(source);
        ClearCube();uploaded=null;
        imageBounds=mapRect=default;
        imageGain=source switch {
            LightImage.Wall=>16, LightImage.Grid=>4, LightImage.Sending=>4, _=>1};
        if(source==LightImage.Off)
        {
            previewTexture?.Dispose();
            previewTexture=null;
        }
        else live.RefreshControls();
    }
    Point SampleAt(Point p)=>new(sourceRect.X+(p.X-mapRect.X)*sourceRect.Width/mapRect.Width,
        sourceRect.Y+(p.Y-mapRect.Y)*sourceRect.Height/mapRect.Height);
    void PickProbe(Point p)
    {
        if(GpuComposite.Device is { Watching:LightImage.Grid } gpu){PickCube(p,gpu);return;}
        if(!mapRect.Contains(p) || uploaded==null || !uploaded.Mode.Surface())return;
        var at=SampleAt(p);
        GpuComposite.Device?.Watch(uploaded.Mode,at.X,at.Y);
        live.RefreshControls();
    }
    static Color Display(System.Numerics.Vector4 v,float gain,bool raw=false)
    {
        // Map color and visibility are already in display range. Compress
        // the HDR pass for inspection without changing its numeric readout.
        byte Channel(float c)
        {
            float f=MathF.Max(0,c*gain);
            return (byte)MathF.Round(255*(raw?Math.Min(f,1):MathF.Sqrt(f/(1+f))));
        }
        return new Color(Channel(v.X),Channel(v.Y),Channel(v.Z));
    }
    void DrawImage(SpriteBatch batch,Rectangle panel,Point mouse)
    {
        imageBounds=mapRect=default;
        var gpu=GpuComposite.Device;
        if(gpu==null || gpu.Watching==LightImage.Off)return;
        int w=Math.Min(640,panel.Left-24),h=Math.Min(780,Game1.uiViewport.Height-24);
        if(w<128 || h<156)return;
        int x=panel.Left-w-12,y=12;
        imageBounds=new(x,y,w,h);
        void Box(Rectangle rect,Color color)=>batch.Draw(Game1.staminaRect,rect,color);
        void Text(string label,int l,int t,Color color,int width,float scale=.82f)
        {
            var font=Game1.smallFont;
            scale=Math.Min(scale,width/Math.Max(1,font.MeasureString(label).X));
            batch.DrawString(font,label,new(x+l,y+t),color,0,Vector2.Zero,scale,SpriteEffects.None,0);
        }
        Box(imageBounds,Ink);
        Box(new(x,y,w,4),Mint);
        Text(gpu.Watching.Name(),14,12,Paper,w-96,1);
        Text(imageGain+"x",w-67,13,Mint,54);
        if(gpu.Watching==LightImage.Grid){DrawCube(batch,gpu,mouse);return;}
        if(gpu.Picture is not { } frame || frame.Mode!=gpu.Watching)
        {
            Text(gpu.PendingLights?"Reading probes...":gpu.Watching>=LightImage.Texture?
                "Farm ground needs an open farmhouse window.":"No samples in this location.",14,58,Quiet,w-28);
            return;
        }
        if(!ReferenceEquals(frame,uploaded))
        {
            if(previewTexture==null || previewTexture.IsDisposed || previewTexture.Width!=frame.Width ||
               previewTexture.Height!=frame.Height || previewTexture.GraphicsDevice!=batch.GraphicsDevice)
            {
                previewTexture?.Dispose();
                previewTexture=new(batch.GraphicsDevice,frame.Width,frame.Height);
            }
            var rgb=new Color[frame.Pixels.Length];
            for(int i=0;i<rgb.Length;i++)rgb[i]=Display(frame.Pixels[i],imageGain,frame.Mode is LightImage.Texture or LightImage.Shadow);
            previewTexture.SetData(rgb);
            uploaded=frame;
        }
        bool surface=frame.Mode.Surface(),ground=frame.Mode>=LightImage.Texture;
        bool strip=surface && h>320;
        sourceRect=new(0,0,frame.Width,frame.Height);
        if(ground && closeUp)
        {
            int sx=Math.Min(108,frame.Width),sy=Math.Min(84,frame.Height);
            sourceRect=new(Math.Clamp(frame.X-sx/2,0,frame.Width-sx),Math.Clamp(frame.Y-sy/2,0,frame.Height-sy),sx,sy);
        }
        string help=frame.Mode switch {
            LightImage.Shadow=>"White sees the sun. Black is behind the house.",
            LightImage.Texture=>"Seasonal Farm ground before lighting",
            LightImage.Yard=>"Farm ground under the sun and sky",
            LightImage.Window=>"Exterior light reaching each ceiling probe",
            LightImage.Wall=>"Front wall sections, each shown from top to bottom",
            LightImage.Ceiling=>"After ceiling diffusion, one probe per tile",
            _=>"Click a surface cell to inspect its directions"};
        Text(help,14,43,Quiet,w-28);
        int available=h-122-(strip?143:0);
        float fit=Math.Min((w-28f)/sourceRect.Width,(float)available/sourceRect.Height);
        int mw=Math.Max(1,(int)(fit*sourceRect.Width)),mh=Math.Max(1,(int)(fit*sourceRect.Height));
        mapRect=new(x+(w-mw)/2,y+74+(available-mh)/2,mw,mh);
        Box(new(mapRect.X-1,mapRect.Y-1,mw+2,mh+2),Slate);
        batch.Draw(previewTexture!,mapRect,sourceRect,Color.White);
        if(frame.Mode==LightImage.Wall)
            for(int row=gpu.WallBand;row<frame.Height;row+=gpu.WallBand)
                Box(new(mapRect.X,mapRect.Y+mh*row/frame.Height,mw,1),Slate);
        if(surface)
        {
            int cx=mapRect.X+(2*frame.X+1)*mw/(2*frame.Width),cy=mapRect.Y+(2*frame.Y+1)*mh/(2*frame.Height);
            for(int i=-1;i<=1;i+=2)
            {
                Box(new(cx-5,cy+5*i,11,1),Gold);
                Box(new(cx+5*i,cy-5,1,11),Gold);
            }
        }
        var at=mapRect.Contains(mouse)?SampleAt(mouse):surface?new Point(frame.X,frame.Y):sourceRect.Center;
        var pixel=frame.Pixels[at.Y*frame.Width+at.X];
        int offset=80+available;
        string value=$"({at.X+frame.OriginX}, {at.Y+frame.OriginY})   RGB  {pixel.X:0.000}   {pixel.Y:0.000}   {pixel.Z:0.000}";
        if(ground)value+=pixel.W<.5f?"    Shade":"    Open";
        Text(value,14,offset,Paper,w-28);
        if(!strip || frame.Directions==null)return;
        // Individual ray bins are dimmer than the integrated return.
        float rayGain=imageGain*16;
        Text($"Probe ({frame.X}, {frame.Y})    East  /  South  /  West  /  North    {rayGain}x",14,offset+34,Mint,w-28);
        int first=x+74,span=w-88;
        for(int layer=0;layer<frame.Directions.Length;layer++)
        {
            if(frame.Directions[layer] is not { } samples)continue;
            int top=offset+64+layer*24;
            Text($"C{layer}   {samples.Length}",14,top-2,Quiet,55,.74f);
            for(int i=0;i<samples.Length;i++)
            {
                int left=first+i*span/samples.Length,right=first+(i+1)*span/samples.Length;
                Box(new(left,y+top,Math.Max(1,right-left-1),17),Display(samples[i],rayGain));
                Box(new(left,y+top+17,Math.Max(1,right-left-1),2),Mint*Math.Clamp(samples[i].W,0,1));
            }
        }
    }
}
