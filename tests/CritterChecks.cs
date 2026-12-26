using System.Numerics;

namespace StardewPBR;

internal static class CritterChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var native=new CritterArt.Frame(96,96,32,32);
        check(CritterArt.AtlasFrame(new(127.999f,96.001f),new(-31.998f,31.998f),out var flipped) &&
            flipped==native && !CritterArt.AtlasFrame(new(96.04f,96),new(32,32),out _),
            "critter matching uses the same authored frame on mirrored draws without accepting a cropped fragment");
        var bird=CritterArt.At(CritterArt.Body.Bird,native,new(40.25f,70),-21);
        var second=CritterArt.At(CritterArt.Body.Bird,native,new(44.25f,70),-21);
        check(bird.Center==new Vector2(40.25f,33) && bird.FootY==70 &&
            CritterArt.Match(bird,native,bird.Center)==0 &&
            float.IsPositiveInfinity(CritterArt.Match(second,native,bird.Center)) &&
            float.IsPositiveInfinity(CritterArt.Match(bird,native with {X=128},bird.Center)),
            "a flying bird retains its ground position and cannot borrow a neighbour on the same atlas");
        var moth=CritterArt.At(CritterArt.Body.Butterfly,new(48,128,16,16),new(70,100),0);
        var crab=CritterArt.At(CritterArt.Body.Crab,new(0,290,18,18),new(20,48),-2);
        check(moth.Center==new Vector2(62,76) && moth.FootY==100 &&
            moth.Profile==ActorProfile.Insect && crab.Center==new Vector2(29,50) && crab.FootY==61 &&
            crab.Profile==ActorProfile.Armored,
            "insects remain at their hover height and shore crabs keep a low shell through a hop");
        var parrot=CritterArt.Parrot(new(24,0,24,24),new(70,48),new(65,83));
        check(CritterArt.ParrotAtlas(@"LooseSprites\Parrots") && parrot.Center==new Vector2(70,40) &&
            parrot.FootX==65 && parrot.FootY==83,
            "the overhead parrot uses the game draw origin and its separate native shadow anchor");
        var wings=new Cutout(12,28,24,12);
        for(int y=16;y<28;y++)
        for(int x=0;x<24;x++)wings.Paint(x,y,0xffdfb851);
        wings.AnchorY=50;
        var insect=new ActorVolume(wings,.18f,ActorProfile.Insect);
        var avian=new ActorVolume(wings,.18f,ActorProfile.Winged);
        check(insect.Reach<avian.Reach && insect.DepthAt(3,21)<insect.DepthAt(12,21),
            "insect wings are thin and meet a thicker body without a rectangular shadow plate");
    }
}
