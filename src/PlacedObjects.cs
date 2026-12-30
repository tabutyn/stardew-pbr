using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

internal sealed partial class Capture
{
    readonly WorldGeometry world=new();
    readonly HashSet<int> craftableOwners=new();
    readonly Dictionary<(int,int),int> objects=new();
    readonly Dictionary<(int,int),int> outputs=new();
    readonly Dictionary<(int,int),int> icons=new();
    readonly List<Vector2> crabPots=new();
    readonly record struct PlacardDraw(int Owner,Atlas Atlas,Rectangle Source,bool Large);
    readonly Dictionary<(int,int),PlacardDraw> placards=new();
    readonly Dictionary<int,Atlas> resourceTextures=new();
    readonly record struct ClumpArt(Kind Kind,int Width,int Height,int Tile,string? Asset=null,Point Source=default);
    readonly Dictionary<(int X,int Y),ClumpArt> resourceClumps=new();

    internal static FenceCell PlacedFence(GameLocation farm,Vector2 tile,Fence fence,int id,int left,int top)
    {
        bool gate=fence.isGate.Value;
        Links links=Links.None;
        void Connect(int dx,int dy,Links bit)
        {
            if(farm.objects.TryGetValue(tile+new Vector2(dx,dy),out var next) &&
               next is Fence peer && peer.health.Value>0 && fence.health.Value>0 &&
               (gate || !peer.isGate.Value && (peer.ItemId==fence.ItemId || peer.countsForDrawing(fence.ItemId))))links|=bit;
        }
        Connect(-1,0,Links.West);Connect(1,0,Links.East);
        Connect(0,-1,Links.North);Connect(0,1,Links.South);
        uint ink=fence.ItemId switch {
            "323"=>0xff878792u,"324"=>0xff937d71u,"298"=>0xff426098u,_=>0xff3a527fu
        };
        return new(id,left+8,top+9,links,gate,fence.gatePosition.Value==Fence.gateOpenedPosition,ink,
            NativeWood:fence.ItemId=="322" && fence.health.Value>0,Material:fence.health.Value>0?fence.ItemId:null);
    }

