using System.Numerics;
using static System.MathF;

namespace StardewPBR;

// The normal map is indexed by the same (x, y-z) coordinates as the sprite.
// It never moves the wall, a light's shadow origin, or a cursor contact.
internal static class ArchitecturalRelief
{
    internal enum Finish : byte { None, Floor, Wall, Building, Blades }

    internal static Finish Classify(Sprite s,bool indoors)
    {
        if(indoors && s.Kind is Kind.Ground or Kind.Wood or Kind.Paving)return Finish.Floor;
        if(s.Kind==Kind.Grass || s.Design is Design.MapMazeAlong or Design.MapMazeAcross)return Finish.Blades;
        if(s.Design is Design.MapMazeWitchHut or Design.MapWizardTower)return Finish.Building;
        if(s.Craftable || Builder.MeasuredCraftable(s.Design))return Finish.Building;
        if(IndoorWall.Model(s.Design))return Finish.Wall;
        if(s.Design is Design.GoldClock or Design.Silo or Design.SewingStation or Design.PreservesJar or Design.StardewTrophy or Design.FortuneCat ||
            GlassRoomArt.Frame(s.Design) || s.Kind is Kind.Glasshouse or Kind.Furniture)return Finish.Building;
        if(s.Kind is Kind.House or Kind.Barn or Kind.Shed or Kind.Stable or Kind.Windmill)
            return Finish.Building;
        return Finish.None;
    }

    // Include the strongest colour channel. Red siding loses most of its
    // contrast when treated as luminance alone.
    static float Tone(byte[] rgb,int i,float luma)
    {
        int k=3*i;
        return .45f*luma+(.55f/255)*Math.Max(rgb[k],Math.Max(rgb[k+1],rgb[k+2]));
    }

    internal static Vector3 Normal(Frame frame,float[] luma,int x,int y,Vector3 face,Finish finish)
    {
        int w=frame.Width,i=y*w+x,id=frame.Owner[i];
        if(finish==Finish.Blades)
        {
            float Value(int j)=>(.26f*frame.Rgb[3*j]+.56f*frame.Rgb[3*j+1]+.18f*frame.Rgb[3*j+2])/255;
            float value=Value(i);
            float Blade(int j)=>frame.Owner[j]==id?Value(j):value;
            return Apply(face,(x>0?Blade(i-1):value)-(x+1<w?Blade(i+1):value),
                (y>0?Blade(i-w):value)-(y+1<frame.Height?Blade(i+w):value),frame.Reconstruction,finish);
        }
        float center=Tone(frame.Rgb,i,luma[i]);
        float Read(int u,int v)
        {
            if((uint)u>=w || (uint)v>=frame.Height || frame.Owner[v*w+u]!=id)return center;
            return Tone(frame.Rgb,v*w+u,luma[v*w+u]);
        }
        // A narrow painted joint has two opposite shoulders. Sample both
        // scales, averaging along the grain so a stray bright pixel doesn't
        // become a sharp spike. Stop at other objects, even one-pixel posts.
        float l=Read(x-1,y),r=Read(x+1,y),t=Read(x,y-1),b=Read(x,y+1);
        float tl=Read(x-1,y-1),tr=Read(x+1,y-1),bl=Read(x-1,y+1),br=Read(x+1,y+1);
        float dx=.43f*(l-r)+.16f*(tl-tr+bl-br)+.25f*(
            (x>0 && frame.Owner[i-1]==id?Read(x-2,y):center)-
            (x+1<w && frame.Owner[i+1]==id?Read(x+2,y):center));
        float dy=.43f*(t-b)+.16f*(tl-bl+tr-br)+.25f*(
            (y>0 && frame.Owner[i-w]==id?Read(x,y-2):center)-
            (y+1<frame.Height && frame.Owner[i+w]==id?Read(x,y+2):center));
        // A centered derivative cancels on single-pixel dial strokes.
        // Take the leading edge on the ink and the opposite edge on the
        // enamel. Keep the actual dial planar for picking and shadows.
        var sprite=frame.Sprites[id];
        // One-sided sampling retains the fine grooves in alternating boards.
        if(sprite.Design==Design.Mill && y-sprite.Y is >=32 and <70 && face.Y>.95f)
        {
            dx=.5f*dx+1.2f*(l-center);
            dy=.5f*dy+1.2f*(t-center);
        }
        if(sprite.Design==Design.Hutch && x-sprite.X is >=46 and <66 &&
            y-sprite.Y is >=54 and <71 && face.Y>.99f)return face;
        if(sprite.Design==Design.GoldClock && face.Y>.99f &&
            x-sprite.X is >=11 and <=35 && y-sprite.Y is >=26 and <=50)
        {
            dx=1.6f*(l-center);
            dy=1.6f*(t-center);
        }
        return Apply(face,dx,dy,frame.Reconstruction,finish);
    }

    internal static bool HasGlazing(Design design)=>design==Design.Greenhouse || GlassRoomArt.Frame(design);
    internal static bool HasPolish(Design design)=>design is Design.GoldClock or Design.MapWizardTower || HasGlazing(design);

    // Keep the clock enamel and painted greenhouse timber diffuse.
    // The cool pane tint is shared by the interior and exterior views.
    internal static bool Polished(Design design,uint rgba,int x=-1,int row=-1)
    {
        int r=(byte)rgba,g=(byte)(rgba>>8),b=(byte)(rgba>>16);
        return design switch {
            Design.MapWizardTower=>x is >=36 and <=60 && row is >=40 and <=60 &&
                (x>=51 || row>=53) && r>=185 && r>g+22 && g>b+22,
            Design.GoldClock=>r>105 && r>b+38 && g>b && r>=g,
            _ when HasGlazing(design)=>b>95 && b>r+25 && g>r-10,
            _=>false
        };
    }

    internal static Vector3 Apply(Vector3 face,float dx,float dy,Reconstruction camera,Finish finish=Finish.Building)
    {
        if(dx==0 && dy==0)return face;

        // Pull the sprite gradient onto the physical tangent plane. The
        // vertical sprite axis points toward the viewer on a floor and
        // down on a wall. Convert back to stored normals exactly once.
        var n=camera.Normal(face);
        var g=new Vector3(dx,dy,-dy/camera.ZScale);
        g-=n*Vector3.Dot(g,n);
        float gain=finish switch { Finish.Blades=>1.35f,Finish.Floor=>2.1f,Finish.Wall=>2.35f,_=>1.95f };
        g*=gain;
        // Limit large paint transitions to a shallow bevel (at most 30°).
        g/=Sqrt(1+3*g.LengthSquared());
        return Vector3.Normalize(camera.Physical(n+g));
    }
}
