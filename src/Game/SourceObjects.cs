using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace StardewPBR;

internal sealed partial class Capture
{
    // Snapshot game references on the game thread. Finish only sees private
    // pixels, instance IDs and source rectangles, even if a draw was occluded.
    readonly List<(ObjectPart Part, Atlas Sheet)> logParts=new();

    readonly Dictionary<(int X,int Y,string Path),(int X,int Y)> fixtures=new();

    void ReadObjectAssets(GameLocation location,Func<Texture2D,Atlas> read)
    {
        if(location is not Farm)
        {
            BindBuildings(null);
            return;
        }
        var buildingFrames=new Dictionary<Atlas,List<BuildingModels.Instance>>();
        var recorded=draws.Select(d=>(d.Texture,(int)MathF.Round(d.Origin.X),(int)MathF.Round(d.Origin.Y),
            (int)MathF.Round(d.Right.X),(int)MathF.Round(d.Down.Y))).ToHashSet();
        foreach(var b in location.buildings)
        {
            if(b.isUnderConstruction() || b.texture==null)continue;
            string type=b.buildingType.Value?.ToLowerInvariant()??"";
            var rect=b.getSourceRect();
            string path=b.textureName().Replace('\\','/').ToLowerInvariant();
            string family=path.StartsWith("buildings/")?path[10..]:type;
            var design=Designs.Building(family,rect.Y,Design.None);
            if(design==Design.None)design=Designs.Building(type,rect.Y,Design.None);
            if(rect.Width is <1 or >256 || rect.Height is <1 or >256)continue;
            int tx=b.tileX.Value,ty=b.tileY.Value;
            int foot=(ty+b.tilesHigh.Value)*16-region.Y;
            var offset=b.GetData()?.DrawOffset??default;
            int x=tx*16-region.X+(int)MathF.Round(offset.X),y=foot-rect.Height+(int)MathF.Round(offset.Y);
            var bounds=new Rectangle(x,y,rect.Width,rect.Height);
            if(!bounds.Intersects(new Rectangle(0,0,w,h)))continue;
            // Existing multipart assets supply their own bowl, lid and
            // mill body paint. Link those to the native placement once.
            if(!BuildingModels.Supports(design))
            {
                if(type is "mill" or "pet bowl" or "shipping bin")fixtures[(x,y,path)]=(tx,ty);
                continue;
            }
            var texture=b.paintedTexture??b.texture.Value;
            if(texture==null || texture.IsDisposed)continue;
            var atlas=read(texture);
            // A custom renderer may replace the main quad or move it. Do not
            // register a second body at the nominal location in that case.
            if(!recorded.Contains((atlas,x,y,rect.Width,rect.Height)))continue;
            if(atlas.Art is not { } ink || rect.X<0 || rect.Y<0 ||
                rect.Right>atlas.Width || rect.Bottom>atlas.Height)continue;
            var body=new Cutout(x+rect.Width/2,bounds.Bottom,rect.Width,rect.Height){CompleteArt=true};
            ObjectAsset.PaintFrame(body,x,y,rect.Width,rect.Height,
                (u,v)=>ink[(rect.Y+v)*atlas.Width+rect.X+u].PackedValue);
            if(ObjectAsset.Bounds(body) is not { } box)continue;
            Kind kind=BuildingModels.KindOf(design);
            int id=kinds.Count;
            var origin=new SpriteOrigin(path,rect.X,rect.Y,rect.Width,rect.Height);
            var instance=new BuildingModels.Instance(id,kind,design,new(x,y,rect.Width,rect.Height),foot,b.tilesHigh.Value*16);
            if(!buildingFrames.TryGetValue(atlas,out var frames))buildingFrames.Add(atlas,frames=new());
            frames.Add(instance);
            kinds.Add(kind);
            world.BuildingRoots[id]=(tx,ty);
            world.Objects.Add(id,new("building:"+design,tx,ty,origin,Array.Empty<ObjectPart>(),body));
            world.Paint.Add(id,body);
            reviewSources.Add(id,origin);
            silhouettes.Add(id,new(box.Left,box.Top,box.Width,box.Height));
            anchors.Add(id,(foot,instance.Depth));
            designs.Add(id,design);
        }

        BindBuildings(buildingFrames);

        if(!location.IsOutdoors)return;
        var map=location.Map;
        var sheets=new Dictionary<xTile.Tiles.TileSheet,Atlas>();
        Atlas Sheet(xTile.Tiles.TileSheet s)
        {
            if(!sheets.TryGetValue(s,out var tex))
                sheets[s]=tex=read(Game1.content.Load<Texture2D>(s.ImageSource));
            return tex;
        }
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
                string family=ShoreCatalog.Family(sheet.ImageSource);
                if(ObjectAsset.Log(family,part))logParts.Add((part,Sheet(sheet)));
                if(ObjectAsset.Plant(family,sheet.SheetWidth,part) is not { } plant)continue;
                if(!groups.TryGetValue((sheet,plant),out var cells))groups.Add((sheet,plant),cells=new());
                cells.Add(part);
            }
        }
        foreach(var ((sheet,plant),cells) in groups)
        {
            if(!ObjectAsset.Rooted(plant,cells,map.DisplayHeight/64))continue;
            var group=plant with { X=plant.X-region.X/16,Y=plant.Y-region.Y/16 };
            int left=group.X*16,top=group.Y*16;
            var bounds=new Rectangle(left,top,group.Width*16,group.Rows*16);
            if(!bounds.Intersects(new Rectangle(0,0,w,h)) || forest.ContainsKey(group))continue;
            var tex=Sheet(sheet);
            if(tex.Width!=400 || tex.Height<(group.Row+group.Rows)*16 || tex.Art is not { } ink)continue;
            if(!treeAlpha.TryGetValue(tex,out var alpha))
                treeAlpha[tex]=alpha=Array.ConvertAll(ink,c=>c.A);
            var body=group.Make(h,0,alpha,tex.Width,i=>ink[i].PackedValue,complete:true);
            foreach(var cell in ObjectAsset.Slots(group))
                ObjectAsset.PaintFrame(body,cell.X*16,cell.Y*16,16,16,
                    (u,v)=>ink[(cell.Tile/25*16+v)*tex.Width+cell.Tile%25*16+u].PackedValue);
            if(body.Top==0)continue;
            int id=kinds.Count;
            kinds.Add(Kind.Canopy);
            body.ProxyOwner=id;
            forest.Add(group,body);
            var origin=new SpriteOrigin(tex.Name,group.Column*16,group.Row*16,bounds.Width,bounds.Height);
            world.Objects.Add(id,new($"plant:outdoorsTileSheet:{group.Column},{group.Row}",
                plant.X,plant.Y,origin,cells.AsReadOnly(),body));
            reviewSources.Add(id,origin);
            silhouettes.Add(id,bounds);
            anchors.Add(id,(body.Y,0));
        }
    }

    void CompleteLogs()
    {
        foreach(var group in logParts.GroupBy(x=>x.Sheet).ToArray())
            foreach(var extra in ObjectAsset.HiddenRails(group.Select(t=>t.Part)))
            {
                terrain.RegisterFence(extra.Tile,extra.X-region.X/16,extra.Y-region.Y/16);
                logParts.Add((extra,group.Key));
            }
    }

    void BindCompletedAssets()
    {
        foreach(var (id,body) in world.Paint)
        {
            if(world.Objects.ContainsKey(id) || !reviewSources.TryGetValue(id,out var origin) ||
               !fixtures.TryGetValue((body.Left,body.Y-body.Height,origin.Asset),out var site))continue;
            world.Objects.Add(id,new("building:"+designs.GetValueOrDefault(id),site.X,site.Y,
                origin,Array.Empty<ObjectPart>(),body));
        }
        BindLogs();
    }

    // Pair the placed map cells using exactly the same post and direction
    // lookup that produced the physical timbers. A root can have two layers
    // at one coordinate, in particular where a horizontal run turns.
    void BindLogs()
    {
        if(logParts.Count==0)return;
        var parts=new Dictionary<int,List<ObjectPart>>();
        foreach(var (part,sheet) in logParts)
        {
            int x=part.X-region.X/16,y=part.Y-region.Y/16;
            if(terrain.FarmFence(part.Tile,x,y) is not { } rail ||
                !world.Fences.TryGetValue((x*16+8,rail.Row*16+24),out var post) ||
                !post.MapWood || sheet.Art is not { } pixels || sheet.Width!=400)continue;
            int u=part.Tile%25*16,v=part.Tile/25*16;
            if(v+16>sheet.Height)continue;
            if(!parts.TryGetValue(post.Owner,out var cells))
            {
                parts.Add(post.Owner,cells=new());
                int top=rail.Row*16;
                var body=new Cutout(x*16+8,top+32,16,32){CompleteArt=true};
                int frame=post.MapFrame;
                var source=new SpriteOrigin(sheet.Name,frame%25*16,frame/25*16,16,16);
                world.Objects.Add(post.Owner,new($"log:{frame}:{(int)post.Links}",part.X,rail.Row+region.Y/16,
                    source,cells.AsReadOnly(),body));
                reviewSources[post.Owner]=source;
                silhouettes[post.Owner]=new(x*16,top,16,32);
            }
            if(part.Layer.Length!=0)cells.Add(part);
            var paint=world.Objects[post.Owner].Paint;
            ObjectAsset.PaintFrame(paint,x*16,y*16,16,16,(i,j)=>pixels[(v+j)*sheet.Width+u+i].PackedValue);
        }
        logParts.Clear();
    }

    // Only attachments and custom art without a registered body use the
    // footprint fallback. Clipping and alpha cannot move a resolved owner.
    void BindBuildings(Dictionary<Atlas,List<BuildingModels.Instance>>? frames)
    {
        if(buildings.Length==0)return;
        for(int i=0;i<draws.Count;i++)
        {
            var q=draws[i];
            if(frames!=null && frames.TryGetValue(q.Texture,out var candidates))
            {
                var (min,max)=q.Bounds;
                var part=new MapWindow((int)MathF.Round(min.X),(int)MathF.Round(min.Y),
                    (int)MathF.Round(max.X-min.X),(int)MathF.Round(max.Y-min.Y));
                if(BuildingModels.Resolve(candidates,part) is { } match)
                {
                    draws[i]=q with {Building=match};
                    continue;
                }
            }
            bool painted=q.Texture.Name.Length==0;
            if(!painted && !q.Texture.Name.StartsWith("buildings/",StringComparison.Ordinal))continue;
            var (lo,hi)=q.Bounds;
            if(painted && (hi.X-lo.X<32 || hi.Y-lo.Y<32))continue;
            world.BuildingFallbackDraws++;
            if(BuildingModels.Attachment(buildings,region,lo.X,lo.Y,hi.X,hi.Y,painted) is { } site)
                draws[i]=q with {Attachment=site};
        }
    }
}