    // Read the actual placed entities before considering their draw calls.
    // Keep local atlas pixels so a rock revealed from the side never reads
    // the overlapping tree's paint from the composited map.
    void ReadObjects(GameLocation farm,Func<Texture2D,Atlas> pixelsFor)
    {
        // Register roots before rasterizing. A cap, leaf canopy and stump
        // may use different source rectangles and end on different ink rows.
        if(farm is Farm && Game1.mailbox.Count>0)
        {
            var tile=Game1.player.getMailboxPosition();
            mailbox=new Point(tile.X*16-region.X,tile.Y*16-region.Y);
        }
        foreach(var (tile,feature) in farm.terrainFeatures.Pairs)
        {
            int x=(int)tile.X-region.X/16,y=(int)tile.Y-region.Y/16;
            if(feature is StardewValley.TerrainFeatures.HoeDirt {crop:{ } crop} && detached?.Crops.Owns(tile,crop)!=true &&
                x>=-2 && y>=-1 && x*16<w+16 && y*16<h+48)
                crops[(x,y)]=(crop.overrideTexturePath.Value,crop.raisedSeeds.Value,
                    SpriteProfiles.CropShape(crop.netSeedIndex.Value,!crop.dead.Value && crop.currentPhase.Value==crop.phaseDays.Count-1));
            if(feature is StardewValley.TerrainFeatures.FruitTree orchard)
                ReadOrchard(orchard,x,y,pixelsFor);
            if(feature is not StardewValley.TerrainFeatures.Tree tree || detached?.Trees.Owns(tree)==true)continue;
            if(x>=-2 && y>=0 && x*16<w+32 && y*16<h+112)
            {
                var art=trees[(x,y)]=MapGeometry.TreeAt(x,y);
                if(SaplingFrame.ForStage(tree.growthStage.Value) is { } frame)
                    art.WildTree=new(WildTreeGeometry.Sapling(tree.treeType.Value,frame.Height),tree.flipped.Value);
            }
        }
        foreach(var clump in farm.resourceClumps)
        {
            if(detached?.Resources.Owns(clump)==true)continue;
            int x=(int)clump.Tile.X-region.X/16,y=(int)clump.Tile.Y-region.Y/16;
            var foot=(x,y+clump.height.Value-1);
            int width=clump.width.Value*16,height=clump.height.Value*16;
            if(clump is StardewValley.TerrainFeatures.GiantCrop giant && giant.GetData() is {Texture:{Length:>0} texture} data)
            {
                resourceClumps[foot]=new(Kind.GiantCrop,width,height+16,-1,
                    texture.Replace((char)92,'/').ToLowerInvariant(),data.TexturePosition);
                continue;
            }
            int index=clump.parentSheetIndex.Value;
            Kind? kind=index switch
            {
                600=>Kind.Stump,
                602=>Kind.FallenLog,
                622 or 672 or 752 or 754 or 756 or 758=>Kind.Rock,
                _=>null
            };
            if(kind is not Kind solid)continue;
            resourceClumps[foot]=new(solid,width,height,index);
        }
        foreach(var (tile,obj) in farm.objects.Pairs)
        {
            if(detached?.Owns(tile)==true)continue;
            int x=(int)tile.X-region.X/16,y=(int)tile.Y-region.Y/16;
            // Allow art to overhang the window from neighbouring tiles.
            if(x < -4 || y < -1 || x*16>=w+16 || y*16>=h+112)continue;
            Atlas? loose=null;
            if(live && LiveObjects.Loose(obj) && ItemRegistry.GetData(obj.QualifiedItemId)?.GetTexture() is {IsDisposed:false} sheet)
                loose=pixelsFor(sheet);
            var style=obj.QualifiedItemId is "(O)599" or "(O)621" or "(O)645"?LiveObjects.ReadSprinkler(obj):default;
            var item=new Item(obj.Name,obj.QualifiedItemId,obj is StardewValley.Objects.Chest,
                obj is Fence,obj.bigCraftable.Value,loose,style);
            items[(x,y)]=item;
            int left=x*16,top=y*16;
            if(obj is StardewValley.Objects.CrabPot pot && obj.GetType()==typeof(StardewValley.Objects.CrabPot))
                crabPots.Add(new Vector2(left,top)+pot.directionOffset.Value/4);
            if(left<0 || top<0 || left>=w || top>=h)continue;
            int Add(Kind k)
            {
                int id=kinds.Count;
                kinds.Add(k);
                objects[(x,y)]=id;
                return id;
            }
            if(obj is Fence fence)
            {
                int id=Add(Kind.Fence);
                world.Fence(PlacedFence(farm,tile,fence,id,left,top));
                silhouettes[id]=new Rectangle(left,top-5,16,16);
                continue;
            }
            bool stone=obj.IsBreakableStone() || obj.Name=="Stone";
            bool weed=!stone && !obj.bigCraftable.Value && obj.IsWeeds();
            bool twig=!stone && !weed && obj.IsTwig();
            bool material=(twig || LiveObjects.Loose(obj)) && ForageArt.Item(obj.QualifiedItemId)!=ForageForm.None;
            if(!stone && !weed && !material && !obj.bigCraftable.Value)continue;
            var data=ItemRegistry.GetData(obj.QualifiedItemId);
            if(data==null)continue;
            var tex=data.GetTexture();
            var rect=data.GetSourceRect();
            if(rect.Width!=16 || rect.Height is not (16 or 32) || tex.IsDisposed ||
                !tex.Bounds.Contains(rect))continue;
            var atlas=pixelsFor(tex);
            atlas.Coverage?.Include(rect.X,rect.Y,rect.Width,rect.Height);
            var art=atlas.Art;
            if(art==null)continue;
            bool secondary=tex==Game1.objectSpriteSheet_2;
            bool native=rect.Height==16 && (tex==Game1.objectSpriteSheet || secondary);
            var tuft=weed && native?GroundTuft.Match(secondary,tex.Width/16,rect.X,rect.Y):TuftForm.None;
            var forage=material && native?ForageArt.Match(obj.QualifiedItemId,tex.Width/16,rect.X,rect.Y,secondary):ForageForm.None;
            if(weed && tuft==TuftForm.None || material && forage==ForageForm.None)continue;
            var kind=stone?Kind.Rock:weed?Kind.Brush:material?(twig?Kind.Twig:Kind.Prop):Classify("tilesheets/craftables",rect.X,rect.Y,rect.Height,x,y,item)??Kind.Box;
            var model=stone||weed||material?Design.None:Designs.Craft(rect.Y/32*(tex.Width/16)+rect.X/16,
                obj.Name,obj is StardewValley.Objects.Chest,obj.QualifiedItemId);
            // The rendered atlas cell supplies the seasonal pot and foliage.
            // Reading the registry's spring frame here would leave old leaves
            // in the winter vessel even after the draw was captured.
            if(PlanterArt.Model(model))
            {
                if(tex==Game1.bigCraftableSpriteSheet)continue;
                model=Design.Plant;
            }
            int owner=Add(kind);
            bool standing=StandingSign.Model(model);
            bool storage=NativeStorage.Model(model) && rect.Height==32;
            bool capsule=CapsuleArt.Model(model) && rect.Height==32;
            bool mineProp=MinePropArt.Model(model);
            bool opaqueOnly=Builder.OpaqueCraftable(model);
            var layer=new Cutout(left+8,top+16,16,rect.Height);
            SpriteProfiles.Stamp? resourceStamp=null;
            var ore=stone && native?OreGeometry.Match(secondary,tex.Width/16,rect.X,rect.Y):Boulder.None;
            bool mirrored=(ore!=Boulder.None || weed || material) && obj.flipped.Value;
            if(stone || weed || material)
            {
                resourceTextures[owner]=atlas;
                var profile=weed?new ShrubProfile(ShrubForm.GroundTuft,Tuft:tuft):default;
                resourceStamp=profiles.Shape(owner,left,top+16-rect.Height,16,rect.Height,ore,mirrored:mirrored,shrub:profile,forage:forage);
            }
            int l=16,r=0,u=rect.Height,b=0;
            for(int v=0;v<rect.Height;v++)
            for(int j=0;j<16;j++)
            {
                var color=art[(v+rect.Y)*tex.Width+rect.X+(mirrored?15-j:j)];
                if((capsule?!CapsuleArt.Solid(color.PackedValue):mineProp?!MinePropArt.Solid(color.A):
                     opaqueOnly?color.A!=255:!ForageArt.Solid(forage,color.A)) ||
                    standing && StandingSign.FootPaint(v,color.PackedValue) ||
                    storage && !NativeStorage.SolidColor(color.PackedValue) ||
                    ore!=Boulder.None && !OreGeometry.Solid(color.PackedValue) ||
                    weed && !GroundTuft.Solid(color.PackedValue))continue;
                int xSample=left+j,ySample=top+16-rect.Height+v;
                layer.Paint(xSample,ySample,color.PackedValue);
                resourceStamp?.Set(xSample,ySample,(byte)Math.Max(1,(color.R+2*color.G+color.B)/4));
                l=Math.Min(l,j);r=Math.Max(r,j+1);u=Math.Min(u,v);b=Math.Max(b,v+1);
            }
            if(r>l)
            {
                world.Paint[owner]=layer;
                silhouettes[owner]=storage || capsule || DisplayArt.Sloth(model)?new Rectangle(left,top-16,16,32):
                    new Rectangle(left+l,top+16-rect.Height+u,r-l,b-u);
                if(storage && obj is StardewValley.Objects.Chest chest && ChestArt.TryPose(chest,out var pose))
                    turns[owner]=NativeStorage.Opening(model,pose.Start,pose.Lid);
                if(model!=Design.None)designs[owner]=model;
                if(TreeCollectors.IsTapper(model) && farm.terrainFeatures.TryGetValue(tile,out var host) &&
                    host is StardewValley.TerrainFeatures.Tree tree && tree.growthStage.Value>=5 && !tree.stump.Value)
                {
                    world.TreeMounts[owner]=(left+8,top+16);
                    if(detached?.Trees.Bark(tree) is { } bark)world.TapperBark[owner]=bark;
                }
                if(standing && obj is StardewValley.Objects.Sign sign &&
                    sign.displayItem.Value is StardewValley.Object shown && shown.GetType()==typeof(StardewValley.Object) &&
                    ItemRegistry.GetData(shown.QualifiedItemId) is { } display)
                {
                    var displayAtlas=display.GetTexture();
                    var source=display.GetSourceRect(0,shown.ParentSheetIndex);
                    bool large=shown.bigCraftable.Value;
                    if(!displayAtlas.IsDisposed && source.Width==16 && source.Height==(large?32:16) &&
                        displayAtlas.Bounds.Contains(source) && sign.displayType.Value==(large?3:1))
                        placards[(x,y)]=new(owner,pixelsFor(displayAtlas),source,large);
                }
            }
            if(obj.readyForHarvest.Value && obj.heldObject.Value!=null)outputs[(x,y)]=owner;
        }
    }

