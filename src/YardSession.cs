using Microsoft.Xna.Framework;
using StardewValley;

namespace StardewPBR;

internal sealed partial class ReviewYard
{
    // Placement is fixed, but each visitor gets disposable contents. Returning to
    // a visited aisle during this visit must show machines in their current state.
    sealed record Aisle(GameLocation Location,Station[] Stations,int Width);
    readonly Dictionary<string,Aisle> aisles=new(StringComparer.Ordinal);
    sealed class YardSession
    {
        readonly Farmer farmer;
        readonly Item?[] backpack;
        readonly int[] experience;
        readonly int tool,health,cash,clock,facing;
        readonly Vector2 position;
        readonly float stamina;
        readonly GameLocation place;
        internal YardSession()
        {
            farmer=Game1.player;
            place=Game1.currentLocation;
            position=farmer.Position;
            facing=farmer.FacingDirection;
            clock=Game1.gameTimeInterval;
            tool=farmer.CurrentToolIndex;
            health=farmer.health;
            cash=farmer.Money;
            stamina=farmer.Stamina;
            experience=farmer.experiencePoints.ToArray();
            backpack=farmer.Items.ToArray();
        }
        internal void Begin()
        {
            // Finish cloning before replacing anything. A tool can consume its
            // own water, ammo or attachment without touching the original item.
            var items=backpack.Select(item=>{
                if(item==null)return null;
                var copy=item.getOne();
                copy.Stack=item.Stack;
                return copy;
            }).ToArray();
            for(int i=0;i<items.Length;i++)farmer.Items[i]=items[i];
        }
        internal void Restore()
        {
            farmer.Items.Clear();
            foreach(var item in backpack)farmer.Items.Add(item);
            farmer.CurrentToolIndex=tool;
            farmer.Stamina=stamina;
            farmer.health=health;
            farmer.Money=cash;
            for(int i=0;i<experience.Length;i++)farmer.experiencePoints[i]=experience[i];
            if(!ReferenceEquals(farmer,Game1.player))return;
            Game1.gameTimeInterval=clock;
            if(Game1.currentLocation!=place)return;
            farmer.Position=position;
            farmer.FacingDirection=facing;
        }
    }
    YardSession? session;
    void BeginSession()
    {
        if(session!=null)return;
        session=new YardSession();
        session.Begin();
    }
    void RestoreSession()
    {
        session?.Restore();
        session=null;
        aisles.Clear();
    }
}
