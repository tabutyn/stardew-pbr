namespace StardewPBR;

internal sealed partial class Builder
{
    // Both display doors, the adjoining shelves, and the cabinets
    // below them share source cells. The rubble at either end and
    // the missing patch of the fascia remain with the backing.
    static RoomProfile DamagedDisplayProfile()
    {
        static bool Cabinet(int x,int y)
        {
            if(x>=8 && x<71 && y<=52)
                return y switch {5=>x is >=12 and <67,6=>x is >=10 and <69,7=>x is >=9 and <70,_=>y>=8};
            if(x>=70 && x<118 && y is >=19 and <58)
                return y>=22 || x<80+y-19 || x>=(y==19?86:106-y) && (y>19 || x<117);
            return x is >=16 and <48 && y>=48 ||
                x is >=48 and <64 && (y>=60 || y==59 && x is >=49 and <63) ||
                x>=90 && y>=58 && (y!=58 || x>90) || x==89 && y is >=65 and <79;
        }
        return new(Design.RoomDamagedDisplay,144,80,16,b=>b.DamagedDisplay(),Raised:true,
            Origin:new("jojaruins_tilesheet",16,4),Freestanding:true,
            Pattern:new[]{
                 4, 5, 6, 7, 8,-1,-1,-1,-1,
                20,21,22,23,24,25,26,27,-1,
                36,37,38,39,40,41,42,43,-1,
                52,53,54,55,56,57,58,59,60,
                -1,69,70,71,-1,73,74,75,76
            },
            Motif:new(119,119,0){Outline=Cabinet});
    }

    void DamagedDisplay()
    {
        // Rounded metal hood, recessed back, shelf and two mullions.
        Roof(2,16,54,(8,55.75f),(10,57.75f),(12,58.5f),(13,59),(66,59),(67,58.5f),(69,57.75f),(71,55.75f));
        Box(8,71,1,16,26,29);
        Box(8,71,14,16,29,54);
        foreach(int x in new[]{8,38,68})Box(x,x+3,1,14,29,54);
        Box(41,68,3,14,41,42);
        Box(35,37,.5f,2,38,47);

        // The left glass is intact. The two jagged boundaries of the
        // broken pane are independent, leaving daylight between them.
        int mark=faces.Count;
        Box(11,38,2,2.5f,29,55);
        Roof(2,2.5f,29,(41,32),(44,40),(46,34),(48,37),(50,32),(56,39),(61,32),(64,36),(68,30));
        Extrude(2,2.5f,0,0,new (float,float)[]{(41,55),(45,55),(49,55),(51,55),(54,55),(60,55),(62,55),(68,55)},
            underside:new (float,float)[]{(41,54),(45,48),(49,54),(51,51),(54,54),(60,54),(62,49),(68,54)});
        (transparentFaces??=new()).UnionWith(Enumerable.Range(mark,faces.Count-mark));

        // The next case has a chipped sign and three narrow shelves.
        Roof(2,16,40,(70,45),(79.75f,45),(82.75f,42),(84.25f,42),(85.5f,43.25f),(86.5f,45),(117,45),(118,43.75f));
        Box(70,118,13,16,24,40);
        Box(70,74,1,13,21,40);
        Box(115,118,1,13,21,40);
        foreach(int z in new[]{21,28,35})Box(74,115,1,13,z,z+1);
        Box(70,118,1,14,21,23);

        // The bin and control unit sit under the two doors. A ribbed
        // bank of drawers occupies only the right end of the lower row.
        Box(16,48,0,16,0,5);
        Box(16,48,0,2,5,16);
        Box(16,48,14,16,5,16);
        Box(16,18,2,14,5,16);
        Box(46,48,2,14,5,16);
        Box(48,64,0,8,0,12);
        Box(49,63,0,8,12,13);
        Box(91,144,1,8,0,14);
        Box(91,144,0,1,0,1);
        for(int x=91;x<144;x+=6)
        {
            Box(x,x+5,0,1,1,14);
            Box(x+1,x+4,0,1,14,15);
        }
        Box(90,91,0,7,0,14);
        Box(89,90,1,6,0,9);
    }