    bool PaintPlacard(Draw q,Vector2 lo,Vector2 hi,int left,int top,int right,int bottom)
    {
        if(placards.Count==0 || q.Texture.Art is not { } atlas || q.Right.Y!=0 || q.Down.X!=0 ||
            hi.X-lo.X>17 || hi.Y-lo.Y>17 || q.Right.X<=0 || q.Down.Y<=0)return false;
        int tileX=(int)MathF.Floor((lo.X+hi.X)/32);
        int row=(int)MathF.Floor(lo.Y/16);
        for(int tileY=row;tileY<=row+1;tileY++)
        {
            if(!placards.TryGetValue((tileX,tileY),out var display) || display.Atlas!=q.Texture ||
                Math.Abs(q.Uv.X-display.Source.X)>.02f || Math.Abs(q.Uv.Y-display.Source.Y)>.02f ||
                Math.Abs(q.Span.X-display.Source.Width)>.02f || Math.Abs(q.Span.Y-display.Source.Height)>.02f ||
                !StandingSign.DisplayPlacement(lo.X-tileX*16,lo.Y-tileY*16,hi.X-lo.X,hi.Y-lo.Y,display.Large))continue;
            int id=display.Owner;
            var face=world.Paint[id];
            if(lo.X<face.Left-1 || hi.X>face.Left+face.Width+1 || lo.Y<face.Y-30 || hi.Y>face.Y-7)continue;
            if(!world.PlacardInk.TryGetValue(id,out var overlay))
                world.PlacardInk[id]=overlay=new Cutout(face.X,face.Y,face.Width,face.Height);
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
            {
                if(!face.Covers(x,y))continue;
                float u=(x+.5f-q.Origin.X)/q.Right.X,v=(y+.5f-q.Origin.Y)/q.Down.Y;
                if(u<0 || v<0 || u>=1 || v>=1)continue;
                int sx=(int)(q.Uv.X+u*q.Span.X),sy=(int)(q.Uv.Y+v*q.Span.Y);
                if((uint)sx>=q.Texture.Width || (uint)sy>=q.Texture.Height)continue;
                uint ink=atlas[sy*q.Texture.Width+sx].PackedValue;
                if(ink!=0)overlay.Paint(x,y,WorldGeometry.IconInk(overlay.Pixel(x,y),ink,q.Tint.PackedValue));
            }
            return true;
        }
        return false;
    }

