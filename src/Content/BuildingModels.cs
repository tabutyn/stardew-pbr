namespace StardewPBR;

internal static class BuildingModels
{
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
