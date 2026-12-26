using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using V2=System.Numerics.Vector2;
using V3=System.Numerics.Vector3;

namespace StardewPBR;

internal sealed partial class OrbitMenu
{
    static OrbitLens ElevationLens(int width,int height,Scene map)
    {
        float zoom=Math.Min((width-8f)/map.W,(height-24f)/map.H);
        return new(width,height,new V3(map.W*.5f,map.H*.5f,0),new V2(width*.5f,height*.5f-5),zoom);
    }

    void ToggleElevation()
    {
        drag=null;
        pan=null;
        discard=render!=null;
        if(beforeElevation is Pose original)
        {
            target=original;
            beforeElevation=null;
            return;
        }
        beforeElevation=target;
        target=new(new Orbit(0,90),ElevationLens(target.Lens.Width,target.Lens.Height,scene),false,false,true);
    }

    void DrawElevationLegend(SpriteBatch batch)
    {
        int height=Game1.uiViewport.Height,width=Game1.uiViewport.Width;
        batch.Draw(Game1.staminaRect,new Rectangle(0,height-87,width,87),new Color(18,26,35,245));
        batch.DrawString(Game1.smallFont,"Terrain elevation   /   H Orbit   MMB Pan   Wheel Zoom   Home Fit",
            new Vector2(16,height-81),Color.White);

        const int labelWidth=57;
        int left=16;
        for(int band=-1;band<=ElevationScale.LastBand && left+labelWidth<=width;band++)
        {
            int z=band*ElevationScale.Step;
            batch.Draw(Game1.staminaRect,new Rectangle(left,height-52,17,17),
                new Color{PackedValue=ElevationScale.Color(z)});
            batch.DrawString(Game1.smallFont,band<0?"<0":band==ElevationScale.LastBand?$"≥{z}":$"{z}",
                new Vector2(left+21,height-56),Color.White);
            left+=labelWidth;
        }
        var mouse=Pixel(Game1.getMouseX(),Game1.getMouseY());
        if(visible!.SurfaceAt((int)MathF.Floor(mouse.X),(int)MathF.Floor(mouse.Y)) is V3 contact)
        {
            float z=scene.Frame.Reconstruction.Physical(contact).Z;
            batch.DrawString(Game1.smallFont,FormattableString.Invariant(
                $"X {contact.X+visibleArea.X:0.0}   Y {contact.Y+visibleArea.Y:0.0}   Z {z:0.0}   ·   16 units per band"),
                new Vector2(16,height-31),Color.White);
        }
        else batch.DrawString(Game1.smallFont,"Height in world units   ·   16 units per band",
            new Vector2(16,height-31),Color.White);
    }
}
