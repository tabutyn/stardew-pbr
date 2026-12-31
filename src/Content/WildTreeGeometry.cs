using System.Numerics;

namespace StardewPBR;

internal enum WildTreeForm
{
    Ordinary, Mushroom, Mystic, Palm, CoconutPalm, Oak, Maple, Pine, Mahogany, RainOak, RainMaple,
    BareOak, BareMaple, BareMahogany, BareRainOak, BareRainMaple, Fiddlehead, YoungMushroom, YoungLeaves
}

internal readonly record struct WildTreeProfile(WildTreeForm Form,bool Mirror=false,bool Fruit=false)
{
    internal bool Authored=>Form!=WildTreeForm.Ordinary;
}

internal static class WildTreeGeometry
{
    internal const int Width=48,Height=96;

    // These complete crowns share a native (24,96) origin. Detached
    // stump, sapling and falling pieces don't have that projection.
    internal static WildTreeProfile Match(string atlas,int atlasWidth,int atlasHeight,
        int sourceX,int sourceY,int sourceWidth,int sourceHeight,bool mirror)
    {
        if(atlasHeight!=160 || sourceY!=0 || sourceWidth!=Width || sourceHeight!=Height)return default;
        return (atlas,atlasWidth,sourceX) switch {
            ("terrainfeatures/mushroom_tree",144,0 or 96)=>new(WildTreeForm.Mushroom,mirror),
            ("terrainfeatures/mystic_tree",48,0)=>new(WildTreeForm.Mystic,mirror),
            ("terrainfeatures/tree_palm",48,0)=>new(WildTreeForm.Palm,mirror),
            ("terrainfeatures/tree_palm2",96,0 or 48)=>new(WildTreeForm.CoconutPalm,mirror,sourceX==48),
            ("terrainfeatures/tree1_spring" or "terrainfeatures/tree1_summer" or
                "terrainfeatures/tree1_fall",144,0 or 96)=>new(WildTreeForm.Oak,mirror),
            ("terrainfeatures/tree2_spring" or "terrainfeatures/tree2_summer" or
                "terrainfeatures/tree2_fall",144,0 or 96)=>new(WildTreeForm.Maple,mirror),
            ("terrainfeatures/tree3_spring" or "terrainfeatures/tree3_fall",144,0 or 96) or
                ("terrainfeatures/tree3_winter",48,0)=>new(WildTreeForm.Pine,mirror),
            ("terrainfeatures/tree8_spring" or "terrainfeatures/tree8_summer" or
                "terrainfeatures/tree8_fall",48,0)=>new(WildTreeForm.Mahogany,mirror),
            ("terrainfeatures/tree1_greenrain",144,0 or 96)=>new(WildTreeForm.RainOak,mirror),
            ("terrainfeatures/tree2_greenrain",144,0 or 96)=>new(WildTreeForm.RainMaple,mirror),
            ("terrainfeatures/tree1_winter",48,0)=>new(WildTreeForm.BareOak,mirror),
            ("terrainfeatures/tree2_winter",48,0)=>new(WildTreeForm.BareMaple,mirror),
            ("terrainfeatures/tree8_winter",48,0)=>new(WildTreeForm.BareMahogany,mirror),
            ("terrainfeatures/tree1_greenrain_winter",48,0) or
                ("terrainfeatures/tree1_greenrain_fall",144,0 or 96)=>new(WildTreeForm.BareRainOak,mirror),
            ("terrainfeatures/tree2_greenrain_winter",48,0) or
                ("terrainfeatures/tree2_greenrain_fall",144,0 or 96)=>new(WildTreeForm.BareRainMaple,mirror),
            ("terrainfeatures/tree3_greenrain" or "terrainfeatures/tree3_greenrain_fall" or
                "terrainfeatures/tree3_greenrain_winter",48,0)=>new(WildTreeForm.Fiddlehead,mirror),
            _=>default
        };
    }

