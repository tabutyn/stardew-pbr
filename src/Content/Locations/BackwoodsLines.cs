using Point=System.ValueTuple<int,int>;

namespace StardewPBR;

// Join the Backwoods survey into editable courses. Seasonal measurements
// supply the small changes along the rock, while the shared endpoints keep
// both sides of a return connected even under trees and at the map cuts.
internal static class BackwoodsLines
{
    internal const int Width=800,Height=640;
    internal static ElevationEdits Connect(ElevationEdits survey)
    {
        var drawing=new TerrainLineBuilder(survey);

        // The west face, diagonal and long northern wall share a single
        // rim interrupted by two drops. The returns start at the foot of
        // the preceding drop, not alongside it.
        drawing.SurveyWall(new Point[]{(0,448),(47,448),(111,416),(165,416),(172,409)},
            new Point[]{(0,508),(48,505),(110,474),(163,474),(172,470)});
        drawing.Edge((0,448),(0,508));
        drawing.Edge((172,409),(171,422),(173,434),(171,446),(173,454),(172,470));
        drawing.Rim((172,409),(174,396),(172,376),(174,363),(172,343),(174,331),
            (172,311),(174,299),(172,279),(174,267));

        drawing.SurveyWall(new Point[]{(174,211),(177,208),(239,176),(248,173),(253,165)},
            new Point[]{(174,267),(184,264),(209,249),(218,248),(244,233),(253,232)});
        drawing.Edge((174,211),(173,220),(175,228),(173,237),(175,247),(173,258),(174,267));
        drawing.Edge((253,165),(252,177),(254,186),(252,201),(254,213),(253,232));
        drawing.Rim((253,165),(254,153));

        drawing.SurveyWall(new Point[]{(254,100),(260,97),(304,96),(367,64),(432,64),(465,80),
                (592,80),(625,96),(800,96)},
            new Point[]{(254,153),(303,154),(311,152),(337,137),(345,136),(369,122),
                (438,123),(463,138),(599,139),(624,154),(800,155)});
        drawing.Edge((254,100),(252,111),(254,120),(252,132),(254,139),(254,153));
        drawing.Edge((800,96),(800,155));

        // South of the trail the short ledge ends above the tunnel. The
        // restored shortcut clips the adjoining wall at its actual treads.
        drawing.SurveyWall(new Point[]{(382,372),(387,369),(449,369),(456,367),(459,365)},
            new Point[]{(382,424),(395,427),(433,427),(454,425),(460,421)});
        drawing.Edge((382,372),(380,384),(382,392),(380,405),(382,415),(382,424));
        drawing.Rim((460,360),(459,365));
        drawing.Edge((459,365),(459,372),(461,380),(459,393),(461,404),(460,421));

        drawing.SurveyWall(new Point[]{(460,310),(465,306),(478,304),(576,304),(608,320),
                (640,320),(671,304),(800,304)},
            new Point[]{(460,360),(469,363),(583,363),(608,377),(647,378),(672,363),(800,363)});
        drawing.Edge((460,310),(459,319),(461,329),(459,342),(461,351),(460,360));
        drawing.Edge((800,304),(800,363));

        // The stone tunnel return and the grass lip below the road
        // close the lower terrace against the southern map cut.
        drawing.Rim((382,424),(374,419),(360,419),(357,449),(359,473),
            (357,512),(360,527),(367,534),(612,535),(650,567),(652,568));

        // Keep the last exposed lip at the map cut. Its base is offscreen.
        drawing.Rim((590,612),(596,609),(646,609),(652,602),(653,581),(652,568));
        drawing.Edge((590,612),(588,624),(590,633),(589,640));
        drawing.Edge((652,602),(651,613),(653,629),(651,640));

        // The stairs change height only between their two landings.
        foreach(int x in new[]{BackwoodsTrail.Left,BackwoodsTrail.Right})
        {
            drawing.Rim((x,480),(x,BackwoodsTrail.Top));
            drawing.Edge((x,BackwoodsTrail.Top),(x,BackwoodsTrail.Bottom));
            drawing.Rim((x,BackwoodsTrail.Bottom),(x,640));
        }
        return drawing.Finish(survey:true) with {Stairs=new[]{
            new StairGuide(true,BackwoodsTrail.Left,BackwoodsTrail.Top,BackwoodsTrail.Right,BackwoodsTrail.Top),
            new StairGuide(false,BackwoodsTrail.Left,BackwoodsTrail.Bottom,BackwoodsTrail.Right,BackwoodsTrail.Bottom)
        }};
    }
}
