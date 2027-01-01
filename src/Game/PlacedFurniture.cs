using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Objects;
using System.Reflection;

namespace StardewPBR;

internal sealed class PlacedFurniture
{
    internal readonly record struct Layer(Rectangle Source,Point Draw);
    internal readonly record struct Piece(Rectangle Source,Rectangle Draw,int Depth,int Turn,Design Design,Layer[]? Layers=null,BedLayout? Bed=null,BookcaseLayout? Bookcase=null,DresserLayout? Dresser=null,UpholsteryLayout? Upholstery=null,AquariumLayout? Aquarium=null,FixtureLayout? Fixture=null,bool FixtureLit=false,HearthLayout? Hearth=null,bool HearthLit=false,Rectangle? WindowPair=null,IndoorPlantLayout? IndoorPlant=null,IndoorWall.Span? Mount=null)
    {
        internal bool ScreenLit {get;init;}=false;
        internal (int X,int Y) Foot {get;init;}=default;
    }

    internal static (int X,int Y) Footprint(Rectangle bounds,MapWindow area)=>
        (bounds.Center.X/4-area.X,bounds.Bottom/4-area.Y);

    readonly Dictionary<Capture.Atlas,List<Piece>> textures=new();
    readonly HashSet<Point> hearthFlames=new();
    readonly Dictionary<(Capture.Atlas,Rectangle,Point),Cutout> frozen=new();

    internal Cutout? TableDraw(Capture.Atlas atlas,Vector2 at,Vector2 uv,Vector2 span)
    {
        if(frozen.Count==0)return null;
        var source=new Rectangle((int)MathF.Round(uv.X),(int)MathF.Round(uv.Y),
            (int)MathF.Round(Math.Abs(span.X)),(int)MathF.Round(Math.Abs(span.Y)));
        var position=new Point((int)MathF.Round(at.X),(int)MathF.Round(at.Y));
        return frozen.GetValueOrDefault((atlas,source,position));
    }

    // TV.screen is set for an active broadcast and cleared by turnOffTV.
    // Capture only a boolean on the main thread, never the animated sprite.
    static readonly FieldInfo? Screen=typeof(TV).GetField("screen",BindingFlags.Instance|BindingFlags.NonPublic);
    internal static TemporaryAnimatedSprite? Broadcast(TV tv)=>Screen?.GetValue(tv) as TemporaryAnimatedSprite;
    internal static bool Broadcasting(Furniture f)=>f is TV && f.QualifiedItemId=="(F)1466" && Screen?.GetValue(f)!=null;

    static readonly FieldInfo? DrawOrigin=typeof(Furniture).GetField("drawPosition",
        BindingFlags.Instance|BindingFlags.NonPublic);

    static readonly FieldInfo? SourceIndexOffset=typeof(Furniture).GetField("sourceIndexOffset",
        BindingFlags.Instance|BindingFlags.NonPublic);

    internal static Rectangle Source(Furniture furniture)
    {
        var source=furniture.sourceRect.Value;
        // Vanilla draws windows from the offset frame in rain and at
        // night. Match the frame actually submitted to SpriteBatch.
        if(furniture.furniture_type.Value==Furniture.window &&
            SourceIndexOffset?.GetValue(furniture) is Netcode.NetInt offset)
            source.Offset(source.Width*offset.Value,0);
        return source;
    }

    internal static Vector2 Position(Furniture furniture,Rectangle bounds,Rectangle source)=>
        DrawOrigin?.GetValue(furniture) is Netcode.NetVector2 native
            ?native.Value/4:new Vector2(bounds.X/4f,bounds.Bottom/4f-source.Height);

