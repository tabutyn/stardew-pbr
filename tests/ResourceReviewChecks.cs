using System.Numerics;
using StardewPBR;

internal static class ResourceReviewChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var grain=new uint[256];
        for(int row=0;row<16;row++)
        for(int x=0;x<16;x++)grain[row*16+x]=0xff303030u+(uint)((x+row)*0x030303);
        var rock=PropShape.Make(Kind.Rock,grain,false)!;
        var rockPose=rock.Place(20,20);
        check(rock.HasRelief && Enumerable.Range(0,256).Count(i=>{
            int x=i%16+20,y=i/16+20;
            var face=rockPose.LocalNormal(x,y);
            var shade=rockPose.ShadingNormal(x,y,new Reconstruction(true),face);
            return Vector3.Distance(shade,face)>.01f && Math.Abs(shade.Length()-1)<.001f;
        })>60,"stone highlights perturb the shading normal without changing the collision plane");
        var main=PropShape.Make(Kind.Twig,grain,false,forage:ForageForm.Twig)!.Place(0,0);
        var fork=PropShape.Make(Kind.Twig,grain,false,forage:ForageForm.ForkedTwig)!.Place(0,0);
        check(main.LocalHeight(8,9)>2 && fork.LocalHeight(4,12)>.6f && fork.LocalHeight(9,9)>2,
            "the thick diagonal shaft and the second twig's low branch each have independent raised bark");
        var pixels=PropChecks.Pixels();
        pixels[1+8*16]=0xff706867;pixels[8+8*16]=0xff4040f7;
        pixels[6*16+7]=0;pixels[1*16+12]=0xff304469;
        // Inspect the solid used at other angles independently of the
        // game-angle hit buffer, including a hole and an isolated tip.
        bool Covers(PropShape shape,bool mirror)
        {
            var placed=shape.Place(0,0);
            var mesh=shape.At(placed).Mesh!;
            var physical=new Structure(mesh.WorldFaces,mesh.Width,mesh.Height,mesh.RearDepth,true,mesh.ForwardDepth);
            for(int i=0;i<256;i++)
            {
                int x=mirror?15-i%16:i%16,y=i/16;
                if(physical.Hit(x-placed.Left,y-placed.Y+placed.Height,out _,out _)!=(pixels[i]!=0))return false;
            }
            return true;
        }
        foreach(bool flip in new[]{false,true})
        {
            foreach(int id in new[]{535,92,771,709,330,388,378,380,384,386,80,24,309})
            {
                var form=ForageArt.Item("(O)"+id);
                var placed=PropShape.Make(Kind.Prop,pixels,flip,forage:form)!;
                var loose=new DropGeometry.Art(pixels,form).Fit(1,0,0,flip)!;
                check(form!=ForageForm.None && Covers(placed,flip) && Covers(loose,flip),
                    $"pickup {id} has matching solid coverage in the yard and as loose debris (flip {flip})");
            }
            var gravel=PropShape.Make(Kind.Rock,pixels,flip,boulder:Boulder.OreDebris)!;
            check(gravel.Top<=4.31f && Covers(gravel,flip),$"three low stone lobes share the debris stencil (flip {flip})");
            var ore=PropShape.Make(Kind.Rock,pixels,flip,boulder:Boulder.OreRuby)!;
            var ruby=ore.Place(0,0);
            check(Covers(ore,flip) && ore.MetalAt((flip?7:8)-ruby.Left,ruby.Y-8) &&
                !ore.MetalAt((flip?14:1)-ruby.Left,ruby.Y-8),
                $"ruby geometry and polish follow the ore without turning its stone shiny (flip {flip})");
            var plant=PropShape.Make(Kind.Brush,pixels,flip,shrub:new(ShrubForm.GroundTuft,Tuft:TuftForm.Split))!;
            check(plant.Top<2.8f && Covers(plant,flip) &&
                Covers(PropShape.Make(Kind.Twig,pixels,flip,forage:ForageForm.Twig)!,flip) &&
                Covers(PropShape.Make(Kind.Prop,pixels,flip,forage:ForageForm.Daffodil)!,flip),
                $"the low weed, twig and daffodil cut their physical meshes at the sprite edge (flip {flip})");
        }
        foreach(var type in new[]{ForageForm.CopperOre,ForageForm.Sap,ForageForm.Fiber})
        {
            var body=PropShape.Make(Kind.Prop,pixels,false,forage:type)!;
            var part=body.At(body.Place(0,0)).Mesh!;
            check(Covers(body,false) && part.WorldFaces.All(f=>Math.Min(f.A.Z,Math.Min(f.B.Z,f.C.Z))>=.75f)
                && Enumerable.Range(0,part.Width*part.Depth).Any(i=>part.Underside(i%part.Width,i/part.Width)>.65f),
                $"{type} is raised with a real opening below its shadow volume");
        }
        check(FieldStone.Polished(Boulder.Meteorite,0xffd42def) &&
            !FieldStone.Polished(Boulder.Meteorite,0xffcf6f92) &&
            MachinePaint.MetalTexel(Design.LightningRod,16,7,15) &&
            !MachinePaint.MetalTexel(Design.LightningRod,16,7,1),
            "the meteor's pink crystal and lightning rod shaft have a separate reflective material");
        var test=new Scene(new Frame(48,48,new byte[48*48*3],new int[48*48],
            new[]{new Sprite(Kind.Ground,0,0,48,48)},Array.Empty<Vector2>()));
        var actor=PropShape.Make(Kind.Rock,Enumerable.Repeat(0xffcf6f92u,256).ToArray(),false,
            boulder:Boulder.TallCrystal)!.Place(16,16);
        var actors=new[]{actor};
        const int size=Scene.CursorStampSize;
        var stamp=new byte[size*size];
        foreach(int center in new[]{15,16})
        {
            test.CursorStamp(test.Pick(center,24,actors),actors,stamp);
            int mask=0;
            for(int i=0;i<stamp.Length;i++)
                if(stamp[i]==2)mask|=test.Pick(center+i%size-size/2,24+i/size-size/2,actors).Form==Form.Plane?1:2;
            check(mask==3,$"the cursor crosses the crystal outline from both sides at {center}");
        }
    }
}
