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
            Arrange(0);
        }
        readonly List<Furniture> furnishings=new();
        internal int Layout { get; private set; }
        internal const int Layouts=6;
        internal string LayoutName=>Layout switch
        {
            0=>"Reading room",1=>"Fireside",2=>"Gallery",3=>"Empty",
            4=>"Sunroom",_=>"Sunroom with bookcase"
        };
        internal Furniture? Fire { get;private set; }
        internal TV? Television { get;private set; }
        internal Furniture? Lamp { get;private set; }

        internal void SwitchFire()
        {
            if(Fire==null)return;
            Fire.IsOn=!Fire.IsOn;
            Fire.setFireplace(playSound:false,broadcast:false);
        }

        internal void SwitchLamp()
        {
            if(Lamp==null)return;
            if(Lamp.lightSource==null)Lamp.addLights();
            else Lamp.removeLights();
        }

        internal void ClearLights()
        {
            if(Fire?.IsOn==true)SwitchFire();
            if(Lamp?.lightSource!=null)Lamp.removeLights();
        }

        internal bool UseAt(Vector2 mouse)
        {
            foreach(var item in furnishings)
            {
                if(item!=Television && item!=Fire && item!=Lamp)continue;
                var source=PlacedFurniture.Source(item);
                var pt=PlacedFurniture.Position(item,item.GetBoundingBox(),source);
                if(!new Rectangle((int)pt.X,(int)pt.Y,source.Width,source.Height)
                    .Contains((int)(mouse.X/4),(int)(mouse.Y/4)))continue;
                if(item==Fire)SwitchFire();
                else if(item==Lamp)SwitchLamp();
                else Television!.checkForAction(Game1.player,false);
                return true;
            }
            return false;
        }

        internal void Arrange(int layout)
        {
            ClearLights();
            foreach(var item in furnishings)furniture.Remove(item);
            furnishings.Clear();
            Layout=layout;
            Fire=null;Lamp=null;Television=null;
            if(Layout==3)return;
            // Use real game items so live placement, screen captures, orbit
            // and shadow maps see the same poses as in a decorated home.
            Furniture Add(string id,int x,int y)
            {
                var item=Place(id,x,y);
                furnishings.Add(item);
                return item;
            }
            // Leave the pane projection at (5,4) clear and a central aisle
            // through to the south door. Pale wood shows the reflected hue.
            if(Layout==1)
            {
                Fire=Add("1794",1,4);
                Television=Add("1466",9,4) as TV;
                Lamp=Add("1447",11,7);
                Add("1395",8,5).heldObject.Value=(StardewValley.Object)ItemRegistry.Create("(O)421");
                Add("288",2,8);
                Add("1220",8,8);
                Add("416",1,11);
                Add("1379",11,11);
                Add("714",8,11);
                Add("1376",1,7);
                return;
            }
            if(Layout==2)
            {
                Television=Add("1468",8,4) as TV;
                Lamp=Add("1443",3,7);
                Add("2322",1,4);
                Add("1379",11,5);
                Add("714",1,10);
                Add("1280",9,10);
                // Identical tables, contrasting held materials, silhouettes
                // and apertures for testing the spacing of their shadows.
                foreach(var (x,id) in new[]{(1,72),(5,336),(7,390),(9,421)})
                    Add("1395",x,7).heldObject.Value=(StardewValley.Object)ItemRegistry.Create($"(O){id}");
                return;
            }
            if(Layout is 4 or 5)
            {
                // A matched pair. One bookcase cuts into the afternoon
                // beam, leaving a strip of light on the floor beside it.
                Fire=Add("1794",1,4);
                Television=Add("1468",9,4) as TV;
                Lamp=Add("1443",1,8);
                Add("1379",3,4);
                Add("1381",8,4);
                Add("288",2,7);
                Add("1395",4,7).heldObject.Value=(StardewValley.Object)ItemRegistry.Create("(O)421");
                Add("1376",8,7);
                Add("1291",11,7);
                Add("416",8,10);
                Add("1220",2,10);
                Add("6",4,11);
                Add("1395",11,10).heldObject.Value=(StardewValley.Object)ItemRegistry.Create("(O)72");
                if(Layout==5)Add("1283",6,7);
                return;
            }
            Add("1283",1,4); // Artist bookcase
            Add("1381",3,4);
            Add("416",8,4); // Blue couch
            Add("1379",11,4);
            Add("1848",8,1);
            Add("288",1,8); // Blue armchair
            Add("1395",3,8).heldObject.Value=(StardewValley.Object)ItemRegistry.Create("(O)421");
            Add("1220",8,7); // Birch tea table
            Add("6",10,7);
            Add("714",1,11); // Birch dresser
            Add("1376",3,11);
            Add("1291",10,11);
            Add("1299",9,11);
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
        RenderSettings Settings,LightInspection View,ProbeMode Mode,AirMode Air,AirSource Scope);
    Visit? study;
    bool InStudy=>study!=null && ReferenceEquals(Game1.currentLocation,study.Room);

    void ToggleStudy()
    {
        if(crossing || !Context.IsPlayerFree || !LiveLighting.Available() || live.Orbiting || editor.Editing)return;
        if(study is { } trip)
        {
            trip.Room.ClearLights();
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
            Game1.gameTimeInterval,RenderSettings.Current,gpu.Inspect,gpu.Grids,gpu.Air,gpu.AirScope);
        RenderSettings.Current=RenderSettings.Current.WithTime(960);
        gpu.Inspect=LightInspection.Combined;
        gpu.Grids=ProbeMode.Cascades;
        crossing=true;
        Warp(room,new(5,9),0);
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
            Transition=before.Transition,SweepStart=before.SweepStart,IndirectPercent=before.IndirectPercent,
            StudyLamp=before.StudyLamp,StudyCeiling=before.StudyCeiling};
        if(GpuComposite.Device is { } gpu)
        {
            gpu.Inspect=trip.View;
            gpu.Grids=trip.Mode;
            gpu.Air=trip.Air;
            gpu.AirScope=trip.Scope;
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
        else if(e.Button is SButton.K or SButton.B)
        {
            var settings=RenderSettings.Current;
            RenderSettings.Current=e.Button==SButton.K?settings with {StudyLamp=!settings.StudyLamp}:
                settings with {StudyCeiling=!settings.StudyCeiling};
            GpuComposite.Device?.RepaintLighting();
        }
        else if(!live.Orbiting && e.Button==SButton.N)
        {
            room.Arrange((room.Layout+1)%StudyRoom.Layouts);
            // Never trap a walking reviewer inside newly placed furniture.
            if(room.furniture.Any(f=>f!=room.Carpet && f.GetBoundingBox().Intersects(Game1.player.GetBoundingBox())))
                Game1.player.setTileLocation(new Vector2(5,9));
            live.RefreshStudyMaterial();
        }
        else if(!live.Orbiting && e.Button==SButton.H && room.Fire!=null)room.SwitchFire();
        else if(!live.Orbiting && e.Button==SButton.L && room.Lamp!=null)room.SwitchLamp();
        else if(!live.Orbiting && e.Button==SButton.Y && room.Television!=null)
            room.Television.checkForAction(Game1.player,false);
        else if(!live.Orbiting && e.Button.IsActionButton())room.UseAt(e.Cursor.AbsolutePixels);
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
        var settings=RenderSettings.Current;
        DrawLabel(batch,$"Window study    {time}    , .  Time",20);
        DrawLabel(batch,$"I  {gpu?.Inspect}    {gpu?.Grids}    {gpu?.QueuedProbes} waiting",44);
        DrawLabel(batch,$"Indirect light  {settings.IndirectLabel}"+(live.Orbiting?"":"    0 to 12x"),68);
        DrawLabel(batch,$"K  Cursor {(settings.StudyLamp?"on":"off")}    J  Sun {(room.Closed?"blocked":"open")}",126);
        DrawLabel(batch,$"B  Ceiling bounce {(settings.StudyCeiling?"on":"off")}",151);
        DrawLabel(batch,$"G  {room.Surface}"+(room.Carpet==null?"":$"    T  {room.FinishLabel}"),176);
        DrawLabel(batch,$"N  {room.LayoutName}    F10  Return",201);
        if(!live.Orbiting && room.Television!=null)
        {
            DrawLabel(batch,$"Y  TV    L  Lamp {(room.Lamp?.lightSource!=null?"on":"off")}"+
                (room.Fire==null?"":$"    H  Fire {(room.Fire.IsOn?"on":"off")}"),226);
        }
        DrawLabel(batch,$"V  Air {gpu?.AirLabel}    Shift+V  {gpu?.AirScope}",!live.Orbiting && room.Television!=null?251:226);
        if(live.Orbiting)return;
        var r=GainTrack;
        int x=r.X+r.Width*settings.IndirectPercent/RenderSettings.MaxIndirect;
        batch.Draw(Game1.staminaRect,r,Color.Black*.75f);
        batch.Draw(Game1.staminaRect,new Rectangle(r.X,r.Y,x-r.X,r.Height),Color.Goldenrod);
        batch.Draw(Game1.staminaRect,new Rectangle(r.X+r.Width*100/RenderSettings.MaxIndirect-1,r.Y-3,2,14),Color.Wheat);
        batch.Draw(Game1.staminaRect,new Rectangle(x-6,r.Y-5,12,18),Color.White);
    }
}
