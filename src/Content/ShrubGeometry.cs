using System.Numerics;

namespace StardewPBR;

internal enum ShrubForm { None, Compact, Berry, Broad, Ornamental, Pointed, Walnut, Tea, GroundTuft, Pasture }

internal readonly record struct ShrubProfile(ShrubForm Form,TeaForm Tea=TeaForm.None,TuftForm Tuft=TuftForm.None,
    GrassForm Grass=GrassForm.None)
{
    internal bool Authored=>Form!=ShrubForm.None;
    internal bool NativeGround=>Tuft!=TuftForm.None || Grass!=GrassForm.None;
    internal bool Solid(uint ink)=>Grass==GrassForm.None?GroundTuft.Solid(ink):GrassArt.Solid(ink,Grass);
}

internal static class ShrubGeometry
{
    internal static ShrubProfile Frame(int x,int y,int width,int height)
    {
        var tea=TeaBush.Frame(x,y,width,height);
        if(tea!=TeaForm.None)return new(ShrubForm.Tea,tea);
        return (x,y,width,height) switch
        {
            (>=0 and <128,224,16,32) when x%16==0=>new(ShrubForm.Compact),
            (0 or 32,0 or 48,32,48) or (64,48,32,48)=>new(ShrubForm.Berry),
            (64 or 96,0,32,48)=>new(ShrubForm.Pointed),
            (0 or 32 or 64 or 96,96,32,32)=>new(ShrubForm.Ornamental),
            (0 or 48,128 or 176,48,48)=>new(ShrubForm.Broad),
            (0 or 32,320,32,32)=>new(ShrubForm.Walnut),
            _=>default
        };
    }

    internal static Structure Build(ShrubProfile profile,int width,int height,byte[] mask,bool mirror)
    {
        if(profile.Form==ShrubForm.Tea)return TeaBush.Build(profile.Tea,width,height,mask,mirror);
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface((mirror?1-x:x)*width,(row-1)*height,z*height);
        void Stem(Vector3 a,Vector3 b,float first,float last)=>PlantGeometry.Stem(faces,a,b,first*width,last*width);
        void Lobe(Vector3 center,float x,float y,float z)=>PlantGeometry.Lobe(faces,center,new(x*width,y*width,z*height));

        var root=At(.50f,.98f,0);
        if(profile.Form is ShrubForm.Walnut or ShrubForm.Pointed)
        {
            // The blade tips grow from a common socket, but each leaf
            // curves away into world depth in the original plant's fan.
            bool walnut=profile.Form==ShrubForm.Walnut;
            var heart=At(.50f,walnut?.55f:.61f,walnut?.40f:.29f);
            Stem(root,heart,walnut?.13f:.09f,.08f);
            foreach(var (x,row,z) in new (float,float,float)[]{
                (.13f,.42f,.42f),(.30f,.21f,.44f),(.59f,.17f,.70f),
                (.88f,.32f,.55f),(.81f,.61f,.46f),(.27f,.72f,.45f)})
            {
                var tip=At(x,row,z);
                var elbow=Vector3.Lerp(heart,tip,.58f)+Vector3.UnitZ*(height*.06f);
                Stem(heart,elbow,.072f,.085f);
                Stem(elbow,tip,.085f,.016f);
            }
            if(walnut)Lobe(heart,.15f,.11f,.16f);
        }
        else
        {
            // Compact stems are taller and leaner. Wider natural bushes
            // branch near the ground, under a rounded multi-lobed crown.
            bool compact=profile.Form==ShrubForm.Compact;
            bool ornamental=profile.Form==ShrubForm.Ornamental;
            var fork=At(.49f,.75f,.18f);
            Stem(root,fork,compact?.10f:.08f,compact?.08f:.06f);
            var left=At(.29f,.53f,.37f);
            var right=At(.70f,.49f,.36f);
            Stem(fork,left,.066f,.045f);
            Stem(fork,right,.067f,.042f);
            Lobe(left,.26f,compact?.145f:.21f,.20f);
            Lobe(right,.27f,compact?.145f:.21f,.22f);
            Lobe(At(.51f,.38f,.48f),.32f,ornamental?.18f:.24f,.23f);
            Lobe(At(.50f,.58f,.25f),.27f,.19f,.20f);
            if(!compact)
            {
                Lobe(At(.32f,.38f,.29f),.24f,.18f,.22f);
                Lobe(At(.67f,.34f,.34f),.25f,.18f,.21f);
            }
        }
        return PlantGeometry.Stencil(faces,width,height,mask,physicalStencil:true);
    }
}
