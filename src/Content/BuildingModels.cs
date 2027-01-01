namespace StardewPBR;

internal static class BuildingModels
{
    internal sealed record Instance(int Owner,Kind Kind,Design Design,MapWindow Bounds,int Foot,int Depth);

    // Called once per draw within a texture group, before clipping or tinting.
    // An exact body wins over any number of overlapping roofs. A door or
    // other part may inherit only a unique enclosing native body.
    internal static Instance? Resolve(List<Instance> frames,MapWindow part)
    {
        Instance? match=null;
        int rank=0;
        foreach(var frame in frames)
        {
            var b=frame.Bounds;
            if(part.X<b.X || part.Y<b.Y || part.X+part.Width>b.X+b.Width ||
                part.Y+part.Height>b.Y+b.Height)continue;
            int fit=b==part?2:1;
            if(fit<rank)continue;
            match=fit==rank?null:frame;
            rank=fit;
        }
        return match;
    }

    internal sealed record Footprint(int X,int Y,int Width,int Height,string Type);

    internal static Footprint? Attachment(Footprint[] sites,MapWindow area,
        float left,float top,float right,float bottom,bool painted)
    {
        float center=(left+right+2*area.X)/32;
        float nearest=float.PositiveInfinity;
        Footprint? match=null;
        foreach(var b in sites)
        {
            float diff=Math.Abs(b.Y+b.Height-(bottom+area.Y)/16);
            if(center<b.X || center>b.X+b.Width || diff>=3.01f || diff>nearest)continue;
            if(painted && !Designs.FootprintMatches(center,right-left,bottom-top,diff,b.X,b.Width,b.Height))continue;
            match=diff==nearest?null:b;
            nearest=diff;
        }
        return match;
    }

    internal static bool Supports(Design d)=>d is Design.House or Design.Cottage or Design.Manor
        or Design.Cabin or Design.StoneCabin or Design.Lodge or Design.Trailer
        or Design.Barn or Design.LargeBarn or Design.DeluxeBarn or Design.Coop or Design.BigCoop or Design.DeluxeCoop
        or Design.Shed or Design.BigShed or Design.Greenhouse or Design.RuinedGreenhouse
        or Design.Stable or Design.Silo or Design.Hutch or Design.Well;

    internal static Kind KindOf(Design d)=>d switch {
        Design.House or Design.Cottage or Design.Manor or Design.Cabin or Design.StoneCabin or Design.Lodge or Design.Trailer=>Kind.House,
        Design.Barn or Design.LargeBarn or Design.DeluxeBarn=>Kind.Barn,
        Design.Coop or Design.BigCoop or Design.DeluxeCoop or Design.Shed or Design.BigShed=>Kind.Shed,
        Design.Greenhouse or Design.RuinedGreenhouse=>Kind.Glasshouse,
        Design.Stable=>Kind.Stable,Design.Silo=>Kind.Silo,
        _=>Kind.Prop
    };
}
