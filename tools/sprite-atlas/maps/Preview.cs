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
        readonly xTile.Map native;
        readonly bool interior;
        readonly CaveCourses? caves;
        readonly byte[]? minePaint;
        readonly ushort[]? mineIds;
        readonly byte[] ownership;
        readonly string[] names;
        internal readonly Dictionary<SpriteKey,TerrainRole> Assignments;
        internal readonly IReadOnlyDictionary<SpriteKey,SpriteTile.Piece> Models;
        internal Scene Scene {get;private set;}=null!;
        internal InteriorFrame.Receipt? Room {get;private set;}
        internal WorldMesh Mesh {get;private set;}=null!;

        internal Terrain.RockPlacement[] Rocks {get;private set;}=Array.Empty<Terrain.RockPlacement>();


        readonly IReadOnlyDictionary<string,string> choices;
        readonly SpritePattern[] drawings;
        internal Preview(string path,int season,Dictionary<SpriteKey,TerrainRole> assignments,IReadOnlyDictionary<SpriteKey,SpriteTile.Piece> models,
            IReadOnlyDictionary<string,string> choices,SpritePattern[] drawings)
        {
            this.drawings=drawings;
            var map=native=maps[path];
            w=map.DisplayWidth/4;
            h=map.DisplayHeight/4;
            rgb=new byte[checked(w*h*3)];
            names=map.Layers.Select(l=>l.Id).ToArray();
            ownership=new byte[w*h];
            if(Underground(path))
            {
                caves=Caves(path,map,path=="Maps/Mines/VolcanoTemplate");
                minePaint=new byte[w*h];
                Array.Fill(minePaint,MineLobbyArt.Void);
                mineIds=new ushort[w*h];
            }
            interior=caves==null && InteriorFrame.Applies(map,path[5..]);
            Assignments=assignments;Models=models;this.choices=choices;
            this.season=season;
            Landscape(map,path,this);
        }

        // A shape change does not affect which native stamps the drawing
        // claims. Reuse their source pixels, then resolve every occurrence,
        // shared border and cut through the normal world assembler.
        internal bool Redraw(SpritePattern draft)
        {
            var world=Scene.Frame.World;
            var placements=world.Patterns;
            var first=placements.Find(p=>p.Stamp.Drawing.Id==draft.Id);
            if(first==null || draft.Steps.Length==0)return false;
            var stamp=new PatternStamp(draft,draft.Compile(),first.Stamp.Ink);
            int left=draft.Left(),top=draft.Top();
            for(int i=0;i<placements.Count;i++)
            {
                var p=placements[i];
                if(p.Stamp.Drawing.Id!=draft.Id)continue;
                var updated=placements[i]=p with {Stamp=stamp};
                foreach(var m in draft.Members)
                    world.PatternAt[(m.X-left+p.X,m.Y-top+p.Y,m.Layer)]=updated;
            }
            Mesh=WorldAssembly.Assemble(Scene);
            if(interior)Room=InteriorFrame.Measure(Scene,Mesh);
            return true;
        }

        internal Sheet? Seasonal(string path)
        {
            int start=path.LastIndexOf('/')+1,end=path.IndexOf('_',start);
            if(end<=start || path[start..end] is not ("spring" or "summer" or "fall" or "winter"))return null;
            string prefix=season switch {0=>"spring",1=>"summer",2=>"fall",_=>"winter"};
            return sheets.GetValueOrDefault(path[..start]+prefix+path[end..]);
        }

        internal void Paint(int x,int y,string layer,string sheet,int id,Func<int,int,uint> pixel)
        {
            if(interior || (uint)x>=w/16 || (uint)y>=h/16)return;
            byte owner=(byte)(Array.IndexOf(names,layer)+1);
            bool stone=caves!=null && (DungeonArt.TerrainSheet(sheet) || VolcanoArt.Sheet(sheet)) &&
                caves.Mesh(16*x,16*y,id)?.Index==id;
            for(int j=0;j<16;j++)
            for(int i=0;i<16;i++)
            {
                uint color=pixel(i,j);
                int alpha=(int)(color>>24);
                if(alpha==0)continue;
                int p=((y*16+j)*w+x*16+i)*3;
                if(alpha>=128)
                {
                    int n=p/3;
                    if(layer=="Back")ownership[n]=owner;
                    if(minePaint!=null && (stone || layer=="Back"))
                    {
                        bool matte=DungeonArt.Matte(DungeonArt.Backdrop(sheet),(byte)color,(byte)(color>>8),(byte)(color>>16));
                        minePaint[n]=matte?MineLobbyArt.Void:stone?MineLobbyArt.Rock:MineLobbyArt.Floor;
                        mineIds![n]=(ushort)(stone?id+1:0);
                        ownership[n]=matte?(byte)0:owner;
                    }
                }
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
            frame.World.CaveCourses=caves;
            frame.World.MineWallPaint=minePaint;
            frame.World.CaveSprite=mineIds;
            if(sprites.Stamps().Any(s=>s.Item3.Family=="outdoorsTileSheet") &&
                Seasonal("Maps/spring_outdoorsTileSheet") is {Width:400,Height:>=352} art)
                frame.World.Rock=RockSurface.Atlas((x,y)=>BitConverter.ToUInt32(art.Bytes,(y*art.Width+x)*4));
            PatternLayout.Read(frame.World,native,name,frame.Area,drawings,sheet=>
            {
                string key=Sheet.Key(sheet);
                if((Seasonal(key)??sheets.GetValueOrDefault(key)) is not { } art)return null;
                return (x,y)=>(uint)x<art.Width && (uint)y<art.Height?BitConverter.ToUInt32(art.Bytes,4*(y*art.Width+x)):0u;
            });
            if(interior)frame=InteriorFrame.Build(native,name,frame,
                sheet=>Seasonal(sheet)??sheets.GetValueOrDefault(sheet),ownership,choices);
            // Keep only stage masks per tile for the inspector. The live
            // game does not allocate or retain a write history.
            proposals=new (int,int)[w/16*(h/16)];
            void Record(int i,SurfaceInput from,SurfaceInput to,bool accepted)
            {
                if(accepted && from==SurfaceInput.Datum)return;
                ref var tile=ref proposals[i/w/16*(w/16)+i%w/16];
                if(accepted)tile.Support|=1<<(int)from;
                else tile.Blocked|=1<<(int)to;
            }
            Scene=new Scene(frame,new Terrain(frame,frame.Tiles!,trace:Record),null);
            Mesh=Camera.Prepare(Scene);
            if(interior)Room=InteriorFrame.Measure(Scene,Mesh);
            if(interior || Scene.Terrain is not { } terrain)return;
            Rocks=terrain.PublishedRocks().ToArray();
            // A ground stamp can live on Buildings. A rock may be split
            // across layers. The world publishes the visible parts of both
            // in the instance list. Project each part in the source view.
            foreach(var draw in terrain.Instances)
            {
                if(draw.Source is not { } source)continue;
                byte owner=(byte)(Array.IndexOf(names,source.Source.Layer)+1);
                if(owner==0)continue;
                int left=(int)draw.Offset.X,top=(int)MathF.Round(draw.Offset.Y-draw.Offset.Z);
                foreach(var panel in draw.Part.Panels)
                {
                    var a=panel.A;var b=panel.B;var c=panel.C;
                    int x0=(int)MathF.Min(a.X,MathF.Min(b.X,c.X));
                    int x1=(int)MathF.Max(a.X,MathF.Max(b.X,c.X));
                    int y0=(int)MathF.Round(MathF.Min(a.Y-a.Z,MathF.Min(b.Y-b.Z,c.Y-c.Z)));
                    int y1=(int)MathF.Round(MathF.Max(a.Y-a.Z,MathF.Max(b.Y-b.Z,c.Y-c.Z)));
                    for(int y=y0;y<y1;y++)
                    for(int x=x0;x<x1;x++)
                        if(source.Solid(y*16+x))ownership[(top+y)*w+left+x]=owner;
                }
            }
        }

        byte[]? original,ground;
        bool isolated;
        internal void TerrainPaint(bool isolate)
        {
            if(interior || isolated==isolate)return;
            original??=rgb.ToArray();
            if(ground==null)
            {
                ground=new byte[rgb.Length];
                for(int y=0;y<h/16;y++)
                for(int x=0;x<w/16;x++)
                {
                    int start=(y*w+x)*16;
                    var layers=new Dictionary<byte,(Sheet Art,int Offset)>();
                    for(int v=0;v<16;v++)
                    for(int u=0;u<16;u++)
                    {
                        int i=start+v*w+u;
                        byte index=ownership[i];
                        if(index==0)continue;
                        if(!layers.TryGetValue(index,out var entry))
                        {
                            var layer=native.GetLayer(names[index-1]);
                            if(x>=layer.LayerWidth || y>=layer.LayerHeight ||
                                MapTerrain.FirstFrame(layer.Tiles[x,y]) is not { } tile)continue;
                            string image=Sheet.Key(tile.TileSheet.ImageSource);
                            if((Seasonal(image)??sheets.GetValueOrDefault(image)) is not { } art)continue;
                            int id=tile.TileIndex,cols=tile.TileSheet.SheetWidth;
                            layers[index]=entry=(art,(id/cols*art.Width+id%cols)*16);
                        }
                        int offset=4*(entry.Offset+v*entry.Art.Width+u);
                        if(offset>=0 && offset+3<entry.Art.Bytes.Length)
                            Array.Copy(entry.Art.Bytes,offset,ground,i*3,3);
                    }
                }
            }
            Array.Copy(isolate?ground:original,rgb,rgb.Length);
            isolated=isolate;
        }

        (int Support,int Blocked)[] proposals=Array.Empty<(int,int)>();
        internal string? Inspect(int x,int y)
        {
            if((uint)x>=w || (uint)y>=h || Scene.Terrain is not { } terrain)return null;
            int i=y*w+x;
            string? layer=Layer(x,y);
            var stamp=layer!=null?MapTerrain.FirstFrame(native.GetLayer(layer)?.Tiles[x/16,y/16]):null;
            string source=stamp==null?"":$"{stamp.TileSheet.ImageSource} · {layer} #{stamp.TileIndex}\n";
            string? candidate=terrain.Landscape?.DescribePixel(x,y);
            var (support,blocked)=proposals[y/16*(w/16)+x/16];
            string List(int bits)=>bits==0?"none":string.Join(", ",Enum.GetValues<SurfaceInput>().Where(s=>(bits&(1<<(int)s))!=0));
            string offset=terrain.MountedBank(i)?$" · bank offset {terrain.ShoreLevel(x,y)} px":"";
            return source+(candidate==null?"":$"Candidate {candidate}\n")+
                $"Published {terrain.SourceAt(i)} · {terrain.ContributorAt(i)}{offset} · Z {terrain.Height(i):0.##} · floor {terrain.FloorAt(i)} · support {Terrain.Supports(terrain.Tile(x,y))}\n"+
                $"Across tile · support inputs {List(support)} · declined {List(blocked)}";
        }

        // Invert the actual visible surface, including the slope along
        // a tile. A screen-space rectangle would mark the wrong cliff.
        internal string? Layer(int x,int y)
        {
            if((uint)x>=w || (uint)y>=h)return null;
            int l=ownership[y*w+x];
            return l==0?null:names[l-1];
        }

        // One source layer per exposed pixel, the same lookup as depth picks.
        // Constant tiles take one byte. Stencils retain the entire 16x16 mask.
        internal object Owners()
        {
            var tiles=new byte[w*h/256];
            var cuts=new Dictionary<int,byte[]>();
            byte[] mask=new byte[256];
            for(int p=0;p<tiles.Length;p++)
            {
                int index=(p/(w/16)*w+p%(w/16))*16;
                for(int y=0;y<16;y++)Array.Copy(ownership,index+y*w,mask,y*16,16);
                tiles[p]=mask[0];
                if(mask.Any(i=>i!=mask[0]))cuts.Add(p,mask.ToArray());
            }
            // Send the resolved roles for affected instances, including paint
            // on a different layer that lost its inferred wall support.
            var corrections=new Dictionary<int,string>();
            if(interior)
                foreach(var part in Scene.Frame.World.RoomTiles.Values)
                    if(part.Correction is { } role)
                        corrections[(Array.IndexOf(names,part.Layer)*(h/16)+part.Y)*(w/16)+part.X]=role;
            return new {names,tiles,cuts,corrections};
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
                return v.Layer==null || Layer(left+(int)u,top+(int)t)==v.Layer;
            }
            // Depth is immutable after Draw. Each strip writes its own rows.
            void Rows(int first,int end)
            {
                for(int y=first;y<end;y++)
                for(int x=0;x<v.Width;x++)
                    if(Inside(x,y) && !(Inside(x-1,y) && Inside(x+1,y) && Inside(x,y-1) && Inside(x,y+1)))
                        pixels[y*v.Width+x]=0xff71e4ff;
            }
            if(pixels.Length<65536)Rows(0,v.Height);
            else Parallel.For(0,4,i=>Rows(v.Height*i/4,v.Height*(i+1)/4));
        }

        // Use the exact hit from the same frame for paint, including any
        // intervening ground or adjacent cliff. The first plane is RGBA.
        // The second carries texel + 1 and a wire flag. Zero cannot paint.
        internal byte[] BrushFrame(Camera camera,ViewRequest v,uint[] pixels,System.Net.WebHeaderCollection headers,byte[] data)
        {
            if(v.TileX is not int tx || v.TileY is not int ty || (uint)tx>=w/16 || (uint)ty>=h/16)
                throw new InvalidDataException("Missing occurrence");
            int left=16*tx,top=16*ty;
            var picks=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,ushort>(data.AsSpan(pixels.Length*4));
            picks.Clear();
            if(headers["X-Pattern"] is { } id)
            {
                headers["X-Model"]=id;
                headers["X-Role"]=Scene.Frame.World.PatternAt[(tx,ty,v.Layer!)].Stamp.Drawing.Floor?"Floor":"Object";
                Buffer.BlockCopy(pixels,0,data,0,pixels.Length*4);
                return data;
            }
            if(camera.OnlyRoomSprite is { } selected)
            {
                var part=selected.Piece;
                var key=part.Asset.Key;
                var tile=MapTerrain.FirstFrame(native.GetLayer(part.Layer).Tiles[tx,ty])!;
                var path=Sheet.Key(tile.TileSheet.ImageSource);
                var texture=Seasonal(path)??sheets[path];
                int u0=key.Tile%key.Columns*16,v0=key.Tile/key.Columns*16;
                if(part.Role=="Fixture" && part.Fixture is { } fixture)
                    headers["X-Fixture"]=$"{fixture.Model}@{fixture.Left},{fixture.Top}";
                headers["X-Model"]=key.ToString();
                headers["X-Role"]=part.Role;
                headers["X-Surface-Z"]=selected.Faces.Length==0?"empty":string.Join(",",
                    selected.Faces.SelectMany(f=>new[]{f.A.Z,f.B.Z,f.C.Z}).Select(z=>z+selected.Offset.Z)
                        .Distinct().OrderBy(z=>z).Take(2).Select(z=>z.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                headers["X-Triangles"]=selected.Faces.Length.ToString();
                for(int i=0;i<pixels.Length;i++)
                {
                    if(camera.SurfaceAt(i%v.Width,i/v.Width) is not { } hit)
                    {
                        pixels[i]=0xff292019u;
                        continue;
                    }
                    // A connected assembly uses the same material lookup as
                    // the room. The selected member supplies its source ID.
                    if(part.Role=="Fixture" && !part.SingleFixture)continue;
                    // Preserve the material sampled on the actual vertical face.
                    if(part.Trim is {Cutaway:false} rim && hit.Z<rim.Height-.001f)continue;
                    int u=(int)MathF.Floor(hit.X)-left;
                    int t=(int)MathF.Floor(hit.Y-hit.Z)-top;
                    if(part.Trim is {Cutaway:false} trim)
                    {
                        t+=trim.PaintShift;
                        if(trim.Timber is {Start:<0})t=Math.Max(0,t);
                    }
                    if((uint)u>=16 || (uint)t>=16)
                    {
                        pixels[i]=OrbitArt.UnpaintedBuilding;
                        continue;
                    }
                    int offset=4*((v0+t)*texture.Width+u0+u);
                    pixels[i]=BitConverter.ToUInt32(texture.Bytes,offset);
                    if(!v.Thumbnail)picks[i]=(ushort)(t*16+u+1);
                }
                Buffer.BlockCopy(pixels,0,data,0,pixels.Length*4);
                return data;
            }
            var layer=Array.IndexOf(names,v.Layer)+1;
            var draw=Rocks.FirstOrDefault(r=>r.X==tx && r.Y==ty && r.Layer.Source.Layer==v.Layer).Draw;
            headers["X-Model"]=draw is {} cliff?cliff.Asset.Key.Family+"#"+cliff.Asset.Key.Id:"";
            var line=Math.Min(.07f,.6f/v.Zoom);
            for(int y=0;y<v.Height;y++)
            for(int x=0;x<v.Width;x++)
            {
                int i=y*v.Width+x;
                if(camera.SurfaceAt(x,y) is not { } hit){pixels[i]=0xff292019u;continue;}
                float u=hit.X-left,t=hit.Y-hit.Z-top;
                if(u<0 || u>=16 || t<0 || t>=16 || layer==0 || ownership[(top+(int)t)*w+left+(int)u]!=layer)
                {
                    if(v.Solo)pixels[i]=0xff292019u;
                    continue;
                }
                int cell=16*(int)t+(int)u;
                // Sample the native terrain paint with the same source UV.
                int j=3*((top+(int)t)*w+left+(int)u);
                pixels[i]=0xff000000u|rgb[j]|((uint)rgb[j+1]<<8)|((uint)rgb[j+2]<<16);
                if(v.Thumbnail)continue;
                u-=MathF.Floor(u);t-=MathF.Floor(t);
                bool wire=Math.Min(Math.Min(u,t),Math.Min(1-u,1-t))<line || Math.Abs(u-t)<line;
                picks[i]=(ushort)(cell+1+(wire?512:0));
            }
            Buffer.BlockCopy(pixels,0,data,0,pixels.Length*4);
            return data;
        }

        // Isolation is a visibility filter on published patches. Preserve
        // every vertex, offset and clipping decision from the full solve.
        WorldMesh Isolate(int x,int y)
        {
            var subset=new WorldMesh();
            foreach(var patch in Mesh.Ground)
            {
                var a=patch.A;var b=patch.B;var c=patch.C;var d=patch.D;
                if(Math.Max(Math.Max(a.X,b.X),Math.Max(c.X,d.X))<=x ||
                   Math.Min(Math.Min(a.X,b.X),Math.Min(c.X,d.X))>=x+16)continue;
                if(Math.Max(Math.Max(a.Y-a.Z,b.Y-b.Z),Math.Max(c.Y-c.Z,d.Y-d.Z))<=y ||
                   Math.Min(Math.Min(a.Y-a.Z,b.Y-b.Z),Math.Min(c.Y-c.Z,d.Y-d.Z))>=y+16)continue;
                subset.Ground.Add(patch);
            }
            subset.Finish(Scene);
            return subset;
        }

        internal Camera Render(ViewRequest v,uint[] pixels,float[] depth)
        {
            TerrainPaint(v.TerrainOnly);
            int x=Math.Clamp((int)v.X,0,w-1),y=Math.Clamp((int)v.Y,0,h-1);
            float z=v.Z??Scene.Height[y*w+x];
            var lens=new OrbitLens(v.Width,v.Height,new(v.X,v.Y+z,z),new(v.AnchorX,v.AnchorY),v.Zoom);
            if(v.Solo && v.TileX is int px && v.TileY is int py && v.Layer!=null &&
                Scene.Frame.World.PatternAt.TryGetValue((px,py,v.Layer),out var instance) &&
                Mesh.Patterns.TryGetValue(instance,out var range))
            {
                var subset=new WorldMesh();
                subset.Ground.AddRange(Mesh.Ground.GetRange(range.Start,range.End-range.Start));
                for(int i=range.Start;i<range.End;i++)
                    if(Mesh.PatternPaint.TryGetValue(i,out var paint))subset.PatternPaint.Add(i-range.Start,paint);
                subset.Patterns.Add(instance,(0,subset.Ground.Count));
                subset.Finish(Scene);
                var lo=new Vector3(float.MaxValue);
                var hi=new Vector3(float.MinValue);
                foreach(var batch in subset.Batches)
                {
                    lo=Vector3.Min(lo,batch.Center-batch.Radius);
                    hi=Vector3.Max(hi,batch.Center+batch.Radius);
                }
                var pivot=(lo+hi)*.5f;
                var fit=new OrbitLens(v.Width,v.Height,pivot,new(v.AnchorX,v.AnchorY),
                    v.Zoom*22/Math.Max(12,(hi-lo).Length()));
                if(v.Profile)
                {
                    // Fit the projected silhouette, including the original
                    // datum so moving a whole face is legible in the inset.
                    var grid=instance.Stamp.Grid;
                    var datum=new Vector3(instance.X*16+grid.Width*.5f,instance.Y*16+grid.Height*.5f+z,z);
                    var lensAtUnit=new OrbitLens(v.Width,v.Height,pivot,Vector2.Zero);
                    var measure=new Camera(w,h,new(v.Yaw,v.Pitch),false,[],[],lens:lensAtUnit,calibration:Reconstruction.Game);
                    Vector2 min=new(float.MaxValue),max=new(float.MinValue);
                    void Include(Vector3 pt)
                    {
                        var projected=measure.Project(pt);
                        Vector2 q=new(projected.X,projected.Y);
                        min=Vector2.Min(min,q);max=Vector2.Max(max,q);
                    }
                    Include(datum);
                    foreach(var patch in subset.Ground)
                    {
                        Include(patch.A);Include(patch.B);Include(patch.C);Include(patch.D);
                    }
                    var size=Vector2.Max(max-min,new Vector2(2));
                    float zoom=.82f*Math.Min(v.Width/size.X,v.Height/size.Y);
                    fit=fit with {Zoom=zoom,Anchor=fit.Anchor-(min+max)*(.5f*zoom)};
                }
                var solo=new Camera(w,h,new(v.Yaw,v.Pitch),false,pixels,depth,lens:fit,
                    mesh:subset,paint:!v.Plain,calibration:Reconstruction.Game){OnlyGround=true,PickGround=v.OutlineUV?new int[pixels.Length]:null};
                solo.Draw(Scene);
                return solo;
            }
            if(v.Solo && interior && v.TileX is int col && v.TileY is int row && v.Layer!=null)
            {
                if(!Scene.Frame.World.RoomTiles.TryGetValue((col,row,v.Layer),out var piece))
                    throw new InvalidDataException("Unknown interior occurrence");
                var draw=RoomDraw.Select(Scene,piece);
                var (center,diameter)=draw.Bounds();
                var framed=new OrbitLens(v.Width,v.Height,center,new(v.AnchorX,v.AnchorY),
                    v.Zoom*Math.Min(1,21/diameter));
                var single=new Camera(w,h,new(v.Yaw,v.Pitch),false,pixels,depth,lens:framed,
                    mesh:Mesh,paint:piece.Trim!=null || piece.Role=="Fixture",calibration:Reconstruction.Game){OnlyRoomSprite=draw};
                single.Draw(Scene);
                return single;
            }
            var camera=new Camera(w,h,new(v.Yaw,v.Pitch),false,pixels,depth,lens:lens,
                mesh:v.Solo && v.TileX is int tx && v.TileY is int ty?Isolate(tx*16,ty*16):Mesh,paint:!v.Plain,calibration:Reconstruction.Game){OnlyGround=v.Solo,PickGround=v.OutlineUV && v.Pattern!=null?new int[pixels.Length]:null};
            camera.Draw(Scene);
            if(!v.Thumbnail && v.Draft==null && v.Pattern==null)Outline(camera,v,pixels);
            return camera;
        }
    }
}
