using Point=System.ValueTuple<int,int>;

namespace StardewPBR;

// Source-pixel control points on the 80 x 65 Standard Farm. The same
// outdoor tiles have the same silhouettes in all four seasons. Keep the
// long returns as crests, and use Edge only where the face runs downhill.
// This is a starting drawing. No geometry is baked into the renderer here.
internal static class StandardFarmLines
{
    internal const int Width=80*16,Height=65*16;
    internal static readonly Lazy<ElevationEdits> Initial=new(Build);

    internal static bool Native(Func<int,int,int> wall)=>
        (wall(10,7),wall(39,7),wall(42,7),wall(46,6))==(543,544,541,371) &&
        (wall(0,19),wall(3,35),wall(75,62))==(543,371,542);

    static ElevationEdits Build()
    {
        var drawing=new TerrainLineBuilder();

        // North retaining wall. Repeat the painted pair of rock tiles,
        // stopping at the door jambs and at the road.
        var lip=new List<Point>{(46,99),(49,95),(76,68),(82,65)};
        var toe=new List<Point>{(46,146),(49,143),(54,140),(59,137),(64,128),(71,126),(76,121),(81,121)};
        for(int x=80;x<624;x+=32)
        {
            lip.AddRange(new Point[]{(x+6,65),(x+9,66),(x+13,66),(x+16,65),(x+29,65),(x+32,64)});
            if(x==528)toe.AddRange(new Point[]{(531,122),(537,122),(541,120),(543,121),(561,121)});
            else
            {
                // The shrine stands on the same landing as the rocks.
                if(x>=112 && x<144)toe.AddRange(new Point[]{(114,122),(143,122),(145,121)});
                else toe.AddRange(Foot(x,121));
            }
        }
        lip.AddRange(new Point[]{(628,64),(633,62),(638,55)});
        toe.AddRange(new Point[]{(629,121),(633,119),(635,115),(635,111)});
        drawing.Wall(lip,toe);
        drawing.Edge((46,99),(45,107),(47,114),(45,122),(47,132),(45,138),(46,146));
        drawing.Edge((638,55),(636,64),(635,81),(637,88),(639,94),(637,101),(635,111));
        drawing.Edge((543,121),(543,103),(541,98),(543,94),(542,88),(545,82),(548,80),
            (556,80),(560,84),(561,94),(563,98),(561,103),(561,121));
        drawing.Rim((640,0),(639,8),(639,17),(638,22),(640,29),(638,38),(639,46),(638,55));

        // Eastern half falls to a shared tip where the two lines meet.
        drawing.Rim((672,0),(673,8),(673,17),(674,22),(672,29),(674,38),(673,46),(674,55));
        drawing.Edge((674,55),(676,65),(677,81),(675,89),(673,95),(675,104),(676,109));
        drawing.Wall(new Point[]{(674,55),(678,61),(685,65),(726,65),(732,63),(760,35),(766,33),
                (782,33),(787,35),(824,72),(837,83),(849,90)},
            new Point[]{(676,109),(677,117),(681,122),(689,124),(701,124),(707,121),
                (717,121),(724,125),(731,121),(761,92),(766,88),(782,88),(793,91),
                (802,89),(816,91),(829,89),(839,92),(845,92),(849,90)});

        // Two short courses facing south on the western boundary and the
        // diagonal ledge between them. The left ends are map cuts.
        foreach(int y in new[]{256,560})
        {
            drawing.Wall(new Point[]{(0,y),(10,y+1),(20,y),(26,y-1),(28,y-4)},
                new Point[]{(0,y+60),(6,y+60),(11,y+58),(16,y+56),(21,y+60),(28,y+60)});
            drawing.Edge((0,y),(0,y+60));
            drawing.Edge((28,y-4),(27,y+10),(28,y+23),(30,y+29),(28,y+38),(30,y+46),(27,y+52),(28,y+60));
        }
        drawing.Rim((30,111),(29,126),(30,147),(28,158),(30,176),(29,203),(30,225),(28,252));
        drawing.Rim((29,535),(30,547),(28,556));
        drawing.Wall(new Point[]{(46,531),(50,526),(100,476),(106,470),(109,465)},
            new Point[]{(46,578),(53,573),(58,570),(64,560),(73,555),(78,550),(81,544),
                (88,542),(94,536),(99,539),(105,540),(108,536)});
        drawing.Edge((46,531),(45,539),(47,546),(45,555),(47,564),(45,570),(46,578));
        drawing.Edge((109,465),(107,476),(108,488),(107,501),(110,515),(108,522),(109,531),(108,536));
        drawing.Rim((109,465),(110,451),(109,433),(111,425),(110,407),(109,390),(111,377),
            (109,361),(105,358),(32,358));
        // The two continuing side crests begin at the foot of an Edge.
        drawing.Rim((46,146),(47,157),(45,172),(47,191),(46,211),(47,232),(45,246),
            (47,268),(46,286),(47,313),(45,332),(46,358));
        drawing.Rim((46,578),(47,591),(45,607),(47,631),(46,675),(47,698),(45,716),
            (47,752),(46,807),(45,821),(47,855),(46,925),(47,957),(46,980),
            (50,983),(628,983),(635,985),(638,993),(637,1012),(638,1040));

        // South exit, stepped eastern plateau, and recessed southeast wall.
        drawing.Rim((674,1040),(675,1013),(674,993),(677,985),(682,983),(1102,983),
            (1105,980),(1105,938),(1109,935),(1166,935),(1169,932),(1169,891),
            (1173,887),(1280,887));
        var south=new List<Point>{(1182,1002),(1185,1004),(1191,1003),(1199,1000)};
        south.AddRange(Foot(1200,1001));
        south.AddRange(Foot(1232,1001));
        south.Add((1266,1002));
        drawing.Wall(new Point[]{(1182,950),(1185,946),(1191,946),(1199,944),(1213,946),
            (1231,944),(1245,946),(1261,945),(1266,950)},south);
        drawing.Edge((1182,950),(1183,956),(1180,966),(1182,976),(1183,983),(1181,992),(1182,1002));
        drawing.Edge((1266,950),(1265,956),(1268,968),(1266,979),(1265,985),(1267,994),(1266,1002));
        drawing.Rim((1182,1002),(1182,1008),(1168,1008),(1168,1040));
        drawing.Rim((1266,1002),(1267,1014),(1266,1040));

        return drawing.Finish();

        static Point[] Foot(int x,int y)=>new Point[]{(x+3,y+1),(x+8,y+1),(x+13,y+3),
            (x+21,y+3),(x+26,y+1),(x+29,y+1),(x+32,y-1)};
    }
}
