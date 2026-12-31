namespace StardewPBR;

// Source rectangles are in native texture pixels. Never persist machine paths.
internal readonly record struct SpriteOrigin(string Asset,int X,int Y,int Width,int Height)
{
    internal static string? LocalName(string? name)
    {
        if(string.IsNullOrWhiteSpace(name))return null;
        string path=name.Replace('\\','/');
        return path.StartsWith('/') || path.Contains(':')?path[(path.LastIndexOf('/')+1)..]:path;
    }

    public override string ToString()=>$"{LocalName(Asset)}@{X},{Y},{Width},{Height}";
}

// Keep inventory identity separate from the actual part under the cursor.
// One object can have several moving, independently shaded surfaces.
public sealed record NoteSurface(string Id,string Kind,string Form,int Owner,
    int X,int Y,int Width,int Height,string? Asset=null,string? Design=null,string? Pose=null)
{
    internal static NoteSurface Actor(Cutout body,MapWindow area,int index)
    {
        var shape=body.Prop;
        string kind=body.IsHeldTool?"Tool":body.IsFarmer?"Farmer":body.Gate!=null?"Gate":
            body.RailArt!=null?"Fence":shape?.Kind.ToString()??"Actor";
        string? design=shape!=null && shape.Design!=StardewPBR.Design.None?shape.Design.ToString():null;
        // Process-random hash codes and actor-array slots are not model IDs.
        // Hash just the occupied texels so a generic moving sheet still has
        // a reproducible pose identifier after a relaunch or palette swap.
        uint hash=2166136261;
        foreach(byte a in body.Silhouette)hash=unchecked((hash^(a==0?0u:1u))*16777619u);
        string pose=$"{body.Width}x{body.Height}-{hash:x8}";
        var asset=SpriteOrigin.LocalName(body.ReviewAsset);
        string id=body.ReviewId??(body.IsFarmer && !body.IsHeldTool?"actor:Farmer":
            design!=null?"design:"+design:
            asset!=null?$"actor:{kind}:{asset}":$"actor:{kind}:{pose}");
        return new(id,kind,shape?.Form.ToString()??"Cutout",-1-index,
            area.X+body.Left,area.Y+body.Y-body.Height,body.Width,body.Height,asset,design,pose);
    }

    internal static NoteSurface Static(Scene scene,int owner,string form)
    {
        var f=scene.Frame;
        if((uint)owner>=f.Sprites.Length)
            return new("surface:"+form,"Terrain",form,owner,f.Area.X,f.Area.Y,scene.W,scene.H);
        var sprite=f.Sprites[owner];
        string? design=sprite.Design!=StardewPBR.Design.None?sprite.Design.ToString():null;
        string? source=f.ReviewSources?.TryGetValue(owner,out var origin)==true?origin.ToString():null;
        string key=design!=null?"design:"+design:source!=null?$"sprite:{sprite.Kind}:{source}":
            $"sprite:{sprite.Kind}:{form}:{sprite.Width}x{sprite.Height}";
        return new(key,sprite.Kind.ToString(),form,owner,f.Area.X+sprite.X,f.Area.Y+sprite.Y,
            sprite.Width,sprite.Height,source,design);
    }
}
