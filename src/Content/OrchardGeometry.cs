using System.Numerics;

namespace StardewPBR;

internal enum OrchardSpecies { None, Cherry, Apricot, Orange, Peach, Pomegranate, Apple, Banana, Mango }

internal readonly record struct OrchardStyle(OrchardSpecies Species,bool Dormant=false,bool Mirror=false)
{
    internal bool Authored=>Species!=OrchardSpecies.None;
}

internal static class OrchardGeometry
{
    internal const int Width=48,Height=80;

    internal static OrchardStyle Match(int atlasWidth,int atlasHeight,int x,int y,bool mirror)
    {
        if(atlasWidth!=432 || atlasHeight!=720 || x<192 || x>336 || (x-192)%48!=0 ||
            y<0 || y>=720 || y%80!=0)return default;
        var species=(y/80) switch {
            0=>OrchardSpecies.Cherry,1=>OrchardSpecies.Apricot,2=>OrchardSpecies.Orange,3=>OrchardSpecies.Peach,
            4=>OrchardSpecies.Pomegranate,5=>OrchardSpecies.Apple,7=>OrchardSpecies.Banana,8=>OrchardSpecies.Mango,
            _=>OrchardSpecies.None
        };
        return species==OrchardSpecies.None?default:new(species,x==336,mirror);
    }

    internal static WildTreeGeometry.CrownInk Ink(OrchardStyle style)
    {
        if(style.Dormant)return default;
        return style.Species switch {
            OrchardSpecies.Cherry=>new(33,69,10,44),
            OrchardSpecies.Apricot=>new(35,68,13,44),
            OrchardSpecies.Orange=>new(36,70,11,42),
            OrchardSpecies.Peach=>new(31,66,13,45),
            OrchardSpecies.Pomegranate=>new(33,67,15,44),
            OrchardSpecies.Apple=>new(33,70,14,46),
            OrchardSpecies.Banana=>new(45,70,10,42),
            OrchardSpecies.Mango=>new(33,70,12,39),
            _=>default
        };
    }

