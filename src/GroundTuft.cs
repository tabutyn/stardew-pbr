using System.Numerics;

namespace StardewPBR;

internal enum TuftForm
{
    None, Rosette, Broad, Split, Spear, Blossom, Fern, Dried, RainBroad, RainFern, RainSpokes
}

internal static class GroundTuft
{
    internal static TuftForm Match(bool secondary,int columns,int x,int y)
    {
        if(columns!=(secondary?8:24) || x<0 || y<0 || x%16!=0 || y%16!=0 || x/16>=columns)
            return TuftForm.None;
        int slot=x/16+y/16*columns;
        return secondary?slot switch {
            40 or 41 or 42 or 43=>TuftForm.RainBroad,
            48 or 49=>TuftForm.RainFern,
            50 or 51=>TuftForm.RainSpokes,
            _=>TuftForm.None
        }:slot switch {
            0 or 313 or 316 or 784=>TuftForm.Rosette,
            314 or 317 or 674 or 882=>TuftForm.Broad,
            315 or 318 or 675 or 785 or 786 or 884=>TuftForm.Split,
            676 or 750=>TuftForm.Spear,
            677 or 678 or 679=>TuftForm.Blossom,
            792 or 793 or 794 or 883=>TuftForm.Fern,
            452=>TuftForm.Dried,
            _=>TuftForm.None
        };
    }

    // The secondary sheet uses near-opaque green on real blades.
    // Only the soft baked contact color is excluded from the mesh.
    internal static bool Solid(uint ink)=>ink>>24>=250;