    static RoomProfile DamagedCounter(Design id,int columns)
    {
        int w=16*columns;
        var tiles=Enumerable.Repeat(122,columns).Concat(Enumerable.Repeat(105,columns)).ToArray();
        tiles[0]=111;
        tiles[columns-1]=110;
        tiles[columns]=127;
        tiles[^1]=126;
        return new(id,w,32,9,b=>{
            b.Box(0,w,0,8,12,14);
            b.Box(1,w-1,8,9,12,14);
            b.Box(0,2,0,8,0,12);
            b.Box(w-2,w,0,8,0,12);
            b.Box(2,w-2,7,8,0,12);
            b.Box(2,w-2,0,7,0,2);
            b.Box(2,w-2,1,7,6,7);
        },Raised:true,Origin:new("jojaruins_tilesheet",16,111),Freestanding:true,Pattern:tiles);
    }

    // Each bank has low shelves either side of the raised divider.
    // The two end stamps have different damage at the leading edge.
    static RoomProfile DamagedRack(Design id,int depth,params int[] tiles)=>
        new(id,32,8*tiles.Length,depth,b=>{
            int end=depth-1;
            if(tiles[0]==96)
            {
                b.Box(10,22,0,end,0,16);
                b.Box(10,16,end,depth,0,16);
                b.Box(17,22,end,depth,0,16);
            }
            else
            {
                b.Box(10,19,0,depth,0,16);
                b.Box(19,20,0,depth-3,0,16);
                b.Box(20,21,0,depth-4,0,16);
                b.Box(21,22,0,depth-5,0,16);
            }
            foreach(int x in new[]{0,22})
            {
                b.Box(x,x+10,0,depth-2,7,8);
                b.Box(x==0?1:22,x==0?10:31,depth-2,depth-1,7,8);
                b.Box(x,x+10,0,depth-2,0,1);
                b.Box(x,x+10,0,depth-2,4,5);
                for(int d=1;d<depth-2;d+=16)b.Box(x,x+10,d,d+1,1,7);
            }
        },Raised:true,Origin:new("jojaruins_tilesheet",16,tiles[0]),Freestanding:true,Pattern:tiles);

    void EnamelBin()
    {
        // The painted lip turns round the opening at row 6, then
        // comes forwards along both sides. Only the base spans it.
        var outline=new float[]{0,1,2,3,5,27,29,30,31,32};
        float Rear(float x)=>Math.Min(x,32-x) switch {
            0=>16,1=>18.25f,2=>19.75f,3=>20.5f,_=>21.625f
        };
        Extrude(0,22,0,0,outline.Select(x=>(x,2f)).ToArray(),backAt:Rear);
        Extrude(0,22,2,0,outline.Select(x=>(x,10f)).ToArray(),frontAt:x=>Math.Min(16,Rear(x)-3),backAt:Rear);
        Box(0,3,0,16,2,10);
        Box(29,32,0,16,2,10);
        Box(3,29,0,1.5f,2,10);
    }
}

internal static partial class RoomFinish
{
    static uint DisplayPaint(Cutout art,int x,int d,int z,bool front,bool top)
    {
        uint Ink(int u,int v)=>art.Pixel(art.X-72+u,art.Y-80+v);
        if(z<21)
        {
            if(x<48)return top?Ink(30,z<6?62:51):Ink(Math.Clamp(x,16,47),Math.Clamp(79-z,65,79));
            if(x<65)return Ink(Math.Clamp(x,49,62),top?62:Math.Clamp(79-z,66,79));
            return Ink(Math.Clamp(x,91,143),top?61:Math.Clamp(79-z,65,79));
        }
        if(x>=70)
        {
            if(z>=40)return Ink(Math.Clamp(x,72,116),top?24:30);
            if(top)return Ink(99,40);
            return Ink(d>=13?94:72,Math.Clamp(78-z,33,57));
        }
        if(z>=54)return Ink(Math.Clamp(x,12,66),top?10:14);
        if(!front || z<29 || d>=13)return Ink(10,Math.Clamp(78-z,23,48));
        return Ink(x,Math.Clamp(77-z,20,49));
    }
}
