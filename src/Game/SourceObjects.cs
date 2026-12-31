using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

internal sealed partial class Capture
{
    // Snapshot game references on the game thread. Finish only sees private
    // pixels, instance IDs and source rectangles, even if a draw was occluded.
    sealed record BuildingFrame(int Owner,Kind Kind,Design Design,Rectangle Bounds,int Foot,int Depth);
    readonly Dictionary<Atlas,List<BuildingFrame>> buildingFrames=new();

    void ReadObjectAssets(GameLocation location,Func<Texture2D,Atlas> read)
    {
        if(location is not Farm)return;
        foreach(var b in location.buildings)
        {
            if(b.isUnderConstruction() || b.texture==null)continue;
            string type=b.buildingType.Value?.ToLowerInvariant()??"";
            var rect=b.getSourceRect();
            string path=b.textureName().Replace('\\','/').ToLowerInvariant();
            string family=path.StartsWith("buildings/")?path[10..]:type;
            var design=Designs.Building(family,rect.Y,Design.None);
            if(design==Design.None)design=Designs.Building(type,rect.Y,Design.None);
            // Multi-pass fixtures (ponds, bowls, bins and mill sails)
            // retain their specialized components.
            if(!BuildingModels.Supports(design) || rect.Width is <1 or >256 || rect.Height is <1 or >256)continue;
            int tx=b.tileX.Value,ty=b.tileY.Value;
            int foot=(ty+b.tilesHigh.Value)*16-region.Y;
            var offset=b.GetData()?.DrawOffset??default;
            int x=tx*16-region.X+(int)MathF.Round(offset.X),y=foot-rect.Height+(int)MathF.Round(offset.Y);
            var bounds=new Rectangle(x,y,rect.Width,rect.Height);
            if(!bounds.Intersects(new Rectangle(0,0,w,h)))continue;
            var texture=b.paintedTexture??b.texture.Value;
            if(texture==null || texture.IsDisposed)continue;
            var atlas=read(texture);
            if(atlas.Art is not { } ink || rect.X<0 || rect.Y<0 ||
                rect.Right>atlas.Width || rect.Bottom>atlas.Height)continue;
            var body=new Cutout(x+rect.Width/2,bounds.Bottom,rect.Width,rect.Height){CompleteArt=true};
            ObjectAsset.PaintFrame(body,x,y,rect.Width,rect.Height,
                (u,v)=>ink[(rect.Y+v)*atlas.Width+rect.X+u].PackedValue);
            if(ObjectAsset.Bounds(body) is not { } box)continue;
            Kind kind=BuildingModels.KindOf(design);
            int id=kinds.Count;
            var origin=new SpriteOrigin(path,rect.X,rect.Y,rect.Width,rect.Height);
            var instance=new BuildingFrame(id,kind,design,bounds,foot,b.tilesHigh.Value*16);
            if(!buildingFrames.TryGetValue(atlas,out var frames))buildingFrames.Add(atlas,frames=new());
            frames.Add(instance);
            kinds.Add(kind);
            world.Objects.Add(id,new("building:"+design,tx,ty,origin,Array.Empty<ObjectPart>(),body));
            world.Paint.Add(id,body);
            reviewSources.Add(id,origin);
            silhouettes.Add(id,new(box.Left,box.Top,box.Width,box.Height));
            anchors.Add(id,(foot,instance.Depth));
            designs.Add(id,design);
        }

        if(!location.IsOutdoors)return;
        var map=location.Map;
        var groups=new Dictionary<(xTile.Tiles.TileSheet Sheet,MapTree Plant),List<ObjectPart>>();
        foreach(var layer in map.Layers)
        {
            if(!ObjectAsset.DrawLayer(layer.Id))continue;
            for(int y=0;y<layer.LayerHeight;y++)
            for(int x=0;x<layer.LayerWidth;x++)
            {
                if(layer.Tiles[x,y] is not xTile.Tiles.StaticTile tile || tile.TileSheet.SheetWidth!=25)continue;
                var part=new ObjectPart(layer.Id,x,y,tile.TileIndex);
                var sheet=tile.TileSheet;
                if(ObjectAsset.Plant(ShoreCatalog.Family(sheet.ImageSource),sheet.SheetWidth,part) is not { } plant)continue;
                if(!groups.TryGetValue((sheet,plant),out var cells))groups.Add((sheet,plant),cells=new());
                cells.Add(part);
            }
        }
        var sheets=new Dictionary<xTile.Tiles.TileSheet,Atlas>();
        foreach(var ((sheet,plant),cells) in groups)
        {
            if(!ObjectAsset.Rooted(plant,cells,map.DisplayHeight/64))continue;
            var group=plant with { X=plant.X-region.X/16,Y=plant.Y-region.Y/16 };
            int left=group.X*16,top=group.Y*16;
            var bounds=new Rectangle(left,top,group.Width*16,group.Rows*16);
            if(!bounds.Intersects(new Rectangle(0,0,w,h)) || forest.ContainsKey(group))continue;
            if(!sheets.TryGetValue(sheet,out var tex))
                sheets[sheet]=tex=read(Game1.content.Load<Texture2D>(sheet.ImageSource));
            if(tex.Width!=400 || tex.Height<(group.Row+group.Rows)*16 || tex.Art is not { } ink)continue;
            if(!treeAlpha.TryGetValue(tex,out var alpha))
                treeAlpha[tex]=alpha=Array.ConvertAll(ink,c=>c.A);
            var body=group.Make(h,0,alpha,tex.Width,i=>ink[i].PackedValue);
            foreach(var cell in ObjectAsset.Slots(group))
                ObjectAsset.PaintFrame(body,cell.X*16,cell.Y*16,16,16,
                    (u,v)=>ink[(cell.Tile/25*16+v)*tex.Width+cell.Tile%25*16+u].PackedValue);
            if(body.Top==0)continue;
            body.CompleteArt=true;
            int id=kinds.Count;
            kinds.Add(Kind.Canopy);
            body.ProxyOwner=id;
            forest.Add(group,body);
            var origin=new SpriteOrigin(tex.Name,group.Column*16,group.Row*16,bounds.Width,bounds.Height);
            world.Objects.Add(id,new($"plant:outdoorsTileSheet:{group.Column},{group.Row}",
                plant.X,plant.Y,origin,cells.AsReadOnly(),body));
            silhouettes.Add(id,bounds);
            anchors.Add(id,(body.Y,0));
        }
    }

    BuildingFrame? NativeBuilding(Atlas atlas,Vector2 lo,Vector2 hi)
    {
        if(!buildingFrames.TryGetValue(atlas,out var instances))return null;
        var area=new Rectangle((int)MathF.Round(lo.X),(int)MathF.Round(lo.Y),
            (int)MathF.Round(hi.X-lo.X),(int)MathF.Round(hi.Y-lo.Y));
        BuildingFrame? match=null;
        foreach(var frame in instances)
        {
            if(!frame.Bounds.Contains(area))continue;
            if(frame.Bounds==area)return frame;
            if(match!=null)return null;
            match=frame;
        }
        return match;
    }
}
