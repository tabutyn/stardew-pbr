// Stardew PBR milestone 1. Add this file beside tests/Program.cs and call
// RiverbankChecks.Run(Check);
// With the water implementation linked into the test assembly, also call
// RiverbankChecks.RunWater(Check, WaterSurface.TryMirror, WaterSurface.Receives);
// No game assets, live graphics device or wall clock are needed.
using System;
using System.Linq;
using System.Numerics;

namespace StardewPBR;

internal static class RiverbankChecks
{
    internal delegate bool Mirror(Vector3 point, float waterZ, out float row);
    const int W = 96, H = 128;
    const int Water = 1, Rim = 2, Plank = 3;
    const int ActorX = 64, Feet = 80;
    const float Eps = 0.0001f;

    // Rectangular solids stand in for a bank and a plank in alpha.4. The
    // test supplies the underlying water footprint independently of owners.
    // A width of eight sets the box depth to eight. Its front is at Y=84.
    static Scene Bank(int rise = 12)
    {
        var sprites = new[] {
            new Sprite(Kind.Ground, 0, 0, 16, H),
            new Sprite(Kind.Water, 16, 0, W - 16, H),
            new Sprite(Kind.Box, 32, 84 - rise - 8, 8, rise + 8),
            new Sprite(Kind.Box, 32, 88, 8, 20)
        };
        int[] owners = new int[W * H];
        byte[] rgb = new byte[3 * W * H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            int i = y * W + x;
            owners[i] = HasWater(x) ? Water : 0;
            if (x >= 32 && x < 40)
            {
                if (y >= sprites[Rim].Y && y < 84) owners[i] = Rim;
                if (y >= 88 && y < 108 && x != 36) owners[i] = Plank;
            }
            // A stripe changes the shading normal, never the cursor plane.
            rgb[i * 3] = x == 35 ? (byte)240 : (byte)15;
        }
        // This fixture measures a 12-unit rim above water at the datum.
        // Specify that level explicitly so the default pond drop is not added.
        var tiles = Enumerable.Range(0, W * H / 256)
            .Select(i => new TileInfo(HasWater(i % (W / 16) * 16), WaterZ: 0)).ToArray();
        return new Scene(new Frame(W, H, rgb, owners, sprites, Array.Empty<Vector2>(), Tiles: tiles));
    }

    static bool HasWater(int x) => x >= 16 && x < W;
    static Cutout Pose(int x, int feet, int lift)
    {
        var sheet = new Cutout(x, feet, 12, 24);
        sheet.Paint(x, feet - 8);          // fixed shirt mark
        sheet.Paint(x, feet - 1 - lift);   // animated boot
        return sheet;
    }

