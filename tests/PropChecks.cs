using StardewPBR;
using System.Numerics;

internal static class PropChecks
{
    internal static uint[] Pixels()
    {
        var rgb=new uint[256];
        for(int y=2;y<15;y++)
        for(int x=1;x<14;x++)
            if((x-7)*(x-7)+(y-9)*(y-9)<46 && !(x<5 && y<8))
                rgb[x+y*16]=0xffbc5800u+(uint)x;
        return rgb;
    }

    public static void Run(Action<bool,string> check)
    {
        var ink=Pixels();
        var shape=PropShape.Make(Kind.Rock,ink,false)!;
        var rock=shape.Place(48,32);
        var pair=shape.Place(64,32);
        var flipped=PropShape.Make(Kind.Rock,ink,true)!.Place(48,32);
        check(ReferenceEquals(shape.At(rock).Mesh,shape.At(pair).Mesh) &&
            rock.Pixel(53,42)==pair.Pixel(69,42) && shape.At(pair).Art.X==shape.At(rock).Art.X+16,
            "separate tiles share immutable item art and triangles without moving the model");
        check(Enumerable.Range(0,256).All(i=>rock.Pixel(48+i%16,32+i/16)==ink[i] &&
            flipped.Pixel(63-i%16,32+i/16)==ink[i]),"flipped resources follow item texels and alpha");
        check(PropShape.Make(Kind.Rock,new uint[256],false)==null &&
            PropShape.Make(Kind.Twig,new uint[255],false)==null && PropShape.Make(Kind.Chest,ink,false)==null,
            "unsupported and empty art stays outside the resource layer");
        const int w=112,h=96;
        var scene=new Scene(new Frame(w,h,new byte[3*w*h],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>()));
        var sunlight=new Sunlight(scene);
        bool Equivalent(Cutout[] pose,Sky sky)
        {
            // This fixture has no static objects. The snapshot pass
            // rasterizes every placement independently.
            var exact=new float[w*h];
            var shared=new float[w*h];
            var view=new View(0,0,w,h,0,0);
            sunlight.Project(view,sky,pose,exact);
            sunlight.Project(view,sky,pose,shared,false);
            return exact.SequenceEqual(shared);
        }
        foreach(var (slot,expectedForm) in new[]{(382,ForageForm.Coal),(378,ForageForm.CopperOre),
            (334,ForageForm.Bar),(24,ForageForm.Parsnip)})
        {
            var form=ForageArt.Match($"(O){slot}",24,slot%24*16,slot/24*16);
            var exhibit=new DropGeometry.Art(ink,expectedForm).Fit(1,0,0,false)!.PlacePickup(48,32);
            var stack=new DropGeometry.Art(ink,form).Fit(1,0,0,false)!;
            var drop=stack.PlacePickup(48,32);
            var held=stack.Carry(48,15,(56,48),drop);
            var panel=scene.World.Panel(held);
            check(form==expectedForm && DropGeometry.LooseStack(form) &&
                ReferenceEquals(scene.World.Panel(exhibit).Model,panel.Model) &&
                ReferenceEquals(scene.World.Panel(drop).Model,panel.Model) &&
                held.IsCarried && held.SupportAnchor==(56,48) && held.AnchorY==51 &&
                panel.Model.Min.Z+panel.Offset.Z>DropGeometry.Clearance &&
                ReferenceEquals(held,stack.Carry(48,15,(56,48),held)) &&
                !stack.PlacePickup(48,32,previous:held).IsCarried,
                $"{form} uses one mesh for review, dropped and carried poses with separate support");
        }
        check(!DropGeometry.LooseStack(ForageForm.Daffodil) && !DropGeometry.LooseStack(ForageForm.Truffle) &&
              !DropGeometry.LooseStack(ForageForm.Twig) && !DropGeometry.LooseStack(ForageForm.IceCrate),
            "wild forage and field debris stay grounded on both the farm and review tiles");
        var dropArt=new DropGeometry.Art(ink,ForageForm.Wood);
        var falling=DropGeometry.Project(97.9f,115.8f,147,.8f,false,true,17,5,4,2);
        var shown=DropGeometry.Project(97.9f,115.8f,147,.8f,true,false,17,5,4,2);
        var shifted=DropGeometry.Project(97.9f,115.8f,147,.8f,false,true,21,9,12,6);
        check(falling==new DropGeometry.Projection(20,26,.25f,.75f,.8f,8,true) &&
              shown.Left==29 && shown.Top==36 && Math.Abs(shown.PhaseX-.85f)<.0001f &&
              Math.Abs(shown.PhaseY-.35f)<.0001f &&
              shifted==falling with {Left=12,Top=22},
            "dropping a native item keeps the viewport-snapped pose and menu centering across scene origins");
        var dropShape=dropArt.Fit(falling.Scale,falling.PhaseX,falling.PhaseY,falling.Flip)!;
        var suspended=dropShape.Place(falling.Left,falling.Top,rise:falling.Rise);
        var settled=dropShape.Place(falling.Left,falling.Top+falling.Rise);
        var hover=dropShape.PlacePickup(falling.Left,falling.Top+falling.Rise);
        var airborne=dropShape.PlacePickup(falling.Left,falling.Top,falling.Rise);
        var restPose=scene.World.Panel(settled);
        var hoverPose=scene.World.Panel(hover);
        check(hover.SupportAnchor==(settled.AnchorX,settled.AnchorY) && airborne.SupportAnchor==hover.SupportAnchor &&
              airborne.AnchorY==hover.AnchorY && hover.AnchorY==settled.Y+3 &&
              ReferenceEquals(hover,dropShape.PlacePickup(falling.Left,falling.Top+falling.Rise,previous:hover)),
            "a hovering drop follows its bounce, holds the native landing tile and reuses the stationary pose");
        check(ReferenceEquals(restPose.Model,hoverPose.Model) &&
              hoverPose.Offset-restPose.Offset==new Vector3(0,3,3) &&
              Math.Abs(hoverPose.Model.Min.Z+hoverPose.Offset.Z-3)<.001f &&
              Enumerable.Range(0,hover.Width*hover.Height).All(i=>{
                  int x=hover.Left+i%hover.Width,y=hover.Y-hover.Height+i/hover.Width;
                  return hover.Pixel(x,y)==settled.Pixel(x,y) && (!hover.Covers(x,y) ||
                      Math.Abs(scene.Pick(x,y,new[]{hover}).Point.Z-scene.Pick(x,y,new[]{settled}).Point.Z-3)<.012f);
              }),
            "the shared light mesh and every picked texel rise three pixels along the view ray without shifting the image");
        bool CoversDrop(int x,int y)
        {
            int u=(int)MathF.Floor((x+.5f-falling.PhaseX)/falling.Scale);
            int v=(int)MathF.Floor((y+.5f-falling.PhaseY)/falling.Scale);
            return (uint)u<16 && (uint)v<16 &&
                suspended.Pixel(falling.Left+x,falling.Top+y)==ink[v*16+15-u] ||
                ((uint)u>=16 || (uint)v>=16) && !suspended.Covers(falling.Left+x,falling.Top+y);
        }
        check(dropShape.NativeContacts && Enumerable.Range(0,256).All(i=>CoversDrop(i%16,i/16)) &&
              suspended.AnchorY==settled.AnchorY &&
              Enumerable.Range(0,suspended.Width*suspended.Height).All(i=>
              {
                  int x=suspended.Left+i%suspended.Width,y=suspended.Y-suspended.Height+i/suspended.Width;
                  return !suspended.Covers(x,y) || Math.Abs(scene.Pick(x,y,new[]{suspended}).Point.Z-
                      scene.Pick(x,y+falling.Rise,new[]{settled}).Point.Z-falling.Rise)<.012f;
              }),
            "an airborne pickup retains its scaled paint and lifts geometry without moving the resting anchor");
        var dropLayer=new ObjectSheets();
        dropLayer.Replace(new[]{suspended});
        var dropView=new View(0,0,w,h,0,0);
        var dropSky=Sky.At(427,1100,1220,0,0);
        var airShadow=new float[w*h];var restShadow=new float[w*h];var noDropShadow=new float[w*h];
        sunlight.Project(dropView,dropSky,dropLayer.Include(Array.Empty<Cutout>()),airShadow);
        sunlight.Project(dropView,dropSky,new[]{settled},restShadow);
        dropLayer.Replace(Array.Empty<Cutout>());
        sunlight.Project(dropView,dropSky,dropLayer.Include(Array.Empty<Cutout>()),noDropShadow);
        var noObjects=new float[w*h];
        sunlight.Project(dropView,dropSky,Array.Empty<Cutout>(),noObjects);
        check(!airShadow.SequenceEqual(restShadow) && !airShadow.SequenceEqual(noDropShadow) &&
              noDropShadow.SequenceEqual(noObjects),
            "a falling pickup moves its cast shadow and removal restores the original ground lighting");

        var chipInk=new uint[256];
        chipInk[1]=chipInk[16]=chipInk[17]=chipInk[18]=chipInk[33]=0xff45565au;
        var coalChip=new DropGeometry.Art(chipInk,ForageForm.None,ResourceChip.Frame(4)).Fit(.5f,0,0,false)!;
        var timberChip=new DropGeometry.Art(ink,ForageForm.None,ResourceChip.Frame(35)).Fit(1,.25f,.75f,false)!;
        check(coalChip.NativeContacts && coalChip.Top<1 && timberChip.NativeContacts && timberChip.Top>2 &&
              coalChip.Form==Form.Stone && timberChip.Form==Form.Branch &&
              ResourceChip.Frame(8)==ChipForm.None && ResourceChip.Frame(27)==ChipForm.None &&
              ResourceChip.Frame(37)==ChipForm.None,
            "tiny coal keeps a point-sampled contact while real timber forks and decorative flecks remain distinct");

        var shortPlant=IndoorPlantLayout.Match("(F)1362","TileSheets/furniture",32,288,672,16,16);
        var longCactus=IndoorPlantLayout.Match("(F)984","TileSheets/furniture",32,384,480,16,48);
        var cactusInk=new uint[16*48];
        for(int y=2;y<46;y++)
        for(int x=y<39?5:2;x<(y<39?10:14);x++)cactusInk[y*16+x]=0xff36764au;
        var cactusPlant=IndoorPlantGeometry.Placeable(longCactus!.Value,cactusInk)!;
        var upright=cactusPlant.Place(46,20);
        var onStand=cactusPlant.Place(46,20,rise:12);
        var cactusFaces=cactusPlant.At(upright).Mesh!.WorldFaces;
        check(shortPlant?.Vessel==PlantVessel.Bowl &&
              IndoorPlantLayout.Match("(F)1362","TileSheets/furniture_2",32,288,672,16,16)==null &&
              IndoorPlantLayout.Match("(F)984","TileSheets/furniture",32,400,480,16,48)==null &&
              cactusPlant.NativeContacts && cactusPlant.Top>30 &&
              cactusFaces.Any(f=>f.A.Z==0) &&
              cactusFaces.Where(f=>f.A.Z>30).Average(f=>f.A.Y)>-6 &&
              Math.Abs(scene.Pick(52,28,new[]{onStand}).Point.Z-scene.Pick(52,28,new[]{upright}).Point.Z-12)<.012f,
            "native potted cacti keep a vertical stem, seated pot and the same painted contacts on a table");

        var foliageMask=new byte[16*32];
        for(int y=1;y<32;y++)Array.Fill(foliageMask,(byte)1,16*y+(y<22?1:3),y<22?14:10);
        var leafy=IndoorPlantGeometry.Fit(IndoorPlantLayout.Stock("(F)1376")!.Value,foliageMask);
        check(leafy.ForwardDepth==0 && leafy.RearDepth<=16 &&
            leafy.WorldFaces.Any(f=>f.A.Z==0) && leafy.WorldFaces.All(f=>f.A.Y<=0 && f.B.Y<=0 && f.C.Y<=0),
            "the pot and broad leaves fit the last native floor tile without entering the south wall");
        var cactusFrames=new IndoorCactusFrames(17,9,14);
        var cactusAtlas=new uint[IndoorCactusFrames.Atlas*IndoorCactusFrames.Atlas];
        for(int row=6;row<16;row++)
        for(int col=5;col<11;col++)cactusAtlas[(32+row)*IndoorCactusFrames.Atlas+16+col]=0xff6ccd70u;
        for(int row=0;row<14;row++)
        for(int col=5;col<11;col++)cactusAtlas[(64+row)*IndoorCactusFrames.Atlas+16+col]=0xff479352u;
        for(int row=4;row<14;row++)
        for(int col=1;col<14;col++)cactusAtlas[(112+row)*IndoorCactusFrames.Atlas+96+col]=0xff4277a0u;
        var cactusLayers=cactusFrames.Paint(cactusAtlas);
        var cactusLayout=cactusFrames.Layout();
        var layeredCactus=IndoorPlantGeometry.Placeable(cactusLayout,cactusLayers)!;
        var tablePose=TabletopPlacement.At(192,192,false,0,0,12,16,furniture:true);
        int cactusX=tablePose.Left+IndoorCactusFrames.Left,cactusY=tablePose.Top+IndoorCactusFrames.Top;
        var cactusFloor=layeredCactus.Place(cactusX,cactusY);
        var cactusTable=layeredCactus.Place(cactusX,cactusY,rise:tablePose.AnchorY-tablePose.Top-16);
        var crownOnTable=scene.Pick(cactusX+5,cactusY+8,new[]{cactusTable});
        var crownOnFloor=scene.Pick(cactusX+5,cactusY+8,new[]{cactusFloor});
        check(cactusFrames.Valid && !(cactusFrames with {Body=24}).Valid &&
              IndoorCactusFrames.Matches(@"tilesheets\FreeCactuses",128,128) &&
              !IndoorCactusFrames.Matches("TileSheets/furniture",128,128) &&
              cactusLayout.Vessel==PlantVessel.PlanterBox && layeredCactus.NativeContacts &&
              cactusLayers[8*IndoorCactusFrames.Width+5]==0xff6ccd70u &&
              cactusLayers[19*IndoorCactusFrames.Width+5]==0xff479352u &&
              cactusLayers[34*IndoorCactusFrames.Width+3]==0xff4277a0u &&
              crownOnTable.Owner==-1 && crownOnFloor.Owner==-1 &&
              Math.Abs(crownOnTable.Point.Z-crownOnFloor.Point.Z-12)<.012f,
            "randomized cactus layers keep their native offsets and rise together on a table");

        check(SaplingFrame.ForStage(0)==new SaplingFrame(32,128,16) &&
            SaplingFrame.ForStage(1)==new SaplingFrame(0,128,16) &&
            SaplingFrame.ForStage(2)==new SaplingFrame(16,128,16) &&
            SaplingFrame.ForStage(3)==new SaplingFrame(0,96,32) &&
            SaplingFrame.ForStage(4)==SaplingFrame.ForStage(3),
            "young wild trees select the native seed, sprout and juvenile growth frames");
        check(SaplingFrame.ForStage(5)==null && SaplingFrame.ForStage(-1)==null &&
            PropShape.Make(Kind.Seedling,new uint[16*24],false)==null,
            "mature crowns and unexpected frames stay on the forest path");
        var saplingInk=ink.Concat(ink).ToArray();
        var shortTree=PropShape.Make(Kind.Seedling,ink,false)!.Place(32,32);
        var sapling=PropShape.Make(Kind.Seedling,saplingInk,true)!;
        var taller=sapling.Place(32,16);
        check(taller.Y==shortTree.Y && taller.Top>shortTree.Top &&
            Enumerable.Range(0,saplingInk.Length).All(i=>taller.Pixel(47-i%16,16+i/16)==saplingInk[i]),
            "the taller mirrored tree keeps its roots and the holes in the juvenile crown");
        check(Equivalent(new[]{shortTree,sapling.Place(48,16),sapling.Place(80,-9)},Sky.At(427,1100,1220,0,0)),"young tree shadows match the full projection through growth and clipping");
        var tuft=PropShape.Make(Kind.Brush,ink,true)!;
        var twig=PropShape.Make(Kind.Twig,ink,false)!;
        var mixed=new[]{rock,pair,flipped,shape.Place(0,0),tuft.Place(34,21),tuft.Place(33,21),
            twig.Place(80,40),twig.Place(96,80),shape.Place(48,40)};
        var dawn=Sky.At(427,1100,1220,0,0);
        check(Enumerable.Range(0,15).All(x=>PropShape.CropTexel(x,7,true)==(int)(.001f+x*(14.998f/15)) &&
            PropShape.CropTexel(14-x,7,true,true)==(int)(14.999f-x*(14.998f/15))),
            "odd-width grass UVs mirror around their centre without a one-texel seam");
        var grassArt=new uint[15*20];
        for(int y=1;y<20;y++)
        for(int x=0;x<15;x++)
            if(y>16 || (x+y)%4<2)grassArt[x+y*15]=0xff009100u+(uint)(x+16*y);
        var pasture=PropShape.Make(Kind.Grass,grassArt,false)!;
        var stem=pasture.Place(18,36);
        var backwardGrass=PropShape.Make(Kind.Grass,grassArt,true)!.Place(18,36);
        check(Enumerable.Range(0,300).All(i=>stem.Pixel(18+i%15,36+i/15)==grassArt[i] &&
            backwardGrass.Pixel(32-i%15,36+i/15)==grassArt[i]),"native 15 by 20 grass frames keep forks and mirrored edge pixels");
        check(ReferenceEquals(stem,pasture.Place(18,36,stem)) && pasture.Place(19,36,stem)!=stem &&
            pasture.Place(18,35,stem)!=stem && pasture.Place(18,36,backwardGrass)!=backwardGrass,
            "grazing retains unchanged blades without moving or repainting published ones");
        check(PropShape.Make(Kind.Grass,new uint[16*20],false)==null && pasture.Form==Form.Shrub,
            "native grass volume rejects wider decorative frames");
        check(Equivalent(new[]{stem,backwardGrass,pasture.Place(18,38)},dawn) &&
              Equivalent(new[]{backwardGrass},dawn),"clipped grass shadows track both full and partially cut patches");
        check(Equivalent(mixed,dawn) && Equivalent(mixed.Reverse().ToArray(),dawn) &&
              Equivalent(new[]{pair},dawn) && Equivalent(Array.Empty<Cutout>(),dawn),
            "overlapping and clipped resource shadows match independent projection after removal");
        check(Enumerable.Range(0,36).All(i=>Equivalent(mixed,Sky.At(330+i*39,1100,1220,.2f,0))),
            "moving sun and moon change the shadow templates without rounding or stale penumbrae");
        var variants=Enumerable.Range(0,103).Select(i=>PropShape.Make(Kind.Rock,ink,i%2==0)!
            .Place(28+i%5*10,28+i%4*10)).ToArray();
        check(Equivalent(variants,dawn) && Equivalent(mixed,dawn),
            "extra art variants beyond the bounded shadow cache retain their full silhouette");
        var ocean=ForageArt.Match("(O)394",24,10*16,16*16);
        var conch=PropShape.Make(Kind.Prop,Enumerable.Repeat(0xff6583bdu,256).ToArray(),false,forage:ocean)!;
        var lip=new Vector3(10.75f,-1.72f,3.48f);
        var axis=Vector3.Normalize(new Vector3(3.42f,-5.72f,5.3f)-lip);
        check(ForageArt.Match("(O)394",8,10*16,16*16)==ForageForm.None &&
              ForageArt.Match("(O)393",24,10*16,16*16)==ForageForm.None && conch.NativeContacts &&
              !conch.Blocks(lip-axis*1.1f,axis*4.8f) && conch.Blocks(lip-axis*1.1f,axis*7),
            "the stock conch keeps an open mouth and a solid enclosure further inside");

        const int mushroomSlot=281;
        var nativeMushroom=ForageArt.Match("(O)281",24,mushroomSlot%24*16,mushroomSlot/24*16);
        var warmInk=Enumerable.Repeat(0xff638fafu,256).ToArray();
        var chanterelle=PropShape.Make(Kind.Prop,warmInk,false,forage:nativeMushroom)!;
        var morel=PropShape.Make(Kind.Prop,warmInk,false,forage:ForageArt.Item("(O)257"))!;
        check(nativeMushroom==ForageForm.Chanterelle && morel.Top>chanterelle.Top+2 &&
              ForageArt.Match("(O)281",24,mushroomSlot%24*16+1,mushroomSlot/24*16)==ForageForm.None &&
              !chanterelle.Blocks(new(4,-8,2.2f),new(0,7,0)) && chanterelle.Blocks(new(4,-8,7.05f),new(0,7,0)),
            "wild mushrooms retain distinct cap heights and light passes below the flared chanterelle cap");
        check(ForageArt.Item("(O)430")==ForageForm.Truffle && ForageArt.Item("(BC)430")==ForageForm.None &&
              ForageArt.Surface(ForageForm.Holly)==Form.Shrub && ForageArt.Surface(ForageForm.Grape)==Form.Stone,
            "native picked foliage, fruit and truffles retain their own physical forms");

        var beach=new ObjectSheets();
        var emptyActors=Array.Empty<Cutout>();
        beach.Replace(new[]{conch.Place(48,32)});
        var onSand=beach.Include(emptyActors);
        var solidShadow=new float[w*h];
        var clearShadow=new float[w*h];
        var bareShadow=new float[w*h];
        var beachView=new View(0,0,w,h,0,0);
        sunlight.Project(beachView,dawn,onSand,solidShadow);
        beach.Replace(Array.Empty<Cutout>());
        sunlight.Project(beachView,dawn,beach.Include(emptyActors),clearShadow);
        sunlight.Project(beachView,dawn,emptyActors,bareShadow);
        check(Equivalent(onSand,dawn) && !solidShadow.SequenceEqual(bareShadow) && clearShadow.SequenceEqual(bareShadow),
            "collecting a shell removes the cast shadow with its geometry");

        const int twigSlot=294;
        var nativeTwig=ForageArt.Match("(O)294",24,twigSlot%24*16,twigSlot/24*16);
        var forkInk=new uint[256];
        for(int row=2;row<15;row++)
        {
            forkInk[row*16+16-row]=0xff204987u;
            forkInk[row*16+17-row]=0x99204987u;
        }
        var nativeFork=PropShape.Make(Kind.Twig,forkInk,false,forage:nativeTwig)!;
        var branch=nativeFork.Place(32,32);
        var mirroredBranch=PropShape.Make(Kind.Twig,forkInk,true,forage:nativeTwig)!.Place(32,32);
        check(nativeTwig==ForageForm.Twig && nativeFork.NativeContacts && nativeFork.Form==Form.Branch &&
              ForageArt.Item("(O)295")==ForageForm.ForkedTwig &&
              Enumerable.Range(2,13).All(row=>branch.Covers(48-row,32+row) &&
                  !branch.Covers(49-row,32+row) && mirroredBranch.Covers(31+row,32+row) &&
                  scene.Pick(48-row,32+row,new[]{branch}).Owner==-1),
            "native twigs keep rounded branch volume and exclude translucent ground paint in each orientation");

        var yard=new ObjectSheets();
        var lump=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)330"))!.Place(48,32);
        yard.Replace(new[]{branch,lump});
        sunlight.Project(beachView,dawn,yard.Include(emptyActors),solidShadow);
        yard.Replace(new[]{lump});
        sunlight.Project(beachView,dawn,yard.Include(emptyActors),clearShadow);
        sunlight.Project(beachView,dawn,new[]{lump},bareShadow);
        check(!solidShadow.SequenceEqual(clearShadow) && clearShadow.SequenceEqual(bareShadow) &&
            ForageArt.Surface(ForageArt.Item("(O)709"))==Form.Branch && ForageArt.Item("(O)92")==ForageForm.Sap,
            "removing a native twig clears its shadow while the neighboring raw material retains its volume");

