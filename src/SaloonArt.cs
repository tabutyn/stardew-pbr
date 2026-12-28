namespace StardewPBR;

internal static class SaloonArt
{
    internal const int Columns=32;
    internal readonly record struct Site(Design Model,int X,int Y,int W,int H);
    internal static readonly Site[] Walls=
    {
        new(Design.MapSaloonWall,3,0,9,4),
        new(Design.MapSaloonWall,14,0,11,4),
        new(Design.MapSaloonWall,28,1,10,4),
        new(Design.MapSaloonWall,3,7,8,4),
        new(Design.MapSaloonWall,12,7,7,4),
        new(Design.MapSaloonWall,20,7,5,4),
        new(Design.MapSaloonWall,1,13,2,4),
        new(Design.MapSaloonWall,5,13,24,4),
        new(Design.MapSaloonWall,32,13,13,4)
    };
    internal static readonly Site[] Furniture=
    {
        new(Design.MapSaloonCounter,8,16,12,4),
        new(Design.MapSaloonShelves,10,13,8,4),
        new(Design.MapSaloonHearth,22,13,2,5),
        new(Design.MapSaloonCooler,18,15,2,3),
        new(Design.MapSaloonJukebox,1,15,2,3),
        new(Design.MapSaloonArcade,33,16,1,2),
        new(Design.MapSaloonArcade,35,16,1,2),
        new(Design.MapSaloonVendor,37,15,2,3),
        new(Design.MapSaloonPool,37,19,5,3),
        new(Design.MapSaloonBear,25,14,2,4)
    };

    internal static bool Native(Func<int,int,int> walls,Func<int,int,int> front)=>
        walls(10,14)==877 && walls(17,16)==948 && walls(8,19)==949 &&
        walls(41,20)==1451 && front(1,15)==664 && front(33,16) is 1410 or 1474;

    internal static bool Primary(string texture)=>GuildArt.Sheet(texture);
    internal static bool Secondary(string texture)=>
        texture.Replace((char)92,'/').Equals("maps/towninterior_2",StringComparison.OrdinalIgnoreCase);
    internal static bool Model(Design model)=>model is Design.MapSaloonWall or Design.MapSaloonCounter or
        Design.MapSaloonShelves or Design.MapSaloonHearth or Design.MapSaloonCooler or Design.MapSaloonJukebox or
        Design.MapSaloonArcade or Design.MapSaloonVendor or Design.MapSaloonPool or Design.MapSaloonStool or
        Design.MapSaloonBear;

    internal static bool WallTile(int tile,bool secondary)
    {
        if(secondary)
            return tile is 540 or 541 or 572 or 573 or 758 or >=949 and <=950 or >=978 and <=982;
        return tile is >=1 and <=3 or 10 or 41 or 43 or 79 or 80 or 81 or 111 or 112 or 113 or
            120 or 143 or 145 or 186 or 187 or 193 or 194 or 218 or 219 or 246 or 256 or 288 or
            324 or 325 or 356 or 357 or 418 or 419 or 450 or 451 or 556 or 557 or 558 or 566 or 567 or
            588 or 589 or 590 or 756 or 757 or 760 or 761 or >=788 and <=793 or
            >=820 and <=823 or 826 or 829 or 1253 or 1285 or 1344 or >=1378 and <=1380;
    }

    internal static bool Tile(Design model,int tile,bool secondary)
    {
        if(model==Design.MapSaloonWall)return WallTile(tile,secondary);
        if(secondary)return model switch
        {
            Design.MapSaloonCounter=>tile==1047,
            Design.MapSaloonCooler=>tile is 14 or 15 or 46,
            _=>false
        };
        return model switch
        {
            Design.MapSaloonCounter=>tile is 829 or 861 or 885 or 893 or 917 or 918 or 919 or 949 or 950,
            Design.MapSaloonShelves=>tile is >=845 and <=852 or >=877 and <=884 or >=909 and <=916 or >=941 and <=948,
            Design.MapSaloonHearth=>tile is 666 or 667 or 698 or 699 or 730 or 731 or 762 or 763 or 794 or 795,
            Design.MapSaloonJukebox=>tile is 664 or 665 or 696 or 697 or 728 or 729,
            Design.MapSaloonArcade=>tile is 1410 or 1411 or 1442 or 1443 or 1474 or 1475,
            Design.MapSaloonVendor=>tile is 1412 or 1413 or 1444 or 1445 or 1476 or 1477,
            Design.MapSaloonPool=>tile is >=1415 and <=1419 or >=1447 and <=1451 or >=1479 and <=1483,
            Design.MapSaloonStool=>tile is 854 or 886,
            Design.MapSaloonBear=>tile is 1376 or 1377 or 1408 or 1409 or 1440 or 1441 or 1472 or 1473,
            _=>false
        };
    }

    internal static bool Fixture(Design model)=>model is Design.MapSaloonArcade or Design.MapSaloonVendor or
        Design.MapSaloonJukebox or Design.MapSaloonPool;

    internal static bool JukeboxInk(int u,int v)
    {
        if(u/16+Columns*(v/16)!=728)return true;
        int x=u&15,y=v&15;
        // The left foot shares a native atlas tile with the stair.
        return y<12?x>=5:y==12?x is >=5 and <=9:y==13 && x is >=6 and <=8;
    }

    internal static bool MissingFloor(int columns,int tile,string? sheet)=>
        columns==0 || tile==0 && sheet!=null && Primary(sheet);

    internal static void KeepBackdrop(bool[] matte,int width,int height,int originX,int originY)
    {
        foreach(var site in Walls)
        {
            int x=Math.Max(0,site.X*16-originX);
            int right=Math.Min(width,(site.X+site.W)*16-originX);
            if(right<=x)continue;
            int y=Math.Max(0,site.Y*16-originY);
            int bottom=Math.Min(height,(site.Y+3)*16-originY);
            for(;y<bottom;y++)Array.Fill(matte,true,y*width+x,right-x);
        }
    }
}