    internal PlacedFurniture(GameLocation location,MapWindow area,Func<Texture2D,Capture.Atlas> pixelsFor,InteriorBuilder? walls,LiveFurniture? dynamicLayer=null)
    {
        if(dynamicLayer==null && location.furniture.Any(f=>f.IsTable()))
            LiveFurniture.CaptureTables(location,area,(texture,rect,at,body)=>frozen[(pixelsFor(texture),rect,at)]=body);
        foreach(var furniture in location.furniture)
        {
            if(dynamicLayer?.Owns(furniture)==true)continue;
            var item=ItemRegistry.GetData(furniture.QualifiedItemId);
            if(item==null)continue;
            var texture=item.GetTexture();
            var source=Source(furniture);
            if(texture.IsDisposed || source.IsEmpty || !texture.Bounds.Contains(source))continue;

            var bounds=furniture.GetBoundingBox();
            int depth=bounds.Height/4;
            var position=Position(furniture,bounds,source);
            int left=(int)MathF.Round(position.X)-area.X,top=(int)MathF.Round(position.Y)-area.Y;
            var draw=new Rectangle(left,top,source.Width,source.Height);
            var atlas=pixelsFor(texture);
            int turn=Turn(furniture);
            var group=new Rectangle(source.X-DresserLayout.Offset(turn),source.Y,DresserLayout.AtlasWidth,48);
            var fixture=FixtureLayout.Stock(furniture.QualifiedItemId);
            if(fixture is { } layout && (source.Width!=FixtureArt.Width || source.Height!=layout.Height || furniture.flipped.Value))
                fixture=null;
            Rectangle? windowPair=null;
            if(fixture?.Kind==FixtureKind.Window)
            {
                var day=furniture.sourceRect.Value;
                if((source.X==day.X || source.X==day.Right) &&
                    texture.Bounds.Contains(new Rectangle(day.X,day.Y,day.Width*2,day.Height)))
                    windowPair=day;
                else fixture=null;
            }
            var hearth=source.Width==HearthArt.Width && source.Height==HearthArt.Height && !furniture.flipped.Value
                ?HearthLayout.Stock(furniture.QualifiedItemId):null;
            bool fire=hearth!=null && furniture.IsOn;
            if(fire)
            {
                hearthFlames.Add(new(left+7,top+56));
                hearthFlames.Add(new(left+13,top+56));
            }
            if(!textures.TryGetValue(atlas,out var pieces))textures[atlas]=pieces=new();
            Piece piece=furniture is RandomizedPlantFurniture plant
                ?Plant(plant,texture,draw,depth)
                :new(source,draw,depth,turn,Model(furniture),Bed:source.Height==BedLayout.Height &&
                    source.Width is 32 or 48 && source.Right+source.Width<=texture.Width && !furniture.flipped.Value
                        ?BedLayout.Stock(furniture.QualifiedItemId):null,
                    Bookcase:furniture.furniture_type.Value==Furniture.bookcase &&
                        BookcaseLayout.Stock(furniture.QualifiedItemId) is { } shelves &&
                        source.Width==shelves.Width && source.Height==shelves.Height && !furniture.flipped.Value
                        ?shelves:null,
                    Dresser:furniture.furniture_type.Value==Furniture.dresser &&
                        source.Width==DresserLayout.Width(turn) && source.Height==DresserLayout.Height(turn) &&
                        texture.Bounds.Contains(group)
                        ?DresserLayout.Stock(furniture.QualifiedItemId):null,
                    Upholstery:UpholsteryLayout.Stock(furniture.QualifiedItemId) is { } cushions &&
                        source.Width==cushions.FrameWidth(turn) && source.Height==cushions.FrameHeight(turn) &&
                        furniture.flipped.Value==(turn==3) &&
                        texture.Bounds.Contains(new Rectangle(source.X-cushions.Offset(turn),source.Y,cushions.AtlasWidth,cushions.Width))
                        ?cushions:null,
                    Aquarium:furniture is FishTankFurniture && AquariumLayout.Stock(furniture.QualifiedItemId) is { } tank &&
                        source.Width==tank.Width && source.Height==AquariumArt.Height &&
                        source.Right+source.Width<=texture.Width && !furniture.flipped.Value
                        ?tank:null,
                    Fixture:fixture,FixtureLit:fixture is { } emitter &&
                        (emitter.AlwaysLit || emitter.Kind!=FixtureKind.Window && furniture.lightSource!=null),
                    Hearth:hearth,HearthLit:fire,WindowPair:windowPair,IndoorPlant:IndoorPlant(furniture,texture,source),
                    Mount:walls?.Mount(furniture));
            pieces.Add(piece with {Foot=Footprint(bounds,area),ScreenLit=Broadcasting(furniture)});
        }
    }

    internal static IndoorPlantLayout? IndoorPlant(Furniture furniture,Texture2D texture,Rectangle source)=>
        !furniture.flipped.Value?IndoorPlantLayout.Match(furniture.QualifiedItemId,texture.Name,texture.Width/16,
            source.X,source.Y,source.Width,source.Height):null;

    internal bool HearthFlame(Vector2 at,Vector2 uv)=>
        HearthArt.FlameFrame((int)MathF.Round(uv.X),(int)MathF.Round(uv.Y)) && At(hearthFlames,at);

    static bool At(HashSet<Point> anchors,Vector2 at)
    {
        var point=new Point((int)MathF.Round(at.X),(int)MathF.Round(at.Y));
        return anchors.Contains(point) && Vector2.DistanceSquared(at,new(point.X,point.Y))<.0001f;
    }

    internal static IndoorCactusFrames? Cactus(Furniture? furniture)
    {
        if(furniture is not RandomizedPlantFurniture plant || furniture.QualifiedItemId!="(F)FreeCactus" ||
            furniture.flipped.Value)return null;
        var result=new IndoorCactusFrames(plant.topIndex.Value,plant.middleIndex.Value,plant.bottomIndex.Value);
        return result.Valid?result:null;
    }

