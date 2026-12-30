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
        internal Furniture? Carpet {get;private set;}
        internal int Finish;
        internal string FinishLabel=>Finish switch {1=>"Brushed metal",2=>"Polished metal",_=>"Fabric"};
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
            if(Carpet!=null)furniture.Remove(Carpet);
            Rug=rug;
            if(Rug==2)Finish=0;
            Carpet=rug==2?null:Place(rug==0?"1618":"1623",5,4);
        }
    }

    // The test swatch uses the actual placed rug footprint and frame,
    // including its rounded transparent corners. Only its finish changes.
    internal static FinishSwatch? Swatch(GameLocation place,MapWindow area,Func<Texture2D,Capture.Atlas> pixels)
    {
        if(place is not StudyRoom {Carpet:{ } rug,Finish:>0} room)return null;
        var source=PlacedFurniture.Source(rug);
        var pos=PlacedFurniture.Position(rug,rug.GetBoundingBox(),source);
        var texture=ItemRegistry.GetData(rug.QualifiedItemId)?.GetTexture();
        if(texture==null || texture.IsDisposed || !texture.Bounds.Contains(source) || pixels(texture).Art is not { } atlas)return null;
        int left=(int)MathF.Round(pos.X)-area.X,top=(int)MathF.Round(pos.Y)-area.Y;
        var indices=new List<int>();
        for(int v=0;v<source.Height;v++)for(int u=0;u<source.Width;u++)
        {
            if((uint)(left+u)>=area.Width || (uint)(top+v)>=area.Height)continue;
            if(atlas[(source.Y+v)*texture.Width+source.X+u].A>=128)
                indices.Add((top+v)*area.Width+left+u);
        }
        return new(indices.ToArray(),new(.95f,room.Finish==1?.72f:.12f));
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
            Transition=before.Transition,SweepStart=before.SweepStart,IndirectPercent=before.IndirectPercent};
        if(GpuComposite.Device is { } gpu)
        {
            gpu.Inspect=trip.View;
            gpu.Grids=trip.Mode;
            gpu.RepaintLighting();
        }
        draggingGain=false;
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
        if(!live.Orbiting && e.Button==SButton.MouseLeft &&
            LiveLighting.OrbitPointer(e.Cursor) is var pointer && GainHit(pointer.X,pointer.Y))
        {
            draggingGain=true;
            SetGain(pointer.X);
        }
        else if(e.Button==SButton.I && GpuComposite.Device is { } gpu)
        {
            gpu.Inspect=gpu.Inspect switch {LightInspection.Combined=>LightInspection.Direct,
                LightInspection.Direct=>LightInspection.Send,LightInspection.Send=>LightInspection.Bounce,_=>LightInspection.Combined};
            gpu.RepaintLighting();
        }
        else if(!live.Orbiting && e.Button==SButton.G)room.SetRug((room.Rug+1)%3);
        else if(!live.Orbiting && e.Button==SButton.T && room.Carpet!=null)
        {
            room.Finish=(room.Finish+1)%3;
            live.RefreshStudyMaterial();
        }
        else if(!live.Orbiting && e.Button==SButton.J)
        {
            room.Closed=!room.Closed;
            live.RefreshStudy();
        }
        else if(live.Orbiting || !(e.Button.IsActionButton() || e.Button.IsUseToolButton()))return false;
        helper.Input.Suppress(e.Button);
        return true;
    }
    bool draggingGain;
    internal bool DraggingGain=>draggingGain;
    static Rectangle GainTrack=>new(22,103,Math.Max(60,Math.Min(320,Game1.uiViewport.Width-72)),8);
    static bool GainHit(int x,int y)
    {
        var r=GainTrack;
        r.Inflate(10,10);
        return r.Contains(x,y);
    }
    static void SetGain(int x)
    {
        var r=GainTrack;
        float position=Math.Clamp((x-r.X)/(float)r.Width,0,1);
        RenderSettings.Current=RenderSettings.Current.AdjustIndirect((int)MathF.Round(position*RenderSettings.MaxIndirect));
    }
    void DragGain()
    {
        if(!draggingGain)return;
        if(Microsoft.Xna.Framework.Input.Mouse.GetState().LeftButton!=Microsoft.Xna.Framework.Input.ButtonState.Pressed || !Context.IsPlayerFree || live.Orbiting || crossing)
        {
            draggingGain=false;
            return;
        }
        SetGain(LiveLighting.OrbitPointer(helper.Input.GetCursorPosition()).X);
    }
    void StudyLegend(SpriteBatch batch)
    {
        var room=study!.Room;
        var gpu=GpuComposite.Device;
        if(Game1.activeClickableMenu!=null)return;
        string time=RenderSettings.Clock(live.HudMinutes??(int)Sky.Minutes(Sky.ReviewTime));
        DrawLabel(batch,$"Window study    {time}    , .  Time    G  {room.Surface}    J  {(room.Closed?"Closed":"Open")}    F10  Return",20);
        DrawLabel(batch,$"I  {gpu?.Inspect}    {gpu?.Grids}    {gpu?.QueuedProbes} patches waiting    Try 4 to 6 PM",44);
        var settings=RenderSettings.Current;
        DrawLabel(batch,$"Indirect light  {settings.IndirectLabel}"+(live.Orbiting?"":"    0 to 12x"),68);
        if(room.Carpet!=null)DrawLabel(batch,$"T  {room.FinishLabel}",126);
        if(live.Orbiting)return;
        var r=GainTrack;
        int x=r.X+r.Width*settings.IndirectPercent/RenderSettings.MaxIndirect;
        batch.Draw(Game1.staminaRect,r,Color.Black*.75f);
        batch.Draw(Game1.staminaRect,new Rectangle(r.X,r.Y,x-r.X,r.Height),Color.Goldenrod);
        batch.Draw(Game1.staminaRect,new Rectangle(r.X+r.Width*100/RenderSettings.MaxIndirect-1,r.Y-3,2,14),Color.Wheat);
        batch.Draw(Game1.staminaRect,new Rectangle(x-6,r.Y-5,12,18),Color.White);
    }
}