    internal static Structure Build(TuftForm form,int width,int height,int left,int top,byte[] mask,bool mirrored)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);

        var root=At(7.9f,10.65f,0);
        var crown=At(7.85f,8.5f,2.6f);
        PlantGeometry.Stem(faces,root,crown,.95f,.57f);

        switch(form)
        {
            case TuftForm.Spear:
                Leaf(crown,At(7.25f,2.95f,6.25f),1.18f,.78f);
                Leaf(crown,At(3.0f,4.0f,4.25f),1.04f,.75f);
                Leaf(crown,At(13.15f,3.9f,4.45f),1.17f,.7f);
                Leaf(crown,At(9.1f,13.85f,3.15f),1.3f,1.55f);
                Leaf(crown,At(3.95f,11.8f,1.95f),.88f,1.65f);
                Leaf(crown,At(11.85f,11.15f,2.65f),.97f,1.55f);
                break;
            case TuftForm.Dried:
                DryTwigs();
                break;
            case TuftForm.Fern:
            case TuftForm.RainFern:
                Fern();
                break;
            case TuftForm.Blossom:
                Fan(crown,false,false);
                var bud=At(7.75f,7.2f,5.55f);
                PlantGeometry.Stem(faces,crown,bud,.48f,.43f);
                PlantGeometry.Lobe(faces,bud,new Vector3(1.65f,1.22f,.94f));
                for(int i=0;i<5;i++)
                {
                    float a=i*MathF.Tau/5;
                    PlantGeometry.Lobe(faces,bud+new Vector3(MathF.Cos(a)*1.43f,MathF.Sin(a)*1.43f,-.1f),
                        new Vector3(.85f,.7f,.49f));
                }
                break;
            case TuftForm.Split:
            case TuftForm.RainSpokes:
                Fan(crown,true,true);
                break;
            case TuftForm.Broad:
            case TuftForm.RainBroad:
                Fan(crown,false,true);
                break;
            default:
                Fan(crown,false,false);
                break;
        }
        if(mirrored)
        {
            Vector3 Mirror(Vector3 p)=>p with {X=16-2*left-p.X};
            for(int i=0;i<faces.Count;i++)
            {
                var f=faces[i];
                faces[i]=new(Mirror(f.A),Mirror(f.C),Mirror(f.B),f.Normal with {X=-f.Normal.X},f.CastsShadow);
            }
        }
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f);

        void Fan(Vector3 hub,bool split,bool wide)
        {
            // Tips toward the bottom of the sprite bend forward and down.
            // The tips toward the top open behind the common root.
            var tips=new Vector3[]{
                At(3.15f,3.6f,3.55f),At(7.55f,2.55f,5.5f),At(12.15f,3.55f,4.0f),
                At(13.5f,8.2f,2.5f),At(12.0f,12.3f,2.2f),At(7.85f,13.35f,2.1f),
                At(3.1f,12.15f,1.95f),At(2.05f,7.55f,2.6f)
            };
            for(int i=0;i<tips.Length;i++)
            {
                float breadth=wide?(i%2==0?1.55f:1.08f):1.24f;
                var tip=tips[i];
                Leaf(hub,tip,split?breadth*.66f:breadth,i>=4 && i<=6?1.35f:1.04f);
                if(!split || i%2!=0)continue;
                var fork=Vector3.Lerp(hub,tip,.57f)+Vector3.UnitZ*.62f;
                var across=Vector3.Normalize(Vector3.Cross(tip-hub,Vector3.UnitZ));
                Leaf(fork,Vector3.Lerp(hub,tip,.89f)+across*1.35f,.58f,.56f);
            }
            if(!split)PlantGeometry.Lobe(faces,hub+Vector3.UnitZ*.5f,new Vector3(1.42f,1.28f,1.05f));
        }

        void DryTwigs()
        {
            var fork=At(7.8f,8.55f,3.25f);
            PlantGeometry.Stem(faces,root,fork,.8f,.46f);
            foreach(var (x,row,z) in new (float,float,float)[]{
                (8.35f,2.8f,6.55f),(4.85f,5.8f,3.65f),(2.35f,8.7f,2.15f),
                (12.85f,6.8f,4.05f),(13.55f,9.65f,2.25f),(9.8f,12.6f,1.15f)})
            {
                var tip=At(x,row,z);
                var joint=Vector3.Lerp(fork,tip,.62f)+Vector3.UnitZ*.44f;
                PlantGeometry.Stem(faces,fork,joint,.48f,.34f);
                PlantGeometry.Stem(faces,joint,tip,.34f,.1f);
            }
        }

        void Fern()
        {
            var spore=At(7.85f,7.35f,3.5f);
            PlantGeometry.Stem(faces,crown,spore,.55f,.48f);
            foreach(var (x,row,z) in new (float,float,float)[]{
                (3.65f,4.2f,4.6f),(12.05f,4.15f,4.8f),(3.75f,10.95f,2.5f),(11.75f,10.95f,2.7f)})
            {
                var tip=At(x,row,z);
                var bend=Vector3.Lerp(spore,tip,.63f)+Vector3.UnitZ*1.15f;
                Leaf(spore,bend,1.08f,.45f);
                Leaf(bend,tip,1.25f,.85f);
                PlantGeometry.Lobe(faces,tip+Vector3.UnitZ*.32f,new Vector3(1.27f,1.13f,.78f));
            }
            Leaf(spore,At(7.75f,2.8f,5.0f),1.0f,.8f);
        }

        void Leaf(Vector3 start,Vector3 end,float breadth,float arch)
        {
            // A curved blade has a thin underside and a raised midrib. Its
            // width is perpendicular to growth in the ground plane.
            var across=Vector3.Normalize(Vector3.Cross(end-start,Vector3.UnitZ));
            var middle=Vector3.Lerp(start,end,.52f)+Vector3.UnitZ*arch;
            var shoulder=Vector3.Lerp(start,end,.79f)+Vector3.UnitZ*(arch*.74f);
            var raised=Vector3.UnitZ*.3f;
            var thin=Vector3.UnitZ*.23f;
            Band(start,0,middle,breadth);
            Band(middle,breadth,shoulder,breadth*.58f);
            Band(shoulder,breadth*.58f,end,0);

            void Band(Vector3 a,float wa,Vector3 b,float wb)
            {
                var l=a+across*wa;var r=a-across*wa;
                var nextL=b+across*wb;var nextR=b-across*wb;
                SpriteProfiles.Quad(faces,l,nextL,b+raised,a+raised);
                SpriteProfiles.Quad(faces,a+raised,b+raised,nextR,r);
                SpriteProfiles.Quad(faces,a-thin,b-thin,nextL,l);
                SpriteProfiles.Quad(faces,r,nextR,b-thin,a-thin);
            }
        }
    }
}