    // Sampling bands use the same atlas as the crown. The top of a
    // round lobe can project above the first painted row when rotated.
    internal readonly record struct CrownInk(float Floor,float Peak,int Top,int Bottom)
    {
        internal bool Covers(float height)=>Peak>Floor && height>=Floor;
    }

    internal static CrownInk Ink(WildTreeForm form)=>form switch {
        WildTreeForm.Mushroom=>new(52,76,20,46),
        WildTreeForm.Mystic=>new(44,96,13,49),
        WildTreeForm.Palm=>new(49,69,33,52),
        WildTreeForm.CoconutPalm=>new(64,82,18,35),
        WildTreeForm.Oak=>new(45,92,17,53),
        WildTreeForm.Maple=>new(44,90,17,53),
        WildTreeForm.Pine=>new(34,89,23,57),
        WildTreeForm.Mahogany=>new(46,88,16,51),
        WildTreeForm.RainOak=>new(45,89,14,42),
        WildTreeForm.RainMaple=>new(42,89,14,61),
        _=>default
    };

    internal static WildTreeForm Sapling(string? type,int height)=>height!=32?WildTreeForm.Ordinary:type switch
    {
        "7"=>WildTreeForm.YoungMushroom,"9"=>WildTreeForm.YoungLeaves,_=>WildTreeForm.Ordinary
    };

    static Structure Young(WildTreeProfile profile,int width,int height,byte[] mask)
    {
        float cx=width*.5f;
        var faces=new List<Facet>();
        if(profile.Form==WildTreeForm.YoungMushroom)
        {
            float rim=height*.70f;
            PlantGeometry.Stem(faces,new(cx,-1,0),new(cx,-1,rim),2,1.65f);
            // The round gill plate sits under a shallow red dome.
            PlantGeometry.Lobe(faces,new(cx,-1,rim),new(cx,4.25f,2.65f));
        }
        else
        {
            PlantGeometry.Stem(faces,new(cx,-1,0),new(cx,-1,height*.67f),1.25f,.7f);
            foreach(int side in new[]{-1,1})
            {
                PlantGeometry.Blade(faces,new(cx,-1,height*.48f),new(cx+side*cx,1,height*.57f),2,2);
                PlantGeometry.Blade(faces,new(cx,-1,height*.61f),new(cx+side*cx*.78f,-3,height*.76f),1.8f,1.7f);
            }
            PlantGeometry.Blade(faces,new(cx,-1,height*.6f),new(cx,-5,height*.8f),2.4f,1.8f);
        }
        if(profile.Mirror)PlantGeometry.Mirror(faces,width);
        return PlantGeometry.Stencil(faces,width,height,mask,separateShadowParts:true,tree:true);
    }

