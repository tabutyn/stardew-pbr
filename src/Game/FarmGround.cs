using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using System.Numerics;

namespace StardewPBR;

internal sealed partial class Capture
{
    // One diffuse mip of the actual seasonal Back layer. Register the two
    // doorways once per capture, including a farmhouse moved by the player.
    static OutsideGround? FarmGround(Func<Texture2D,Atlas> read,int doorX,int doorY)
    {
        var farm=Game1.getFarm();
        if(farm?.Map?.GetLayer("Back") is not { } back)return null;
        var entry=farm.GetMainFarmHouseEntry();
        const int samples=4;
        int w=back.LayerWidth*samples,h=back.LayerHeight*samples;
        if(w<=0 || h<=0)return null;
        var map=new Vector4[w*h];
        var view=new Vector4[w*h];
        var cache=new Dictionary<(xTile.Tiles.TileSheet,int),Vector4[]>();
        foreach(var layer in farm.Map.Layers.Where(l=>l==back || ObjectAsset.DrawLayer(l.Id)).OrderBy(l=>l==back?0:1))
        for(int y=0;y<Math.Min(back.LayerHeight,layer.LayerHeight);y++)
        for(int x=0;x<Math.Min(back.LayerWidth,layer.LayerWidth);x++)
        {
            if(layer.Tiles[x,y] is not {TileSheet:{SheetWidth:>0} sheet,TileIndex:>=0} tile)continue;
            int id=tile.TileIndex;
            if(!cache.TryGetValue((sheet,id),out var swatch))
            {
                swatch=cache[(sheet,id)]=new Vector4[samples*samples];
                int u=id%sheet.SheetWidth*16,v=id/sheet.SheetWidth*16;
                if(!Game1.content.DoesAssetExist<Texture2D>(sheet.ImageSource) ||
                   read(Game1.content.Load<Texture2D>(sheet.ImageSource)) is not {Art:{ } art} atlas ||
                   u+16>atlas.Width || v+16>atlas.Height)continue;
                for(int j=0;j<16;j++)
                for(int i=0;i<16;i++)
                {
                    var c=art[(v+j)*atlas.Width+u+i];
                    swatch[j/4*samples+i/4]+=SurfaceRadiometry.LinearArt(new Vector4(c.R,c.G,c.B,c.A)/255)/16;
                }
            }
            for(int j=0;j<samples;j++)
            for(int i=0;i<samples;i++)
            {
                var c=swatch[j*samples+i];
                int index=(y*samples+j)*w+x*samples+i;
                if(layer==back)map[index]=c;
                view[index]=c+(1-c.W)*view[index];
            }
        }

        for(int i=0;i<map.Length;i++)
        {
            map[i]=SurfaceRadiometry.SrgbArt(map[i]);
            view[i]=SurfaceRadiometry.SrgbArt(view[i]);
        }

        Vector2 boundaries=default;
        var casters=new List<ModelInstance>();
        foreach(var b in farm.buildings)
        {
            if(b.isUnderConstruction() || b.texture==null)continue;
            var rect=b.getSourceRect();
            var design=Designs.Building(b.buildingType.Value.ToLowerInvariant(),rect.Y,Design.None);
            if(design is not (Design.House or Design.Cottage or Design.Manor))continue;
            var offset=b.GetData()?.DrawOffset??default;
            int left=b.tileX.Value*16+(int)MathF.Round(offset.X);
            int foot=(b.tileY.Value+b.tilesHigh.Value)*16;
            boundaries=new(b.tileY.Value*16,foot);
            var sprite=new Sprite(Kind.House,left,foot-rect.Height+(int)MathF.Round(offset.Y),
                rect.Width,rect.Height,foot,b.tilesHigh.Value*16,design);
            var proxy=Proxy.Build(new[]{sprite})[0];
            if(proxy.Mesh is { } roof)
                casters.Add(new(WorldRenderer.Caster(roof),WorldPrimitives.Placement(proxy,proxy.Lift)));
        }
        return new(w,h,new(entry.X*16-doorX,entry.Y*16-doorY,1f/(w*4),1f/(h*4)),map)
            {Casters=casters.ToArray(),Scenery=view,Walls=boundaries};
    }
}
