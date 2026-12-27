using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class FishPickups
{
    internal static ForageForm Frame(int slot)=>slot switch
    {
        128=>ForageForm.PufferFish,
        129 or 131 or 147 or 161 or 164 or 698 or 702 or 705 or 706 or 707=>ForageForm.NarrowFish,
        130 or 138 or 139 or 141 or 144 or 150 or 156 or 159 or 163 or 165 or 699 or 701 or
            704 or 734 or 795 or 796 or 898 or 900=>ForageForm.StreamFish,
        132 or 136 or 137 or 140 or 142 or 145 or 146 or 269 or 799 or 838=>ForageForm.DeepFish,
        143 or 700=>ForageForm.BarbelFish,
        158 or 267 or 708=>ForageForm.FlatFish,
        160 or 682 or 899 or 901=>ForageForm.AnglerFish,
        775 or 837 or 902=>ForageForm.SpinedFish,
        800=>ForageForm.Blobfish,
        _=>ForageForm.None
    };

    readonly record struct Profile(float BodyWidth,float Height,float TailWidth,float TailFork,float FinRise,float Shoulder);

    static Profile Shape(ForageForm form)=>form switch
    {
        ForageForm.NarrowFish=>new(.73f,.52f,.78f,.13f,.25f,.67f),
        ForageForm.StreamFish=>new(.81f,.69f,.99f,.21f,.53f,.72f),
        ForageForm.DeepFish=>new(.96f,.88f,.85f,.16f,.68f,.65f),
        ForageForm.BarbelFish=>new(.90f,.71f,.76f,.13f,.43f,.76f),
        ForageForm.FlatFish=>new(1.07f,.31f,.63f,.07f,.19f,.68f),
        ForageForm.AnglerFish=>new(.96f,1.03f,.73f,.06f,.34f,.79f),
        _=>new(.85f,.74f,1.05f,.20f,1.13f,.67f)
    };

    internal static Structure Build(ForageForm form,int width,int height,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        // Work in the original orientation and mirror the complete solid,
        // including fins and shadow columns, just once at the end.
        var outline=new Outline(width,height,mask,mirror);
        if(form==ForageForm.PufferFish)Puffer();
        else if(form==ForageForm.Blobfish)Blobfish();
        else Fish(Shape(form));
        PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,width);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);

        Vector3 At(Vector2 p,float z)=>ArtCamera.Surface(p.X,p.Y-height,z);

        void Fish(Profile profile)
        {
            // Most native fish icons have the head at upper right. The
            // flatter icons need a more horizontal backbone. Width comes
            // from the actual painted frame, without inflating the body
            // to cover the tips of the dorsal or tail fins.
            var axis=Vector2.Normalize(new Vector2(width*(form==ForageForm.FlatFish?1.22f:1),-height*.86f));
            var side=new Vector2(-axis.Y,axis.X);
            var (start,end)=outline.Span(axis);
            var (_,edge)=outline.Span(side);
            float bodyWidth=Math.Clamp(edge*profile.BodyWidth,1.2f,4.7f);
            float bodyHeight=Max(.40f,bodyWidth*profile.Height);
            Vector2 Ink(float t,float offset=0)=>outline.Center+axis*(start+(end-start)*t)+side*offset;
            Vector3 Spine(float t,float offset,float z)=>At(Ink(t,offset),z);
            float[] portions={.19f,.31f,.46f,.61f,profile.Shoulder,.87f,.965f};
            float[] radii={.17f,.34f,.68f,.91f,1,.72f,.27f};
            float[] curve={.20f,.16f,.05f,-.10f,-.20f,-.18f,-.14f};
            const int sides=14;
            Vector3 Point(int ring,int i)
            {
                float t=Tau*i/sides,scale=radii[ring];
                return Spine(portions[ring],curve[ring]+bodyWidth*scale*Cos(t),
                    bodyHeight*(1+.88f*scale*Sin(t))+.24f);
            }
            for(int j=0;j<portions.Length-1;j++)
            for(int i=0;i<sides;i++)
                SpriteProfiles.Quad(faces,Point(j,i),Point(j,i+1),Point(j+1,i+1),Point(j+1,i));
            int last=portions.Length-1;
            for(int i=0;i<sides;i++)
            {
                PickupVessel.Cap(faces,Spine(portions[0],curve[0],bodyHeight+.24f),Point(0,i+1),Point(0,i));
                PickupVessel.Cap(faces,Spine(portions[last],curve[last],bodyHeight+.24f),Point(last,i),Point(last,i+1));
            }

            // Fins are thin, with an underside. The tail divides into
            // separate lobes, and a narrow peduncle joins them to the body.
            float tail=Math.Clamp(bodyWidth*profile.TailWidth,1.14f,3.8f);
            float tailZ=bodyHeight*.64f;
            var root=Spine(.34f,.11f,tailZ);
            var fork=Spine(profile.TailFork,.16f,tailZ*.73f);
            Fin(root,Spine(.031f,-tail,tailZ+.34f),fork,.28f);
            Fin(root,fork,Spine(.036f,tail,tailZ*.55f),.24f);
            var dorsal=Spine(.56f,-bodyWidth*.68f,bodyHeight*1.52f);
            Fin(dorsal,Spine(.45f,-bodyWidth*(.94f+profile.FinRise*.26f),
                bodyHeight*(1.37f+profile.FinRise)),Spine(.78f,-bodyWidth*.56f,bodyHeight*1.49f),.22f);
            Fin(Spine(.59f,bodyWidth*.52f,bodyHeight),Spine(.38f,bodyWidth*1.12f,bodyHeight*.42f),
                Spine(.75f,bodyWidth*.45f,bodyHeight*.96f),.24f);
            if(form==ForageForm.SpinedFish)
            {
                for(int i=0;i<5;i++)
                {
                    float t=.38f+i*.072f;
                    Fin(Spine(t,-bodyWidth*.65f,bodyHeight*1.53f),
                        Spine(t-.035f,-bodyWidth*1.18f,bodyHeight*(2.38f-i*.07f)),
                        Spine(t+.062f,-bodyWidth*.66f,bodyHeight*1.51f),.14f);
                }
            }
            if(form==ForageForm.BarbelFish)
            {
                foreach(float sign in new[]{-1f,1f})
                {
                    var basePoint=Spine(.88f,sign*bodyWidth*.46f,bodyHeight*.71f);
                    var bend=Spine(.95f,sign*bodyWidth*.82f,bodyHeight*.50f);
                    var endPoint=Spine(.87f,sign*bodyWidth*1.26f,bodyHeight*.29f);
                    Tendril(basePoint,bend,.27f,.20f);
                    Tendril(bend,endPoint,.20f,.06f);
                }
            }
            else if(form==ForageForm.AnglerFish)
            {
                var basePoint=Spine(.82f,-bodyWidth*.22f,bodyHeight*1.78f);
                var bend=Spine(.87f,-bodyWidth*.25f,bodyHeight*2.45f);
                var light=Spine(1.01f,-bodyWidth*.38f,bodyHeight*2.26f);
                Tendril(basePoint,bend,.27f,.22f);
                Tendril(bend,light,.22f,.13f);
                PlantGeometry.Lobe(faces,light,new(.47f,.43f,.42f));
            }
        }

        void Puffer()
        {
            var eye=outline.Center+new Vector2(.10f,.55f);
            float size=Min(width,height);
            var center=At(eye,size*.28f);
            PlantGeometry.Lobe(faces,center,new(size*.32f,size*.30f,size*.28f));
            for(int i=0;i<12;i++)
            {
                float a=Tau*(i+.16f)/12,u=Cos(a),v=Sin(a);
                var start=center+new Vector3(u*size*.28f,v*size*.24f,(i%3-1)*size*.075f);
                var endPoint=center+new Vector3(u*size*.38f,v*size*.33f,(i%3-1)*size*.096f);
                Tendril(start,endPoint,.52f,.08f);
            }
            Fin(center+new Vector3(-size*.21f,.6f,.38f),
                center+new Vector3(-size*.44f,1.42f,-.24f),
                center+new Vector3(-size*.17f,size*.28f,-.74f),.23f);
        }

        void Blobfish()
        {
            var center=outline.Center+new Vector2(.00f,.87f);
            var basePoint=At(center,0);
            float breadth=width*.34f;
            PickupVessel.Turn(faces,basePoint,breadth,height*.25f,20,false,
                new(0,.76f),new(.60f,.94f),new(1.83f,1),new(3.12f,.87f),new(4.22f,.61f),new(4.62f,.25f));
            PlantGeometry.Lobe(faces,basePoint+new Vector3(.31f,-.52f,3.04f),new(breadth*.68f,2.42f,2.32f));
            PlantGeometry.Lobe(faces,basePoint+new Vector3(.04f,1.61f,1.59f),new(1.85f,1.50f,1.17f));
            foreach(float sign in new[]{-1f,1f})
                Fin(basePoint+new Vector3(sign*breadth*.75f,.30f,1.72f),
                    basePoint+new Vector3(sign*breadth*1.42f,1.27f,.21f),
                    basePoint+new Vector3(sign*breadth*.51f,2.2f,.54f),.26f);
        }

        void Tendril(Vector3 a,Vector3 b,float start,float tip)
        {
            float distance=Vector3.Distance(a,b);
            PickupVessel.Bottle(faces,a,b,start,start*.9f,new Ring(0,1),new Ring(distance,tip/start));
        }

        void Fin(Vector3 a,Vector3 b,Vector3 c,float thickness)
        {
            var n=Vector3.Cross(b-a,c-a);
            if(n.LengthSquared()<.00001f)return;
            var rise=Vector3.Normalize(n)*thickness*.5f;
            PickupVessel.Cap(faces,a+rise,b+rise,c+rise);
            PickupVessel.Cap(faces,c-rise,b-rise,a-rise);
            SpriteProfiles.Quad(faces,a-rise,b-rise,b+rise,a+rise);
            SpriteProfiles.Quad(faces,b-rise,c-rise,c+rise,b+rise);
            SpriteProfiles.Quad(faces,c-rise,a-rise,a+rise,c+rise);
        }
    }

    sealed class Outline
    {
        readonly List<Vector2> paint=new();
        internal Vector2 Center { get; }

        internal Outline(int w,int h,byte[] mask,bool mirror)
        {
            var sum=Vector2.Zero;
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                if(mask[y*w+x]==0)continue;
                var p=new Vector2(mirror?w-x-.5f:x+.5f,y+.5f);
                paint.Add(p);
                sum+=p;
            }
            Center=paint.Count>0?sum/paint.Count:new(w*.5f,h*.5f);
        }

        internal (float Low,float High) Span(Vector2 axis)
        {
            float low=-.75f,high=.75f;
            foreach(var at in paint)
            {
                float along=Vector2.Dot(at-Center,axis);
                low=Min(low,along);
                high=Max(high,along);
            }
            return (low,high);
        }
    }
}