    static Piece Plant(RandomizedPlantFurniture plant,Texture2D texture,Rectangle draw,int depth)
    {
        int columns=texture.Width/16;
        if(columns==0)return new(plant.sourceRect.Value,draw,depth,0,Design.FurniturePlant);
        var layers=new List<Layer>(3);
        void Add(int index,int firstRow,int dx,int dy)
        {
            if(index<0)return;
            var source=new Rectangle(index%columns*16,(firstRow+index/columns)*16,16,16);
            if(texture.Bounds.Contains(source))layers.Add(new(source,new(draw.X+dx,draw.Y+dy)));
        }
        Add(plant.topIndex.Value,0,-1,-24);
        Add(plant.middleIndex.Value,3,-1,-8);
        Add(plant.bottomIndex.Value,6,0,0);
        if(layers.Count==0)return new(plant.sourceRect.Value,draw,depth,0,Design.FurniturePlant);
        int x=layers.Min(t=>t.Draw.X),y=layers.Min(t=>t.Draw.Y);
        int right=layers.Max(t=>t.Draw.X+16),bottom=layers.Max(t=>t.Draw.Y+16);
        var layout=Cactus(plant) is { } cactus && IndoorCactusFrames.Matches(texture.Name,texture.Width,texture.Height)
            ?cactus.Layout():(IndoorPlantLayout?)null;
        return new(plant.sourceRect.Value,new(x,y,right-x,bottom-y),depth,0,Design.FurniturePlant,layers.ToArray(),
            IndoorPlant:layout);
    }

    // Two-frame pieces use frame 2 for a quarter turn. The game
    // has already swapped the sides of their placement rectangle.
    internal static int Turn(Furniture item)=>
        (item.rotations.Value==2?item.currentRotation.Value/2:item.currentRotation.Value)&3;

