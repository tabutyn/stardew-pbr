using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool RaisedParts(Design shape) => FieldOfficeArt.Specimen(shape) || MeasuredCraftable(shape) || StandingSign.Model(shape) || shape is
        Design.Shed or Design.Coop or Design.Hut or Design.Pond or Design.MapFieldTable or Design.MapFieldDesk or
        Design.TripodBrazier or
        Design.FarmComputer or Design.Solar or Design.Well or Design.MapFishShop or
        Design.MapDesertBench or Design.MapDesertSkull or Design.MapDesertStop or
        Design.MapMayorHouse or Design.MapMuseum or Design.MapTrailer or Design.MapRanchStable or Design.MapMinePortal or Design.MapIslandCabin or
        Design.MapCalderaForge or Design.MapIslandTreehouse or Design.MapDesertCavern or
        Design.MapTheater or Design.MapTheaterSign or Design.MapLimousine or
        Design.MapMineHoist or Design.MapMineBoarded or Design.MapMineCart or Design.MapMineCrate or
        Design.MapPierBench or Design.MapPierFascia or
        Design.MapMuseumFireplace or Design.MapMuseumBookcase or Design.MapMuseumReadingTable or Design.MapMuseumStudyDesk or
        Design.MapSaloonPool or Design.MapSaloonStool or Design.MapSaloonHearth or Design.MapSaloonShelves or
        Design.MapScienceBed or Design.MapScienceShelf or Design.MapScienceTable or Design.MapScienceSeat or
        Design.MapGlassShelf or Design.MapTradeBed or Design.MapTradeTable or
        Design.MapIceDome or Design.MapIceMerchant or Design.MapIceStand or
        Design.MapFlowerStall or Design.MapFlowerBanquet or Design.MapFlowerPicnic or Design.MapAnimalPen or Design.MapClinicCurtain or Design.MapClinicCurtainSide or Design.MapClinicBed or Design.MapClinicSeat or
        Design.MapShopGondola or Design.MapShopShelf or
        Design.MapCenterHearth or Design.MapCenterTank or Design.MapCenterBoiler or Design.MapCenterPipe or Design.MapCenterFloorPipe or Design.MapCenterVault or
        Design.MapGuildHearth or Design.MapGuildShelf or Design.MapGuildTable or Design.MapGuildStool or
        Design.MapStationCanopy or Design.MapStationBench or Design.MapStationChair or
        Design.MapSummitSeat or Design.MapDungeonLadder or Design.MapSewerGrate or Design.MapSewerArch or
        Design.MapSwampHut or Design.MapSwampTree or Design.MapSwampSapling or
        Design.MapFestivalStall or Design.MapFestivalEggTent or Design.MapFestivalKitchen or Design.MapFestivalArena or
        Design.MapFestivalWagon or Design.MapFestivalPig or Design.MapFestivalCotSide or Design.MapFestivalCotFront or
        Design.MapPamChair or Design.MapRuinedMarket or Design.MapMarketClosedSign or Design.MapMarketVan or Design.MapDogHouse or Design.MapDogPen or
        Design.MapLeoTreehouse or
        Design.FurnitureSeat or Design.FurnitureSofa or Design.FurnitureTable or Design.FurnitureBed or Design.FurnitureHearth or Design.StoneFireplace or
        Design.MapResortBar or Design.MapResortUmbrella or Design.MapResortSeat or Design.MapResortStool or Design.MapResortTable;

    // Narrow sign boards and open supports keep their actual depth when
    // the camera turns and when the lantern passes behind them.
    void CraftableGeometry(Design shape)
    {
        switch(shape)
        {
            case Design.Sign or Design.StoneSign or Design.TextSign or Design.DarkSign:
                StandingBoard(shape);
                break;
            case Design.Torch:
                // Native x1 is the stem and the cup's center. The
                // painted side tips are the lips of that same cup.
                Box(1,2,.25f,2.25f,0,2.2f);
                Box(0,3,.5f,2,1,2.45f);
                Box(0,1,.5f,2,2.45f,3.5f);
                Box(2,3,.5f,2,2.45f,3.5f);
                break;
            case Design.TripodBrazier:
                Turn(8,5,7,4.5f,16,(9,.55f),(10,.79f),(12,1),(15,1),(15,.78f),(12,.60f));
                SplayedLeg(0,2.75f,.75f,3,4,1.5f,10);
                SplayedLeg(13.25f,16,.75f,3,-4,1.5f,10);
                SplayedLeg(7,9,7,10,0,-3,10);
                break;
            case Design.FarmComputer:
                Box(1,4,0,10,0,5);
                Box(11,15,1,10,0,5);
                Across(0,16,4,(0,9),(4,13),(10,13));
                Roof(4,10,12,(1,20),(6,21),(11,21),(15,18));
                Across(6,15,12,(3,16),(6,21),(10,21));
                Box(4,6,7,9,19,29);
                Roof(7,9,24,(0,25),(2,28),(6,29));
                Box(9,11,5,7,20,28);
                Box(8,12,5,7,27,29);
                break;
            default:
                if(AuthoredFireFixture(shape))FireFixture(shape);
                else if(AuthoredSculpture(shape))Sculpture(shape);
                else if(YardSculptureModel(shape))YardSculpture(shape);
                else if(AuthoredContainer(shape))ContainerGeometry(shape);
                else if(AuthoredUtility(shape))UtilityGeometry(shape);
                else if(AuthoredHardware(shape))HardwareGeometry(shape);
                else if(MushroomLog(shape))MushroomLogGeometry(shape);
                else if(ScarecrowShell(shape).Width>0)ScarecrowGeometry(shape);
                break;
        }
    }

    void BigChestLid()
    {
        // The sides reach the full 16px across the body. Only the
        // two end pixels of the lowest painted row tuck into the foot.
        Box(.75f,15.25f,.1f,11.25f,0,1.15f);
        Box(0,16,.1f,10.25f,1.05f,13);
        Box(6,10,0,.8f,6.5f,10.75f);
        // Native lid pixels reach x4–11 at the rear crown, x2–13
        // one row lower, and the full width across the forward band.
        (float D,float Z,float Inset)[] lid={(0,13,0),(1.5f,14.25f,0),(4,14.9f,0),
            (7,15.05f,0),(9.5f,14.7f,1.35f),(11,14.25f,2.15f),(12,13.5f,3.75f)};
        const float low=12.25f;
        for(int i=1;i<lid.Length;i++)
        {
            var first=lid[i-1];var last=lid[i];
            var a=P(first.Inset,first.D,first.Z);var b=P(16-first.Inset,first.D,first.Z);
            var c=P(16-last.Inset,last.D,last.Z);var d=P(last.Inset,last.D,last.Z);
            var e=a with {Z=low};var f=b with {Z=low};var g=c with {Z=low};var h=d with {Z=low};
            Quad(a,b,c,d,Vector3.UnitZ);
            Quad(e,h,g,f,-Vector3.UnitZ);
            Quad(e,a,d,h,-Vector3.UnitX);
            Quad(f,g,c,b,Vector3.UnitX);
            if(i==1)Quad(e,f,b,a,Vector3.UnitY);
            if(i==lid.Length-1)Quad(h,d,c,g,-Vector3.UnitY);
        }
    }

    void SignBoard(int width,int lower,int upper,int postLeft,int postRight)
    {
        Box(postLeft,postRight,0,3,0,lower);
        Box(1,width-1,1,4,lower,upper);
        Box(0,1,1,4,lower+1,upper-1);
        Box(width-1,width,1,4,lower+1,upper-1);
        Box(postLeft,postRight,1,3,upper,upper+2);
    }

    void SplayedLeg(float left,float right,float front,float back,float dx,float dd,float top)
    {
        int start=faces.Count;
        Box(left,right,front,back,0,top);
        Vector3 Move(Vector3 p)=>p+new Vector3(dx,-dd,0)*(p.Z/top);
        for(int i=start;i<faces.Count;i++)
        {
            var (a,b,c,n)=faces[i];
            faces[i]=(Move(a),Move(b),Move(c),n);
        }
    }
}