    internal static void Run(Action<bool, string> check)
    {
        const uint snow=0xffffc88a;
        var bank=WaterSurface.Reference(0xff154e8e);
        var pond=WaterSurface.Reference(0xffca9838);
        var weeds=WaterSurface.Reference(0xff5d6977);
        check(!WaterSurface.Still(bank,snow) && !WaterSurface.Wave(bank,snow) &&
              WaterSurface.Still(pond,snow) && WaterSurface.Wave(pond,snow),
            "blue winter banks and water follow the matching snow-free tile");
        check(WaterSurface.Wave(weeds,snow) && !WaterSurface.Still(weeds,snow) &&
              WaterSurface.Still(WaterSurface.Reference(0),snow) &&
              !WaterSurface.Wave(WaterSurface.Reference(0x7fffffff),0xff154e8e),
            "shallow weeds still need a wave and missing reference pixels use current art");
        check(WaterSurface.Foam(163,Kind.Ground,new(true)) && WaterSurface.Foam(163,Kind.Water,new(true)) &&
              !WaterSurface.Foam(255,Kind.Ground,new(true)) && !WaterSurface.Foam(163,Kind.Ground,new(false)),
            "animated foam preserves the substrate on both sides of a mixed bank tile");
        check(!WaterSurface.Foam(163,Kind.Wood,new(true)) && !WaterSurface.Foam(163,Kind.Ground,new(true,true)) &&
              !WaterSurface.Foam(163,Kind.Ground,new(true,Material:Kind.Ridge)),
            "bridge decks, foreground objects and material overrides keep their own coverage");
        check(!WaterSurface.UnderWave(0xff154e8e) && !WaterSurface.UnderWave(0xff113778),
            "the wave sheet leaves warm bank art dry");
        check(WaterSurface.UnderWave(0) && WaterSurface.UnderWave(0xff5d6977) &&
              WaterSurface.UnderWave(0xff24e5d5) && WaterSurface.UnderWave(0xffca9838),
            "animated shallows include uncovered water, grey weeds and the green island bed");
        check(WaterSurface.PaintedWater(0xffca9838) && !WaterSurface.PaintedWater(0xff154e8e) &&
              !WaterSurface.PaintedWater(0xff24e5d5) && !WaterSurface.PaintedWater(0),
            "still water follows blue map ink on mixed tiles");
        uint[] shallows={0xffadd300,0xff70af0e,0xffccf74f,0xff9dde00,0xffa8d500};
        check(shallows.All(ink=>WaterSurface.Reference(ink,islandAtlas:true)==WaterSurface.Bed.Lake &&
            WaterSurface.Reference(ink)==WaterSurface.Bed.Shallows &&
            ShoreFit.Classify("island_tilesheet_1",ink)==ShoreFit.Contact.Water) &&
            WaterSurface.Reference(0xff6abaee,islandAtlas:true)==WaterSurface.Bed.Land &&
            ShoreFit.Classify("island_tilesheet_1",0xff6abaee)==ShoreFit.Contact.Land,
            "still turquoise ocean stays level across island atlas transitions while native sand remains dry");
        var s = Bank();
        var deck = s.Pick(36, 68);
        var high = Bank(16).Pick(36, 64);
        check(deck.Owner == Rim && deck.Point == new Vector3(36.5f, 80.5f, 12) &&
              high.Point == new Vector3(36.5f, 80.5f, 16), "deck moves vertically at fixed world XY");
        check(deck.Screen.Y == 68.5f && high.Screen.Y == 64.5f &&
              deck.Light == deck.Point + Vector3.UnitZ * Contact.StandOff,
              "deck cursor stays on the pixel center and offsets the lamp upward");
        var lip = s.Pick(36, 71);
        var face = s.Pick(36, 72);
        var foot = s.Pick(36, 83);
        var lower = s.Pick(36, 84);
        check(lip.Normal == Vector3.UnitZ && face.Normal == Vector3.UnitY &&
              face.Point == new Vector3(36.5f, 84, 11.5f) &&
              face.Light == face.Point + Vector3.UnitY * Contact.StandOff,
              "crossing the lip moves the lantern from upward to outward");
        check(foot.Point.Y == face.Point.Y && foot.Point.Z == .5f &&
              lower.Owner == Water && lower.Point.Z == 0 && lower.Normal == Vector3.UnitZ,
              "vertical face ends at the lower water plane");
        check(s.Normal[68 * W + 36] != deck.Normal && s.Pick(35, 68).Normal == deck.Normal,
              "painted relief does not tilt the picked plane");
        check(HasWater(35) && s.Pick(35, 92).Owner == Plank && s.Pick(36, 92).Owner == Water,
              "plank and adjacent one-pixel gap have distinct visible owners");

        var planted = new[] { Pose(ActorX, Feet, 0) };
        var lifted = new[] { Pose(ActorX, Feet, 2) };
        var moved = new[] { Pose(ActorX + 5, Feet + 3, 0) };
        var shirt = s.Pick(ActorX, 72, planted);
        check(shirt.Owner < 0 && shirt.Point == new Vector3(64.5f, 80, 7.5f) &&
              shirt.Point == s.Pick(ActorX, 72, lifted).Point &&
              s.Pick(ActorX, 79, planted).Owner < 0 && s.Pick(ActorX, 79, lifted).Owner == Water,
              "a raised boot changes coverage without shifting a fixed shirt anchor");
        check(s.Pick(ActorX, 72, moved).Owner == Water &&
              s.Pick(ActorX + 5, 75, moved).Point == shirt.Point + new Vector3(5, 3, 0),
              "an actor step clears the old position and translates the anchor");
        var nearer = Pose(36, 88, 0);
        nearer.Paint(36, 72); // overlap the same bank pixel from the near side
        check(s.Pick(36, 72, new[] { Pose(36, 80, 0) }).Owner == Rim &&
              s.Pick(36, 72, new[] { nearer }).Owner < 0,
              "only an actor in front of the bank can cover it");

        var light = new Lighting(s);
        var full = new LightWindow(W,H) { View = new View(0,0,W,H,36,68,DisplayMode.SurfaceNormals), Actors = planted };
        var crop = new LightWindow(50,44) { View = new View(24,58,50,44,36,68,DisplayMode.SurfaceNormals), Actors = planted };
        light.RenderLive(full);
        light.RenderLive(crop);
        check(Enumerable.Range(0, crop.Emit.Length).All(i => crop.Emit[i] ==
              full.Emit[(crop.View.Y + i / crop.View.Width) * W + crop.View.X + i % crop.View.Width]),
              "scrolling preserves all overlapping bank, plank and actor normals");
        crop.Actors = moved;
        light.RenderLive(crop);
        int At(int x, int y) => (y - crop.View.Y) * crop.View.Width + x - crop.View.X;
        check(crop.Emit[At(64,72)] == full.Emit[72 * W + 65] &&
              crop.Emit[At(69,75)] == full.Emit[72 * W + 64] &&
              crop.Emit[At(64,72)] != crop.Emit[At(69,75)],
              "moving through a scrolled view leaves no actor in the old water pixel");
    }

