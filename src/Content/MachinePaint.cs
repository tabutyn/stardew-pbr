using System.Numerics;
using System.Runtime.CompilerServices;

namespace StardewPBR;

// The scene RGB buffer includes whatever was behind a transparent texel.
// Extend only the object's own opaque paint onto unseen faces.
internal sealed class MachinePaint
{
    readonly int width,height;
    readonly uint[] body;
    readonly uint[] metal;
    readonly Design design;
    readonly LeafWrap leaves;
    readonly WildTreeGeometry.CrownInk crown;
    readonly int crownHeight;
    readonly FaceDecal decal;
    readonly Vector2 lidRotation;
    static readonly ConditionalWeakTable<Cutout,MachinePaint> stencils=new();

    internal readonly record struct LeafWrap(int Width,int Rear,int Front,int LeftOffset,int BottomOffset)
    {
        internal static LeafWrap From(Cutout art,Proxy p)=>new(p.Art.Width,p.Mesh!.RearDepth,
            p.Mesh.ForwardDepth,p.Art.X-art.Left,(int)p.Front-art.Y);
    }

    internal readonly record struct FaceDecal(Cutout? Paint,int Left,int Foot)
    {
        internal uint At(Vector3 local)=>Paint?.Pixel(Left+(int)MathF.Floor(local.X),
            Foot+(int)MathF.Floor(local.Y-local.Z))??0;
    }

    internal static MachinePaint From(Cutout art,Design design,LeafWrap leaves=default,FaceDecal decal=default,int opening=0)=>
        stencils.GetValue(art,texture=>new(texture,design,leaves,decal,opening));

    internal readonly record struct Handle(float Left,float Right,float Depth,float Lid,float Rise);
    internal static Handle Pull(Design design)=>design switch {
        Design.PreservesJar=>new(6.2f,9.8f,8.2f,12.5f,1.25f),
        Design.Cask=>new(5.35f,10.65f,7.55f,15.25f,1.35f),
        _=>default
    };

    internal static bool Matte(Design d)=>d is Design.Mill or Design.Textile or Design.OilMaker or
        Design.TownGrave or Design.TownGraveSide or Design.TownMarker or Design.TownTuft or Design.TownBloom;
    internal static bool Gold(Design d)=>d is Design.GoldFireBowl or Design.GoldLewis;

    internal static bool MetalTexel(Design design,int width,int x,int rise,int opening=0)
    {
        if(design==Design.MapHaleyHouse && width is 127 or 128)
        {
            // The sun occupies rows 55..70 above the base. Restrict
            // the brass finish to the disk and eight projecting rays.
            int dx=Math.Abs(x-24);
            return rise switch
            {
                55 or 70=>dx==0,
                56 or 68 or 69=>dx<=1,
                57 or 67=>dx<=1 || dx is 4 or 5,
                58 or 66=>dx<=5,
                65=>dx<=4 || x==29,
                61 or 63=>dx<=7,
                62=>dx<=7 || x==16,
                59 or 60 or 64=>dx<=4,
                _=>false
            };
        }
        if(Gold(design))return (uint)x<width && rise>0;
        if(design==Design.LightningRod)return (uint)x<width && rise>2;
        if(design==Design.HeartEffigy)return (uint)x<width && rise>0;
        if(design==Design.ArmorDisplay)return (uint)x<width && rise is >=3 and <=27;
        // The opening animation shortens the grip and finally hides
        // both feet behind the lid. The hinge plates reappear below it.
        if(design==Design.MiniShippingBin && width==16)
        {
            bool bar=x is >=6 and <=9, feet=x is 5 or 6 or 9 or 10;
            bool hinges=x is >=3 and <=5 or >=10 and <=12;
            return opening switch {
                1=>rise==20 && bar || rise==19 && feet || rise==23 && hinges,
                2=>rise==22 && bar || rise==21 && feet,
                3=>rise==26 && bar || rise==21 && hinges || rise==20 && x is 4 or 11,
                _=>rise==19 && bar || rise==18 && x is >=5 and <=10 || rise==17 && feet || rise==23 && hinges
            };
        }
        // Rise is measured from the cropped frame, including the
        // rounded two-pixel ends of the grip and the diagonal hammer.
        if(design==Design.SodaCabinet)
            return rise is 8 or 15 ? x is 11 or 12 : rise is >=9 and <=14 && x is >=10 and <=13;
        if(design==Design.Workbench)return rise switch {
            16=>x is 11 or 12,15=>x is >=10 and <=13,14=>x is >=9 and <=13,
            13=>x is >=8 and <=12,12=>x is >=8 and <=11,11=>x is 9 or 10,_=>false
        };
        if(design==Design.MiniObelisk)return rise switch {
            28 or 22=>x is >=6 and <=9,27 or 23=>x is >=5 and <=10,
            >=24 and <=26=>x is >=4 and <=11,_=>false
        };
        if(design==Design.DriedSunflowers && width is 15 or 16)
            return rise is >0 and <=14 && x is >=3 and <=12;
        // The trophy includes the blue enamel plinth and its star.
        // The fortune statue loses its first transparent column when cropped.
        if(design is Design.StardewTrophy or Design.FortuneCat && width is 15 or 16)
            return (uint)x<width && rise is >=1 and <=32;
        if(width!=16)return false;
        return design switch {
            Design.PreservesJar=>rise==22 && x is 7 or 8 ||
                rise==21 && x is >=6 and <=9 || rise==20 && x is 6 or 9,
            Design.Cask=>rise==24 && x is >=6 and <=9 || rise==23 && x is 5 or 10,
            _=>false
        };
    }

