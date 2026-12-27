using Point=System.ValueTuple<int,int>;

namespace StardewPBR;

// Junctions on the unmodified Maps/Forest in source pixels. A front ends
// at each return, landing or change of course, not at a screenshot seam.
// The seasonal survey supplies the measured rows close to each span.
internal static class ForestLines
{
    internal const int Size=120*16,BluffStart=1200;

    // The ordinary four-row stone and stair fit owns the other faces.
    // Measure the whole course before clipping. A change to an endpoint
    // or a shift in the camera must not switch the height under the lip.
    internal static bool Tall(CliffNetwork.Face face)=>
        face.Ground[0].Y>=BluffStart && face.Openings.Length==0 &&
        face.Ground.Average(p=>p.Y)-face.Crest.Average(p=>p.Y)>5*16;

    // The paired seven-tile faces use mixed, interrupted rock stacks.
    // Require the actual native contacts on both sides of the river.
    internal static bool Matches(Func<int,int,int> tile)=>
        (tile(30,100),tile(30,101),tile(30,106),tile(30,107))==(467,492,518,543) &&
        (tile(80,100),tile(80,101),tile(80,106),tile(80,107))==(468,492,517,542);

    internal static ElevationEdits Connect(ElevationEdits survey)
    {
        var pen=new TerrainLineBuilder(survey);
        void Face(Point[] crest,Point[] foot)
        {
            pen.SurveyWall(crest,foot);
            pen.Edge(crest[0],foot[0]);
            pen.Edge(crest[^1],foot[^1]);
        }

        // Farm trail and the three turns behind the ranch.
        pen.Rim((1169,0),(1171,16));
        Face(new[]{(1171,16),(1200,19),(1222,41),(1279,66)},
             new[]{(1171,76),(1200,77),(1225,101),(1262,122),(1279,124)});
        pen.Rim((1279,124),(1283,137),(1289,144));
        Face(new[]{(1289,144),(1458,144),(1468,140)},
             new[]{(1289,205),(1328,204),(1392,204),(1468,205)});
        pen.Rim((1468,140),(1471,119),(1470,104));
        Face(new[]{(1470,48),(1503,32),(1712,32),(1761,56)},
             new[]{(1470,104),(1502,92),(1710,92),(1761,117)});
        pen.Rim((1761,117),(1763,151),(1765,170),(1769,176));
        Face(new[]{(1769,176),(1808,176),(1858,202)},
             new[]{(1769,236),(1807,236),(1858,262)});
        pen.Rim((1858,262),(1861,280),(1868,288));
        Face(new[]{(1868,288),(1920,288)},new[]{(1868,348),(1920,348)});

        // Split at the exposed stair cheeks. The treads have their own
        // landing labels and must never be spanned by a cliff stroke.
        Face(new[]{(30,489),(38,483),(73,483),(76,480)},new[]{(30,539),(57,540),(76,544)});
        Face(new[]{(116,480),(120,483),(144,483),(194,502)},
             new[]{(116,544),(144,541),(181,555),(194,556)});
        pen.Rim((194,556),(197,571),(202,576));
        Face(new[]{(202,576),(260,576),(268,570)},new[]{(202,634),(227,638),(268,633)});
        pen.Rim((268,570),(271,524),(269,497),(244,479),(224,460));

        // Western bluffs, the pass under the stone path and the exposed
        // return down to the tall southern course.
        Face(new[]{(0,899),(48,899),(60,891)},new[]{(0,926),(48,925),(60,919)});
        pen.Rim((60,891),(63,851),(77,836),(78,704));
        Face(new[]{(109,983),(118,978),(173,952),(211,934),(236,921)},
             new[]{(109,1039),(126,1037),(159,1018),(208,996),(236,985)});
        pen.Rim((236,921),(238,880));
        pen.Rim((109,1039),(111,1074),(108,1117));
        Face(new[]{(0,1156),(30,1155),(52,1146),(108,1117)},
             new[]{(0,1201),(66,1201),(82,1188),(108,1178)});
        Face(new[]{(0,1233),(26,1233),(43,1226),(65,1234),(112,1281)},
             new[]{(0,1366),(25,1342),(69,1342),(112,1375)});
        pen.Rim((112,1375),(114,1422),(118,1446));

        // Eastern stacked terraces. Keep the two courses separate at each
        // turn, including the recessed cabin in the lower wall.
        pen.Rim((1681,976),(1685,988),(1692,992));
        Face(new[]{(1692,992),(1728,992),(1794,1026),(1841,1026)},
             new[]{(1692,1051),(1728,1051),(1793,1082),(1841,1082)});
        pen.Rim((1841,1082),(1844,1099),(1850,1104));
        Face(new[]{(1850,1104),(1874,1106)},new[]{(1850,1163),(1874,1164)});
        pen.Rim((1874,1164),(1871,1200),(1875,1254),(1883,1264));
        Face(new[]{(1883,1264),(1920,1264)},new[]{(1883,1324),(1920,1324)});
        pen.Rim((1535,960),(1521,960),(1520,1060),(1525,1082),(1531,1088));
        pen.SurveyWall(new[]{(1531,1088),(1568,1088),(1600,1104),(1682,1104)},
             new[]{(1531,1146),(1568,1147),(1602,1162),(1615,1162)});
        pen.Wall(Array.Empty<Point>(),new[]{(1633,1162),(1682,1163)});
        pen.Edge((1531,1088),(1531,1146));
        pen.Edge((1615,1162),(1615,1127),(1619,1120),(1629,1120),(1633,1127),(1633,1162));
        pen.Edge((1682,1104),(1682,1163));
        pen.Rim((1682,1163),(1685,1177),(1691,1184));
        Face(new[]{(1691,1184),(1711,1184),(1810,1234)},
             new[]{(1691,1243),(1711,1244),(1810,1292)});
        pen.Rim((1810,1292),(1812,1340),(1817,1353),(1825,1360));
        Face(new[]{(1825,1360),(1840,1360),(1874,1379)},
             new[]{(1825,1420),(1840,1420),(1874,1439)});
        pen.Rim((1874,1379),(1877,1382),(1878,1398),(1885,1408));
        Face(new[]{(1885,1408),(1920,1408)},new[]{(1885,1467),(1920,1467)});

        // Tall rock stacks along the southern bank. The two crossings
        // have distinct upper and lower lips separated by open water.
        // At the forks one Edge belongs to both faces. Lay that edge
        // down once, including the junction with the shorter Base.
        pen.SurveyWall(new[]{(118,1446),(209,1537),(270,1537),(302,1570),(384,1570),
                (416,1602),(595,1602),(627,1570),(687,1570),(719,1602),(754,1602)},
             new[]{(118,1550),(227,1659),(280,1659),(312,1691),(392,1691),(424,1723),
                (582,1723),(614,1691),(693,1691),(725,1723),(746,1723),(754,1715)});
        pen.Edge((118,1446),(118,1550));
        pen.Edge((754,1602),(754,1754));
        pen.Wall(new[]{(754,1602),(783,1602),(815,1586),(963,1586),(971,1580),
                (975,1558),(982,1553),(1042,1553),(1086,1575),(1092,1595),(1099,1602),(1148,1602)},
             new[]{(754,1660),(783,1660),(815,1643),(966,1643),(971,1637),
                (975,1611),(1041,1611),(1089,1627),(1093,1654),(1099,1660),(1148,1660)});
        pen.Wall(new[]{(754,1715),(764,1705),(799,1714),(900,1714),(928,1729),(966,1729),
                (972,1723),(976,1702),(983,1697),(1072,1697),(1104,1682),(1148,1682)},
             new[]{(754,1754),(800,1771),(898,1771),(928,1787),(966,1787),
                (972,1781),(976,1755),(1074,1755),(1106,1739),(1148,1739)});
        pen.Edge((1148,1602),(1148,1739));

        // The sewer apron sits between the upper drop and the footpath.
        pen.SurveyWall(new[]{(1148,1602),(1378,1602),(1410,1570),(1442,1570),(1473,1539)},
             new[]{(1148,1723),(1360,1723),(1392,1691),(1431,1691),(1473,1655)});
        pen.Edge((1473,1539),(1473,1655));
        pen.SurveyWall(new[]{(1473,1539),(1490,1522),(1535,1522),(1550,1537),(1564,1537)},
             new[]{(1473,1591),(1504,1591),(1536,1594),(1564,1584)});
        pen.Rim((1564,1537),(1564,1513));
        pen.Edge((1564,1537),(1564,1584));
        pen.Edge((1604,1513),(1604,1584));
        pen.Rim((1604,1513),(1608,1517),(1611,1536),(1617,1563),(1624,1570));
        pen.SurveyWall(new[]{(1473,1591),(1499,1617),(1539,1617),(1555,1601),(1603,1601),(1624,1580)},
             new[]{(1473,1655),(1495,1676),(1624,1676)});
        pen.Edge((1624,1570),(1624,1676));
        pen.SurveyWall(new[]{(1624,1570),(1712,1570),(1744,1602),(1791,1602),(1920,1473)},
             new[]{(1624,1676),(1640,1692),(1717,1692),(1749,1724),(1789,1724),(1920,1593)});
        pen.Edge((1920,1473),(1920,1593));

        return pen.Finish(survey:true) with {Stairs=new[]{
            new StairGuide(true,76,480,116,480),new StairGuide(false,76,544,116,544),
            new StairGuide(true,1564,1513,1604,1513),new StairGuide(false,1564,1584,1604,1584)
        }};
    }
}