    // Resolve the output relative to its actual parent, including the
    // game's small bobbing offset. Two consecutive colored-object layers
    // share one panel. Do not treat the product as another placed object.
    readonly Dictionary<(int,int),Point> bubbles=new();
    void LocateBubble(Draw q)
    {
        if(!q.Texture.Cursors || MathF.Round(q.Uv.X)!=141 || MathF.Round(q.Uv.Y)!=465 ||
            MathF.Abs(q.Right.X-20)>.1f || MathF.Abs(q.Down.Y-24)>.1f)return;
        int cx=(int)MathF.Round(q.Origin.X+10),y=(int)MathF.Round(q.Origin.Y);
        var key=(cx/16,(int)MathF.Round((y+29)/16f));
        if(!MailLayer(q,20,24).HasValue && outputs.ContainsKey(key))bubbles[key]=new(cx,y);
    }

    int Sign(Draw q,Vector2 lo,Vector2 hi)
    {
        if(bubbles.Count==0 || hi.X-lo.X>21 || hi.Y-lo.Y>25)return -1;
        int cx=(int)MathF.Round((lo.X+hi.X)/2),top=(int)MathF.Round(lo.Y);
        var key=(cx/16,(int)MathF.Round((top+28)/16f));
        if(!bubbles.TryGetValue(key,out var bubble) || Math.Abs(cx-bubble.X)>1)return -1;
        bool back=q.Texture.Cursors && MathF.Round(q.Uv.X)==141 && MathF.Round(q.Uv.Y)==465;
        if(!back && (Math.Abs(top-bubble.Y-2)>1 || MathF.Abs(hi.X-lo.X-16)>.1f || MathF.Abs(hi.Y-lo.Y-16)>.1f))return -1;
        var stamp=(outputs[key],back?0:1);
        if(!icons.TryGetValue(stamp,out int id))
        {
            icons[stamp]=id=kinds.Count;
            kinds.Add(Kind.Decor);
            var panel=new Cutout(bubble.X,bubble.Y+24,20,24);
            world.Sign(id,panel,bubble.X,key.Item2*16+12,!back);
        }
        return id;
    }
}