    MachinePaint(Cutout art,Design design,LeafWrap leaves,FaceDecal decal,int opening)
    {
        this.design=design;
        if(design==Design.MiniShippingBin)
        {
            float angle=NativeStorage.BinAngle(opening);
            lidRotation=new(MathF.Cos(angle),MathF.Sin(angle));
        }
        this.leaves=leaves;
        crown=art.Orchard.Authored?OrchardGeometry.Ink(art.Orchard):WildTreeGeometry.Ink(art.WildTree.Form);
        crownHeight=art.Orchard.Authored?OrchardGeometry.Height:WildTreeGeometry.Height;
        this.decal=decal;
        width=art.Width;height=art.Height;
        body=new uint[width*height];
        metal=Pull(design).Rise>0 || design==Design.MiniShippingBin?new uint[body.Length]:Array.Empty<uint>();
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            uint ink=art.Pixel(art.Left+x,art.Y-height+y);
            int i=y*width+x;
            if(metal.Length>0 && MetalTexel(design,width,x,height-y,opening))metal[i]=ink;
            else body[i]=ink;
        }
        Extend(body);
        if(metal.Length>0)Extend(metal);
    }

    void Extend(uint[] paint)
    {
        var queue=new int[paint.Length];
        int length=0;
        for(int i=0;i<paint.Length;i++)
            if(paint[i]!=0)queue[length++]=i;
        for(int i=0;i<length;i++)
        {
            int p=queue[i];
            if(p%width>0)Offer(p-1);
            if(p%width<width-1)Offer(p+1);
            if(p>=width)Offer(p-width);
            if(p<paint.Length-width)Offer(p+width);

            void Offer(int next)
            {
                if(paint[next]!=0)return;
                paint[next]=paint[p];
                queue[length++]=next;
            }
        }
    }

    bool BinGrip(Vector3 local)
    {
        if(local.X is <5 or >11)return false;
        // Undo the lid rotation before testing the two legs and bar.
        Vector3 p=local-NativeStorage.BinHinge;
        float depth=-NativeStorage.BinHinge.Y-p.Y*lidRotation.X-p.Z*lidRotation.Y;
        float height=NativeStorage.BinHinge.Z+p.Z*lidRotation.X-p.Y*lidRotation.Y;
        return depth is >=5.09f and <=6.11f && height is >11.16f and <=13.01f &&
            (height>=12.24f || local.X<=7 || local.X>=9);
    }

    internal uint Sample(Vector3 local,Vector3 normal,out bool shiny)
    {
        var pull=Pull(design);
        int x=(int)MathF.Floor(local.X),rise=-(int)MathF.Floor(local.Y-local.Z);
        shiny=Gold(design) || design==Design.HeartEffigy || design==Design.LightningRod && local.Z>2 ||
            design==Design.ArmorDisplay && MetalTexel(design,width,x,rise) ||
            design==Design.MiniShippingBin && BinGrip(local) ||
            design==Design.SodaCabinet && local.Y>-.34f && MetalTexel(design,width,x,rise) ||
            design==Design.Workbench && local.Z>10.05f && -local.Y<6.2f && MetalTexel(design,width,x,rise) ||
            design==Design.MiniObelisk && local.Z>20.1f && local.X is >=4 and <=12 ||
            design is Design.StardewTrophy or Design.FortuneCat || design==Design.DriedSunflowers && local.Z<12 || pull.Rise>0 && local.Z>pull.Lid+.09f &&
            local.X>=pull.Left-.05f && local.X<=pull.Right+.05f &&
            MathF.Abs(-local.Y-pull.Depth)<=(design==Design.Cask?.73f:.54f);

        // Only the forward fascia carries the controls and grille.
        // Newly exposed hood surfaces take paint from the near crown.
        int y=height-rise;
        if(leaves.Width>0)
        {
            // Use transverse paint around the side. A forward projection
            // of the same X would stretch one leaf through the whole crown.
            float u=local.X/leaves.Width;
            float side=Math.Clamp(MathF.Abs(normal.X)*1.45f,0,1);
            float depth=Math.Clamp((local.Y+leaves.Rear)/(leaves.Rear+leaves.Front),0,1);
            float across=normal.X<0?depth:1-depth;
            float rear=Math.Clamp(-normal.Y,0,1);
            u+=(1-2*u)*rear;
            u+=(across-u)*side;
            x=leaves.LeftOffset+(int)MathF.Floor(Math.Clamp(u,.02f,.98f)*leaves.Width);
            y+=leaves.BottomOffset;
            if(crown.Covers(local.Z))
            {
                // Give the exposed side and top a range of real foliage
                // rows, including geometry beyond the front projection.
                float stand=1-Math.Clamp((local.Z-crown.Floor)/(crown.Peak-crown.Floor),0,1);
                float upper=Math.Clamp(normal.Z,0,1);
                float t=stand+(depth-stand)*upper*.79f;
                x=width/2-16+(int)MathF.Floor(Math.Clamp(u,.04f,.96f)*32);
                y=height-crownHeight+crown.Top+(int)MathF.Floor(t*(crown.Bottom-crown.Top));
            }
        }
        if(design==Design.HeavyFurnace && normal.Y<.3f)
            x=local.X<width*.5f?2:width-3;
        if(design==Design.GeodeCrusher && normal.Y<.3f && (normal.Z<.65f || local.Z>17.65f))
            x=0;
        if(design is Design.MiniForge or Design.AutoGrabber && normal.Y<.3f && normal.Z<.65f)
            x=local.X<width*.5f?1:width-2;
        if((design is Design.Workbench or Design.MiniJukebox or Design.SolarCollector) &&
            normal.Y<.23f && normal.Z<.55f && !shiny)
            x=local.X<width*.5f?1:width-2;
        if((StandingSign.Model(design) || NativeStorage.Model(design) ||
            Builder.WorkshopModel(design)) && normal.Y<.42f && normal.Z<.55f && !shiny)
            x=local.X<width*.5f?1:width-2;
        if((PortableArcades.Model(design) || design==Design.MiniJukebox) && normal.Y<.16f && MathF.Abs(normal.Z)<.58f)
        {
            // Carry the native side paint around the cabinet at a fixed
            // height. Projecting through the case would skew the bands.
            x=normal.X<0?1:width-2;
            y=(int)MathF.Floor(height-local.Z-1.15f);
        }
        if((Builder.YardSculptureModel(design) || DisplayArt.Model(design) || OrnamentArt.Model(design)) && normal.Y<-.12f)
            x=local.X<width*.5f?1:width-2;
        if(Builder.IsScarecrow(design) && normal.Y<.22f && local.Z>5)
            x=local.X<width*.5f?2:width-3;
        if(design==Design.SingingCrystal)
        {
            // Keep the crystal color off the timber plinth, including
            // its rear face where the source projection lands higher.
            if(local.Z<=4.45f)
            {
                y=Math.Max(y,height-4);
                if(normal.Y<.25f)x=local.X<width*.5f?2:width-3;
            }
            else
            {
                x=Math.Clamp(x,4,Math.Max(4,width-5));
                y=Math.Min(y,height-7);
            }
        }
        if(design is Design.ClawedOwl or Design.PlinthOwl or Design.FortuneCat or
            Design.HeartEffigy or Design.BlessingFigure or Design.DwarfFigure &&
            normal.Y<.25f && local.Z>8)
            x=local.X<width*.5f?2:width-3;
        if(normal.Z>.57f)
        {
            if(design==Design.Dehydrator && local.Z>16)y=Math.Min(y,6);
            if(design==Design.Smoker && local.Z>17)y=Math.Min(y,4);
        }
        int i=Math.Clamp(y,0,height-1)*width+Math.Clamp(x,0,width-1);
        if(shiny && metal.Length>0)
        {
            if(metal[i]!=0)return metal[i];
            return design==Design.Cask?0xff596e7fu:0xff778272u;
        }
        uint backing=body[i]!=0?body[i]:0xff808080u;
        return decal.Paint!=null && normal.Y>.72f
            ?WorldGeometry.IconInk(backing,decal.At(local),uint.MaxValue):backing;
    }
}