    internal static Structure Build(OrchardStyle style,int width,int height,int left,int foot,byte[] mask)
    {
        var faces=new List<Facet>();
        bool banana=style.Species==OrchardSpecies.Banana;
        Vector3 Point(float x,float y,float z)=>new(x-left,y+foot,z);
        if(banana)Banana();
        else
        {
            var (stem,trunk,pitch)=style.Species switch {
                OrchardSpecies.Cherry=>(24f,4.65f,-1.1f),
                OrchardSpecies.Apricot=>(24f,3.8f,-.65f),
                OrchardSpecies.Orange=>(25f,4.1f,.7f),
                OrchardSpecies.Peach=>(24.5f,6.0f,-1.15f),
                OrchardSpecies.Pomegranate=>(24.6f,5.4f,.45f),
                OrchardSpecies.Apple=>(24f,6.5f,1.35f),
                _=>(23.6f,4.25f,-.75f)
            };
            Hardwood(stem,trunk,pitch);
            if(style.Dormant)Winter(stem,trunk,pitch);
            else
                switch(style.Species)
                {
                    case OrchardSpecies.Cherry:Cherry();break;
                    case OrchardSpecies.Apricot:Apricot();break;
                    case OrchardSpecies.Orange:Orange();break;
                    case OrchardSpecies.Peach:Peach();break;
                    case OrchardSpecies.Pomegranate:Pomegranate();break;
                    case OrchardSpecies.Apple:Apple();break;
                    case OrchardSpecies.Mango:Mango();break;
                }
        }
        if(style.Mirror)PlantGeometry.Mirror(faces,Width-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,tree:true,separateShadowParts:true,
            physicalStencil:style.Dormant && !banana);

        void Lobe(float x,float y,float z,float wide,float deep,float tall)=>
            PlantGeometry.Lobe(faces,Point(x,y,z),new Vector3(wide,deep,tall));

        void Stem(float x,float y,float z,float radius,float tipX,float tipY,float tipZ,float tipRadius)=>
            PlantGeometry.Stem(faces,Point(x,y,z),Point(tipX,tipY,tipZ),radius,tipRadius);

        void Leaf(float x,float y,float z,float tipX,float tipY,float tipZ,float wide,float arch)=>
            PlantGeometry.Blade(faces,Point(x,y,z),Point(tipX,tipY,tipZ),wide,arch);

        void Hardwood(float x,float radius,float pitch)
        {
            Lobe(x,-3.8f,1.7f,radius*1.32f,5.6f,1.7f);
            Stem(x,-4,0,radius,x+pitch,-5,27.5f,radius*.83f);
            Stem(x+pitch,-5,27,radius*.82f,x+pitch*.4f,-7,48,radius*.57f);
            Stem(x+pitch,-5,26,radius*.63f,x-7.5f,-11.2f,43,radius*.48f);
            Stem(x+pitch,-5,28,radius*.66f,x+8.8f,1.2f,45,radius*.44f);
            Stem(x-2,-4,.25f,radius*.65f,x-radius*1.65f,-1,1.4f,.6f);
            Stem(x+2.45f,-4,.25f,radius*.63f,x+radius*1.54f,-7,1.17f,.55f);
        }

        void Cherry()
        {
            Lobe(19,-11,52,18,14,15.5f);
            Lobe(22,-8,61,16.1f,13.8f,12);
            Lobe(32,-6,53,13.95f,12.5f,16.4f);
            Lobe(12,-7,42,11.7f,10,12.3f);
            Lobe(30,4,43,14.3f,11.9f,12.1f);
            Lobe(20,3,39,15.1f,10.3f,11.2f);
            Lobe(20,-18,45,13.3f,9.7f,12.5f);
        }

        void Apricot()
        {
            Stem(24,-7,43,2.9f,9,-10.1f,58,1.15f);
            Stem(24,-4,33,2.75f,39,1.25f,49,1.13f);
            Lobe(12,-11,54,12.4f,12.6f,13.55f);
            Lobe(27,-9,59,15.1f,13.3f,13.25f);
            Lobe(37,-4,49,10.15f,10.8f,13.0f);
            Lobe(15,6,39,14,9.3f,10.4f);
            Lobe(33,3,39,13.5f,12.4f,11.5f);
            Lobe(22,-17,44,13.55f,9.5f,12.65f);
            Leaf(29,-8,58,46,-2,51,3.4f,5);
            Leaf(15,-8,53,3,-11,39,3.5f,4.85f);
        }

        void Orange()
        {
            Lobe(24,-8.8f,53.5f,19.8f,15.1f,17.25f);
            Lobe(15,-10,51,13,12.5f,12.85f);
            Lobe(33,-6,51,13.75f,11.1f,14.2f);
            Lobe(29,5.2f,43,14.5f,9.6f,11.5f);
            Lobe(17,4,42,11.6f,11.6f,10.3f);
            Lobe(27,-17,50,13.35f,8.75f,14.55f);
        }

        void Peach()
        {
            Stem(25,-6,29,5.1f,12,-7,48,2.45f);
            Stem(24,-4,29,4.35f,37,2,49,2.7f);
            Lobe(12,-9,52,11.75f,12.5f,14.2f);
            Lobe(23,-9,57,14.3f,14.5f,13.75f);
            Lobe(34,-7,52,12.3f,11.3f,13.8f);
            Lobe(13,3,41,12.55f,10.2f,12.1f);
            Lobe(29,4,42,14.2f,12.5f,11.4f);
            Lobe(24,-16,47,14.65f,10.1f,12.2f);
            Leaf(14,-7,56,3,-2,33,4.0f,5.8f);
            Leaf(32,-8,57,43,2,31.5f,4.2f,5.65f);
            Leaf(29,0,46,31,12,33,4.45f,5.15f);
        }

        void Pomegranate()
        {
            Lobe(26,-9,56,15.7f,12.6f,14.5f);
            Lobe(29,-7,49,16.5f,14.25f,15.9f);
            Lobe(13,-9,44,11,12.55f,12.4f);
            Lobe(16,5.2f,39,14,10.85f,12.35f);
            Lobe(31,7,42,13.4f,10.5f,11.6f);
            Lobe(30,-16,44,13.15f,10.4f,13.45f);
        }

        void Apple()
        {
            Stem(24,-4,23,5.1f,12.5f,-5.4f,45,3.1f);
            Stem(24,-5,28,4.8f,37,3,47,2.9f);
            Lobe(20,-9,53,16.5f,13.85f,16);
            Lobe(28,-9,61,15.4f,13.3f,11.95f);
            Lobe(34,-6,49,13.4f,11.8f,15.8f);
            Lobe(14,4.7f,42,13.9f,12.85f,13.6f);
            Lobe(27,7,42,14.55f,12.2f,12.8f);
            Lobe(20,-19,46,14,9.6f,12.5f);
        }

        void Mango()
        {
            Lobe(23,-8,55.5f,18.9f,14.1f,13.9f);
            Lobe(16,-12,49.8f,14.05f,12.4f,11.55f);
            Lobe(35,-5,49,12.2f,11.8f,13.2f);
            Lobe(26,5,42,17.0f,11.55f,12.4f);
            Lobe(12,2.5f,43,10.8f,10.8f,10.75f);
            Leaf(16,-8,54,3,0,41,4.1f,6);
            Leaf(26,-10,57,45,2,48,4.4f,5.9f);
            Leaf(22,-8,54,35,-22,48,4.66f,6);
            Leaf(25,0,48,20,13,37,4.65f,4.75f);
        }

        void Winter(float x,float r,float pitch)
        {
            Stem(x+pitch*.4f,-7,46,r*.58f,x+pitch,-11,69,r*.20f);
            Stem(x-6,-10.5f,41,r*.48f,x-14.5f,-18,53,r*.28f);
            Stem(x-14,-17.8f,51,r*.28f,x-20,-21,62,r*.11f);
            Stem(x+7.5f,.5f,44,r*.44f,x+13,-2.5f,56,r*.26f);
            Stem(x+13,-2.5f,55,r*.29f,x+17,-.4f,63,r*.12f);
            Stem(x-2.0f,-6.5f,41,r*.47f,x-14.5f,3.25f,46,r*.23f);
            Stem(x-13.8f,3.1f,45,r*.24f,x-19.5f,4.75f,51,r*.08f);
            Stem(x+4.9f,-3.1f,42,r*.45f,x+14.5f,-14.2f,53,r*.22f);
            Stem(x+14.2f,-14,52,r*.22f,x+20,-17,59,r*.09f);
            Stem(x-3,-8,50,r*.33f,x-8.3f,-12.65f,64,r*.14f);
            Stem(x+2.2f,-8,51,r*.36f,x+9.65f,-6,63,r*.13f);
        }

        void Banana()
        {
            Lobe(24,-4,5.5f,8.3f,6.6f,5.5f);
            Stem(24,-3.7f,0,6.0f,22.75f,-4.5f,15,7.4f);
            Stem(22.75f,-4.5f,14,7.1f,23.1f,-7,31,5.8f);
            Stem(23.1f,-7,28,5.6f,22.7f,-8.1f,style.Dormant?38:51,style.Dormant?2.6f:3.85f);
            if(style.Dormant)
            {
                Leaf(23,-7.8f,33,26,-11,44,2.7f,1.8f);
                return;
            }
            Leaf(22.7f,-8.1f,50,44,-16.5f,65,4.5f,7.1f);
            Leaf(22.7f,-8.1f,51,13,-18,64,5.45f,6.3f);
            Leaf(22.7f,-8.1f,50,4,-7.25f,53,5.1f,6.7f);
            Leaf(22.7f,-8.1f,48,44,5,51,5.15f,8.1f);
            Leaf(22.7f,-8.1f,47,15,10,41,4.65f,7.0f);
            Leaf(22.7f,-8.1f,47,44,-3,38,5.45f,7.8f);
            Leaf(22.7f,-8.1f,48,27,13,39,4.45f,6.7f);
        }
    }
}
