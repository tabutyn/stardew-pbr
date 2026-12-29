using System.Numerics;

namespace StardewPBR;

internal static class OreGeometry
{
    internal static bool Model(Boulder form)=>form>=Boulder.OreDiamond;

    // The stock atlases bake their soft contact stamps as translucent ink.
    internal static bool Solid(uint ink)=>ink>>24==255;

    // Indexes are selected from the native object's actual source rectangle.
    // The two sheets have independent indexes, including index 10.
    internal static Boulder Match(bool secondary,int columns,int x,int y)
    {
        if(columns!=(secondary?8:24) || x<0 || y<0 || x%16!=0 || y%16!=0 || x/16>=columns)
            return Boulder.None;
        int index=x/16+y/16*columns;
        return secondary?index switch {
            10 or 12=>Boulder.OreEggTall, 11=>Boulder.OreEggLow, 60=>Boulder.OreVolcanoGold,
            136=>Boulder.OreCoalSharp, 137=>Boulder.OreCoalRound,
            146=>Boulder.OreCoalBand, 147=>Boulder.OreCoalAngled, _=>Boulder.None
        }:index switch {
            2=>Boulder.OreDiamond, 4=>Boulder.OreRuby, 6=>Boulder.OreJade,
            8=>Boulder.OreAmethyst, 10=>Boulder.OreTopaz, 12=>Boulder.OreEmerald, 14=>Boulder.OreAquamarine,
            25=>Boulder.OreMussel, 32 or 38=>Boulder.OreRidge, 34 or 42=>Boulder.OreSpur,
            36 or 40 or 760=>Boulder.OreRounded, 44=>Boulder.OreGemShell, 46=>Boulder.OreMystic,
            48 or 56=>Boulder.OreIcePoint, 50 or 52 or 762=>Boulder.OreLow,
            54 or 58=>Boulder.OreIceSplit, 75=>Boulder.OreGeode, 76=>Boulder.OreFrozenGeode,
            77=>Boulder.OreMagmaGeode, 95=>Boulder.OreRadioactive, 290=>Boulder.OreIron,
            343=>Boulder.OreDebris, 450=>Boulder.OreBroken, 668=>Boulder.OreCoalBand, 670=>Boulder.OreCoalAngled,
            751=>Boulder.OreCopper, 764=>Boulder.OreGold, 765=>Boulder.OreIridium,
            816=>Boulder.OreFossilGray, 817=>Boulder.OreFossilRust, 818=>Boulder.OreClay, 819=>Boulder.OreOmniGeode,
            843=>Boulder.OreCinderSplit, 844=>Boulder.OreCinderPoint, 845=>Boulder.OreCoalSharp,
            846=>Boulder.OreCoalRound, 847=>Boulder.OreCoalBlock,
            849=>Boulder.OreCopperTall, 850=>Boulder.OreIronBlue, _=>Boulder.None
        };
    }

