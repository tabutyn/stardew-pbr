using System.Numerics;

namespace StardewPBR;

internal enum WildTreeForm { Ordinary, Mushroom, Mystic, Palm, CoconutPalm }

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
            _=>default
        };
    }

    internal static Structure Build(WildTreeProfile profile,int width,int height,int left,int foot,byte[] mask)
    {
        var faces=new List<Facet>();
        Vector3 Point(float x,float y,float z)=>new(x-left,y+foot,z);
        switch(profile.Form)
        {
            case WildTreeForm.Mushroom:Mushroom();break;
            case WildTreeForm.Mystic:Mystic();break;
            case WildTreeForm.Palm:Palm(false);break;
            case WildTreeForm.CoconutPalm:Palm(true);break;
        }
        if(profile.Mirror)PlantGeometry.Mirror(faces,Width-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,separateShadowParts:true);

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
            Bowl(24,-6.8f,59,new Vector3(24.1f,16.2f,12.2f),6.45f);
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
    }
}