// The dry clearing above the sewer and the trail north of the river
// share one contour region. Find the clearing on the full native map,
// before cropping. End the search at the pair of stone crossings so
// walking across their roofs cannot flood the opposite bank.
internal sealed class ForestBank
{
    const int Width=ForestLines.Size/16,Rows=96;
    readonly byte[,] inland=new byte[Width,Rows];

    internal ForestBank(Func<int,int,bool> wet)
    {
        var queue=new Queue<(int X,int Y)>();
        void Visit(int x,int y)
        {
            if((uint)x>=Width || (uint)y>=Rows || inland[x,y]!=0 || wet(x,y))return;
            inland[x,y]=1;
            queue.Enqueue((x,y));
        }
        Visit(100,80);
        while(queue.TryDequeue(out var p))
        {
            Visit(p.X-1,p.Y);
            Visit(p.X+1,p.Y);
            Visit(p.X,p.Y-1);
            Visit(p.X,p.Y+1);
        }
        // Count dry rings from the shore. The first one meets the
        // fitted bank at zero. Share each vertex across all four tiles.
        for(int r=1;r<=4;r++)
        for(int y=0;y<Rows;y++)
        for(int x=0;x<Width;x++)
            if(inland[x,y]==r && (x==0 || inland[x-1,y]>=r) && (x==Width-1 || inland[x+1,y]>=r)
                && (y==0 || inland[x,y-1]>=r) && (y==Rows-1 || inland[x,y+1]>=r))
                inland[x,y]++;
    }

    float Corner(int x,int y)
    {
        int l=Math.Clamp(x-1,0,Width-1),r=Math.Min(x,Width-1);
        int a=Math.Clamp(y-1,0,Rows-1),b=Math.Min(y,Rows-1);
        int d=Math.Min(Math.Min(inland[l,a],inland[l,b]),Math.Min(inland[r,a],inland[r,b]));
        return Math.Max(0,d-1)*.25f;
    }

    internal float Grade(int x,int y)
    {
        int i=x/16,j=y/16;
        float u=(x%16)/16f,v=(y%16)/16f;
        float a=Corner(i,j)*(1-u)+Corner(i+1,j)*u;
        float b=Corner(i,j+1)*(1-u)+Corner(i+1,j+1)*u;
        return a*(1-v)+b*v;
    }
}