    internal static Design Model(Furniture furniture)
    {
        if(furniture.QualifiedItemId=="(F)1364")return Design.DecorativeBowl;
        if(!furniture.isGroundFurniture())return Design.FurniturePanel;
        if(furniture is FishTankFurniture)return Design.FurnitureTank;
        if(furniture is TV && furniture.QualifiedItemId=="(F)1466")return Design.FurnitureTubeTV;
        if(furniture is RandomizedPlantFurniture || IndoorPlantLayout.Stock(furniture.QualifiedItemId)!=null ||
            furniture.Name.StartsWith("House Plant",StringComparison.OrdinalIgnoreCase))return Design.FurniturePlant;
        return furniture.furniture_type.Value switch
        {
            Furniture.rug=>Design.None,
            Furniture.chair=>furniture.QualifiedItemId switch
            {
                "(F)0" or "(F)3" or "(F)6"=>Design.FurnitureSlatChair,
                "(F)9"=>Design.FurnitureMahoganyChair,
                "(F)12" or "(F)15"=>Design.FurnitureDinerChair,
                "(F)24" or "(F)27"=>Design.FurnitureOfficeChair,
                "(F)30" or "(F)31"=>Design.FurnitureOfficeStool,
                "(F)91"=>Design.FurnitureMetalChair,
                "(F)94"=>Design.FurnitureWoodStool,
                "(F)95"=>Design.FurnitureMetalStool,
                "(F)JojaStool"=>Design.FurnitureJojaStool,
                "(F)JunimoStool"=>Design.FurnitureJunimoStool,
                "(F)RetroStool"=>Design.FurnitureRetroStool,
                "(F)WizardStool"=>Design.FurnitureWizardStool,
                "(F)PlasticLawnChair"=>Design.FurnitureLawnChair,
                "(F)18"=>Design.FurnitureCountryChair,
                "(F)21"=>Design.FurnitureBreakfastChair,
                "(F)67" or "(F)70" or "(F)85"=>Design.FurnitureDiningChair,
                "(F)73" or "(F)76"=>Design.FurniturePlushSeat,
                "(F)79"=>Design.FurnitureWinterChair,
                "(F)82"=>Design.FurnitureGroovyChair,
                "(F)RetroChair"=>Design.FurnitureRetroChair,
                "(F)DesertChair"=>Design.FurnitureDesertChair,
                "(F)JojaChair"=>Design.FurnitureJojaChair,
                "(F)64"=>Design.FurnitureDarkThrone,
                "(F)128"=>Design.FurnitureKingChair,
                "(F)131"=>Design.FurnitureCrystalChair,
                "(F)WizardChair"=>Design.FurnitureWizardChair,
                "(F)134"=>Design.FurnitureTropicalChair,
                "(F)88"=>Design.FurnitureStumpSeat,
                "(F)JunimoChair"=>Design.FurnitureJunimoChair,
                _=>Design.FurnitureSeat
            },
            Furniture.bench=>furniture.QualifiedItemId switch
            {
                "(F)192" or "(F)197" or "(F)202"=>Design.FurnitureSlatBench,
                "(F)207"=>Design.FurnitureMahoganyBench,
                "(F)212"=>Design.FurnitureModernBench,
                _=>Design.FurnitureSeat
            },
            Furniture.couch or Furniture.armchair=>Design.FurnitureSofa,
            Furniture.table or Furniture.longTable=>furniture.QualifiedItemId switch
            {
                "(F)1120" or "(F)1122" or "(F)1124" or "(F)1126"=>Design.FurniturePlankTable,
                "(F)1391" or "(F)1393" or "(F)1395" or "(F)1397" or
                    "(F)JojaEndTable" or "(F)GrayJojaEndTable"=>Design.FurnitureEndTable,
                "(F)724" or "(F)JojaCoffeeTable" or "(F)GrayJojaCoffeeTable"=>Design.FurnitureCoffeeTable,
                "(F)727"=>Design.FurnitureStoneSlab,
                "(F)800" or "(F)807"=>Design.FurnitureClothTable,
                "(F)BountifulDiningTable"=>Design.FurnitureFeastTable,
                "(F)1224"=>Design.FurnitureModernTeaTable,
                "(F)814"=>Design.FurnitureDiningTable,
                "(F)821"=>Design.FurnitureSteelDiningTable,
                "(F)1134"=>Design.FurniturePubTable,
                "(F)1136"=>Design.FurnitureLuxuryTable,
                "(F)1216" or "(F)1218" or "(F)1220"=>Design.FurnitureTeaTable,
                "(F)1222"=>Design.FurnitureMahoganyTeaTable,
                "(F)1128" or "(F)1130" or "(F)1132" or "(F)1138" or "(F)1142" or "(F)1144" or
                    "(F)1146" or "(F)1148" or "(F)1150" or "(F)DesertTable" or "(F)JojaTable" or
                    "(F)WizardTable" or "(F)RetroTable"=>Design.FurnitureSquareTable,
                "(F)1140" or "(F)1226" or "(F)1399" or "(F)1400" or "(F)1401" or
                    "(F)DesertEndTable"=>Design.FurnitureShortTable,
                "(F)WizardEndTable" or "(F)RetroEndTable"=>Design.FurnitureLowEndTable,
                "(F)JunimoTable"=>Design.FurnitureJunimoTable,
                "(F)JunimoEndTable"=>Design.FurnitureJunimoEndTable,
                _=>Design.FurnitureTable
            },
            Furniture.dresser or Furniture.bookcase or Furniture.other=>Design.FurnitureCabinet,
            Furniture.fireplace=>furniture.QualifiedItemId=="(F)1794"?Design.StoneFireplace:Design.FurnitureHearth,
            Furniture.bed=>Design.FurnitureBed,
            Furniture.lamp or Furniture.torch=>Design.Lamp,
            _ when furniture.Name.EndsWith("Pillar",StringComparison.Ordinal)=>Design.Post,
            _=>Design.Figure
        };
    }

    internal Piece? Match(Capture.Atlas texture,Vector2 xy,Vector2 uv,Vector2 span)
    {
        if(!textures.TryGetValue(texture,out var pieces))return null;
        int u=(int)MathF.Round(uv.X),v=(int)MathF.Round(uv.Y);
        int w=(int)MathF.Round(Math.Abs(span.X)),h=(int)MathF.Round(Math.Abs(span.Y));
        var rect=new Rectangle(u,v,w,h);
        Piece? found=null;
        float nearest=8;
        foreach(var piece in pieces)
        {
            if(piece.Layers!=null)
            {
                foreach(var part in piece.Layers)
                {
                    float score=Distance(part.Source,part.Draw);
                    if(score<nearest){nearest=score;found=piece;}
                }
                continue;
            }
            var source=piece.Source;
            if(!source.Contains(rect))
            {
                // Paired furnishings draw their front or lit layer over
                // the same world rectangle.
                if(piece.Design is not (Design.FurnitureBed or Design.FurnitureTank) && piece.Fixture?.Paired!=true)continue;
                source.Offset(source.Width,0);
            }
            float distance=Distance(source,piece.Draw.Location);
            if(distance>=nearest || piece.Mount!=null && distance>.5f)continue;
            found=piece;
            nearest=distance;
        }
        return found;

        float Distance(Rectangle source,Point draw)
        {
            if(!source.Contains(rect))return float.PositiveInfinity;
            int dx=span.X<0?source.Right-rect.Right:u-source.X;
            int dy=span.Y<0?source.Bottom-rect.Bottom:v-source.Y;
            return Math.Abs(xy.X-draw.X-dx)+Math.Abs(xy.Y-draw.Y-dy);
        }
    }
}
