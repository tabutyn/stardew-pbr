namespace StardewPBR;

internal enum ForageForm
{
    None, Seaweed, Clam, Nautilus, Coral, Conch, Urchin, Cockle, Mussel, Oyster,
    Horseradish, Daffodil, Leek, Dandelion, CaveCarrot, Coconut, CactusFruit,
    Morel, Fiddlehead, Chanterelle, Holly, Salmonberry, SpiceBerry, Grape, Onion,
    SweetPea, Mushroom, Plum, Hazelnut, Blackberry, WinterRoot, CrystalFruit,
    SnowYam, Crocus, RedCap, PurpleCap, Truffle, Ginger, MagmaCap,
    Twig, ForkedTwig, Driftwood, Wood, Hardwood, Sap, Clay
}

internal static class ForageArt
{
    internal static ForageForm Item(string? id)=>
        id?.StartsWith("(O)",StringComparison.Ordinal)==true && int.TryParse(id.AsSpan(3),out int index)
            ?Frame(index):ForageForm.None;

    static ForageForm Frame(int index)=>index switch {
        152=>ForageForm.Seaweed,372=>ForageForm.Clam,392=>ForageForm.Nautilus,393=>ForageForm.Coral,
        394=>ForageForm.Conch,397=>ForageForm.Urchin,718=>ForageForm.Cockle,719=>ForageForm.Mussel,723=>ForageForm.Oyster,
        16=>ForageForm.Horseradish,18=>ForageForm.Daffodil,20=>ForageForm.Leek,22=>ForageForm.Dandelion,
        78=>ForageForm.CaveCarrot,88=>ForageForm.Coconut,90=>ForageForm.CactusFruit,
        257=>ForageForm.Morel,259=>ForageForm.Fiddlehead,281=>ForageForm.Chanterelle,283=>ForageForm.Holly,
        296=>ForageForm.Salmonberry,396=>ForageForm.SpiceBerry,398=>ForageForm.Grape,399=>ForageForm.Onion,
        402=>ForageForm.SweetPea,404=>ForageForm.Mushroom,406=>ForageForm.Plum,408=>ForageForm.Hazelnut,
        410=>ForageForm.Blackberry,412=>ForageForm.WinterRoot,414=>ForageForm.CrystalFruit,416=>ForageForm.SnowYam,
        418=>ForageForm.Crocus,420=>ForageForm.RedCap,422=>ForageForm.PurpleCap,430=>ForageForm.Truffle,
        829=>ForageForm.Ginger,851=>ForageForm.MagmaCap,
        294=>ForageForm.Twig,295=>ForageForm.ForkedTwig,169=>ForageForm.Driftwood,388=>ForageForm.Wood,
        709=>ForageForm.Hardwood,92=>ForageForm.Sap,330=>ForageForm.Clay,_=>ForageForm.None
    };

    internal static ForageForm Match(string? id,int columns,int x,int y)
    {
        var art=Item(id);
        return art!=ForageForm.None && columns==24 && x>=0 && x<384 && y>=0 && x%16==0 && y%16==0 &&
            int.TryParse(id.AsSpan(3),out int index) && index==x/16+y/16*columns?art:ForageForm.None;
    }

    // Both native twigs include translucent dirt marks below the bark.
    internal static bool Solid(ForageForm art,byte alpha)=>
        art is ForageForm.Twig or ForageForm.ForkedTwig?alpha==255:alpha>=128;

    internal static Form Surface(ForageForm art)=>GroundMaterials.Timber(art)?Form.Branch:art is ForageForm.Seaweed or ForageForm.Coral or
        ForageForm.Daffodil or ForageForm.Dandelion or ForageForm.Fiddlehead or ForageForm.Holly or
        ForageForm.SweetPea or ForageForm.Crocus?Form.Shrub:Form.Stone;

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)=>
        art<=ForageForm.Oyster?TidalForage.Build(art,width,height,left,top,mask,mirror):
        art<ForageForm.Twig?WildForage.Build(art,width,height,left,top,mask,mirror):
        GroundMaterials.Build(art,width,height,left,top,mask,mirror);
}