    internal static Structure Build(Boulder form,int width,int height,int left,int top,byte[] ink,bool mirrored)
    {
        var faces=new List<Facet>();
        switch(form)
        {
            case Boulder.OreDiamond:
                Rock(7.9f,10.65f,6.65f,4.7f,6.5f,11);
                Crystal(7.9f,10.0f,3.35f,2.8f,3.6f,7.6f,.35f);
                Crystal(3.35f,7.15f,1.55f,1.3f,3.5f,6.05f,-.55f);
                Crystal(12.35f,6.65f,1.65f,1.1f,3.5f,6.7f,.46f);
                break;
            case Boulder.OreRuby:
                Rock(7.8f,10.35f,6.5f,4.9f,6.15f,8);
                Crystal(7.4f,10.25f,2.35f,2.2f,3.1f,6.35f,-.35f);
                Crystal(2.55f,7.1f,1.3f,1.15f,2.35f,5.0f,-.28f);
                Crystal(12.95f,7.25f,1.4f,1.3f,2.4f,5.4f,.36f);
                break;
            case Boulder.OreJade:
                Rock(7.7f,10.7f,6.3f,4.9f,6.1f,10);
                Crystal(9.4f,9.2f,3.25f,2.9f,3.3f,7.65f,1.0f);
                Crystal(4.05f,9.5f,1.65f,1.6f,2.4f,5.35f,-.45f);
                break;
            case Boulder.OreAmethyst:
                Rock(7.7f,10.6f,6.35f,4.65f,5.45f,9);
                Crystal(9.35f,7.9f,2.1f,2.05f,3.4f,8.0f,.45f);
                Crystal(2.8f,8.25f,1.35f,1.2f,2.65f,5.55f,-.8f);
                Crystal(11.6f,10.9f,1.45f,1.25f,1.9f,4.2f,.9f);
                break;
            case Boulder.OreTopaz:
                Rock(7.9f,10.3f,6.45f,4.75f,5.75f,8);
                Crystal(4.05f,7.9f,1.5f,1.35f,3.45f,6.55f,-1.45f);
                Crystal(11.7f,7.55f,1.6f,1.4f,3.3f,7.1f,1.0f);
                Crystal(8.15f,10.6f,1.32f,1.2f,2.4f,4.2f,.35f);
                break;
            case Boulder.OreEmerald:
                Rock(7.55f,10.7f,6.2f,4.45f,5.6f,9);
                Crystal(9.45f,8.2f,2.7f,2.45f,3.8f,8.35f,1.0f);
                Crystal(4.0f,10.65f,1.55f,1.35f,2.3f,5.3f,-.5f);
                break;
            case Boulder.OreAquamarine:
                Rock(7.9f,10.1f,6.45f,4.7f,4.8f,8);
                Crystal(7.95f,7.15f,1.65f,1.55f,2.95f,6.5f,0);
                Crystal(3.25f,8.5f,1.45f,1.45f,2.35f,5.0f,-1);
                Crystal(12.2f,8.65f,1.6f,1.45f,2.5f,5.3f,.8f);
                Crystal(9.6f,11.0f,1.7f,1.4f,2.15f,4.25f,.75f);
                break;
            case Boulder.OreMystic:
                Rock(7.65f,10.4f,6.55f,4.75f,7.9f,12);
                break;
            case Boulder.OreGeode:
            case Boulder.OreFrozenGeode:
            case Boulder.OreMagmaGeode:
            case Boulder.OreOmniGeode:
                Geode(form);
                break;
            case Boulder.OreRadioactive:
                Rock(7.85f,10.55f,6.2f,4.55f,5.3f,9);
                Crystal(5.45f,6.9f,1.9f,1.75f,3.45f,7.65f,-.8f);
                Crystal(11.05f,7.7f,1.7f,1.55f,3.3f,6.3f,.7f);
                Crystal(6.7f,11.0f,2.3f,1.95f,2.2f,5.6f,-.3f);
                Crystal(12.25f,11.4f,1.55f,1.45f,1.6f,3.9f,.7f);
                break;
            case Boulder.OreIridium:
            case Boulder.OreCinderSplit:
            case Boulder.OreCinderPoint:
                Spires(form);
                break;
            case Boulder.OreIron:
            case Boulder.OreIronBlue:
            case Boulder.OreCopper:
            case Boulder.OreCopperTall:
            case Boulder.OreGold:
            case Boulder.OreVolcanoGold:
                Ore(form);
                break;
            case Boulder.OreMussel:
                Rock(7.85f,10.55f,6.2f,4.3f,5.1f,9);
                Rock(5.1f,9.55f,3.0f,2.15f,7.35f,10,lean:-.7f);
                Rock(11.05f,9.65f,3.75f,2.7f,6.35f,10,lean:1.2f);
                Rock(5.25f,12.15f,2.35f,1.8f,3.05f,10);
                break;
            case Boulder.OreFossilGray:
            case Boulder.OreFossilRust:
                Rock(7.85f,10.7f,6.25f,4.6f,5.45f,9);
                Crystal(4.3f,7.8f,1.3f,1.15f,2.75f,5.65f,-1.7f);
                Crystal(8.8f,8.65f,1.22f,1.1f,3.2f,7.2f,.28f);
                Crystal(11.3f,9.2f,1.25f,1.1f,2.95f,5.7f,2.1f);
                if(form==Boulder.OreFossilRust)Rock(8.9f,11.65f,3.95f,1.65f,3.3f,9);
                break;
            case Boulder.OreEggTall:
            case Boulder.OreEggLow:
                Rock(8,10.6f,6.5f,4.45f,4.2f,10);
                Rock(8,9.15f,4.28f,3.55f,form==Boulder.OreEggTall?8.6f:7.35f,14,lean:.4f);
                break;
            case Boulder.OreDebris:
                Rock(7.9f,8.8f,4.95f,3.7f,7.25f,9);
                Rock(4.1f,13.05f,2.65f,2.0f,3.55f,8);
                Rock(11.85f,12.65f,2.8f,2.05f,4.15f,8);
                break;
            case Boulder.OreCoalSharp:
            case Boulder.OreCoalRound:
            case Boulder.OreCoalBlock:
            case Boulder.OreCoalBand:
            case Boulder.OreCoalAngled:
                Coal(form);
                break;
            default:
                Stone(form);
                break;
        }

        int depth=(int)MathF.Ceiling(MathF.Max(0,-faces.Min(f=>MathF.Min(f.A.Y,MathF.Min(f.B.Y,f.C.Y)))));
        int forward=(int)MathF.Ceiling(MathF.Max(0,faces.Max(f=>MathF.Max(f.A.Y,MathF.Max(f.B.Y,f.C.Y)))));
        var physical=new Structure(faces.ToArray(),width,height,depth,true,forward,separateShadowParts:true);
        return FieldStone.Fits(form)?FieldStone.Fit(physical,form,left,top,ink):
            SpriteSkin.Shape(physical,ink,false,preserveSolid:true,measuredContacts:true,minimumHeight:.125f);

        void Stone(Boulder model)
        {
            switch(model)
            {
                case Boulder.OreLow: Rock(7.95f,10.4f,6.65f,4.85f,4.4f,11);break;
                case Boulder.OreRidge: Rock(8.0f,10.4f,6.65f,4.4f,7.4f,7,lean:-.75f);break;
                case Boulder.OreSpur:
                    Rock(7.9f,10.8f,6.35f,4.65f,5.3f,9);
                    Rock(7.25f,9.45f,3.25f,2.85f,7.95f,6,lean:-.8f);
                    break;
                case Boulder.OreIcePoint: Rock(8,10.7f,6.65f,4.85f,9.2f,7,lean:-1.2f);break;
                case Boulder.OreIceSplit:
                    Rock(5.4f,11.15f,3.85f,4.25f,6.9f,8,lean:.75f);
                    Rock(10.5f,10.7f,4.5f,4.55f,8.15f,9,lean:1.05f);
                    break;
                case Boulder.OreGemShell: Rock(8,10.25f,6.05f,4.95f,8.15f,11);break;
                case Boulder.OreBroken:
                    Rock(8.2f,10.3f,6.5f,4.75f,7.8f,8);
                    Rock(4.2f,8.9f,2.35f,2.6f,7.4f,7,lean:-.5f);
                    Rock(11.3f,12.55f,3.1f,2.45f,4.15f,9);
                    break;
                case Boulder.OreClay: Rock(8,10.8f,6.9f,4.85f,6.9f,12,lean:.65f);break;
                default: Rock(8,10.4f,6.55f,4.8f,6.3f,10);break;
            }
        }

        void Geode(Boulder model)
        {
            // A rounded crust sits low and the exposed core has its own profile.
            Rock(8,10.9f,6.65f,4.55f,4.35f,12);
            Rock(8,10.15f,5.75f,4.4f,5.1f,13);
            switch(model)
            {
                case Boulder.OreFrozenGeode: Crystal(8.15f,8.7f,2.65f,2.4f,3.15f,8.45f,.12f);break;
                case Boulder.OreMagmaGeode: Crystal(8.25f,8.85f,3.8f,3.3f,3.25f,7.95f,.37f,7);break;
                case Boulder.OreOmniGeode:
                    Rock(7.95f,9.35f,4.8f,3.9f,7.7f,11);
                    Crystal(10.05f,8.5f,1.35f,1.14f,5.2f,7.4f,.48f);
                    break;
                default: Crystal(8,9.1f,3.75f,3.05f,3.15f,8.3f,.35f,9);break;
            }
        }

        void Ore(Boulder model)
        {
            bool tall=model==Boulder.OreCopperTall;
            bool volcano=model==Boulder.OreVolcanoGold;
            bool iron=model is Boulder.OreIron or Boulder.OreIronBlue;
            Rock(7.85f,10.45f,6.7f,4.65f,volcano?7.95f:6.05f,volcano?10:8,lean:tall?-.85f:.15f);
            if(tall)Rock(6.25f,9.15f,3.9f,3.1f,8.5f,8,lean:-1.15f);
            Crystal(4.05f,10.2f,1.8f,1.45f,2.45f,4.75f,-.6f,5);
            Crystal(8.65f,8.45f,2.15f,1.8f,3.9f,tall||volcano?7.6f:6.3f,.46f,5);
            Crystal(11.8f,11.45f,1.7f,1.45f,1.55f,3.6f,.7f,5);
            if(iron || volcano || model==Boulder.OreGold)
                Crystal(12.25f,7.35f,1.6f,1.3f,3.05f,volcano?6.9f:5.8f,.8f,5);
        }

        void Spires(Boulder model)
        {
            Rock(8,10.9f,6.6f,4.75f,5.45f,9);
            float tip=model==Boulder.OreCinderSplit?6.15f:8.9f;
            Crystal(8.05f,8.75f,model==Boulder.OreCinderPoint?2.7f:1.6f,1.95f,3.3f,tip,.45f);
            Crystal(3.95f,9.4f,1.75f,1.5f,2.7f,5.8f,-1.4f);
            Crystal(11.65f,8.45f,1.9f,1.65f,3.05f,model==Boulder.OreCinderSplit?7.85f:6.1f,1.45f);
            if(model==Boulder.OreIridium)Crystal(10.65f,12.05f,1.45f,1.4f,1.65f,3.75f,.55f);
        }

        void Coal(Boulder model)
        {
            Rock(8.0f,10.55f,6.5f,4.75f,model==Boulder.OreCoalRound?6.05f:6.75f,9,lean:.55f);
            if(model==Boulder.OreCoalRound)Rock(8.2f,8.95f,4.65f,3.65f,7.35f,12,lean:-.45f);
            if(model is Boulder.OreCoalSharp or Boulder.OreCoalBlock)
            {
                Rock(5.05f,10.1f,3.65f,3.95f,8.55f,6,lean:-.85f);
                Rock(10.85f,10.55f,3.45f,3.8f,7.55f,7,lean:1.0f);
            }
        }

        void Rock(float x,float row,float rx,float ry,float rise,int count,float lean=0)=>
            Layered(x,row,0,rx,ry,rise,count,lean,false);

        void Crystal(float x,float row,float rx,float ry,float start,float tip,float lean,int count=6)=>
            Layered(x,row,start,rx,ry,tip-start,count,lean,true);

        void Layered(float x,float row,float start,float rx,float ry,float rise,int count,float lean,bool crystal)
        {
            var root=ArtCamera.Surface(x-left,row-top-height,start);
            Vector3 Mirror(Vector3 p)=>mirrored?p with {X=16-2*left-p.X}:p;
            Vector3 Point(float along,float radius,int side)
            {
                float angle=(side%count)*MathF.Tau/count+.26f;
                float irregular=crystal?1:1+(side%count%2==0?.06f:-.06f);
                return Mirror(root+new Vector3(lean*along+rx*radius*irregular*MathF.Cos(angle),
                    ry*radius*MathF.Sin(angle),rise*along));
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                if(mirrored)SpriteProfiles.Quad(faces,a,d,c,b);
                else SpriteProfiles.Quad(faces,a,b,c,d);
            }

            float step=crystal?.69f:.32f;
            float bevel=crystal?.89f:.76f;
            for(int i=0;i<count;i++)
            {
                var a=Point(0,crystal?.86f:.73f,i);
                var b=Point(0,crystal?.86f:.73f,i+1);
                var c=Point(step,1,i);
                var d=Point(step,1,i+1);
                var e=Point(bevel,crystal?.92f:.79f,i);
                var f=Point(bevel,crystal?.92f:.79f,i+1);
                var g=Point(1,crystal?.14f:.38f,i);
                var h=Point(1,crystal?.14f:.38f,i+1);
                var foot=Mirror(root);
                var crown=Mirror(root+new Vector3(lean,0,rise));
                Quad(foot,b,a,foot);
                Quad(a,b,d,c);
                Quad(c,d,f,e);
                Quad(e,f,h,g);
                Quad(crown,g,h,crown);
            }
        }
    }
}
