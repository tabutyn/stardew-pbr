using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace StardewPBR;

// Launch into the real farm. All review choices are made inside X.
internal sealed record LatestStartup(string Slot)
{
    internal static LatestStartup? Read(IMonitor log)
    {
        string? mode=Environment.GetEnvironmentVariable("PBR_LAUNCH_MODE");
        if(mode is null or "" or "game")return null;
        if(mode!="play")
        {
            log.Log($"Unsupported launch mode '{mode}'. Open Stardew PBR - Latest, then X for scenes.",LogLevel.Error);
            return null;
        }

        string? slot=Environment.GetEnvironmentVariable("PBR_LAUNCH_SAVE");
        string? saves=Environment.GetEnvironmentVariable("PBR_LAUNCH_SAVES");
        var comparison=OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal;
        if(string.IsNullOrWhiteSpace(slot) || slot is "." or ".." || slot.IndexOfAny(new[]{'/','\\'})>=0 ||
           string.IsNullOrWhiteSpace(saves) || !Path.IsPathFullyQualified(saves) ||
           !Path.TrimEndingDirectorySeparator(Path.GetFullPath(saves)).Equals(
               Path.TrimEndingDirectorySeparator(Path.GetFullPath(Constants.SavesPath)),comparison) ||
           !File.Exists(Path.Combine(saves,slot,slot)))
        {
            log.Log("Startup could not find the specified save in the offline profile.",LogLevel.Error);
            return null;
        }
        return new(slot);
    }

    internal void Open(IModHelper helper,IMonitor log)
    {
        var deadline=DateTime.UtcNow.AddSeconds(90);
        bool loading=false,warping=false;
        helper.Events.GameLoop.UpdateTicked+=Update;
        void Finish()=>helper.Events.GameLoop.UpdateTicked-=Update;

        void Update(object? sender,UpdateTickedEventArgs tick)
        {
            try
            {
                if(DateTime.UtcNow>deadline)
                    throw new InvalidOperationException("The startup scene did not finish opening.");
                if(!loading)
                {
                    if(tick.Ticks<70 || Game1.activeClickableMenu is not TitleMenu)return;
                    loading=true;
                    SaveGame.Load(Slot);
                    Game1.exitActiveMenu();
                    return;
                }
                if(!Context.IsWorldReady)return;
                if(!Context.IsPlayerFree)return;
                if(Game1.whichFarm!=0)
                    throw new InvalidOperationException("Latest needs a Standard Farm save.");
                // Use the house's native entry if this save wakes elsewhere.
                // The normal shortcut continues to start outside.
                if(Environment.GetEnvironmentVariable("PBR_LAUNCH_FARMHOUSE")=="1")
                {
                    if(Game1.currentLocation is StardewValley.Locations.FarmHouse {Name:"FarmHouse"})
                    {
                        log.Log("Latest ready inside the Standard Farm farmhouse.",LogLevel.Info);
                        Finish();
                    }
                    else if(!warping)
                    {
                        var house=(StardewValley.Locations.FarmHouse)Game1.getLocationFromName("FarmHouse");
                        var entry=house.getEntryLocation();
                        warping=true;
                        Game1.warpFarmer("FarmHouse",entry.X,entry.Y-1,2);
                    }
                    return;
                }
                if(Game1.currentLocation is not Farm)
                {
                    if(!warping)
                    {
                        warping=true;
                        var entry=Game1.getFarm().GetMainFarmHouseEntry();
                        Game1.warpFarmer("Farm",entry.X,entry.Y,2);
                    }
                    return;
                }
                log.Log("Latest ready on the Standard Farm.",LogLevel.Info);
                Finish();
            }
            catch(Exception error)
            {
                log.Log($"Could not open the Standard Farm. {error.Message}",LogLevel.Error);
                if(Context.IsWorldReady)Game1.showRedMessage(error.Message);
                Finish();
            }
        }
    }
}