    internal static Structure Build(WildTreeProfile profile,int width,int height,int left,int foot,byte[] mask,bool detached=false,bool[]? bark=null)
    {
        if(profile.Form is WildTreeForm.YoungMushroom or WildTreeForm.YoungLeaves)
            return Young(profile,width,height,mask);
        if(profile.Form is WildTreeForm.BareOak or WildTreeForm.BareMaple or WildTreeForm.BareMahogany or
            WildTreeForm.BareRainOak or WildTreeForm.BareRainMaple or WildTreeForm.Fiddlehead)
            return BareTreeGeometry.Build(profile,width,height,left,foot,mask,detached);
        var faces=new List<Facet>();
        Vector3 Point(float x,float y,float z)=>new(x-left,y+foot,z);
        switch(profile.Form)
        {
            case WildTreeForm.Mushroom:Mushroom();break;
            case WildTreeForm.Mystic:Mystic();break;
            case WildTreeForm.Palm:Palm(false);break;
            case WildTreeForm.CoconutPalm:Palm(true);break;
            case WildTreeForm.Oak:Oak();break;
            case WildTreeForm.Maple:Maple();break;
            case WildTreeForm.Pine:Pine();break;
            case WildTreeForm.Mahogany:Mahogany();break;
            case WildTreeForm.RainOak:Rain(false);break;
            case WildTreeForm.RainMaple:Rain(true);break;
        }
        if(profile.Mirror)PlantGeometry.Mirror(faces,Width-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:detached ? .25f : 0,
            tree:true,separateShadowParts:true,bark:bark,physicalStencil:detached || Array.IndexOf(mask,(byte)0)>=0);

        void Shoot(float x,float y,float z,float size,float tipX,float tipY,float tipZ,float tipSize)=>
            PlantGeometry.Stem(faces,Point(x,y,z),Point(tipX,tipY,tipZ),size,tipSize);
        void Crown(float x,float y,float z,float wide,float deep,float tall)=>
            PlantGeometry.Lobe(faces,Point(x,y,z),new Vector3(wide,deep,tall));

        void Roots(float x,float y,float spread)
        {
            Crown(x,y,1.65f,spread,4.65f,1.65f);
            Shoot(x-3,y-1,.25f,2.5f,x-5.2f,y+1,1.45f,.55f);
            Shoot(x+2,y,.25f,2.6f,x+6.3f,y-2,1.75f,.55f);
        }

        void Mushroom()
        {
            Roots(24,-4,6.5f);
            Shoot(24,-4,0,4.5f,23.7f,-4.4f,50,4.2f);
            Shoot(23.7f,-4.4f,50,4.2f,24.1f,-6.8f,61,5.4f);
            // A broad dome rises from a shallower gilled underside.
            Bowl(24,-3,58,new Vector3(24,13.4f,17),5.3f);
        }

        void Bowl(float x,float y,float z,Vector3 size,float underside)
        {
            const int rings=8,sides=20;
            Vector3 Rim(int ring,int side)
            {
                float angle=ring*MathF.PI/rings,turn=side*MathF.Tau/sides;
                float radius=MathF.Sin(angle);
                return Point(x+size.X*radius*MathF.Cos(turn),y+size.Y*radius*MathF.Sin(turn),
                    z-MathF.Cos(angle)*(ring<rings/2?underside:size.Z));
            }
            for(int r=0;r<rings;r++)
            for(int i=0;i<sides;i++)
                SpriteProfiles.Quad(faces,Rim(r,i),Rim(r,i+1),Rim(r+1,i+1),Rim(r+1,i));
        }

        void Mystic()
        {
            Roots(25,-4,7.4f);
            Shoot(25,-4,0,5.4f,24,-4.4f,35,5.1f);
            Shoot(24,-4.4f,34,5.2f,15,-10,62,3.5f);
            Shoot(24,-4.4f,34,4.55f,32,2,66,3.2f);
            Shoot(22,-5,38,4.7f,24,-8,78,3.15f);
            Shoot(29,-.5f,53,3.2f,38,-5,70,1.55f);
            Crown(14,-6,54,13,11,13);
            Crown(32,1,58,14,11,17);
            Crown(17,5,72,15.8f,11,13);
            Crown(31,-4,78,14,12.6f,13);
            Crown(13,-12,77,12.5f,11,14);
            Crown(25,-8,89,14.3f,12.6f,8);
            Crown(37,-13,66,9.6f,10.6f,13);
        }

        void Palm(bool tall)
        {
            float height=tall?70:55;
            float x=tall?25:23;
            Roots(24,-4,5.8f);
            Shoot(24,-4,0,4.6f,23,-3.3f,13,6.5f);
            Shoot(23,-3.3f,13,6.2f,23.4f,-3.8f,29,4.65f);
            Shoot(23.4f,-3.8f,29,4.65f,24.8f,-4.6f,43,3.8f);
            Shoot(24.8f,-4.6f,43,3.8f,x,-7,height,3.0f);
            var bud=Point(x,-7,height);
            Crown(x,-7,height,5.35f,4.7f,5.7f);
            PlantGeometry.Blade(faces,bud,Point(3,-4,height-8),4.75f,6);
            PlantGeometry.Blade(faces,bud,Point(44,-2,height-7),5.2f,8);
            PlantGeometry.Blade(faces,bud,Point(7,-20,height-2),5.85f,5);
            PlantGeometry.Blade(faces,bud,Point(39,-22,height-8),5.8f,9);
            PlantGeometry.Blade(faces,bud,Point(19,-25,height+1.5f),5.15f,6);
            PlantGeometry.Blade(faces,bud,Point(12,8,height-12),4.7f,5.5f);
            PlantGeometry.Blade(faces,bud,Point(36,10,height-13),4.5f,7.5f);
            PlantGeometry.Blade(faces,bud,Point(23,13,height-12.5f),4.15f,7);
            if(profile.Fruit)
            {
                Crown(x-2.7f,-2,height-5,2.8f,2.4f,3.4f);
                Crown(x+2,1,height-6.75f,2.7f,2.8f,3.45f);
                Crown(x+3.9f,-3,height-5.9f,2.65f,2.1f,3);
            }
        }

        void Oak()
        {
            Roots(24,-4,6.4f);
            Shoot(24,-4,0,4.8f,24,-4.8f,38,4.85f);
            Shoot(24,-4.8f,36,4.85f,14,-12,67,2.8f);
            Shoot(24,-4.8f,35,4.1f,33,6,62,2.5f);
            Shoot(22,-5,46,3.4f,24,-5.8f,75,2.8f);
            Crown(24,-7,67,17.55f,14,15.3f);
            Crown(23,-8,78,13.4f,10.25f,10);
            Crown(12,-7,54,11.8f,12.6f,14.6f);
            Crown(34,-5,58,12.7f,12.3f,16);
            Crown(16,2,55,13.2f,11.2f,12.4f);
            Crown(30,7,62,13.7f,11.8f,12.2f);
            Crown(23,-15,63,13.8f,10,14);
        }

        void Maple()
        {
            Roots(25,-4,5.8f);
            Shoot(25,-4,0,4.35f,26.7f,-6.6f,41,4);
            Shoot(26.7f,-6.6f,37,4.15f,29,-7.5f,69,2.7f);
            Shoot(26.3f,-6.5f,38,3.95f,14,-14,61,2.15f);
            Shoot(27.8f,-6.9f,48,3.1f,38,2,66,1.8f);
            Crown(27,-7,74,13.4f,10,12.1f);
            Crown(23,-9,61,15.4f,11.2f,15.4f);
            Crown(34,-2,61,13.2f,11.2f,16.5f);
            Crown(13,-7,53,11.4f,9.5f,14);
            Crown(22,-.5f,52,12.05f,10,12.4f);
            Crown(30,5,55,13.2f,11.1f,15.25f);
            Crown(29,-15,61,10.4f,11.6f,14);
        }

        void Pine()
        {
            Roots(24,-5,7.2f);
            Shoot(24,-5,0,6.3f,24.8f,-7,43,4.85f);
            Shoot(24.8f,-7,43,4.85f,23.2f,-8,82,1.4f);
            // Each tier runs outward and down from the same trunk. An
            // inner shoulder carries the needles above the drooping tips.
            Bough(36,23.1f,18.3f,23,.08f);
            Bough(44,21.4f,16.75f,22,.38f);
            Bough(53,18.3f,14.2f,19,.21f);
            Bough(63,14.1f,11.2f,16,.49f);
            Bough(72,8.3f,7.1f,13,.14f);
        }

        void Bough(float z,float width,float depth,float lift,float phase)
        {
            const int tips=20;
            var center=Point(24,-7,z+3.2f);
            var bud=center+Vector3.UnitZ*(lift-3.2f);
            Vector3 Ring(int i,bool inner)
            {
                float angle=i*MathF.Tau/tips+phase;
                float edge=inner?.5f:i%2==0?1:.79f;
                return center+new Vector3(MathF.Cos(angle)*width*edge,
                    MathF.Sin(angle)*depth*edge,inner?lift*.49f:i%2==0?-3.0f:-.5f);
            }
            for(int i=0;i<tips;i++)
            {
                var a=Ring(i,false);var b=Ring(i+1,false);
                var m=Ring(i,true);var n=Ring(i+1,true);
                SpriteProfiles.Quad(faces,a,b,n,m);
                Add(bud,m,n);
                Add(center,b,a);
            }
        }

        void Mahogany()
        {
            Roots(24,-4,7.9f);
            Shoot(24,-4,0,5.3f,23.8f,-4.5f,37,6.1f);
            Shoot(23.8f,-4.5f,34,5.4f,14,-8,58,3.45f);
            Shoot(23.8f,-4.5f,35,5.65f,33,2,63,3.8f);
            Shoot(23.6f,-4.7f,41,5.8f,23.5f,-9,70,3.65f);
            Crown(13,-11,63,13.1f,14.9f,14.1f);
            Crown(34,-8,66,12.6f,14.5f,13.4f);
            Crown(16,3,57,13.6f,10.8f,14.1f);
            Crown(31,4,60,15.05f,11.8f,13.0f);
            Crown(24,-5,72,19.6f,14.8f,10.1f);
            Crown(11,-9,73,10.0f,10.2f,6.6f);
            Crown(36,-7,74,10.3f,9.9f,6.65f);
            Blade(15,-8,73,7,-15,66,4.0f,3.5f);
            Blade(32,-8,73,43,1,66,4.1f,3.6f);
            Blade(25,-8,75,27,6,69,4.8f,3.1f);
        }

        void Rain(bool maple)
        {
            Roots(25,-3.5f,6.6f);
            Shoot(25,-3.5f,0,5.3f,24.8f,-4,36,5.35f);
            Shoot(24.8f,-4,33,4.9f,24.1f,-7,76,4);
            Shoot(24.8f,-4,33,4.1f,13,-4.8f,51,3.3f);
            Shoot(24.8f,-4,42,4.2f,37,1.1f,61,2.85f);
            Shoot(25,-5.2f,50,3.85f,13,-12,69,2.4f);
            Crown(23,-8,74,16.5f,13.8f,13.5f);
            Crown(34,-9,69,12.65f,10.5f,16.5f);
            Crown(14,-14,65,11.8f,10.8f,15.7f);
            Crown(28,-3,67,maple?18.3f:11.7f,11.4f,11);
            Blade(23,-9,77,5,0,61,5.45f,7);
            Blade(23,-9,82,42,-1,69,5.45f,7.4f);
            Blade(20,-8,70,4,-16,55,5.3f,6.6f);
            Blade(29,-4,69,42,10,55,5.25f,6.3f);
            Blade(15,-6,54,3,2,39,4.0f,6.5f);
            Blade(33,0,60,44,9,31,5.3f,6);
            Blade(29,-8,80,33,-22,70,4.5f,6.5f);
            Blade(20,-10,82,10,-19,75,4.85f,6.5f);
            if(maple)
            {
                Crown(14,2,49,13.4f,12.6f,13.1f);
                Crown(33,3,43,14.3f,13.1f,16);
                Blade(28,-2,60,23,14,42,5.75f,6);
                Blade(23,-5,54,13,-14,33,6.2f,6.7f);
                Blade(23,2,49,4,7,32,5.5f,6.2f);
            }
            else
            {
                Shoot(24,-4,34,3.5f,9,2,44,1.65f);
                Shoot(24,-3,40,3.1f,39,4,45,1.55f);
                Blade(14,0,46,2,6,34,4.45f,5.2f);
                Blade(14,1,44,8,-8,38,4.05f,5.75f);
                Blade(34,1,46,45,9,35,4.5f,5.65f);
                Blade(37,1,47,45,-8,36,4.5f,5.85f);
            }
        }

        void Blade(float x,float y,float z,float tipX,float tipY,float tipZ,float width,float arch)=>
            PlantGeometry.Blade(faces,Point(x,y,z),Point(tipX,tipY,tipZ),width,arch);

        void Add(Vector3 a,Vector3 b,Vector3 c)
        {
            var normal=Vector3.Cross(b-a,c-a);
            if(normal.LengthSquared()>1e-8f)faces.Add(new(a,b,c,Vector3.Normalize(normal)));
        }
    }
}
