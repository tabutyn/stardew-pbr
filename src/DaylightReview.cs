using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Objects;

namespace StardewPBR;

// A disposable, native interior. Enter and return directly, without ever
// adding it to the save's locations, the review queue or the player's farm.
internal sealed partial class ReviewYard
{
    sealed class StudyRoom : DecoratableLocation
    {
        internal bool Closed;
        internal int Rug;
        Furniture? carpet;
        internal string Surface=>Rug switch {0=>"Red rug",1=>"Green rug",_=>"Bare boards"};
        public StudyRoom():base("Maps/Shed","Temp_StardewPBR_WindowStudy")
        {
            for(int x=4;x<=6;x++)Place("1614",x,1);
            SetRug(0);
        }
        Furniture Place(string id,int x,int y)
        {
            var item=(Furniture)ItemRegistry.Create("(F)"+id);
            item.TileLocation=new(x,y);
            item.updateDrawPosition();
            furniture.Add(item);
            return item;
        }
        internal void SetRug(int rug)
        {
            if(carpet!=null)furniture.Remove(carpet);
            Rug=rug;
            carpet=rug==2?null:Place(rug==0?"1618":"1623",5,4);
        }
    }

    internal static bool Study(GameLocation place,out bool closed)
    {
        closed=place is StudyRoom {Closed:true};
        return place is StudyRoom;
    }

    sealed record Visit(StudyRoom Room,GameLocation Outside,Point Position,int Facing,int Interval,
        RenderSettings Settings,LightInspection View,ProbeMode Mode);
    Visit? study;
    bool InStudy=>study!=null && ReferenceEquals(Game1.currentLocation,study.Room);

    void ToggleStudy()
    {
        if(crossing || !Context.IsPlayerFree || !LiveLighting.Available() || live.Orbiting || editor.Editing)return;
        if(study is { } trip)
        {
            crossing=true;
            Warp(trip.Outside,trip.Position,trip.Facing);
            return;
        }
        if(GpuComposite.Device is not { } gpu || !RenderSettings.Current.Geometry3D)
        {
            Hint("Window review requires 3D geometry and GPU lighting.");
            return;
        }
        var room=new StudyRoom();
        ReviewWeather.Attach(room);
        study=new(room,Game1.currentLocation,Game1.player.TilePoint,Game1.player.FacingDirection,
            Game1.gameTimeInterval,RenderSettings.Current,gpu.Inspect,gpu.Grids);
        RenderSettings.Current=RenderSettings.Current.WithTime(960);
        gpu.Inspect=LightInspection.Combined;
        gpu.Grids=ProbeMode.Cascades;
        crossing=true;
        Warp(room,new(3,8),0);
    }

    bool StudyWarp(GameLocation location)
    {
        if(study is not { } trip)return false;
        crossing=false;
        if(location==trip.Room)
        {
            trip.Room.warps.Clear();
            return true;
        }
        if(location==trip.Outside)Game1.gameTimeInterval=trip.Interval;
        EndStudy();
        return location==trip.Outside;
    }

    void EndStudy()
    {
        if(study is not { } trip)return;
        var before=trip.Settings;
        RenderSettings.Current=RenderSettings.Current with {PreviewMinutes=before.PreviewMinutes,
            Transition=before.Transition,SweepStart=before.SweepStart};
        if(GpuComposite.Device is { } gpu)
        {
            gpu.Inspect=trip.View;
            gpu.Grids=trip.Mode;
            gpu.RepaintLighting();
        }
        study=null;
    }

    bool LightingInput(ButtonPressedEventArgs e)
    {
        if(!LiveLighting.Available() || crossing || live.EditingNote || live.TerrainEditorOpen ||
            Game1.activeClickableMenu!=null || Game1.keyboardDispatcher?.Subscriber?.Selected==true ||
            Game1.dialogueUp || !(live.Orbiting || Context.IsPlayerFree))return false;
        bool shift=helper.Input.IsDown(SButton.LeftShift) || helper.Input.IsDown(SButton.RightShift);
        if(e.Button is SButton.OemComma or SButton.OemPeriod && RenderSettings.Current.Geometry3D)
        {
            helper.Input.Suppress(e.Button);
            int now=ReviewWeather.Active(Game1.currentLocation)?(int)Sky.Minutes(Sky.ReviewTime):(int)Sky.Minutes(Game1.timeOfDay);
            RenderSettings.Current=RenderSettings.Current.ReviewStep(LocalSky.Seconds,e.Button==SButton.OemComma,
                shift,now,!Game1.currentLocation.IsOutdoors);
            return true;
        }
        if(e.Button==SButton.F10 && (shift || InStudy))
        {
            helper.Input.Suppress(e.Button);
            if(live.CloseOrbitForReview())ToggleStudy();
            return true;
        }
        if(!InStudy)return false;
        var room=study!.Room;
        if(e.Button==SButton.I && GpuComposite.Device is { } gpu)
        {
            gpu.Inspect=gpu.Inspect switch {LightInspection.Combined=>LightInspection.Direct,
                LightInspection.Direct=>LightInspection.Send,LightInspection.Send=>LightInspection.Bounce,_=>LightInspection.Combined};
            gpu.RepaintLighting();
        }
        else if(!live.Orbiting && e.Button==SButton.G)room.SetRug((room.Rug+1)%3);
        else if(!live.Orbiting && e.Button==SButton.J)
        {
            room.Closed=!room.Closed;
            live.RefreshStudy();
        }
        else if(live.Orbiting || !(e.Button.IsActionButton() || e.Button.IsUseToolButton()))return false;
        helper.Input.Suppress(e.Button);
        return true;
    }
    void StudyLegend(SpriteBatch batch)
    {
        var room=study!.Room;
        var gpu=GpuComposite.Device;
        string time=RenderSettings.Clock(live.HudMinutes??(int)Sky.Minutes(Sky.ReviewTime));
        DrawLabel(batch,$"Window study    {time}    , .  Time    G  {room.Surface}    J  {(room.Closed?"Closed":"Open")}    F10  Return",20);
        DrawLabel(batch,$"I  {gpu?.Inspect}    {gpu?.Grids}    {gpu?.QueuedProbes} patches waiting    Try 4 to 6 PM",44);
    }
}
