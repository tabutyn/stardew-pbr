namespace StardewPBR;

// The game supplies the current frame and flip for each rotation. Fit
// once per variant, then translate the same shape for each instance.
internal static class FurnitureShape
{
    internal static PropShape? Cushions(UpholsteryArt source,int footprint)
    {
        int w=source.Width,h=source.Height;
        var paint=new Cutout(w/2,h,w,h);
        var mask=new byte[w*h];
        int covered=0;
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            if(!source.Painted(x,y))continue;
            paint.Paint(x,y,source.Ink(x,y));
            mask[y*w+x]=1;
            covered++;
        }
        if(covered==0)return null;
        var art=new Sprite(Kind.Furniture,0,0,w,h,h,footprint,Design.FurnitureSofa,Turn:source.Turn);
        if(Builder.FitUpholstery(source,mask) is not { } mesh)return null;
        return new(paint,new Proxy(art,Form.Box,h,mesh.RearDepth,mesh),upholstery:source);
    }

    internal static PropShape? Make(Design design,int depth,int turn,int width,int height,bool flip,
        ReadOnlySpan<uint> pixels)
    {
        if(width is <2 or >128 || height is <2 or >128 || pixels.Length!=width*height ||
            depth<=0 || !Builder.FurnitureModel(design))return null;
        return PlacedShape.Fit(Kind.Furniture,design,depth,turn,width,height,flip,pixels);
    }
}

// The painted front and the full physical solid share one frame. Machine
// bodies keep the designed back, feet and overhangs at oblique angles.
internal static class PlacedShape
{
    // The fitted stock pot has a recessed soil plane at 7.12 source pixels.
    internal const int PotSoilHeight=7;

    internal static Cutout OnPotSoil(PropShape shape,Cutout pot,int left,int top)=>
        shape.Place(left,top,rise:PotSoilHeight,support:(pot.AnchorX,pot.AnchorY));

    internal static PropShape? Machine(Design design,ReadOnlySpan<uint> pixels)
    {
        if(pixels.Length!=16*32 || design==Design.None)return null;
        Kind kind=design switch {
            Design.Keg or Design.Drum or Design.Jar or Design.Kiln or Design.Furnace or
            Design.StandardFurnace or Design.HeavyFurnace or Design.PreservesJar or Design.Cask or Design.FiringKiln or
            Design.MayonnaiseMachine or Design.OilMaker or Design.SlimeIncubator or Design.OstrichIncubator=>Kind.Drum,
            _=>Kind.Machine
        };
        return Fit(kind,design,0,0,16,32,false,pixels);
    }

    internal static PropShape? Fit(Kind kind,Design design,int depth,int turn,int width,int height,bool flip,
        ReadOnlySpan<uint> pixels)
    {
        int l=width,r=0,t=height,b=0;
        bool capsule=CapsuleArt.Model(design) && width==16 && height==32;
        bool planter=PlanterArt.Model(design) && width==16 && height==32;
        bool mineProp=MinePropArt.Model(design);
        bool opaqueOnly=Builder.OpaqueCraftable(design);
        bool Covered(int y,uint ink)=>capsule?CapsuleArt.Solid(ink):
            mineProp?MinePropArt.Solid((byte)(ink>>24)):opaqueOnly?ink>>24==255:
            ink>>24>=128 && (!StandingSign.Model(design) || !StandingSign.FootPaint(y,ink));
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x++)
        {
            int u=flip?width-1-x:x;
            uint color=pixels[y*width+u];
            if(!Covered(y,color))continue;
            l=Math.Min(l,x);r=Math.Max(r,x+1);
            t=Math.Min(t,y);b=Math.Max(b,y+1);
        }
        if(r-l<2 || b-t<2)return null;
        if(capsule || planter || DisplayArt.Sloth(design) || NativeUtilityFixtures.Model(design) || CurioFigures.Model(design) || design is Design.CrabPot or Design.Bonfire){l=t=0;r=width;b=height;}
        int w=r-l,h=b-t;
        // The bowl's placement tile includes empty space behind its rim.
        if(design==Design.DecorativeBowl)depth=Math.Clamp(h/2,2,Math.Max(2,w));
        if(design==Design.BigChest && h>27)design=Design.Chest;
        var sprite=new Sprite(kind,l,t,w,h,kind==Kind.Furniture?height:b,depth,design,Turn:turn);
        var proxy=Proxy.Build(new[]{sprite})[0];
        if(proxy.Mesh is not { } template)return null;
        var art=new Cutout(l+w/2,b,w,h);
        var mask=new byte[w*h];
        for(int y=t;y<b;y++)
        for(int x=l;x<r;x++)
        {
            uint pixel=pixels[y*width+(flip?width-1-x:x)];
            if(!Covered(y,pixel))continue;
            mask[(y-t)*w+x-l]=1;
            art.Paint(x,y,pixel|0xff000000u);
        }
        var mesh=SpriteSkin.FitReviewSolid(design,template,mask) ?? Builder.FitLeafRuns(sprite,mask,art) ?? Builder.FitMeasuredFurniture(sprite,template,mask,art) ??
            SpriteSkin.Shape(template,mask,false,
            preserveSolid:kind!=Kind.Furniture || design is Design.FurnitureTable or Design.DecorativeBowl || Builder.TableModel(design),
            forwardPaint:IrrigationArt.BaseModel(design)?template.ForwardDepth:0,minimumHeight:Builder.CraftableContactMinimum(design),
            measuredContacts:Builder.AuthoredCraftablePaint(design) || IrrigationArt.BaseModel(design) || design==Design.BigChest);
        return new(art,proxy with {Mesh=mesh},foliage:planter);
    }
}
