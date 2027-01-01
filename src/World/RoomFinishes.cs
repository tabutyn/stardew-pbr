using System.Numerics;

namespace StardewPBR;

// The walls facing away from the game camera have no source texels of
// their own. Bind an unlit material from the room-facing stack, keeping
// the cutout, normal and triangle owner of the receiving sprite intact.
internal sealed class RoomFinishes
{
    readonly record struct Strip(int X,int Foot,int Height,int Details,uint[] Pixels);
    readonly Dictionary<int,Strip> finishes=new();
    readonly Dictionary<int,Cutout[]> coats=new();
    readonly Dictionary<int,int> foldedLips=new();

    // Coincident planes retain their source meshes. Both depth winners
    // use the same native layer order, including holes in the upper art.
    internal uint Face(int id,int x,int y)
    {
        if(coats.TryGetValue(id,out var layers))
            foreach(var layer in layers)
                if(layer.Pixel(x,y) is uint ink && ink!=0)return ink;
        return 0;
    }

    internal uint Wall(int owner,int x,int y)
    {
        uint coat=Face(owner,x,y);
        if(coat!=0)return coat;
        if(!frame.World.Paint.TryGetValue(owner,out var wall))return 0;
        uint ink=wall.Pixel(x,y);
        if(ink!=0)return ink;
        return frame.World.RoomParts.TryGetValue(owner,out var panel) && panel.Fold!=null?Reveal(wall,x,y):0;
    }

    // Orbit and surface probes bind the same material, even for returns
    // projected into empty space or behind another sprite.
    internal uint Trim(int owner,IndoorWall.Trim trim,Vector3 point,Vector3 normal,float foundation,int x,int y,bool orbit)
    {
        if(trim.GlassTile<0 && normal.Z<.8f)return Sample(owner,point,normal,foundation);
        if(!frame.World.Paint.ContainsKey(owner))return 0;
        uint ink=Top(owner,trim,x,y,orbit);
        return trim.GlassTile>=0 && orbit && (normal.Z<.8f || ink==0)
            ?GlassRoomArt.WallInk(frame.World.Paint[owner],trim,point,foundation):ink;
    }

    // The inside edge of a cut opening projects onto the transparent
    // part of the same tile. Continue its nearest painted rim across
    // the reveal without adding geometry to the opening.
    internal static uint Reveal(Cutout tile,int x,int y)
    {
        for(int r=1;r<16;r++)
        for(int i=-r;i<=r;i++)
        {
            uint ink=tile.Pixel(x+i,y+r);
            if(ink==0)ink=tile.Pixel(x+i,y-r);
            if(ink==0)ink=tile.Pixel(x+r,y+i);
            if(ink==0)ink=tile.Pixel(x-r,y+i);
            if(ink!=0)return ink;
        }
        return 0;
    }

