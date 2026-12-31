using System.Numerics;

namespace StardewPBR;

internal static class CaveCourseChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const byte stone=MineLobbyArt.Rock,floor=MineLobbyArt.Floor,empty=MineLobbyArt.Void;
        static CaveCourses Layout(int[] tiles,int split=-1)
        {
            var foot=Enumerable.Repeat((byte)12,16).ToArray();
            return new(3,tiles.Length,(x,y)=>x==1?new CaveCourses.Stamp(
                y==split?"mine_dark":"mine",tiles[y],foot):null);
        }

        static Scene Room(CaveCourses? courses,int origin,int height,Func<int,int,byte> surface)
        {
            int n=48*height;
            var ink=new byte[n];
            var owner=new int[n];
            for(int i=0;i<n;i++)
            {
                ink[i]=surface(i%48,i/48+origin);
                owner[i]=ink[i]==stone?1:0;
            }
            var f=new Frame(48,height,new byte[3*n],owner,new[]{
                new Sprite(Kind.Ground,0,0,48,height),new Sprite(Kind.Ridge,16,0,16,height)},
                Array.Empty<Vector2>(),Tiles:new TileInfo[3*height/16],Area:new MapWindow(0,origin,48,height));
            f.World.MineWallPaint=ink;
            f.World.CaveCourses=courses;
            return new Scene(f);
        }

        foreach(bool mirror in new[]{false,true})
        {
            int side=mirror?71:72;
            int turn=mirror?68:111;
            var stack=Layout(new[]{turn,turn+16,turn+32,turn+48,side,side+16,side+32,side+48});
            byte Paint(int x,int y)
            {
                int u=mirror?47-x:x;
                if(y>=124 || u<16 || u==17 && y is >=76 and <80)return floor;
                return u<32?stone:empty;
            }
            var room=Room(stack,0,144,Paint);
            int x=mirror?29:18;
            check(stack.Count==2 && room.Pick(x,67).Point.Z==44 &&
                room.Pick(x,92).Point.Z is >26 and <30 && room.Pick(x,123).Point.Z<1 &&
                room.Pick(x,124).Point.Z==0 && room.Pick(mirror?32:15,67).Point.Z==0,
                $"visible {side} turn rises from its own foot to the adjoining cap despite floor alongside it");
            check(Enumerable.Range(64,60).All(y=>room.Pick(x,y).Point.Y<room.Pick(x,y+1).Point.Y) &&
                room.Blocks(92*48+x,15,-1,false),
                $"the {side} strip projects in order and stops a ray through its visible face");
            var cut=Room(stack,64,48,Paint);
            check(Enumerable.Range(0,48).All(y=>cut.Pick(x,y).Point.Z==room.Pick(x,y+64).Point.Z),
                $"the {side} wall retains its floor socket outside the camera");
        }
        // A narrow open side (236) joins the wider wall top. The
        // exposed floor alongside ends one row above the full stamp.
        var sideCap=Room(Layout(new[]{236,72,88,104,120}),0,96,
            (x,y)=>y<16?x<16?floor:x<21?stone:empty:
                y<76 && x is >=16 and <32?stone:floor);
        check(Enumerable.Range(16,16).All(x=>sideCap.Pick(x,17).Point.Z==44) &&
            sideCap.Pick(15,15).Point.Z==0 && sideCap.Pick(16,76).Point.Z==0,
            "a foreshortened side strip meets the entire cap without lowering a channel through its first rows");
        check(Layout(new[]{71,87,104,119}).Count==0 && Layout(new[]{72,88,104,120},2).Count==0 &&
            Layout(new[]{71,87,103}).Count==0,
            "an unmatched or mixed-sheet stack defers to the exposed material");
        check(Layout(new[]{73,48,96,112}).Count==1 && Layout(new[]{76,92,64,124}).Count==1 &&
            Layout(new[]{67,83,99,115}).Count==1 && DungeonArt.Tile(Design.MapDungeonElevator,0,48) &&
            DungeonArt.Surface(64)==Kind.Ridge && DungeonArt.Surface(48)==Kind.Ridge &&
            !DungeonArt.Ink(Design.MapDungeonElevator,2,48),
            "both elevator states, the call plate backing and ladder share the enclosing course");
        check(Layout(new[]{4,20,36,52}).Count==1 && Layout(new[]{5,21,50,53}).Count==1 &&
            Layout(new[]{6,22,38,54}).Count==1 && Layout(new[]{4,22,38,54}).Count==0,
            "a complete timber stack carries one uninterrupted rock course behind the posts");
        var twoFeet=new CaveCourses(3,8,(x,y)=>{
            int id=x switch {1 when y>=4=>71+16*(y-4),2 when y<4=>73+16*y,_=>-1};
            return id<0?null:new CaveCourses.Stamp("mine",id,Enumerable.Repeat((byte)12,16).ToArray());
        });
        check(twoFeet.Seams(Enumerable.Repeat(stone,48*128).ToArray(),48,128,0,0)==null,
            "wall stacks separated by an actual landing have no overlapping side joint");
        var turns=new CaveCourses(3,8,(x,y)=>{
            int id=x switch {1 when y>=4=>71+16*(y-4),2 when y<=4=>69+16*y,_=>-1};
            return id<0?null:new CaveCourses.Stamp("mine",id,Enumerable.Repeat((byte)12,16).ToArray());
        });
        var step=Room(turns,0,128,(x,y)=>x<16?floor:x<32?
            y<64?empty:x==31 && y is >=70 and <80 || y>=124?floor:stone:y<76?stone:floor);
        check(step.Pick(31,65).Point.Z==44 && step.Pick(32,65).Point.Z is >7 and <11 &&
            step.Pick(31,72).Point.Z==0 && step.Pick(32,76).Point.Z==0 &&
            Survey.Prepare(step).Walls.Any(wall=>wall.Count>1 && wall.Contact is { RockSide:true } p &&
                p.A.X==32 && p.C.X==32 && Math.Abs(p.A.Z-p.C.Z)>30),
            "a cap alongside another course's toe keeps both heights and closes their physical side");
        // A two-pixel notch in the toe of a diagonal wall used to strike
        // a vertical gutter through every stone up to the cap.
        static float[] Face(bool notch,bool rockInk,out float[] mass)
        {
            const int w=48,h=80;
            var paint=new byte[w*h];
            for(int i=0;i<w*h;i++)paint[i]=i/w<66-(notch && i%w is 23 or 24?3:0)?stone:floor;
            var relief=new CliffReliefField(w,h,(x,y)=>paint[y*w+x]!=stone?(0u,false):
                (rockInk && (x-23)*(x-23)+(y-35)*(y-35)<10?0xff858585u:0xff242424u,false),new());
            var bed=CavePerimeter.Build(paint,w,h,null,0,0);
            return CaveBoulders.Shape(bed,paint,relief,w,h,null,out mass);
        }
        var notched=Face(true,false,out _);
        var plain=Face(false,false,out _);
        var rounded=Face(false,true,out var bulge);
        int mid=36*49+24;
        check(Math.Abs(notched[mid]-plain[mid])<.4f && notched[63*49+24]==0 &&
            notched[66*49+30]==0 && notched[24]==44,
            "a notched foot does not project a matching gutter up the chamber");
        check(rounded[mid]>plain[mid]+.25f && bulge[mid]>.9f && bulge[mid+17]==0 &&
            CaveBoulders.Detail(bulge,49,mid-3,Vector3.UnitY).X<-.15f &&
            CaveBoulders.Detail(bulge,49,mid+2,Vector3.UnitY).X>.15f,
            $"each painted boulder has a raised centre and two differently lit rounded shoulders ({rounded[mid]-plain[mid]:F2} rise, {bulge[mid]:F2} relief)");
        check(Enumerable.Range(0,66).All(y=>rounded[y*49+24]-rounded[(y+1)*49+24]<1) &&
            Math.Abs(rounded[mid+49*16]-plain[mid+49*16])<.001f,
            $"rounding stays local to a boulder and keeps every front-to-back contact ordered ({rounded[mid+49*16]-plain[mid+49*16]:F4} residual)");
        var cavities=Enumerable.Repeat(stone,12*12).ToArray();
        cavities[13]=empty;
        cavities[0]=empty;
        for(int y=4;y<7;y++)
        for(int x=4;x<7;x++)cavities[y*12+x]=empty;
        var outside=CavePerimeter.OpenSpace(cavities,12,12);
        check(!outside[13] && outside[0] && outside.Count(v=>v)==10,
            "matte freckles do not extrude through the boulders, while real holes and map edges retain returns");
        var roomSides=Room(null,0,80,(x,y)=>y<4?empty:y>=64 || x is <19 or >23?floor:stone);
        check(roomSides.Pick(19,7).Point.Z==44 && roomSides.Pick(23,7).Point.Z==44 &&
            roomSides.Pick(21,63).Point.Z<1 && roomSides.Pick(18,7).Point.Z==0,
            "unrecognized cave palettes use the directed foot even when the entire wall is only five pixels wide");
        var corner=Room(Layout(new[]{72,88,104,120}),0,80,
            (x,y)=>x is <16 or >=32 || y>=60 || x==17 && y is >=20 and <26?floor:stone);
        var joints=Survey.Prepare(corner).Ground.Where(p=>p.Unpainted && p.RockSide &&
            p.A.X==17 && p.B.X==18 && Math.Abs(p.A.Y-p.A.Z-20)<.001f).ToArray();
        check(joints.Any(p=>p.A.Z>30 && p.D.Z==0 && p.C.Z==0) && corner.Pick(17,22).Point.Z==0,
            "a visible floor notch closes on its camera ray while remaining flat and open");
        var channel=Room(null,0,80,(x,y)=>x is <12 or >36?empty:x==24?floor:stone);
        check(channel.Pick(24,42).Point.Z==0 && channel.Pick(12,42).Point.Z>40 &&
            channel.Pick(36,42).Point.Z>40 && channel.Pick(22,42).Point.Z==channel.Pick(26,42).Point.Z,
            "opposite cave returns rise independently on both sides of a one-pixel passage");
    }
}
