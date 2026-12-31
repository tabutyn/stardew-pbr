using System.Numerics;
using StardewPBR;
using Camera=StardewPBR.Survey;

internal partial class Survey
{
    // Static xTile inputs only. Use the same frame, terrain solve, published
    // mesh, projection and depth picks as the mod. No browser height field.
    sealed class Preview
    {
        readonly int w,h,season;
        readonly byte[] rgb;
        internal readonly Dictionary<SpriteKey,TerrainRole> Assignments;
        internal Scene Scene {get;private set;}=null!;
        internal WorldMesh Mesh {get;private set;}=null!;

        internal Terrain.RockPlacement[] Rocks {get;private set;}=Array.Empty<Terrain.RockPlacement>();
        readonly Dictionary<int,string?[]> published=new();

        internal Preview(string path,int season,Dictionary<SpriteKey,TerrainRole> assignments)
        {
            var map=maps[path];
            w=map.DisplayWidth/4;
            h=map.DisplayHeight/4;
            rgb=new byte[checked(w*h*3)];
            Assignments=assignments;
            this.season=season;
            Landscape(map,path,this);
        }

        internal Sheet? Seasonal(string path)
        {
            int start=path.LastIndexOf('/')+1,end=path.IndexOf('_',start);
            if(end<=start || path[start..end] is not ("spring" or "summer" or "fall" or "winter"))return null;
            string prefix=season switch {0=>"spring",1=>"summer",2=>"fall",_=>"winter"};
            return sheets.GetValueOrDefault(path[..start]+prefix+path[end..]);
        }

        internal void Paint(int x,int y,Func<int,int,uint> pixel)
        {
            if((uint)x>=w/16 || (uint)y>=h/16)return;
            for(int j=0;j<16;j++)
            for(int i=0;i<16;i++)
            {
                uint color=pixel(i,j);
                int alpha=(int)(color>>24);
                if(alpha==0)continue;
                int p=((y*16+j)*w+x*16+i)*3;
                // Color textures in the game content are premultiplied.
                for(int c=0;c<3;c++,color>>=8)
                    rgb[p+c]=(byte)Math.Min(255,(int)(color&255)+(rgb[p+c]*(255-alpha)+127)/255);
            }
        }

        internal void Assemble(TerrainSpriteMap sprites,TileInfo[] tiles,bool terraces,bool forest,string name)
        {
            var owners=new int[w*h];
            for(int i=0;i<owners.Length;i++)if(tiles[i/w/16*(w/16)+i%w/16].Water)owners[i]=1;
            var frame=new Frame(w,h,rgb,owners,new[]{new Sprite(Kind.Ground,0,0,w,h),
                new Sprite(Kind.Water,0,0,w,h)},Array.Empty<Vector2>(),Tiles:tiles,Area:new(0,0,w,h))
            {
                TerrainSprites=sprites,FixedTerraces=terraces,Reconstruction=Reconstruction.Game,
                Profiles=new SpriteProfiles(w,h),
                TerraceRise=name=="Farm_Mining"?WalkLevels.HilltopRise:WalkLevels.Rise
            };
            frame.World.ForestBluffs=forest;
            if(sprites.Stamps().Any(s=>s.Item3.Family=="outdoorsTileSheet") &&
                Seasonal("Maps/spring_outdoorsTileSheet") is {Width:400,Height:>=352} art)
                frame.World.Rock=RockSurface.Atlas((x,y)=>BitConverter.ToUInt32(art.Bytes,(y*art.Width+x)*4));
            Scene=new Scene(frame);
            Mesh=Camera.Prepare(Scene);
            if(Scene.Terrain is not { } terrain)return;
            Rocks=terrain.PublishedRocks().ToArray();
            foreach(var rock in Rocks)
            {
                int index=rock.Y*(w/16)+rock.X;
                if(!published.TryGetValue(index,out var mask))published[index]=mask=new string?[256];
                if(rock.Draw is not { } draw)continue;
                foreach(var panel in draw.Part.Panels)
                    mask[(int)MathF.Round(panel.A.Y-panel.A.Z)*16+(int)panel.A.X]=rock.Layer.Source.Layer;
            }
        }

        // Invert the actual visible surface, including the slope along
        // a tile. A screen-space rectangle would mark the wrong cliff.
        internal string? Layer(int x,int y)
        {
            if((uint)x>=w || (uint)y>=h || Scene.Terrain is not { } terrain)return null;
            if(published.TryGetValue(y/16*(w/16)+x/16,out var mask))
                return mask[(y%16)*16+x%16]??(terrain.LayerAt(x,y,out var lower) && !lower.Tile.Barrier?lower.Source.Layer:null);
            return terrain.LayerAt(x,y,out var source)?source.Source.Layer:null;
        }

        void Outline(Camera camera,ViewRequest v,uint[] pixels)
        {
            if(v.TileX is not int tx || v.TileY is not int ty)return;
            int left=tx*16,top=ty*16;
            bool Inside(int x,int y)
            {
                if(camera.SurfaceAt(x,y) is not { } hit)return false;
                float u=hit.X-left,t=hit.Y-hit.Z-top;
                if(u<0 || u>=16 || t<0 || t>=16)return false;
                return v.Layer==null || !published.ContainsKey(ty*(w/16)+tx) ||
                    Layer(left+(int)u,top+(int)t)==v.Layer;
            }
            for(int y=0;y<v.Height;y++)
            for(int x=0;x<v.Width;x++)
                if(Inside(x,y) && !(Inside(x-1,y) && Inside(x+1,y) && Inside(x,y-1) && Inside(x,y+1)))
                    pixels[y*v.Width+x]=0xff71e4ff;
        }

        internal Camera Render(ViewRequest v,uint[] pixels)
        {
            int x=Math.Clamp((int)v.X,0,w-1),y=Math.Clamp((int)v.Y,0,h-1);
            float z=v.Z??Scene.Height[y*w+x];
            var lens=new OrbitLens(v.Width,v.Height,new(v.X,v.Y+z,z),new(v.AnchorX,v.AnchorY),v.Zoom);
            var camera=new Camera(w,h,new(v.Yaw,v.Pitch),false,pixels,lens:lens,
                mesh:Mesh,paint:!v.Plain,calibration:Reconstruction.Game);
            camera.Draw(Scene);
            Outline(camera,v,pixels);
            return camera;
        }
    }
}
