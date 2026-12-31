using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class FishingBycatch
{
    internal static ForageForm Frame(int slot)=>slot switch
    {
        153=>ForageForm.GreenAlgae,157=>ForageForm.WhiteAlgae,
        167=>ForageForm.ColaCan,168=>ForageForm.FishingTrash,170=>ForageForm.BrokenGlasses,
        171=>ForageForm.BrokenDisc,172=>ForageForm.SoggyNewspaper,
        _=>ForageForm.None
    };

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        switch(art)
        {
            case ForageForm.GreenAlgae:Algae(false);break;
            case ForageForm.WhiteAlgae:Algae(true);break;
            case ForageForm.ColaCan:Can();break;
            case ForageForm.FishingTrash:Trash();break;
            case ForageForm.BrokenGlasses:Glasses();break;
            case ForageForm.BrokenDisc:Disc();break;
            case ForageForm.SoggyNewspaper:Newspaper();break;
            default:Jelly();break;
        }
        PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        void Algae(bool pale)
        {
            var root=At(8.40f,14.45f,.68f);
            PlantGeometry.Lobe(faces,root,new(2.74f,1.4f,.68f));
            var leftFork=At(6.21f,10.53f,2.03f);
            var rightFork=At(10.21f,7.06f,3.34f);
            PlantGeometry.Blade(faces,root,leftFork,pale?1.34f:.84f,.40f);
            PlantGeometry.Blade(faces,root,rightFork,1.17f,.64f);
            PlantGeometry.Blade(faces,leftFork,At(2.87f,5.71f,pale?2.58f:3.88f),pale?2.03f:1.48f,.63f);
            PlantGeometry.Blade(faces,leftFork,At(6.97f,4.0f,3.40f),.96f,.63f);
            PlantGeometry.Blade(faces,rightFork,At(12.55f,1.91f,5.16f),1.30f,.80f);
            PlantGeometry.Blade(faces,rightFork,At(13.13f,9.47f,2.80f),.66f,.38f);
            if(pale)PlantGeometry.Blade(faces,leftFork,At(2.34f,11.30f,1.66f),1.41f,.57f);
        }

        void Can()
        {
            var foot=At(8.0f,13.64f,0);
            PickupVessel.Turn(faces,foot,3.69f,3.05f,24,false,
                new(0,.71f),new(.38f,.9f),new(.79f,.94f),new(1.12f,1),new(8.0f,1),
                new(8.55f,.8f),new(8.96f,.75f),new(9.28f,.79f),new(9.44f,.78f),
                new(9.44f,.68f),new(9.20f,.66f),new(8.94f,.62f));
            var lid=foot+new Vector3(.23f,.12f,9.41f);
            PlanarRim(lid,1.09f,.71f,.24f,.49f,0,12);
        }

        void Trash()
        {
            var sheet=At(6.25f,12.19f,0);
            Fold(new[]{sheet+new Vector3(-3.25f,-1.44f,.5f),sheet+new Vector3(-2.9f,1.54f,.19f),
                sheet+new Vector3(.31f,1.88f,.54f),sheet+new Vector3(1.55f,.32f,2.06f),
                sheet+new Vector3(1.17f,-1.86f,1.22f)},sheet+new Vector3(-.93f,-.05f,1.88f),.24f);
            var clump=At(9.35f,10.91f,0);
            PickupVessel.Turn(faces,clump,3.12f,2.36f,12,true,new(0,.65f),new(.66f,.90f),new(1.74f,1),
                new(3.75f,.8f,.39f),new(4.62f,.44f,.55f));
            Fold(new[]{At(4.93f,7.05f,4.81f),At(7.66f,6.92f,3.40f),At(8.77f,9.43f,3.83f),
                At(5.83f,10.64f,1.91f)},At(6.17f,8.83f,4.19f),.22f);
        }

        void Glasses()
        {
            // Split temple arms and two rims sit almost flat. Blue
            // remnants of the lenses still transmit the light.
            var l=At(7.63f,11.67f,.46f);
            var r=At(12.46f,11.66f,.51f);
            PlanarRim(l,1.88f,1.42f,.46f,.63f,.22f,16,missingStart:1,missingEnd:4);
            PlanarRim(r,1.69f,1.37f,.45f,.64f,.22f,16,missingStart:10,missingEnd:12);
            Stick(At(9.24f,11.12f,.53f),At(10.92f,10.88f,.50f),.28f,.28f);
            Stick(At(6.1f,10.31f,.57f),At(2.51f,9.62f,.4f),.23f,.24f);
            Stick(At(2.51f,9.62f,.40f),At(.64f,10.05f,.27f),.24f,.15f);
            Stick(At(12.36f,9.91f,.52f),At(10.42f,7.33f,.25f),.22f,.13f);
            int glass=faces.Count;
            PickupVessel.ThinTriangle(faces,l+new Vector3(-1.05f,-.71f,.24f),
                l+new Vector3(1.2f,.23f,.25f),l+new Vector3(-.18f,.96f,.22f),.075f);
            PickupVessel.ThinTriangle(faces,r+new Vector3(-.92f,.54f,.21f),
                r+new Vector3(.81f,-.44f,.22f),r+new Vector3(1.05f,.78f,.21f),.075f);
            for(int i=glass;i<faces.Count;i++)faces[i]=faces[i] with {CastsShadow=false};
        }

        void Disc()
        {
            // The narrow optical disk has a center bore and a chipped
            // lower sector. It rests on an edge at a shallow angle.
            var center=At(8.29f,9.93f,.04f);
            PlanarRim(center,6.02f,4.64f,.36f,.20f,.15f,24,missingStart:7,missingEnd:9);
        }

        void Newspaper()
        {
            var corner=At(3.57f,4.95f,1.32f);
            var spine=At(8.69f,9.28f,.77f);
            Fold(new[]{corner,At(11.55f,3.91f,1.68f),At(14.53f,7.05f,.87f),spine,
                At(4.74f,9.48f,.56f),At(1.08f,6.13f,.41f)},At(7.72f,6.67f,1.57f),.18f);
            Fold(new[]{spine,At(13.71f,9.22f,.78f),At(14.21f,13.94f,.35f),
                At(9.48f,15.04f,.16f),At(7.38f,13.55f,.25f),At(4.18f,14.20f,.21f),
                At(3.07f,9f,.54f)},At(8.59f,11.82f,.95f),.25f);
        }

        void Jelly()
        {
            // The denser center casts. Bubbles and the wet outside can
            // carry a highlight without becoming opaque shadow casters.
            var foot=At(8.35f,11.88f,0);
            PickupVessel.Turn(faces,foot,3.45f,2.95f,18,false,
                new(0,.62f),new(.48f,.88f),new(1.50f,1),new(3.47f,.87f),
                new(4.58f,.60f),new(4.95f,.25f));
            int gel=faces.Count;
            float shift=art==ForageForm.CaveJelly?-.48f:art==ForageForm.SeaJelly?.52f:0;
            PlantGeometry.Lobe(faces,At(6.72f+shift,9.5f,2.08f),new(3.12f,2.51f,1.87f));
            PlantGeometry.Lobe(faces,At(10.15f,10.68f,2.32f),new(3.47f,2.64f,2.1f));
            PlantGeometry.Lobe(faces,At(9.21f-shift,6.25f,3.82f),new(3.19f,2.69f,2.52f));
            PlantGeometry.Lobe(faces,At(7.14f,3.17f,4.76f),new(2.21f,1.77f,1.99f));
            PlantGeometry.Lobe(faces,At(12.65f,4.20f,4.87f),new(.87f,.73f,.85f));
            for(int i=gel;i<faces.Count;i++)faces[i]=faces[i] with {CastsShadow=false};
        }

        void Stick(Vector3 a,Vector3 b,float start,float tip)=>
            PickupVessel.Bottle(faces,a,b,start,start*.86f,new Ring(0,1),new Ring(Vector3.Distance(a,b),tip/start));

        void Fold(Vector3[] edge,Vector3 spine,float thickness)
        {
            for(int i=0;i<edge.Length;i++)
                PickupVessel.ThinTriangle(faces,spine,edge[i],edge[(i+1)%edge.Length],thickness);
        }

        void PlanarRim(Vector3 center,float rx,float ry,float depth,float inner,float slope,int sides,
            int missingStart=-1,int missingEnd=-1)
        {
            Vector3 Point(int i,float r,float z)
            {
                float a=Tau*i/sides;
                var offset=new Vector3(rx*r*Cos(a),ry*r*Sin(a),0);
                return center+offset+Vector3.UnitZ*(z+slope*(offset.Y+ry));
            }
            for(int i=0;i<sides;i++)
            {
                if(i>=missingStart && i<missingEnd)continue;
                var a=Point(i,1,depth);var b=Point(i+1,1,depth);
                var c=Point(i+1,inner,depth);var d=Point(i,inner,depth);
                var e=Point(i,1,0);var f=Point(i+1,1,0);
                var g=Point(i+1,inner,0);var h=Point(i,inner,0);
                SpriteProfiles.Quad(faces,a,b,c,d);SpriteProfiles.Quad(faces,h,g,f,e);
                SpriteProfiles.Quad(faces,e,f,b,a);SpriteProfiles.Quad(faces,d,c,g,h);
                if(i==missingStart-1)SpriteProfiles.Quad(faces,b,f,g,c);
                if(i==missingEnd)SpriteProfiles.Quad(faces,d,h,e,a);
            }
        }
    }
}
