using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Objects;

namespace StardewPBR;

// Use a normal inventory object. Selecting it is the switch, so changing
// tools, stowing the item and switching hotbars all work through Stardew.
internal static class HandLantern
{
    const string Icon="Mods/BallRoller.StardewPBR/HandLantern";
    internal static bool Held=>Context.IsWorldReady && Game1.player.TemporaryItem==null &&
        LanternMotion.Equipped(Game1.player.CurrentItem?.QualifiedItemId);
    // Sample on the game thread. Render workers receive this frame's gain.
    internal static float CursorGain=>LanternMotion.Gain(Held,
        !RenderSettings.Current.StudyLamp && ReviewYard.Study(Game1.currentLocation,out _),
        Game1.currentLocation is { } location && LocalSky.Cave(location));
    static bool HasOne=>Game1.player.Items.Any(item=>LanternMotion.Equipped(item?.QualifiedItemId));
    internal static string Status=>Held?"Held":HasOne?"In pack":"Get one";

    internal static void Give()
    {
        if(!Context.IsWorldReady || Context.IsMultiplayer)return;
        if(HasOne)
        {
            DeveloperPanel.Message(Held?"Select another slot to put the lantern away.":"Select the Hand Lantern on your hotbar.");
            return;
        }
        if(!ItemRegistry.Exists(LanternMotion.QualifiedId))
        {
            DeveloperPanel.Message("Hand Lantern item data is unavailable.");
            return;
        }
        var item=ItemRegistry.Create(LanternMotion.QualifiedId);
        DeveloperPanel.Message(Game1.player.addItemToInventoryBool(item)?
            "Select the Hand Lantern on your hotbar.":"Make room in your backpack for the Hand Lantern.");
    }

    internal static void Register(IModHelper helper)
    {
        helper.Events.Content.AssetRequested+=(_,e)=>
        {
            if(e.NameWithoutLocale.IsEquivalentTo(Icon))
                e.LoadFrom(DrawIcon,AssetLoadPriority.Exclusive);
            else if(e.NameWithoutLocale.IsEquivalentTo("Data/Objects"))
                e.Edit(asset=>asset.AsDictionary<string,ObjectData>().Data[LanternMotion.ItemId]=new()
                {
                    Name="Hand Lantern",DisplayName="Hand Lantern",
                    Description="Select on your hotbar to shine a warm light where you point. Switch slots to return to the dim cursor light.",
                    Type="Basic",Category=StardewValley.Object.CraftingCategory,
                    Texture=Icon,SpriteIndex=0,Price=0,Edibility=-300,
                    ContextTags=new(){"not_placeable"},CanBeGivenAsGift=false,
                    ExcludeFromFishingCollection=true,ExcludeFromShippingCollection=true,ExcludeFromRandomSale=true
                });
        };
    }

    // One 16-pixel inventory and held-item frame. No second world light or
    // baked pool in the art. The renderer owns the projected lamp.
    static Texture2D DrawIcon()
    {
        const string rows=
            "......####......"+
            ".....#hhhc#....."+
            "....#h#..#c#...."+
            "....#c#..#b#...."+
            ".....#cccc#....."+
            "....#hhhhcc#...."+
            "...#hccccbbb#..."+
            "...##oooooo##..."+
            "...#cooyyyo#b..."+
            "...#cyywwyo#b..."+
            "...#cywwwyo#b..."+
            "...#byywyyo#b..."+
            "...##oooooo##..."+
            "...#hhcccccb#..."+
            "....#bbbbbb#...."+
            ".....######.....";
        var pixels=new Color[16*16];
        for(int i=0;i<pixels.Length;i++)pixels[i]=rows[i] switch
        {
            '#'=>new Color(52,29,44),'b'=>new Color(105,53,38),
            'c'=>new Color(185,97,44),'h'=>new Color(251,182,84),
            'o'=>new Color(255,139,38),'y'=>new Color(255,220,67),
            'w'=>new Color(255,255,220),_=>Color.Transparent
        };
        var texture=new Texture2D(Game1.graphics.GraphicsDevice,16,16);
        texture.SetData(pixels);
        return texture;
    }
}