        var bareHead=IrrigationArt.Style("(O)645",null);
        var tankHead=IrrigationArt.Style("(O)645","(O)913");
        var nozzleHead=IrrigationArt.Style("(O)621","(O)915");
        check(bareHead.Base==Design.IridiumSprinkler && tankHead.Model==Design.EnrichedIridiumSprinkler &&
              nozzleHead.Model==Design.NozzleQualitySprinkler &&
              IrrigationArt.MountFrame(tankHead,24,914%24*16,914/24*16) &&
              !IrrigationArt.MountFrame(tankHead,24,913%24*16,913/24*16) &&
              !IrrigationArt.Style("(O)645","(O)91").Native,
            "native sprinklers accept only their mounted adapter frames");
        var baseInk=Enumerable.Repeat(0xff676361u,256).ToArray();
        var tankInk=new uint[256];
        for(int row=0;row<9;row++)
        for(int x=4;x<12;x++)tankInk[row*16+x]=0xffa65d3c;
        var assembled=IrrigationArt.Paint(tankHead,baseInk,tankInk);
        var bareFixture=IrrigationArt.Fit(bareHead,false,baseInk,Array.Empty<uint>())!;
        var tankFixture=IrrigationArt.Fit(tankHead,true,baseInk,tankInk)!;
        var beforeMount=bareFixture.Place(52,36);
        var afterMount=tankFixture.Place(52,36-tankHead.Lift);
        check(assembled.Length==16*21 && assembled[4]==tankInk[4] &&
            assembled[20*16+8]==baseInk[15*16+8] && beforeMount.Y==afterMount.Y &&
            afterMount.Pixel(56,31)==tankInk[4] && beforeMount.Covers(59,51) && afterMount.Covers(59,51) &&
            tankFixture.Top>bareFixture.Top+2,
            "installing an enricher adds a raised casing while the original tile foot stays planted");
        var waterFixtures=new ObjectSheets();
        waterFixtures.Replace(new[]{afterMount});
        sunlight.Project(beachView,dawn,waterFixtures.Include(emptyActors),solidShadow);
        waterFixtures.Replace(new[]{beforeMount});
        sunlight.Project(beachView,dawn,waterFixtures.Include(emptyActors),clearShadow);
        sunlight.Project(beachView,dawn,new[]{beforeMount},bareShadow);
        check(!solidShadow.SequenceEqual(bareShadow) && clearShadow.SequenceEqual(bareShadow),
            "removing an irrigation attachment restores the original sprinkler shadow");

