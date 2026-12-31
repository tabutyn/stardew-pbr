using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // These plans describe the structures in source pixels. The main
    // ridges and the near eaves follow the artwork at the game camera.
    // Fixtures such as signs and painted window trim stay on the walls.
    void MapSamHouse()
    {
        // The apex is at x56; the silver flue cap occupies x35–45.
        // Its narrower shaft disappears into the rear slope at row 29.
        Gable(0,62,0,3,0,65,4,(0,46),(54,99),(58,99),(128,32));
        // One vertical shaft enters the roof. A flared collar here
        // would project out of the silver pipe onto the shingles.
        Turn(40.5f,56,3.45f,3.2f,16,(73,1),(101,1));
        Turn(40.5f,56,5.45f,4,20,(99,.64f),(101,1),(103,1));
    }

    void MapHaleyHouse()
    {
        // Both foundations meet the same flagstones. The stair-shaped
        // pattern on Back is paving, so it stays level outside the door.
        Roof(16.2f,77,0,(2,52),(23,73),(26,73),(46,51));
        Roof(16.2f,66,0,(47,54),(72,81),(101,81),(126,56));
        // The ridge lines flatten over the two actual peaks, then
        // fall as two independent roof courses to the shared valley.
        Eaves(6,79,3,(0,53.15f),(2.02f,54.45f),(21.7f,73.92f),(22.65f,75.7f),
            (23.65f,76.75f),(25.8f,76.75f),(26.8f,75.7f),(27.75f,73.8f),(48,53.75f));
        Eaves(4,75,3,(45,55.05f),(71.02f,80.85f),(72.1f,82.85f),(73,83.9f),
            (101.6f,83.9f),(102.25f,82.8f),(103.28f,81),(128,56.4f));
        Box(45.6f,48,16.2f,18.5f,0,53);
        Box(108,122,44,60,49,91);
        Box(106.75f,122.75f,43,61,89,93);
        Box(109,121,46,58,93,94);

        // 292–294 are one shallow window planter, with the last painted
        // orange band forming the front lip. The soil sits inside it.
        Box(64.6f,112.75f,0,7.4f,0,7);
        Box(64.6f,112.75f,0,1.35f,7,8.3f);
        Box(64.6f,112.75f,6.35f,7.4f,7,8.3f);
        Box(64.6f,65.55f,1.35f,6.35f,7,8.3f);
        Box(111.8f,112.75f,1.35f,6.35f,7,8.3f);

        // Use the same sixteen native rows as the brass material. The
        // center is embossed and the eight painted rays stay thin.
        const int height=159,start=89,end=105;
        AppendPaintedVolume(128,end-start,(x,y)=>MachinePaint.MetalTexel(Design.MapHaleyHouse,128,x,height-start-y),
            (x,y,_)=>
            {
                float dx=(x-24.5f)*.24f,dy=(start+y-97)*.24f;
                float emboss=.95f*Math.Max(0,1-dx*dx-dy*dy);
                float z=height-start-y-15.65f;
                return (z+emboss,z-1.05f);
            },compact:true,origin:end-height);
    }

    void MapAlexHouse()
    {
        // The main roof is one pitch on either side of its high ridge.
        // The small east wing starts at row 52, then slopes to row 69.
        Eaves(0,53.75f,3.75f,(0,52.25f),(54.5f,105.25f),(57.5f,105.25f),(60,104.25f),(80,85.5f),(112,52));
        Roof(.35f,52,0,(2,51.75f),(54.5f,101.5f),(57.5f,101.5f),(112,50));
        Eaves(0,53.5f,3.6f,(109,53.5f),(124,53.5f),(142,36.5f));
        Roof(.35f,52,0,(109,50.5f),(124,50.5f),(139.9f,36.5f));
        // The front sill is against the grass. Only the gray chimney
        // projects out above the left roof slope.
        // At x=5 the last brick is on row 55, dropping to row
        // 45 at x=16. The front edge of the roof occludes the flue
        // along this diagonal. Keep masonry on one vertical plane.
        Box(4,18,43.5f,50,46,78);
        Box(4,18,43,50,78,81);
    }

    void MapMayorHouse()
    {
        // The roof outline extends just past the boards. The lower
        // facade reaches the art's foundation datum at row 175.
        Gable(55,95,0,2,54,103,4,
            (0,51.4f),(67,118.4f),(68.8f,118.4f),(70,119.7f),(74,119.7f),
            (75.3f,118),(77.5f,118),(144,51.4f));
        // Bring the exposed wings forward. The center stays behind
        // the entrance roof so its pitch wins the native contact.
        Roof(47.4f,55,0,(2,49.4f),(16,63.4f));
        Roof(47.4f,55,0,(80,111.5f),(142,49.4f));
        // The blue fascia is behind the gable edge. Use a separate
        // fascia plane and keep the dormer's planks behind both roofs.
        Eaves(12,82,5,(16,59),(25,66),(45,85),(51,85),(70,66),(80,59));
        // Dormer cap occupies rows 48..59. Its left apron ends at
        // column 13, leaving the rear pitch visible below the corner.
        Box(11,12,69,77,94,97);
        Box(12,49,69,77,94,98);
        Box(14,44,69,79,64,94);
        // The painted pediment sits over a recessed doorway. Only the
        // porch posts reach the grass at the sides of the entrance.
        Extrude(23.8f,28,50.6f,0,new (float X,float Z)[]{
            (25,53),(46.25f,73.4f),(49.5f,73.4f),(71.8f,53)});
        Box(27.5f,67.5f,25.4f,48,7.3f,51);
        Box(28,67,23.8f,28.5f,44,50.6f);
        Box(16,19,39,48,0,52);
        Box(77,80,39,48,0,53);
        MayorPost(24,17.1f,25.7f,13.8f);
        MayorPost(71.9f,15.1f,25.7f,14.1f);
        Box(18,30,16.35f,25.7f,0,1.2f);
        Box(66,78,14.35f,25.7f,0,1.2f);
        // 963/964 are the two Back-layer halves of the same stair.
        // The top tread meets the door and the bottom seats on dirt.
        Box(32,64,15.4f,25.7f,0,2.35f);
        Box(32,64,18.9f,25.7f,2.35f,4.65f);
        Box(32,64,22.15f,25.7f,4.65f,7.3f);
        // Masonry meets the right pitch at the outlined edge in row 45 of column 98,
        // descending one row per column to the final brick at 113.
        // Move the shaft back while keeping its lip on rows 13..24.
        Box(98,114,80.4f,90,80,116);
        Box(98,114,80,92,116,118);

        // The long planter wraps the right post at the front. Its soil
        // carries the native flowers at Z7 and the lip is a separate rim.
        Box(80,144,0,39.5f,0,7);
        Box(64,80,0,6.7f,0,7);
        Box(64,144,0,1.8f,7,8.65f);
        Box(142.25f,144,1.8f,39.5f,7,8.65f);
        Box(80,144,38.1f,39.5f,7,8.65f);
        Box(80,81.65f,6.7f,38.1f,7,8.65f);
        Box(64,80,5.2f,6.7f,7,8.65f);
        Box(64,65.55f,1.8f,5.2f,7,8.65f);

        void MayorPost(float x,float front,float back,float width)
        {
            Box(x-width/2,x+width/2,front,back,0,2.9f);
            float depth=(front+back)/2;
            // Parallel fluting runs from the square plinth to the
            // pediment. Do not taper either end of the stone shaft.
            Turn(x,depth,5.45f,(back-front)/2,32,(2.9f,1),(55,1));
        }
    }

    void MapMuseum(bool porch=true)
    {
        // The north edge of the purple roof runs from global sprite row
        // 36 at the left end to row zero at the ridge. The front lip
        // runs 34 rows below it, plus the thickness of the fascia.
        Eaves(-1.4f,32.5f,3.0f,(0,59.5f),(71.5f,95.5f),(73,95.5f),(144,60.75f));
        Roof(.35f,32,45.5f,(4,59),(71.5f,92.5f),(73,92.5f),(140,59));
        // The lower siding meets the grass on both sides. Only the
        // doorway withdraws into the two angled returns at the center.
        Extrude(.35f,32,0,0,new (float X,float Z)[]{
            (4,46),(52,46),(64,46),(112,46),(126,46),(140,46)},
            x=>x is 64 or 112?16:.35f);
        if(porch)MuseumPorch();
        // The dark rectangle at x80–96 ends 16 rows above the feet.
        // Keep its porch open below the painted sill.
        Box(80,96,15.75f,20,0,2.75f);
        Box(52,64,.5f,13,0,5.0f);
        Box(76,80,.5f,16,0,4.25f);
        Box(96,98,.45f,15.5f,0,4.25f);
        Box(110,126,.5f,14,0,6.5f);
        Roof(20,30,64,(16,67.5f),(29,74));
        Box(17,29,20,30,64,79);
        Box(16,30,20,30,79,80);
    }

    void MuseumPorch()
    {
        // The painted log ends are in front of the posts and leave a
        // true opening below them. Their back ends meet the siding.
        Box(51,126,13,17,42.5f,47);
        for(int x=55;x<=121;x+=6)
            TownRod(P(x,-2.75f,44.2f),P(x,14,44.2f),3,3);
        foreach(float x in new[]{71.5f,103.5f})
        {
            Turn(x,5.75f,6.1f,5.2f,20,(0,1),(3.5f,1),(8,.82f),(41.25f,.82f),(43.5f,1));
            Box(x-6.25f,x+6.25f,.25f,11,0,2.75f);
        }
    }

    // A single near/far stencil through both a porch and the wall behind
    // it would turn the gap into a solid wedge. Fit the siding first,
    // then join the detached cylinders to that same triangle list.
    internal static Structure FitMuseum(byte[] mask,Func<int,int,uint> ink)
    {
        var house=new Builder();
        house.MapMuseum(porch:false);
        var porch=new Builder();
        porch.MuseumPorch();
        return house.FitTownFront(porch,144,128,3,mask,(x,y)=>TownNative.MuseumFacadeOffset(x,y,ink(x,y)));
    }

    // Preserve space behind foreground objects. A combined depth envelope
    // would fill the museum portico and the open bucket at the forge.
    Structure FitTownFront(Builder foreground,int w,int h,int forward,byte[] mask,Func<int,int,float> offset)
    {
        var faces=new List<Facet>();
        AppendTown(faces,true);
        var walls=new Structure(faces.ToArray(),w,h,52,true,forwardDepth:forward,separateShadowParts:true);
        var shell=SpriteSkin.Shape(walls,mask,true,.6f,stenciledShadowGaps:true,compactRuns:true,
            surfaceOffset:offset,forwardPaint:forward);
        faces.Clear();
        faces.AddRange(shell.Faces);
        foreground.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,shell.RearDepth,true,forwardDepth:forward,separateShadowParts:true){NativeContacts=true};
    }

    void MapBlacksmith(bool previewShelf=true)
    {
        // The five-tile gable rises 38 rows above the painted eave.
        // Roof overhang, siding and recessed bays use distinct planes.
        Eaves(0,42.5f,.8f,(0,48.5f),(39,84.5f),(41,84.5f),(80,48.5f));
        Roof(.35f,42,32,(3,50.45f),(39,83.7f),(41,83.7f),(77,50.45f));
        Extrude(.35f,39,0,0,new (float X,float Z)[]{
            (3,33),(8,33),(14,33),(32,33),(39,33),(42,33),(46,33),(60,33),(67,33),(74.85f,33)},
            x=>x is 14 or 32?10:.35f);
        // The coal bay retains its outer sill and the doorway keeps a
        // separate threshold. The front of the opposite wing is stone.
        Box(8,39,.85f,10,0,2.25f);
        Box(42,67,.5f,11,0,1.9f);
        Box(76.25f,79.4f,.5f,38,36,46);
        // Rows 10–16 form the chimney cap. Keep the projecting rim
        // separate from the vertical brick courses immediately below.
        Box(61,73,32,38,48,77.5f);
        Box(60,74,31.25f,38.25f,77.5f,78.75f);
        // Bracket, hood, suspended glass and sill on the near side of
        // the coal bay, centred on the source lamp at (23, 89).
        Box(22,24,0,5,42,44);
        Box(19,27,0,4,40,42);
        Box(20,26,0,3,34,40);
        Box(19,27,0,4,33,35);
        if(!previewShelf)return;
        Turn(24,5,6,4,14,(0,.8f),(11,1),(19,.9f),(21,1));
        Turn(16,3,4,3,12,(0,.8f),(5,1),(9,.84f));
        Turn(30,3,5,3,12,(0,.65f),(6,1),(11,.8f),(13,.51f),(14,.75f));
        Box(5,10,3,7,0,23);
    }

    internal static Structure TownBlacksmithShell(Func<int,int,uint> ink,byte[]? mask=null)
    {
        const int w=80,h=127;
        var builder=new Builder();
        builder.MapBlacksmith(previewShelf:false);
        var vessels=mask==null?builder:new Builder();
        bool Colored(int x,int y)=>ink(x,y)>>24>=128;
        bool Warm(int x,int y)
        {
            uint c=ink(x,y);
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            return c>>24>=128 && r-g>=23 && r-b>=12;
        }
        bool Coal(int x,int y)
        {
            uint c=ink(x,y);
            int r=(int)(c&255),g=(int)(c>>8&255),b=(int)(c>>16&255);
            return c>>24>=128 && (r>=45 && Math.Abs(r-g)<=9 && Math.Abs(g-b)<=12 ||
                x is >=27 and <=34 && y is >=116 and <=121);
        }
        // The stock paint has one tall stave barrel behind a small red
        // vessel and a low charcoal bucket. Their widths and upper
        // borders come from their source colors inside the two bays.
        Vessel(18,30,104,119,17.2f,4.9f,9.6f,Warm);
        Vessel(13,24,116,127,6.85f,1.1f,5.1f,Warm);
        Vessel(24,37,114,127,8.7f,.9f,6.2f,Coal,open:true);
        builder.AppendPaintedVolume(w,h,(x,y)=>x is >=58 and <70 && y is >=75 and <89 &&
            Colored(x,y) && (Warm(x,y) || (ink(x,y)&0xffffff)==0x08090c),(x,y,_)=>
        {
            // The painted ring stands proud of the inset coal symbol.
            float offset=x is >=61 and <=67 && y is >=80 and <=86?.30f:-.75f;
            return (h-y-offset,h-y-1.2f);
        },compact:true);
        if(mask!=null)return builder.FitTownFront(vessels,w,h,1,mask,(x,y)=>TownNative.BlacksmithInset(x,y,ink(x,y)));
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,52,true,forwardDepth:1,separateShadowParts:true);

        void Vessel(int left,int right,int top,int bottom,float height,float near,float far,Func<int,int,bool> material,bool open=false)
        {
            int min=right,max=left;
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
                if(material(x,y)){min=Math.Min(min,x);max=Math.Max(max,x+1);}
            if(min>=max)return;
            float center=(min+max)*.5f,radius=(max-min)*.5f;
            // Ink locates the outline, never cuts the iron hoops or dark
            // staves out of the body. Keep the bucket's real inner wall.
            float axis=(near+far)*.5f,rd=(far-near)*.5f;
            if(open)
                vessels.Turn(center,axis,radius,rd,24,(0,.69f),(height-1,.99f),(height,1),
                    (height,.79f),(4.4f,.65f));
            else if(bottom==h)
                // The red pot narrows to a four-pixel foot at row 126.
                // Its lower right quarter leaves daylight beside the bucket.
                vessels.Turn(center,axis,radius,rd,24,(0,.36f),(1,.45f),(2.65f,.50f),
                    (3.5f,1),(height-1,.96f),(height,.8f),(height,.65f),(height-.6f,.65f));
            else
                vessels.Turn(center,axis,radius,rd,24,(0,.82f),(1,.9f),(height*.48f,1),
                    (height-1.2f,.9f),(height,.94f),(height,.79f),(height-.6f,.79f));
        }
    }

    void MapTrailer()
    {
        Roof(4,23,0,(0,19),(4,31),(11,40),(117,40),(124,32),(128,18));
        Eaves(3,23,3,(0,20),(4,32),(11,41),(117,41),(124,33),(128,19));
        Box(35,54,11,19,40,45);Box(37,52,12,18,45,46);
        Turn(96,11,4,3.5f,12,(40,.7f),(45,.7f),(46,1),(48,1));
        Box(49,66,0,8,0,3);
        foreach(int x in new[]{16,100})
        foreach(int y in new[]{3,18})Box(x,x+9,y,y+6,0,6);
    }

    internal static Structure FitTownTrailer(byte[] paint,Func<int,int,uint> pixel)
    {
        const int w=124,h=64;
        var builder=new Builder();
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && paint[y*w+x]!=0;
        bool Wheel(int x,int y)=>y>=58 && (x is >=16 and <=28 or >=95 and <=107);
        bool Step(int x,int y)=>y>=60 && x is >=44 and <=63;

        // The white roof of the native trailer curves over the face.
        // The door, paired windows and side hatch sit on the grey panel
        // beneath it. Grounded wheels and the step use their own outlines.
        int shell=builder.AppendPaintedVolume(w,h,(x,y)=>y<=60 && Ink(x,y) && !Wheel(x,y) && !Step(x,y),
            (x,y,_)=>
            {
                float row=h-y;
                float shoulder=Math.Max(0,6-Math.Min(x,w-x))*.39f;
                float roof=y<=8?39.2f+.45f*y:42.8f-.225f*(y-8);
                float z=y<=22?roof:row-2.35f;
                z=Math.Clamp(z-shoulder+Trim(x,y),0,row);
                float rear=Math.Clamp(row-26.1f,0,z);
                return (z,Math.Max(rear,Math.Min(1.35f,.75f*z)));
            },compact:true);
        // A narrow flue intersects the curved roof. Its circular cap
        // and vertical wall cast even when viewed along the trailer.
        if(Enumerable.Range(89,7).Count(x=>Ink(x,9) && (pixel(x,9)&255)<225)>=4)
            builder.Turn(93.5f,10.25f,4.25f,2.5f,24,(40,1),(46.7f,1),(47.3f,1.08f));
        int wheels=builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && Wheel(x,y),(x,y,_)=>
        {
            float radius=MathF.Abs(x-(x<50?22.5f:101.5f))/6.5f;
            float round=MathF.Sqrt(Math.Max(0,1-radius*radius));
            float z=Math.Max(0,h-y-(1-round)*.95f);
            return (z,Math.Clamp(h-y-4.25f,0,z));
        },compact:true);
        int step=builder.AppendPaintedVolume(w,h,(x,y)=>Ink(x,y) && Step(x,y),(x,y,_)=>
            (Math.Min(1.4f,h-y),0),compact:true);
        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,Math.Max(shell,Math.Max(wheels,step)),true,
            separateShadowParts:true){NativeContacts=true};

        float Trim(int x,int y)
        {
            uint c=pixel(Math.Min(x,w-1),Math.Min(y,h-1));
            int red=(int)(c&255),green=(int)(c>>8&255),blue=(int)(c>>16&255);
            if(x is >=34 and <=52 && y is >=6 and <=14)
                return red<210?.95f:.75f; // low rectangular skylight and surrounding lip
            if((x is >=13 and <=29 or >=95 and <=111) && y is >=29 and <=45 ||
               x is >=49 and <=59 && y is >=34 and <=44)
                return green>red+18 && blue>green+8?-.68f:.44f;
            if(x is >=43 and <=65 && y is >=27 and <=59)
                return x is <=46 or >=62 || y<=30?1.05f:.45f;
            if(x is >=76 and <=89 && y is >=35 and <=44 or >=48 and <=56)
                return red>150?.65f:.43f;
            return y is >=50 and <=53?.45f:0;
        }
    }

    void MapBeachCabin()
    {
        // The two apexes on the 80 x 112 cabin are only 32 rows apart.
        Box(3,77,2,32,0,5);
        Gable(3,32,4,3,1,34,4,(0,46),(38,78),(42,78),(80,46));
    }

    // A roof can run deeper at the ridge than at the corners. The side
    // walls follow those receding ends instead of forming a tall square.
    void TaperedGable(float front,float floor,float lip,params (float X,float Z,float Back)[] outline) =>
        TaperedGable(front,floor,lip,3,3,outline);

    void TaperedGable(float front,float floor,float lip,float westInset,float eastInset,
        params (float X,float Z,float Back)[] outline)
    {
        for(int i=1;i<outline.Length;i++)
        {
            var left=outline[i-1];var right=outline[i];
            var a=P(left.X,front,left.Z);var b=P(right.X,front,right.Z);
            var c=P(right.X,right.Back,right.Z);var d=P(left.X,left.Back,left.Z);
            var drop=lip*Vector3.UnitZ;
            Quad(a,b,c,d,Vector3.UnitZ);
            Quad(a-drop,b-drop,c-drop,d-drop,-Vector3.UnitZ);
            Quad(a,b,b-drop,a-drop,Vector3.UnitY);
            Quad(c,d,d-drop,c-drop,-Vector3.UnitY);
            if(i==1)Quad(a,d,d-drop,a-drop,-Vector3.UnitX);
            if(i==outline.Length-1)Quad(b,c,c-drop,b-drop,Vector3.UnitX);

            // Continue the walls to the underside of the roof, with the
            // eaves projecting beyond their edge on all four sides.
            float x=left.X+(i==1?westInset:0),y=right.X-(i==outline.Length-1?eastInset:0);
            float u=(x-left.X)/(right.X-left.X),v=(y-left.X)/(right.X-left.X);
            var g=Vector3.Lerp(a,b,u)-drop;
            var h=Vector3.Lerp(a,b,v)-drop;
            var j=Vector3.Lerp(d,c,u)-drop;
            var k=Vector3.Lerp(d,c,v)-drop;
            g.Y-=4;h.Y-=4;j.Y+=4;k.Y+=4;
            var g0=g with { Z=floor };var h0=h with { Z=floor };
            var j0=j with { Z=floor };var k0=k with { Z=floor };
            Quad(g,h,h0,g0,Vector3.UnitY);
            Quad(j,k,k0,j0,-Vector3.UnitY);
            Quad(g0,h0,k0,j0,-Vector3.UnitZ);
            if(i==1)Quad(g,j,j0,g0,-Vector3.UnitX);
            if(i==outline.Length-1)Quad(h,k,k0,h0,Vector3.UnitX);
        }
    }
}
