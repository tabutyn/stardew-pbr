namespace StardewPBR;

internal enum ForageForm
{
    None, Seaweed, Clam, Nautilus, Coral, Conch, Urchin, Cockle, Mussel, Oyster,
    Horseradish, Daffodil, Leek, Dandelion, CaveCarrot, Coconut, CactusFruit,
    Morel, Fiddlehead, Chanterelle, Holly, Salmonberry, SpiceBerry, Grape, Onion,
    SweetPea, Mushroom, Plum, Hazelnut, Blackberry, WinterRoot, CrystalFruit,
    SnowYam, Crocus, RedCap, PurpleCap, Truffle, Ginger, MagmaCap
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
        829=>ForageForm.Ginger,851=>ForageForm.MagmaCap,_=>ForageForm.None
    };

    internal static ForageForm Match(string? id,int columns,int x,int y)
    {
        var art=Item(id);
        return art!=ForageForm.None && columns==24 && x>=0 && x<384 && y>=0 && x%16==0 && y%16==0 &&
            int.TryParse(id.AsSpan(3),out int index) && index==x/16+y/16*columns?art:ForageForm.None;
    }

    internal static Form Surface(ForageForm art)=>art is ForageForm.Seaweed or ForageForm.Coral or
        ForageForm.Daffodil or ForageForm.Dandelion or ForageForm.Fiddlehead or ForageForm.Holly or
        ForageForm.SweetPea or ForageForm.Crocus?Form.Shrub:Form.Stone;

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)=>
        art<=ForageForm.Oyster?TidalForage.Build(art,width,height,left,top,mask,mirror):
        WildForage.Build(art,width,height,left,top,mask,mirror);
}