        var cutGem=ForageArt.Match("(O)60",24,12*16,2*16);
        var prism=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)74"))!;
        var greenGem=PropShape.Make(Kind.Prop,ink,false,forage:cutGem)!;
        var diamond=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)72"))!;
        check(cutGem==ForageForm.Emerald && greenGem.NativeContacts && prism.NativeContacts &&
              greenGem.Top<diamond.Top && diamond.Top<prism.Top &&
              ForageArt.Match("(O)60",24,13*16,2*16)==ForageForm.None,
            "native gems retain their distinct cut depths and require the matching source frame");
        var quartzVolume=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)80"))!;
        var quartzMesh=quartzVolume.At(quartzVolume.Place(0,0)).Mesh!;
        var frozenGeode=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)536"))!;
        var caveGeode=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)535"))!;
        check(quartzMesh.WorldFaces.Any(f=>f.A.Z>6.8f && f.B.Z>6.8f) &&
              quartzMesh.WorldFaces.Any(f=>f.A.Z==0) &&
              caveGeode.Top>frozenGeode.Top && frozenGeode.NativeContacts && caveGeode.NativeContacts,
            "quartz has separate raised tips and the frozen geode tapers above its planted foot");

        var copperBar=ForageArt.Match("(O)334",24,334%24*16,334/24*16);
        var bronze=PropShape.Make(Kind.Prop,ink,false,forage:copperBar)!;
        var refined=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)338"))!;
        var barBody=bronze.At(bronze.Place(0,0)).Mesh!;
        var points=barBody.WorldFaces.SelectMany(f=>new[]{f.A,f.B,f.C}).ToArray();
        check(copperBar==ForageForm.Bar && ForageArt.Item("(O)335")==copperBar &&
              ForageArt.Item("(O)336")==copperBar && refined.Top<bronze.Top &&
              points.MinBy(p=>p.X).Y>points.MaxBy(p=>p.X).Y+2 &&
              barBody.WorldFaces.Count(f=>f.Normal.Z>.98f)>=8 &&
              points.Any(p=>p.Z==0),
            "matched metal bars share a grounded diagonal mold while refined quartz stays narrow");
        var cinder=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)848"))!;
        var ore=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)386"))!;
        check(cinder.Top>ore.Top+2.8f && ore.Top>=5.6f && cinder.NativeContacts && ore.NativeContacts,
            "cinder shards have tall separate plates above the smaller iridium ore grains");

        var standardEgg=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)176"))!;
        var largeEgg=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)182"))!;
        var dinoEgg=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)107"))!;
        check(ForageArt.Item("(O)180")==ForageForm.Egg && ForageArt.Item("(O)174")==ForageForm.LargeEgg &&
              standardEgg.Top<largeEgg.Top && largeEgg.Top<dinoEgg.Top &&
              dinoEgg.At(dinoEgg.Place(0,0)).Mesh!.WorldFaces.Any(f=>f.A.Z==0),
            "native egg variants keep their individual proportions and grounded bottoms");

        var jug=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)438"))!;
        var alongY=new Vector3(0,48,0);
        check(jug.Top>10 && !jug.Blocks(new Vector3(2.5f,-24,4.3f),alongY) &&
              jug.Blocks(new Vector3(3.5f,-24,5.7f),alongY) &&
              jug.Blocks(new Vector3(8.5f,-24,4.3f),alongY),
            "large goat milk blocks light at its handle rim and jug but leaves a path through the loop");

        var featherInk=new uint[256];
        for(int i=2;i<13;i++)featherInk[i*16+12-i]=0xff569236;
        var feather=PropShape.Make(Kind.Prop,featherInk,false,forage:ForageForm.DuckFeather)!;
        var featherBody=feather.At(feather.Place(0,0)).Mesh!;
        var cloth=PropShape.Make(Kind.Prop,ink,false,forage:ForageForm.Cloth)!;
        check(feather.NativeContacts && feather.Form==Form.Shrub && cloth.Top>4 &&
              featherBody.WorldFaces.Length>0 && feather.Height(6,4)>0 && !feather.Place(0,0).Covers(8,5),
            "duck feather follows the thin native vane and folded cloth has a raised roll");

        var mayo=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)306"))!;
        var dinosaurMayo=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)807"))!;
        var caviarCup=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)445"))!;
        var inside=caviarCup.At(caviarCup.Place(0,0)).Mesh!.WorldFaces;
        check(ForageArt.Match("(O)807",24,807%24*16,807/24*16)==ForageForm.DinosaurMayo &&
              dinosaurMayo.Top>mayo.Top &&
              inside.Any(f=>f.Normal.Z>.99f && f.A.Z==6.58f && f.B.Z==f.A.Z && f.C.Z==f.A.Z) &&
              inside.Any(f=>f.A.Z>7.65f && f.B.Z>7.65f),
            "preserves keep their lid dimensions and caviar has a bed below the open rim");

        var wedge=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)424"))!;
        var cheeseWheel=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)426"))!;
        var cheese=wedge.At(wedge.Place(0,0)).Mesh!;
        var wheel=cheeseWheel.At(cheeseWheel.Place(0,0)).Mesh!;
        check(cheese.WorldFaces.Any(f=>f.Normal.Z>.75f && f.A.Z>1 && f.C.Z-f.A.Z>2) &&
              cheese.WorldFaces.Any(f=>f.A.Z==0) && wheel.WorldFaces.Length>cheese.WorldFaces.Length,
            "the diagonal cheese wedge has a sloping cut plane and the goat cheese has a rounded rind");

        var wine=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)348"))!;
        var cookingOil=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)247"))!;
        var laidBottle=wine.At(wine.Place(0,0)).Mesh!;
        var beer=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)346"))!;
        var coffee=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)395"))!;
        check(wine.Top<cookingOil.Top*.65f && wine.NativeContacts &&
              laidBottle.WorldFaces.Min(f=>MathF.Min(f.A.Z,MathF.Min(f.B.Z,f.C.Z)))<.035f &&
              beer.At(beer.Place(0,0)).Mesh!.WorldFaces.Length>coffee.At(coffee.Place(0,0)).Mesh!.WorldFaces.Length,
            "wine lies across its heel, oil stands upright, and the mug has separate foam");

        var carrot=ForageArt.Match("(O)Carrot",8,0,160,secondary:true);
        var rawCarrot=PropShape.Make(Kind.Prop,ink,false,forage:carrot)!;
        var beet=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)284"))!;
        var broccoli=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)Broccoli"))!;
        var branches=broccoli.At(broccoli.Place(0,0)).Mesh!;
        check(carrot==ForageForm.Carrot && rawCarrot.NativeContacts && beet.NativeContacts &&
              ForageArt.Match("(O)Carrot",24,0,160)==ForageForm.None &&
              ForageArt.Match("(O)Carrot",8,16,160,secondary:true)==ForageForm.None &&
              ForageArt.Match("(O)80",8,0,160,secondary:true)==ForageForm.None,
            "the modern carrot binds only its authenticated secondary atlas slot");

        check(branches.WorldFaces.Any(f=>f.A.Z==0 && f.B.Z==0) &&
              branches.WorldFaces.Any(f=>f.A.Z>8 && f.B.Z>8) &&
              !broccoli.Blocks(new Vector3(4.5f,-20,1.0f),new Vector3(0,40,0)) &&
              broccoli.Blocks(new Vector3(7.5f,-20,1.0f),new Vector3(0,40,0)),
            "broccoli crowns stay above the floor with a rooted stalk and clear space beside it");

        var star=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)268"))!;
        var fruit=star.At(star.Place(0,0)).Mesh!.WorldFaces;
        var pumpkin=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)276"))!;
        var pumpkinArt=pumpkin.At(pumpkin.Place(0,0));
        var ribs=pumpkinArt.Mesh!.WorldFaces;
        int ring=0;
        for(int i=0;i<10;i++)
        {
            float a=i*MathF.Tau/10;
            if(ribs.Any(f=>MathF.Abs(f.A.Z-2.51f)<.001f &&
                MathF.Abs(pumpkinArt.Art.X+f.A.X-(7.98f+6.37f*1.074f*MathF.Cos(a)))<.001f))ring++;
        }
        check(fruit.Any(f=>f.Normal.Y>.99f && f.A.Z>4 && f.B.Z>4 && f.C.Z>8) &&
              fruit.Any(f=>MathF.Abs(f.A.Z)<.001f) && ring==10,
            "the starfruit has a seated five-point cross section and the pumpkin has ten rounded ribs");

        var pine=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)832"))!;
        var tropical=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)91"))!;
        var arc=tropical.At(tropical.Place(0,0)).Mesh!.WorldFaces;
        check(pine.Top>tropical.Top+4 && arc.All(f=>f.A.Z>=-.001f && f.B.Z>=-.001f && f.C.Z>=-.001f) &&
              ForageArt.Match("(O)Powdermelon",8,3*16,10*16,secondary:true)==ForageForm.Powdermelon,
            "pineapple leaves rise above the low ground-seated banana and modern melon uses its own art");

        var markerInk=new uint[17*16];
        markerInk[7*17+8]=0xff373e3a;
        markerInk[6*17+8]=0xff37593a;
        markerInk[5*17+8]=0xff378052;
        markerInk[4*17+9]=0xff37aa84;
        var sprout=GroundMarker.Fit(NativeProp.SeedSpot,17,false,markerInk)!;
        var reversed=GroundMarker.Fit(NativeProp.SeedSpot,17,true,markerInk)!.Place(16,16);
        var sproutMesh=sprout.At(sprout.Place(0,0)).Mesh!;
        check(GroundMarker.Match(true,160+3*16,0,17,16)==NativeProp.SeedSpot &&
              GroundMarker.Match(false,368,32,16,16)==NativeProp.Worms &&
              GroundMarker.Match(true,160+4*16,0,17,16)==NativeProp.None &&
              sprout.Height(8,7)==0 && sprout.Height(8,6)>0 &&
              reversed.Covers(16+7,16+4) && sproutMesh.NativeContacts &&
              sproutMesh.WorldFaces.Any(f=>!f.CastsShadow && f.A.Z==0 && f.Normal==Vector3.UnitZ),
            "native marker phases mirror the sprout and keep soil paint flat and out of the shadow mesh");

        var fertilizer=ForageArt.Item("(O)368");
        var carton=PropShape.Make(Kind.Prop,ink,false,forage:fertilizer)!;
        var soilBag=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)370"))!;
        var flatPackage=carton.At(carton.Place(0,0)).Mesh!.WorldFaces;
        var acorn=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)309"))!;
        var mapleSeed=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)310"))!;
        check(ForageArt.Item("(O)369")==fertilizer && ForageArt.Item("(O)919")==fertilizer &&
              carton.NativeContacts && soilBag.Depth>carton.Depth &&
              flatPackage.Count(f=>f.Normal.Z>.99f && f.A.Z>9 && f.B.Z==f.A.Z && f.C.Z==f.A.Z)==2 &&
              acorn.Top>mapleSeed.Top*2,
            "fertilizer grades share the folded carton while retaining soil is deeper and maple seed lies low");
        var blueGrass=ForageArt.Match("(O)BlueGrassStarter",8,112,272,secondary:true);
        var longGrass=PropShape.Make(Kind.Prop,ink,false,forage:blueGrass)!;
        check(blueGrass==ForageArt.Item("(O)297") && longGrass.NativeContacts &&
              ForageArt.Match("(O)BlueGrassStarter",24,112,272)==ForageForm.None &&
              ForageArt.Item("(O)MysticTreeSeed")==ForageForm.MysticTreeSeed,
            "blue and ordinary grass share a rooted starter profile but use their own atlas frames");

        var packet=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)472"))!;
        var sack=PropShape.Make(Kind.Prop,ink,false,forage:ForageArt.Item("(O)CarrotSeeds"))!;
        var roughBag=sack.At(sack.Place(0,0)).Mesh!.WorldFaces;
        check(ForageArt.Item("(O)482")==ForageForm.SeedEnvelope && ForageArt.Item("(O)300")==ForageForm.Amaranth &&
              ForageArt.Match("(O)CarrotSeeds",8,64,160,secondary:true)==ForageForm.BurlapSeedBag &&
              ForageArt.Match("(O)CarrotSeeds",24,64,160)==ForageForm.None &&
              sack.Depth>packet.Depth && roughBag.Any(f=>f.A.Z==0),
            "native paper envelopes stay narrow while tied seed sacks fill a grounded volume");
        var seedArt=Enumerable.Repeat(0xff74a14eu,256).ToArray();
        var beanStarter=PropShape.Make(Kind.Prop,seedArt,false,forage:ForageArt.Item("(O)473"))!;
        check(beanStarter.Top>11 &&
              beanStarter.Blocks(new Vector3(3.5f,-24,9),new Vector3(0,48,0)) &&
              !beanStarter.Blocks(new Vector3(8.5f,-24,9),new Vector3(0,48,0)),
            "a trellis starter has a separate high stake with open space over the pouch");

        var relicInk=Enumerable.Repeat(0xff634229u,256).ToArray();
        var urn=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)100"))!;
        var amphora=urn.At(urn.Place(0,0)).Mesh!;
        float topRim=amphora.Column(10,amphora.RearDepth-3);
        check(ForageArt.Item("(O)96")==ForageArt.Item("(O)99") && urn.NativeContacts &&
              amphora.WorldFaces.Any(f=>f.A.Z>7.70f) && amphora.WorldFaces.Any(f=>f.A.Z==6.76f) &&
              amphora.Column(8,amphora.RearDepth-3)<topRim &&
              amphora.WorldFaces.Any(f=>f.A.Z==0),
            "the stock amphora has a chipped mouth, a recessed interior and a seated foot");

        var plate=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)108"))!;
        var helmet=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)121"))!;
        check(plate.Top<3 && helmet.Top>plate.Top*3 && helmet.NativeContacts &&
              !helmet.Blocks(new Vector3(8.5f,1,2.35f),new Vector3(0,-4.20f,0)) &&
              helmet.Blocks(new Vector3(8.5f,1,5.12f),new Vector3(0,-5.10f,0)),
            "the artifact disc lies flat and helmet rays clear the open visor but stop at the dome");

        var cog=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)112"))!;
        var cogMesh=cog.At(cog.Place(0,0)).Mesh!;
        int middle=cogMesh.RearDepth-5;
        var shaft=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)105"))!;
        var cutWood=shaft.At(shaft.Place(0,0)).Mesh!.WorldFaces;
        var ancientSeed=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)114"))!;
        check(cogMesh.Column(8,middle)==0 && cogMesh.Column(11,middle)>1 &&
              shaft.Form==Form.Branch && cutWood.Min(f=>MathF.Min(f.A.Z,MathF.Min(f.B.Z,f.C.Z)))>=0 &&
              cutWood.Any(f=>f.A.Z==0 || f.B.Z==0 || f.C.Z==0) && ancientSeed.Top<1.5f,
            "rusted cog has an open bore, the wooden fork seats on the ground, and the tiny seed stays low");

        var skull=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)581"))!;
        var fossils=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)588"))!;
        var bone=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)580"))!;
        var boneFaces=bone.At(bone.Place(0,0)).Mesh!.WorldFaces;
        check(ForageArt.Item("(O)589")==ForageForm.Trilobite && skull.Top>fossils.Top*2 &&
              skull.NativeContacts && fossils.NativeContacts &&
              boneFaces.All(f=>f.A.Z>=0 && f.B.Z>=0 && f.C.Z>=0) &&
              boneFaces.Any(f=>f.A.Z==0 || f.B.Z==0 || f.C.Z==0),
            "fossil marks stay shallow on their slab while bones keep physically seated joints and crania");

        var tunaForm=ForageArt.Match("(O)130",24,10*16,5*16);
        var goby=ForageArt.Match("(O)Goby",8,7*16,16*16,secondary:true);
        var tuna=PropShape.Make(Kind.Prop,relicInk,false,forage:tunaForm)!;
        var flatFish=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)267"))!;
        var puffer=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)128"))!;
        check(tunaForm==ForageForm.StreamFish && goby==ForageForm.NarrowFish &&
              ForageArt.Match("(O)Goby",8,6*16,16*16,secondary:true)==ForageForm.None &&
              ForageArt.Match("(O)130",24,9*16,5*16)==ForageForm.None &&
              tuna.NativeContacts && flatFish.Top<tuna.Top*.84f && puffer.Top>tuna.Top,
            "native fish authenticate both atlas frames and keep flat bodies distinct from rounded fish");

        var fins=tuna.At(tuna.Place(0,0)).Mesh!.WorldFaces;
        var reversedTuna=PropShape.Make(Kind.Prop,relicInk,true,forage:tunaForm)!;
        var reversedFins=reversedTuna.At(reversedTuna.Place(0,0)).Mesh!.WorldFaces;
        check(fins.Length==reversedFins.Length &&
              fins.Zip(reversedFins).All(f=>Math.Abs(f.First.A.X+f.Second.A.X-16)<.001f &&
                    Math.Abs(f.First.A.Y-f.Second.A.Y)<.001f && Math.Abs(f.First.A.Z-f.Second.A.Z)<.001f) &&
              fins.All(f=>f.A.Z>=-.001f && f.B.Z>=-.001f && f.C.Z>=-.001f) &&
              fins.Any(f=>Math.Abs(f.A.Z)<.001f && f.Normal.Z<0),
            "fish fins and tail mirror as physical pieces and the belly sits on the support");

        var curvedEel=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)148"))!;
        var stingray=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)836"))!;
        var octopus=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)149"))!;
        var eelSolid=curvedEel.At(curvedEel.Place(0,0)).Mesh!;
        check(ForageArt.Item("(O)162")==ForageForm.LavaEel && ForageArt.Item("(O)836")==ForageForm.Stingray &&
              curvedEel.NativeContacts && stingray.NativeContacts && stingray.Top<octopus.Top*.55f &&
              eelSolid.WorldFaces.Any(f=>f.Normal.X>.8f) && eelSolid.WorldFaces.Any(f=>f.Normal.X<-.8f) &&
              eelSolid.WorldFaces.Any(f=>Math.Abs(f.A.Z)<.001f),
            "curved eels keep both flanks seated and the ray is flatter than a rounded mantle");

        var shades=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)170"))!;
        var brokenDisc=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)171"))!;
        var colaCan=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)167"))!;
        var glassesMesh=shades.At(shades.Place(0,0)).Mesh!;
        check(shades.Top<2 && brokenDisc.Top<2 && colaCan.Top>8 &&
              glassesMesh.WorldFaces.Any(f=>!f.CastsShadow) && glassesMesh.WorldFaces.Any(f=>f.CastsShadow),
            "broken glasses keep light through lens remnants and a disk stays thin beside the upright can");
        var riverForm=ForageArt.Match("(O)RiverJelly",8,4*16,16*16,secondary:true);
        var jelly=PropShape.Make(Kind.Prop,relicInk,false,forage:riverForm)!;
        var gel=jelly.At(jelly.Place(0,0)).Mesh!.WorldFaces;
        check(riverForm==ForageForm.RiverJelly &&
              ForageArt.Match("(O)RiverJelly",8,5*16,16*16,secondary:true)==ForageForm.None &&
              gel.Any(f=>!f.CastsShadow && f.A.Z>5) && gel.Any(f=>f.CastsShadow && f.A.Z==0),
            "native river jelly uses its own frame and only its seated center casts a hard shadow");

        var friedEgg=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)194"))!;
        var pancakes=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)211"))!;
        var sushi=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)228"))!;
        var omeletMesh=friedEgg.At(friedEgg.Place(0,0)).Mesh!;
        var rolls=sushi.At(sushi.Place(0,0)).Mesh!;
        check(friedEgg.NativeContacts && pancakes.Top>friedEgg.Top+1.5f &&
              omeletMesh.WorldFaces.Any(f=>f.A.Z==0) &&
              omeletMesh.WorldFaces.Any(f=>Math.Abs(f.A.Z-1.34f)<.001f),
            "the egg, plate well and stacked pancakes retain separate heights above their support");
        check(sushi.NativeContacts && Enumerable.Range(0,rolls.Depth).All(row=>rolls.Column(8,row)==0) &&
              Enumerable.Range(0,rolls.Depth).Any(row=>rolls.Column(6,row)>1 && rolls.Column(10,row)>1),
            "individual maki rolls leave the empty center free for light");

        var soup=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)199"))!;
        var riceBowl=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)232"))!;
        var broth=soup.At(soup.Place(0,0)).Mesh!.WorldFaces;
        check(broth.Any(f=>Math.Abs(f.A.Z-4.53f)<.001f && Math.Abs(f.B.Z-f.A.Z)<.001f &&
                  Math.Abs(f.C.Z-f.A.Z)<.001f && f.Normal.Z>.99f) && soup.Top>5.7f &&
              riceBowl.Top>soup.Top+1.3f &&
              ForageArt.Match("(O)MossSoup",8,0,18*16,secondary:true)==ForageForm.MossSoup,
            "a bowl has a level interior below its rim and the pudding spoon rises independently");

        var cocktail=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)733"))!;
        var cocktailMesh=cocktail.At(cocktail.Place(0,0)).Mesh!;
        bool ClearsStem(int x,int d)=>cocktailMesh.Column(x,d)>4 &&
            !cocktailMesh.BlocksColumn(x,d,1.05f,2.2f) && cocktailMesh.BlocksColumn(x,d,4.0f,5.0f);
        check(Enumerable.Range(0,cocktailMesh.Width*cocktailMesh.Depth).Any(i=>
                ClearsStem(i%cocktailMesh.Width,i/cocktailMesh.Width)),
            "the stemmed serving bowl casts above an open space beside its raised pedestal");

        var tortilla=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)229"))!;
        var burger=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)241"))!;
        var iceCream=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)233"))!;
        var burgerFaces=burger.At(burger.Place(0,0)).Mesh!.WorldFaces;
        check(tortilla.NativeContacts && tortilla.Top<1.1f && burger.Top>8 &&
              burgerFaces.Any(f=>Math.Abs(f.A.Z-1.94f)<.001f) &&
              burgerFaces.Any(f=>Math.Abs(f.A.Z-4.45f)<.001f) && iceCream.Top>burger.Top,
            "paper-thin tortilla, burger fillings and stacked ice cream keep distinct physical heights");
        var elixir=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)773"))!;
        var elixirGlass=elixir.At(elixir.Place(0,0)).Mesh!.WorldFaces;
        check(ForageArt.Item("(O)253")==ForageForm.Espresso &&
              elixirGlass.Any(f=>!f.CastsShadow && f.A.Z>8) &&
              elixirGlass.Any(f=>f.CastsShadow && f.A.Z==0) && elixir.Top>9,
            "the elixir bottle's glass transmits light while the liquid and stopper retain a physical shape");

        var slate=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)576"))!;
        var obsidian=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)575"))!;
        var starShards=ForageArt.Match("(O)578",24,2*16,24*16);
        var starCluster=PropShape.Make(Kind.Prop,relicInk,false,forage:starShards)!;
        check(starShards==ForageForm.StarShards && ForageArt.Item("(O)538")==ForageForm.Alamite &&
              ForageArt.Match("(O)578",24,1*16,24*16)==ForageForm.None &&
              slate.NativeContacts && obsidian.Top>slate.Top+2 && starCluster.Top>obsidian.Top,
            "native specimen slots distinguish flat slate, upright obsidian and a tall cluster of shards");

        var exposed=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)555"))!;
        var specimen=exposed.At(exposed.Place(0,0)).Mesh!.WorldFaces;
        check(specimen.Any(f=>f.A.Z==0 && f.Normal.Z<0) &&
              specimen.Any(f=>Math.Abs(f.A.Z-2.90f)<.001f && f.Normal.Z>.99f) &&
              specimen.Any(f=>f.A.Z>4.5f),
            "the cut specimen retains a grounded outer stone and a recess below its exposed rim");

        var loop=new List<Facet>();
        PickupVessel.Loop(loop,new(8,-4,1),new(3,0,0),new(0,2,0),.72f);
        var eyelet=new Structure(loop.ToArray(),16,16,10,separateShadowParts:true);
        check(eyelet.Column(8,6)==0 && eyelet.Column(10,6)>1 &&
              eyelet.WorldFaces.Any(f=>f.Normal.Z>.88f) &&
              eyelet.WorldFaces.Any(f=>f.Normal.Z<-.88f),
            "a fitted tackle eyelet has physical upper and lower surfaces around an open hole");

        var trap=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)694"))!;
        var trapBody=trap.At(trap.Place(0,0)).Mesh!;
        bool ClearTrap(int x,int d)=>trapBody.Column(x,d)>4.5f &&
            !trapBody.BlocksColumn(x,d,2.0f,3.4f) && trapBody.BlocksColumn(x,d,.2f,.7f);
        check(ForageArt.Match("(O)SonarBobber",8,0,7*16,secondary:true)==ForageForm.SonarBobber &&
              ForageArt.Match("(O)SonarBobber",8,16,7*16,secondary:true)==ForageForm.None &&
              Enumerable.Range(0,trapBody.Width*trapBody.Depth).Any(i=>ClearTrap(i%trapBody.Width,i/trapBody.Width)),
            "native sonar art requires its own frame and the trap's uprights keep the channel clear");

        var potBody=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)461"))!;
        var potShell=potBody.At(potBody.Place(0,0)).Mesh!;
        int potCenter=potShell.RearDepth-3;
        check(potBody.NativeContacts && potShell.Column(8,potCenter)<3 &&
              Enumerable.Range(0,potShell.Width).Any(x=>potShell.Column(x,potCenter)>7.5f) &&
              ForageArt.Match("(O)TentKit",8,3*16,7*16,secondary:true)==ForageForm.TentKit &&
              ForageArt.Item("(O)925")==ForageForm.None,
            "the ordinary pot has a recessed center and blank craft art does not produce a volume");

        var jack=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)746"))!;
        var jackRind=jack.At(jack.Place(0,0)).Mesh!;
        check(jack.NativeContacts && jackRind.WorldFaces.Length<1200 &&
              !jack.Blocks(new Vector3(8.5f,4,2.24f),new Vector3(0,-5,0)) &&
              jack.Blocks(new Vector3(8.5f,4,5.0f),new Vector3(0,-5,0)),
            "a ray enters the lantern's carved mouth while the solid rind above it blocks light");

        var basket=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)790"))!;
        var basketMesh=basket.At(basket.Place(0,0)).Mesh!;
        int opening=basketMesh.RearDepth-3;
        check(basket.NativeContacts && basketMesh.Column(8,opening)<2 &&
              Enumerable.Range(0,basketMesh.Width).Any(x=>basketMesh.Column(x,opening)>6) &&
              ForageArt.Match("(O)788",24,20*16,32*16)==ForageForm.LostAxe,
            "the native lost tools use their exact frame and the basket retains an open woven rim");

        var stocklist=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)897"))!;
        var prize=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)876"))!;
        var ectoplasm=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)875"))!;
        var vapor=ectoplasm.At(ectoplasm.Place(0,0)).Mesh!.WorldFaces;
        check(stocklist.Top<2 && prize.Top>8 &&
              vapor.Any(f=>!f.CastsShadow && f.A.Z>4) && vapor.Any(f=>f.CastsShadow && f.A.Z<.9f),
            "flat quest papers, a sealed jar and translucent ectoplasm retain different shadow volumes");

        var wineFrame=ForageArt.Match("(O)348",8,3*16,15*16,secondary:true);
        var pickleFrame=ForageArt.Match("(O)342",8,0,16*16,secondary:true);
        var jarInk=new[]{0xff204080u,0x00000000u,0xff804020u};
        var dyeInk=new[]{0x80808080u,0xff804020u,0x00000000u};
        var tinted=new[]{0xff804020u};
        TabletopPlacement.Tint(jarInk,dyeInk,0xff4080ffu);
        TabletopPlacement.Tint(tinted,ReadOnlySpan<uint>.Empty,0xff4080ffu);
        check(wineFrame==ForageForm.Wine && pickleFrame==ForageForm.Pickles &&
              ForageArt.Match("(O)348",8,4*16,15*16,secondary:true)==ForageForm.None &&
              ForageArt.Match("(O)344",8,2*16,16*16,secondary:true)==ForageForm.Jelly &&
              ForageArt.Match("(O)350",8,5*16,15*16,secondary:true)==ForageForm.Juice &&
              jarInk.SequenceEqual(new[]{0xff3060c0u,0xff202020u,0xff804020u}) && tinted[0]==0xff202020u,
            "native colorable preserves use their secondary sprite and compose their dye without losing the base");

        uint[] smokedInk={0xff986432u,0,0xff283c90u};
        TabletopPlacement.Tint(smokedInk,smokedInk,TabletopPlacement.SmokeTint);
        check(TabletopPlacement.SmokedParent("145")=="(O)145" &&
              TabletopPlacement.SmokedParent("(O)Goby")=="(O)Goby" &&
              TabletopPlacement.SmokedParent("(R)145")==null && TabletopPlacement.SmokedParent("168")==null &&
              TabletopPlacement.SmokedParent(null)==null &&
              smokedInk.SequenceEqual(new[]{0xff412f1du,0u,0xff111c55u}),
            "smoked fish keep the parent silhouette and overlay the native glaze on that same frame");

        var service=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)341"))!;
        var token=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)GoldCoin"))!;
        var serviceFaces=service.At(service.Place(0,0)).Mesh!.WorldFaces;
        check(service.NativeContacts && service.Top>5.5f && serviceFaces.Any(f=>f.A.Z==0) &&
              serviceFaces.Any(f=>Math.Abs(f.A.Z-.64f)<.001f) && token.Top<1.25f &&
              ForageArt.Match("(O)DriedFruit",8,0,8*16,secondary:true)==ForageForm.DriedFruit &&
              ForageArt.Match("(O)DriedFruit",8,16,8*16,secondary:true)==ForageForm.None,
            "native trade items distinguish flat tokens, a seated tea tray and its raised vessels");

        var cutFlowers=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)458"))!;
        var wilted=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)277"))!;
        var teaLeaves=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)815"))!;
        var bokChoy=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)278"))!;
        check(cutFlowers.NativeContacts && cutFlowers.Top>wilted.Top+2 &&
              teaLeaves.Form==Form.Shrub && bokChoy.Top>teaLeaves.Top+1 &&
              Enumerable.Range(628,6).Concat(new[]{69,835}).All(id=>ForageArt.Item($"(O){id}")==ForageForm.FruitSaplingBag),
            "loose flowers, leaves and orchard saplings use their own native rooted shapes");

        var paper=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)79"))!;
        var hardback=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)Book_PriceCatalogue"))!;
        check(paper.NativeContacts && hardback.NativeContacts && paper.Top<1.25f && hardback.Top>3 &&
              hardback.At(hardback.Place(0,0)).Mesh!.WorldFaces.Any(f=>Math.Abs(f.A.Z-2.88f)<.01f) &&
              ForageArt.Match("(O)Book_PriceCatalogue",8,2*16,14*16,secondary:true)==ForageForm.ReferenceBook &&
              ForageArt.Match("(O)Book_PriceCatalogue",8,3*16,14*16,secondary:true)==ForageForm.None,
            "native book frames seat thick sewn bindings and loose paper at different heights");

        var fossilRibs=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)824"))!;
        var dragonTooth=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)852"))!;
        var boneChip=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)881"))!;
        var ribFaces=fossilRibs.At(fossilRibs.Place(0,0)).Mesh!.WorldFaces;
        check(Enumerable.Range(820,9).All(id=>ForageArt.Item($"(O){id}")!=ForageForm.None) &&
              fossilRibs.NativeContacts && ribFaces.Any(f=>f.A.Z==0) &&
              ribFaces.Any(f=>f.A.Z>2 && Math.Abs(f.Normal.Y)>.3f) &&
              dragonTooth.Top>boneChip.Top+3 && boneChip.Top<2.5f,
            "island finds retain rounded rib sections while a bone fragment sits lower than the tooth");

        var pearl=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)797"))!;
        var wing=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)767"))!;
        var egg=PropShape.Make(Kind.Prop,relicInk,false,forage:ForageArt.Item("(O)413"))!;
        check(pearl.NativeContacts && wing.NativeContacts && wing.Top<pearl.Top/2 && egg.Top>pearl.Top &&
              ForageArt.Item("(O)439")==ForageForm.SlimeEgg &&
              ForageArt.Item("(O)857")==ForageForm.TigerSlimeEgg &&
              ForageArt.Match("(O)CalicoEgg",8,7*16,0,secondary:true)==ForageForm.CalicoEgg &&
              ForageArt.Match("(O)FarAwayStone",8,16,0,secondary:true)==ForageForm.None,
            "native valuables distinguish rounded eggs and pearls, low wing membranes and correct atlas frames");

        var layer=new ObjectSheets();
        layer.Replace(new[]{rock});
        var actors=Array.Empty<Cutout>();
        var placed=layer.Include(actors);
        var live=new Lighting(scene);
        var window=new LightWindow(w,h){View=new View(0,0,w,h,28,38),Actors=actors};
        live.RenderLive(window);
        var baseScale=window.Scale.ToArray();
        var baseGlow=window.Emit.ToArray();
        var coverage=new ActorCoverage(scene);
        var projector=OrbitLens.FromGame(w,h,Vector2.Zero,new(55,42,4));
        var buffer=new uint[w*h];
        var ground=Survey.Prepare(scene);
        var survey=new Survey(w,h,new(0,45),false,buffer,lens:projector,mesh:ground);
        check(Enumerable.Range(0,16).Select(x=>PropShape.CropTexel(x,8,true)).SequenceEqual(
                new[]{0,1,2,3,4,5,6,7,8,8,9,10,11,12,13,14}) &&
            Enumerable.Range(0,16).Select(x=>PropShape.CropTexel(15-x,8,true,true)).SequenceEqual(
                new[]{15,14,13,12,11,10,9,8,8,7,6,5,4,3,2,1}),
            "half-pixel crop draws follow the atlas inset on both orientations");
        check(Enumerable.Range(0,32).All(y=>PropShape.CropTexel(y,16,false)==y &&
            PropShape.CropTexel(y,16,true)==(int)(.001f+y*(31.998f/32))),
            "seed offsets preserve the native centre and last row");
        var stalk=new uint[512];
        for(int row=2;row<30;row++)
        {
            stalk[row*16+7]=0xff00aa44;
            if(row%5<=2)
                for(int u=3;u<=10;u++)stalk[row*16+u]=0xff44aa99;
        }
        check(PropShape.Make(Kind.Plant,ink,false)==null && PropShape.Make(Kind.Brush,stalk,false)==null &&
            PropShape.Make(Kind.Trellis,new uint[512],false)==null,"crop and resource frame sizes are bounded independently");
        var potInk=new uint[512];
        for(int i=16*11;i<16*31;i++)potInk[i]=0xff325aa0;
        var pot=PlacedShape.Machine(Design.GardenPlanter,potInk)!.Place(48,24);
        var seedInk=new uint[512];
        for(int y=19;y<27;y++)
        for(int x=5;x<=8;x++)seedInk[y*16+x]=0xff50991a;
        var seed=PropShape.Make(Kind.Plant,seedInk,false)!;
        var lowSeed=seed.Place(48,18);
        var potSeed=PlacedShape.OnPotSoil(seed,pot,48,18);
        check(lowSeed.Left==potSeed.Left && lowSeed.Y==potSeed.Y && lowSeed.Pixel(54,38)==potSeed.Pixel(54,38) &&
            potSeed.LocalHeight(54,38)==lowSeed.LocalHeight(54,38)+PlacedShape.PotSoilHeight,
            "potted crop rises from recessed soil without shifting its native pixels");
        var terraces=new TileInfo[w*h/256];
        terraces[3*(w/16)+3]=new(false,SurfaceZ:24,Walkable:true);
        var ledgeScene=new Scene(scene.Frame with {Tiles=terraces});
        check(ledgeScene.ActorSupport(potSeed)==ledgeScene.ActorSupport(pot) &&
            ledgeScene.ActorSupport(potSeed)==24 && ledgeScene.ActorSupport(lowSeed)==0,
            "potted crop takes the planter footing when its own painted base crosses a terrain edge");
        var together=new[]{pot,potSeed};
        var afterHarvest=new[]{pot};
        var leaves=ledgeScene.Pick(54,38,together);
        check(leaves.Owner==-2 && leaves.Point.Z>24+PlacedShape.PotSoilHeight &&
            ledgeScene.Pick(54,38,afterHarvest).Owner!=-2 && Equivalent(together,dawn) &&
            Equivalent(afterHarvest,dawn),
            "harvesting removes the raised crop and its shadow while keeping the same clay planter");
        check(TeaBush.Frame(0,256,16,32)==TeaForm.Shoot && TeaBush.Frame(16,288,16,32)==TeaForm.Young &&
            TeaBush.Frame(32,256,16,32)==TeaForm.Mature && TeaBush.Frame(112,256,16,32)==TeaForm.Flush &&
            TeaBush.Frame(112,288,16,32)==TeaForm.Dormant && TeaBush.Frame(0,224,16,32)==TeaForm.None,
            "tea pose selection follows the native seasonal growth rows");
        var summerTea=TeaBush.Fit(TeaForm.Flush,stalk,false)!;
        var winterTea=TeaBush.Fit(TeaForm.Dormant,stalk,true)!;
        var foliage=PlacedShape.OnPotSoil(summerTea,pot,48,18);
        var forks=PlacedShape.OnPotSoil(winterTea,pot,48,18);
        check(Enumerable.Range(0,512).All(i=>foliage.Pixel(48+i%16,18+i/16)==stalk[i] &&
              forks.Pixel(63-i%16,18+i/16)==stalk[i]) &&
              summerTea.At(foliage).Mesh!.WorldFaces.Length>winterTea.At(forks).Mesh!.WorldFaces.Length &&
              winterTea.At(forks).Mesh!.WorldFaces.Any(f=>f.A.Z==0 && f.B.Z==0 && f.C.Z==0),
            "seasonal tea preserves the mirrored paint while swapping round leaves for rooted forks");
        check(ShrubGeometry.Frame(0,128,48,48).Form==ShrubForm.Broad &&
            ShrubGeometry.Frame(32,0,32,48).Form==ShrubForm.Berry &&
            ShrubGeometry.Frame(64,0,32,48).Form==ShrubForm.Pointed &&
            ShrubGeometry.Frame(32,320,32,32).Form==ShrubForm.Walnut &&
            !ShrubGeometry.Frame(64,320,32,32).Authored,
            "the bush atlas separates berry shrubs, rounded crowns, and open fans without using its matte cells");
        var woodlandInk=new byte[32*32];
        for(int y=2;y<32;y++)
        for(int x=0;x<32;x++)
            if(y>25?x is >=13 and <19:(x-16)*(x-16)+(y-14)*(y-14)<13*13)
                woodlandInk[y*32+x]=1;
        var berry=ShrubGeometry.Build(new(ShrubForm.Berry),32,32,woodlandInk,false);
        var fan=ShrubGeometry.Build(new(ShrubForm.Pointed),32,32,woodlandInk,true);
        check(berry.NativeContacts && fan.NativeContacts &&
            Enumerable.Range(0,woodlandInk.Length).All(i=>
                berry.Hit(i%32,i/32,out _,out _)==(woodlandInk[i]!=0) &&
                fan.Hit(i%32,i/32,out _,out _)==(woodlandInk[i]!=0)) &&
            berry.WorldFaces.Any(f=>f.A.Z==0 && f.B.Z==0 && f.C.Z==0) &&
            fan.WorldFaces.Any(f=>f.A.Z==0 && f.B.Z==0 && f.C.Z==0) &&
            berry.Depth!=fan.Depth,
            "round bush and pointed leaves preserve native coverage with different rooted physical volumes");
        var vine=PropShape.Make(Kind.Trellis,stalk,true)!;
        var leaf=vine.Place(48,32);
        var tiles=new TileInfo[w*h/256];
        var owner=new int[w*h];
        for(int y=64;y<h;y++)
        for(int x=48;x<80;x++)
        {
            tiles[y/16*(w/16)+x/16]=new(true,WaterZ:x<64?-8:-18);
            owner[y*w+x]=1;
        }
        var bank=new Scene(new Frame(w,h,new byte[3*w*h],owner,
            new[]{new Sprite(Kind.Ground,0,0,w,h),new Sprite(Kind.Water,48,64,32,h-64)},
            Array.Empty<Vector2>(),Tiles:tiles));
        var mirrors=new Dictionary<int,Reflections.ActorSample>();
        var expected=new Dictionary<int,Reflections.ActorSample>();
        var field=Enumerable.Range(-1,17).SelectMany(k=>Enumerable.Range(0,10)
            .Select(n=>vine.Place(k*8,n*10-18))).ToArray();
        foreach(var a in field)
        {
            float baseZ=bank.Terrain!.Support(a.AnchorX,a.AnchorY);
            foreach(var (left,right,v) in a.Rows())
            for(int x=Math.Max(0,left);x<Math.Min(w,right);x++)
            {
                int y=a.Y-1-v;
                float z=a.LocalHeight(x,y)+baseZ;
                foreach(int plane in new[]{-8,-18})
                {
                    if(!WaterSurface.TryMirror(new Vector3(x+.5f,y+.5f+z,z),plane,out float mirror))continue;
                    int i=(int)MathF.Floor(mirror)*w+x;
                    if((uint)i>=w*h || !bank.Water!.Receiver(i) || bank.Height[i]!=plane)continue;
                    int scenery=bank.Water.Source(i);
                    if((scenery<0 || scenery/w<=y) && (!expected.TryGetValue(i,out var near) || near.SourceRow<=y))
                        expected[i]=new(y,a.Pixel(x,y));
                }
            }
        }
        bank.Water!.UpdateActors(field,mirrors);
        check(expected.Count>0 && expected.Count==mirrors.Count && expected.All(kv=>mirrors.GetValueOrDefault(kv.Key)==kv.Value),
            "culling dry plants preserves exact reflections at two water levels, including clipped stems");
        check(!bank.Water.CanReflect(vine.Place(0,25),0) && bank.Water.CanReflect(leaf,0),
            "inland props skip the water projection while near-bank leaves remain eligible");
        Cutout Post(int x,int y,bool gate=false)
        {
            var cell=new FenceCell(-1,x,y,Links.West|Links.East,gate,false,0xff9a7553u);
            return new GateBody(cell,false,false).Silhouette(cell);
        }
        var border=new[]{Post(8,48),Post(56,42),Post(72,42,true)};
        bank.Water.UpdateActors(border,mirrors);
        check(!bank.Water.CanReflect(border[0],0) && bank.Water.CanReflect(border[1],0) &&
            bank.Water.CanReflect(border[2],0) && mirrors.Keys.Any(i=>i%w<64) && mirrors.Keys.Any(i=>i%w>=64),
            "fences inland skip projection and elevated timbers still reach both water planes");
        check(Enumerable.Range(0,512).All(i=>leaf.Pixel(63-i%16,32+i/16)==stalk[i]),
            "the trellis preserves its whole 16 by 32 frame and mirrored leaf gaps");
        check(Equivalent(new[]{leaf,vine.Place(32,32),vine.Place(16,-14)},dawn),
            "shared and clipped trellis shadows agree with an independent projection");
        foreach(var kind in new[]{Kind.Rock,Kind.Twig,Kind.Brush,Kind.Plant,Kind.Trellis})
        {
            bool crop=kind is Kind.Plant or Kind.Trellis;
            var s=PropShape.Make(kind,crop?stalk:ink,false)!;
            var a=s.Place(48,32);
            var pose=new[]{a};
            coverage.Build(window.View,pose);
            survey.Draw(scene,pose);
            bool match=true;
            for(int y=32;y<(crop?64:48);y++)
            for(int x=48;x<64;x++)
            {
                int i=y*w+x;
                var pick=scene.Pick(x,y,pose);
                int span=4;
                var sample=FocusView.Sample(scene,pose,x*4,y*4,ref span);
                var hit=survey.SurfaceAt(x,y);
                if(hit==null || Math.Abs(hit.Value.Z-pick.Point.Z)>.002f ||
                    Math.Abs(sample.Height-pick.Point.Z)>.0001f || coverage.Owners[i]!=pick.Owner ||
                    (a.Covers(x,y) && (pick.Form!=s.Form || pick.Normal.LengthSquared()<.98f)))match=false;
            }
            check(match,$"{kind} depth agrees across orbit, lighting, aperture and cursor through transparent holes");
        }

        var rays=new ActorRays(scene,placed);
        Vector3 src=new(38.5f,43.5f,.5f),dir=new(32,0,0);
        check(rays.Blocked(src,dir) && !rays.Blocked(src,dir,ActorRays.Owner(0)) &&
            !rays.Blocked(src+Vector3.UnitZ*24,dir),
            "a horizontal ray hits the volume, skips itself and clears the roof");
        var more=Enumerable.Range(0,40).Select(i=>shape.Place(80,10+i)).Prepend(rock).ToArray();
        check(new ActorRays(scene,more).Blocked(src,dir),"a dense ray index includes the recessed side of a resource");
        var mask=new float[w*h];
        rock.Project(mask,w,h,36,43,10,120,0);
        check(mask.Any(v=>v>.5f) && Enumerable.Range(32,16).Count(y=>Enumerable.Range(y*w,w).Any(k=>mask[k]>0))>2,
            "a sideways lantern casts a volumetric footprint");

        var oblique=new Survey(w,h,new(110,32),false,buffer,lens:projector,mesh:ground);
        oblique.Draw(scene,actors);
        var baseline=buffer.ToArray();
        oblique.Draw(scene,placed);
        live.ComposeLive(window,placed);
        check(!buffer.SequenceEqual(baseline) && !window.Scale.SequenceEqual(baseScale),
            "inserting a resource changes the cached orbit and live view");
        layer.Replace(Array.Empty<Cutout>());
        var removed=layer.Include(actors);
        oblique.Draw(scene,removed);
        live.ComposeLive(window,removed);
        check(buffer.SequenceEqual(baseline) && window.Scale.SequenceEqual(baseScale) &&
            window.Emit.SequenceEqual(baseGlow) && scene.Pick(55,42,removed).Owner==0 &&
            !new ActorRays(scene,removed).Blocked(src,dir) && scene.Frame.Owner.All(v=>v==0),
            "breaking the rock restores the floor, cursor, light and shadow with the same terrain");
        layer.Replace(new[]{leaf});
        var ripe=layer.Include(actors);
        live.ComposeLive(window,ripe);
        oblique.Draw(scene,ripe);
        check(!buffer.SequenceEqual(baseline) && !window.Scale.SequenceEqual(baseScale),
            "a mature crop participates in the same lighting and orbit scene");
        layer.Replace(Array.Empty<Cutout>());
        live.ComposeLive(window,layer.Include(actors));
        oblique.Draw(scene,layer.Include(actors));
        check(window.Scale.SequenceEqual(baseScale) && window.Emit.SequenceEqual(baseGlow) &&
            buffer.SequenceEqual(baseline) && ripe.Single()==leaf && scene.Frame.Owner.All(v=>v==0),
            "harvest restores open soil without disturbing the earlier crop pose");
        layer.Replace(new[]{flipped});
        check(layer.Include(actors).Single()==flipped && placed.Single()==rock && removed.Length==0,
            "replacement on the same tile cannot mutate an in-flight pose");
    }
}