    // Fixed expectations derived independently from orthographic point and
    // water-plane coordinates. Test the linked functions, never a substitute.
    internal static void RunWater(Action<bool, string> check, Mirror project,
        Func<bool, bool, bool, bool> receives)
    {
        var s = Bank();
        void Row(Vector3 p, float waterZ, float expected, string label)
        {
            bool valid = project(p, waterZ, out float actual);
            bool ok = valid && MathF.Abs(actual - expected) < Eps;
            check(ok, ok ? label :
                $"{label} (expected {expected}, valid={valid}, row={actual})");
        }
        var deck = s.Pick(36, 68);
        Row(deck.Point, 0, 92.5f, "deck at row 68 reflects to row 92");
        Row(Bank(16).Pick(36,64).Point, 0, 96.5f, "raising only the deck moves its mirror down four");
        Row(deck.Point, 3, 86.5f, "raising only water by three moves the mirror up six");
        Row(s.Pick(36,72).Point, 0, 95.5f, "top of the bank face reflects below its foot");
        Row(s.Pick(36,83).Point, 0, 84.5f, "bank foot joins the first water pixel");
        Row(new Vector3(2, 14.75f, -2), -2, 16.75f, "a point on the waterline meets its own mirror");
        Row(new Vector3(2, 14.75f, 1.125f), -.25f, 16.375f, "subpixel water and object heights survive projection");
        check(!project(new Vector3(2, 12, 2), 3, out _), "submerged samples are rejected");
        check(!project(new Vector3(0,float.MaxValue,float.MaxValue),0,out _),
              "finite inputs with unrepresentable projected row are rejected");
        Row(new Vector3(1, float.MaxValue, float.MaxValue), float.MaxValue, 0,
            "large equal terms cancel before conversion to float");
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            check(!project(new Vector3(bad,1,2),0,out _) && !project(new Vector3(1,bad,2),0,out _) &&
                  !project(new Vector3(1,2,bad),0,out _) && !project(Vector3.One,bad,out _),
                  $"non-finite coordinates and water level rejected ({bad})");

        for (int bits = 0; bits < 8; bits++)
        {
            bool water = (bits & 1) != 0, deckMask = (bits & 2) != 0, foreground = (bits & 4) != 0;
            check(receives(water, deckMask, foreground) == (bits == 1),
                  $"water={water}, deck={deckMask}, foreground={foreground}");
        }
        bool Visible(int x, Cutout[]? actors)
        {
            var p = s.Pick(x,68).Point;
            if (!project(p,0,out float row) || !float.IsFinite(row) || row < 0 || row >= H) return false;
            int y = (int)MathF.Floor(row);
            return receives(HasWater(x), s.Frame.Owner[y*W+x] == Plank, s.Pick(x,y,actors).Owner < 0);
        }
        check(!Visible(35,null) && Visible(36,null), "clip reflected samples at the destination plank, leaving the gap open");
        check(!Visible(36,new[] { Pose(36,100,0) }) && Visible(36,new[] { Pose(37,100,0) }),
              "a foreground actor closes and then uncovers the gap");
        Row(s.Pick(64,79,new[] { Pose(64,80,0) }).Point,0,80.5f,"boot reflection touches water at the feet");
        Row(s.Pick(64,72,new[] { Pose(64,80,0) }).Point,0,87.5f,"shirt mark sits below the boot reflection");
        Row(s.Pick(64,72,new[] { Pose(64,80,2) }).Point,0,87.5f,"boot animation does not move the shirt reflection");
        Row(s.Pick(69,75,new[] { Pose(69,83,0) }).Point,0,90.5f,"moving the actor three rows moves the mirror three rows");
    }
}