    readonly Frame frame;
    internal RoomFinishes(Frame frame)
    {
        this.frame=frame;
        var world=frame.World;
        var strips=new List<Strip>();
        var walls=world.RoomParts.Where(e=>e.Value.Course!=null && e.Value.Standing && !e.Value.Asset.Glazed && world.Paint.ContainsKey(e.Key));
        foreach(var stack in walls.GroupBy(e=>(e.Value.X,e.Value.Y,e.Value.Course!.Value.Bottom)))
        {
            if(stack.Count()<2)continue;
            var layers=stack.OrderBy(e=>e.Value.Backing!=null)
                .ThenByDescending(e=>e.Value.Layer.StartsWith("AlwaysFront"))
                .ThenByDescending(e=>e.Value.Layer,StringComparer.Ordinal)
                .Select(e=>world.Paint[e.Key]).ToArray();
            foreach(var e in stack)coats[e.Key]=layers;
        }
        if(world.RoomTrim.Count==0)return;
        // A mural can include a vent, a beveled end or an entire door.
        // Prefer the repeating background of the same course for the
        // unpainted sides. Never repeat a rare detail as wallpaper.
        var counts=walls.Where(e=>e.Value.Asset.Full && e.Value.Layer is "Back" or "Buildings")
            .Select(e=>e.Value).DistinctBy(p=>(p.Asset.Key,p.X,p.Y,p.Course!.Value.Bottom))
            .GroupBy(p=>(p.Y,p.Course!.Value.Bottom,p.Asset.Key)).ToDictionary(g=>g.Key,g=>g.Count());
        var repeats=counts.Where(c=>c.Value>=3).Select(c=>(c.Key.Y,c.Key.Bottom)).ToHashSet();
        foreach(var group in walls.GroupBy(e=>(e.Value.X,e.Value.Course!.Value.Bottom)))
        {
            // Use the base wallpaper before frames or other wall decorations.
            var parts=group.OrderByDescending(e=>e.Value.Asset.Key.Paper)
                .ThenBy(e=>e.Value.Layer,StringComparer.Ordinal).ToArray();
            int height=group.Key.Bottom-16*parts.Min(e=>e.Value.Y);
            if(height<=0 || height>255)continue;
            var pixels=new uint[height*16];
            int details=0;
            foreach(var (id,part) in parts)
            {
                var ink=world.Paint[id];
                if(part.Asset.Full && !part.Asset.Key.Paper && repeats.Contains((part.Y,group.Key.Bottom)) &&
                    counts.GetValueOrDefault((part.Y,group.Key.Bottom,part.Asset.Key))==1)details++;
                for(int row=0;row<16;row++)
                {
                    int z=group.Key.Bottom-part.Y*16-row-1;
                    if((uint)z>=height)continue;
                    for(int x=0;x<16;x++)
                    {
                        uint color=ink.Pixel(ink.Left+x,ink.Y-16+row);
                        if(color>>24>=128 && (color&0xffffff)>0 && pixels[z*16+x]==0)pixels[z*16+x]=color;
                    }
                }
            }
            if(pixels.Any(c=>c!=0))strips.Add(new(group.Key.X,group.Key.Bottom,height,details,pixels));
        }
        // Continue the fabric or wood at the end of a folded drawing
        // along its rails. Sample just the first four columns inward so
        // a hanging lamp or painted door does not tile around the room.
        foreach(var g in world.RoomParts.Where(e=>e.Value.Fold?.Edge!=null && world.Paint.ContainsKey(e.Key))
            .GroupBy(e=>(e.Value.X,e.Value.Fold!.Edge)))
        {
            var samples=new Dictionary<(int Z,int U),uint>();
            int foot=0;
            foreach(var (id,part) in g)
            {
                var ink=world.Paint[id];
                var fold=part.Fold!;
                for(int v=0;v<16;v++)
                for(int u=0;u<4;u++)
                {
                    var (edge,step)=fold.Edge!.Value;
                    int x=Math.Clamp(edge+step*u,0,15);
                    if(!fold.Solid.Hit(x,v,out float z,out var n) || n.Y<=0)continue;
                    samples[((int)z,u)]=ink.Pixel(ink.Left+x,ink.Y-16+v);
                    foot=Math.Max(foot,part.Y*16+v+1+(int)z);
                }
            }
            if(samples.Count==0)continue;
            int height=samples.Keys.Max(s=>s.Z)+1;
            var pixels=new uint[16*height];
            for(int i=0;i<pixels.Length;i++)
                pixels[i]=samples.GetValueOrDefault((i/16,i%4));
            strips.Add(new(g.Key.X,foot,height,0,pixels));
        }
        foreach(var (id,trim) in world.RoomTrim)
        {
            if(trim.GlassTile>=0 || trim.Cutaway || !world.RoomParts.TryGetValue(id,out var part))continue;
            if(trim.CapDepth<16)foldedLips[id]=trim.PanelHeight;
            if(world.RoomLinings?.TryGetValue((part.Asset.Key.Sheet,trim.Height),out var planks)==true)
            {
                finishes[id]=new(part.X,0,planks.Length/16,0,planks);
                continue;
            }
            int x=part.X+(trim.Side==IndoorWall.Side.Left?1:trim.Side==IndoorWall.Side.Right?-1:0);
            int seat=16*(part.Y+1)+trim.PanelHeight-trim.PaintShift;
            int best=int.MaxValue;
            foreach(var strip in strips)
            {
                int score=96*strip.Details+32*Math.Abs(strip.X-x)+Math.Abs(strip.Foot-seat)+4*Math.Abs(strip.Height-trim.Height);
                if(score>=best)continue;
                finishes[id]=strip;
                best=score;
            }
        }
    }

    // Carry an extended rail's exposed grain back along the same
    // painted column. At a paired elbow the straight side continues
    // past the cutaway, sampling the adjoining run in world space.
    internal uint Top(int owner,IndoorWall.Trim trim,int x,int y,bool orbit)
    {
        var cap=frame.World.Paint[owner];
        if(orbit && trim.Strip is {StraightOffset:var step} && step!=0 &&
            (uint)x<frame.Width && (uint)(y+step)<frame.Height &&
            frame.World.Paint.TryGetValue(frame.Owner[(y+step)*frame.Width+x],out var run) &&
            run.Pixel(x,y+step) is uint paint && paint!=0)return paint;
        if(trim.Timber is {Start:<0})y=Math.Max(y,cap.Y-16);
        return cap.Pixel(x,y);
    }

    internal uint Sample(int owner,Vector3 point,Vector3 normal,float foundation)
    {
        int u=(int)MathF.Floor(MathF.Abs(normal.X)>.9f?point.Y+frame.Area.Y:point.X+frame.Area.X)&15;
        int z=(int)MathF.Floor(point.Z-foundation);
        if(normal.Y>.95f && foldedLips.TryGetValue(owner,out int bottom) && z>=bottom &&
            frame.World.Paint.TryGetValue(owner,out var lip))
        {
            var native=lip.Pixel(lip.Left+u,lip.Y-1-(z-bottom));
            if(native!=0)return native;
        }
        if(finishes.TryGetValue(owner,out var strip))
        {
            // Keep the narrow bright line at the surface. Below the
            // water continue the wet board behind it.
            int row=Math.Min(z<0?1:z,strip.Height-1)*16;
            for(int offset=0;offset<16;offset++)
            {
                uint color=strip.Pixels[row+((u+offset)&15)];
                if(color!=0)return color;
            }
        }
        // An isolated renovation fragment may have no painted wall at all.
        // In that case keep the finish of its own wooden edge.
        if(frame.World.Paint.TryGetValue(owner,out var edge))
        {
            for(int i=0;i<256;i++)
            {
                uint c=edge.Pixel(edge.Left+((u+i)&15),edge.Y-1-((z+i/16)&15));
                if(c>>24>=128 && (c&255)>12)return c;
            }
        }
        return 0;
    }
}