internal sealed partial class Builder
{
    void MapSaloonWall()
    {
        Box(0,128,2,7,0,48);
    }

    void MapSaloonCounter()
    {
        Box(2,190,4,23,0,4);
        Box(3,189,4,22,4,19);
        Box(0,192,0,24,19,23);
    }

    void MapSaloonShelves()
    {
        Box(1,127,10,15,0,47);
        Box(1,7,0,12,0,46);
        Box(121,127,0,12,0,46);
        Box(5,123,0,13,0,7);
        Box(4,124,1,14,16,19);
        Box(4,124,1,14,31,34);
        Roof(0,16,44,(0,45),(7,50),(121,50),(128,45));
    }

    void MapSaloonHearth()
    {
        Box(1,31,0,22,0,4);
        Box(1,8,1,22,4,34);
        Box(24,31,1,22,4,34);
        Box(8,24,17,22,4,31);
        Box(0,32,0,21,27,37);
        Box(4,25,8,20,37,66);
        Box(3,26,7,21,66,70);
    }

    void MapSaloonJukebox()
    {
        Box(4,28,1,17,0,5);
        Box(5,27,2,16,5,25);
        Box(5,27,3,16,25,28);
        Box(8,24,4,15,28,32);
        Box(12,20,5,14,32,34);
    }

    void MapSaloonCabinet(bool arcade)
    {
        if(arcade)
        {
            Box(1,15,2,14,0,5);
            Box(2,14,3,14,5,18);
            Box(1,15,1,14,18,21);
            Box(3,13,7,14,21,33);
            Roof(4,14,32,(2,32),(4,36),(12,36),(14,32));
            return;
        }
        Box(1,31,1,18,0,3);
        Box(2,30,2,17,3,36);
        Box(1,31,0,18,36,40);
    }

    void MapSaloonStool()
    {
        Turn(8,8,6.8f,6.5f,12,(7,.88f),(9,1),(11,.90f));
        Box(4,6,4,6,0,8);
        Box(10,12,4,6,0,8);
        Box(4,6,10,12,0,8);
        Box(10,12,10,12,0,8);
    }

    internal static Structure FitSaloonStool(byte[] mask)
    {
        const int w=16,h=32;
        bool Ink(int x,int y)=>(uint)x<w && (uint)y<h && mask[y*w+x]!=0;
        int first=h,last=0;
        int left=w,right=0;
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            if(!Ink(x,y))continue;
            first=Math.Min(first,y);
            last=Math.Max(last,y+1);
            if(y>=24)continue;
            left=Math.Min(left,x);
            right=Math.Max(right,x+1);
        }
        int apron=first+8;
        float tip=h-last;
        float seatHeight=last-apron+1.4f;
        float center=(left+right)/2f,radius=(right-left)/2f;
        var builder=new Builder();
        builder.AppendPaintedVolume(w,h,(x,y)=>y<apron && Ink(x,y),(x,y,n)=>
        {
            // The native upper outline is the top of the red cushion.
            // Its edges roll over into the dark seam above the wood.
            float edge=Math.Clamp(MathF.Abs(x-center)/Math.Max(1,radius),0,1);
            float lip=Math.Clamp((y-apron+2)/2f,0,1);
            float z=Math.Clamp(seatHeight-1.15f*edge*edge-.7f*lip,0,h-y);
            return(z,Math.Max(0,z-.62f-.34f*n));
        },compact:true);
        builder.AppendPaintedVolume(w,h,(x,y)=>y>=apron && Ink(x,y),(x,y,n)=>
        {
            float z=Math.Max(0,h-y-tip-.36f);
            return(z,Math.Max(0,z-.8f-.26f*n));
        },compact:true);

        // The width and spacing of the visible front feet determine the
        // rear feet. Follow the painted cushion depth and tuck them in.
        int row=Math.Min(last-1,apron+3);
        float backDepth=Math.Max(tip+2.3f,h-first-seatHeight-.85f);
        for(int x=0;x<w;)
        {
            int start=x++;
            if(!Ink(start,row))continue;
            while(x<w && Ink(x,row))x++;
            float middle=(start+x)*.5f;
            if(x-start<2)continue;
            float top=Math.Min(seatHeight-1.06f,h-first-backDepth);
            builder.Box(middle-.83f,middle+.83f,backDepth-1.15f,backDepth+.3f,0,top);
        }

        var faces=new List<Facet>();
        builder.AppendTown(faces,true);
        return new(faces.ToArray(),w,h,(int)MathF.Ceiling(backDepth+1f),true,separateShadowParts:true){NativeContacts=true};
    }

    void MapSaloonBear()
    {
        Turn(16,12,15,11,16,(0,.80f),(2,1),(5,.84f));
        Turn(16,12,11,9.5f,18,(5,.78f),(19,1),(28,.95f),(38,.68f));
        Turn(16,11,10,9,18,(35,.72f),(40,1),(48,.82f),(53,.62f));
        Turn(9,12,3,3,10,(45,.86f),(52,1),(55,.58f));
        Turn(23,12,3,3,10,(45,.86f),(52,1),(55,.58f));
    }

    void MapSaloonPool()
    {
        const int width=80,depth=36;
        Box(3,9,3,9,0,11);
        Box(width-9,width-3,3,9,0,11);
        Box(3,9,depth-9,depth-3,0,11);
        Box(width-9,width-3,depth-9,depth-3,0,11);
        Box(2,width-2,2,depth-2,10,14);
        Box(0,width,0,depth,14,16);
    }
}
