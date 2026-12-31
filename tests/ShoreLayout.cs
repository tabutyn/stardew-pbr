namespace StardewPBR;

// Coordinates are Back-layer tiles. An empty string is open water. An absent
// coordinate is dry land, including the paths between bodies of water.
internal sealed class ShoreLayout
{
    internal const string Prefix="shoreline-banks-";
    internal readonly string Key,Label;
    internal readonly (int X,int Y) Entrance;
    internal readonly string[] Models;
    internal readonly Dictionary<(int X,int Y),string> Water=new();
    readonly HashSet<(int X,int Y)> boards=new();
    readonly HashSet<(int X,int Y)> sand=new();
    readonly int aisle;
    internal int End {get;private set;}=5;

    // Read the silhouette first so both sides of every join use the same
    // eight neighbours as Capture.ReadCoast. Equal signs mark timber.
    static readonly string[] pond={
        "....~~~~.....",
        "..~~~~~~~~...",
        ".~~~~~~~~~~..",
        "~~~~~~~~~~~..",
        "~~~~~~~~~~~~.",
        "~~~~~~~~~~~~~",
        ".~~~~~~~~~~~~",
        ".~~~~~~~~~~~.",
        "...~~~~~~~...",
        "....~~~~~...."
    };
    static readonly string[] river={
        "..................~~~~~~............",
        "...~~~~~........~~~~~~~~~~..........",
        "..~~~~~~~~.....~~~~~~~~~~~~.........",
        ".~~~~~~~~~~....~~~~~~~~~~~~.....~~~.",
        "~~~~~~~~~~~...~~~~~~...~~~~~...~~~~~",
        "~~~~~...~~~~~~~~~~~.....~~~~..~~~~~~",
        "~~~~.....~~~~~~~~~......~~~~~~~~~~~~",
        "~~~~.....~~~~~~~~.......~~~~~~~~~~~~",
        "~~~~.......~~~~..........~~~~~~~~~~.",
        ".~~~.......................~~~~~~..."
    };
    static readonly string[] lagoon={
        "..~~~~~~~........~~....~~~~~....",
        ".~~~~~~~~~~.....~~~...~~~~~~~...",
        "~~~~~~~~~~~~~...~~~...~~~~~~~~~~",
        "~~~~~...~~~~~~..~~~..~~~~..~~~~~",
        "~~~~....~~~~~~~~~~~~~~~~...~~~~~",
        "~~~~....~~~~~~~~~~~~~~~~...~~~~~",
        "~~~~~...~~~~~..~~~~~~~~~...~~~~~",
        ".~~~~~~~~~~~....~~~..~~~~~~~~~~~",
        "..~~~~~~~~~.....~~~...~~~~~~~~~~",
        "....~~~~~.......~~~.....~~~~~~.."
    };

    static readonly string[] cove={
        "....~~~~~~~~~~~~~...........",
        "..~~~~~~~~~~~~~~~~~~~~~~....",
        ".~~~~~~~~~~~~~~~~~~~~~~~~~..",
        ".~~~~~~~~~~~~~~~~~~~~~~~~~~.",
        "~~~~~~~~~~~~~~~~~~~~~~~~~~~~",
        "~~~~~~~~~~~~~~~~~~~~~~~~~~~~",
        "~~~~~~~~~~~~~~~~~~~~~~~~~~~~",
        "~~~~~~~~~~~~~~~~~~~~~~~~~~~~",
        "~~~~~~=================~~~~~",
        "~~~~~~=================~~~~~",
        "~~~~~~===~~~~~~~~~~~===~~~~~",
        "~~~~~~===~~~~~~~~~~~===~~~~~",
        "~~~~~~===~~~~~~~~~~~===~~~~~",
        "~~~~~~===~~~~~~~~~~~===~~~~~",
        "~~~~~~~~~~~~~~~~~~~~~~~~~~~~",
        "~~~~~~~~~~~~~~~~~~~~~~~~~~~~",
        "============================"
    };

    internal static Dry Role(Dry dry)
    {
        const Dry sides=Dry.N|Dry.E|Dry.S|Dry.W;
        return (dry&sides)!=0?dry&sides:dry;
    }

    const string Outdoors="outdoorsTileSheet",Extra="outdoorsTileSheet2";
    static string Id(string sheet,int number)=>$"shore:{sheet}:{number}";
    sealed record Frame(string Id,string Family,int Number,string?[] Patch,int[]? Widths)
    {
        internal readonly Dry Mask=ShoreTile.Neighbours(1,1,(x,y)=>Patch[3*y+x]==null);
    }

    // Atlas rows are interleaved. For example 184 and 709 are both north
    // edges but one continues yellow farm soil and one continues brown rock.
    // The second sheet supplies continuations of both, plus grassy versions.
    static string Palette(Frame f)=>f.Family switch
    {
        Outdoors=>f.Number<500?"Farm":"Mountain",
        Extra=>f.Number switch
        {
            545 or 546 or 547 or 550 or 551 or 565 or 566 or 608 or 609 or >=1072=>"Island",
            417 or 418 or 617 or 632 or 633 or 665 or 682 or 683=>"River mouth",
            <700 or 893 or 906 or 922 or 938 or 954 or 968 or 970 or 984 or 986 or
                1032 or 1033 or 1034 or 1067=>"Forest",
            <884 or 909 or 924 or 925 or 958 or 990 or 1006 or 1022 or 1036 or 1037 or 1038=>"Highland",
            886 or 887 or 901 or 902 or 916 or 917 or 918 or 934 or 950 or 964 or 966 or
                980 or 982 or 998 or 999 or 1014 or 1028 or 1029 or 1030 or 1063=>"Mountain",
            _=>"Farm"
        },
        "DesertTiles" or "DesertTiles_Extended"=>"Oasis",
        "beach"=>"Beach","island_tilesheet_1"=>"Island","mine"=>"Cavern",
        "bugLandTiles"=>"Marsh","witchSwampTiles"=>"Swamp",_=>f.Family
    };

    internal static IEnumerable<ShoreLayout> Build(IReadOnlyDictionary<string,SpriteEntry> entries,int aisle)
    {
        var frames=entries.Where(p=>p.Value.Category==ShoreCatalog.Category && p.Value.ShoreJoin!=null)
            .Select(p=>new Frame(p.Key,ShoreCatalog.Family(p.Value.Asset!),p.Value.Frame!.Value,
                ShoreCatalog.Neighbourhood(p.Value),p.Value.ShoreWidths))
            .OrderBy(f=>f.Family,StringComparer.Ordinal).ThenBy(f=>f.Number);
        foreach(var group in frames.GroupBy(Palette).OrderBy(g=>g.Key switch
            {"Forest"=>0,"Farm"=>1,"Mountain"=>2,"Highland"=>3,_=>4}).ThenBy(g=>g.Key,StringComparer.Ordinal))
            yield return new ShoreLayout(group.Key,group.ToArray(),aisle);
    }

    void Add(string[] rows)
    {
        for(int y=0;y<rows.Length;y++)
        for(int x=0;x<rows[y].Length;x++)
        {
            var pos=(End+x,aisle-pond.Length+y);
            if(rows[y][x]=='~')Water.Add(pos,"");
            if(rows[y][x]=='=')boards.Add(pos);
        }
        End+=rows[0].Length+3;
    }

    internal Dry Edges(int x,int y)
    {
        var dry=ShoreTile.Neighbours(x,y,(u,v)=>!Water.ContainsKey((u,v)));
        // The two spillway tiles are wet along their north end only.
        // The next row meets a solid sill along the full bottom edge.
        if(Label=="River mouth" && Water.GetValueOrDefault((x,y-1)) is
            "shore:outdoorsTileSheet2:417" or "shore:outdoorsTileSheet2:418")dry|=Dry.N;
        return dry;
    }

    internal (string Sheet,int Index) WaterBase=>Label switch
    {
        "Swamp"=>("Maps/witchSwampTiles",7),
        "Marsh"=>("Maps/bugLandTiles",7),
        "Oasis"=>("Maps/DesertTiles",124),
        "Cavern"=>("Maps/Mines/mine",276),
        "Island"=>("Maps/island_tilesheet_1",197),
        "Beach"=>("Maps/spring_beach",75),
        _=>("Maps/spring_outdoorsTileSheet",1246)
    };

    internal bool Sandy=>Label is "Beach" or "Island";
    // Sand and the marsh mats meet the surface almost flush. Keep the
    // entire connected body, including its unpainted center, at one level.
    internal int WaterLevel=>Label=="Island"?TidalArt.BeachWater:
        Label is "Beach" or "Swamp" or "Marsh"?-1:Label=="Farm"?Terrain.FarmWater:Terrain.DefaultWater;

    internal IEnumerable<(int X,int Y)> Boards=>boards;
    internal bool Board(int x,int y)=>boards.Contains((x,y));
    internal int SandReturn(int x,int y)=>Board(x,y+1) && Water.ContainsKey((x,y))
        ?!Water.ContainsKey((x-1,y))?260:!Water.ContainsKey((x+1,y))?209:-1
        :-1;
    bool BesideDeck(int x,int y)=>ShoreTile.Neighbours(x,y,Board)!=0;

    ShoreLayout(string label,Frame[] frames,int aisle)
    {
        this.aisle=aisle;
        Key=Prefix+label.Replace(' ','-').ToLowerInvariant();
        Label=label;
        Models=frames.Select(f=>f.Id).ToArray();
        if(label=="Beach")
        {
            // Dock trim belongs on timber, never scattered among sand.
            Add(cove);
            Entrance=(End-2,aisle-pond.Length/2);
            Add(cove);
            // The end caps on the quay also meet the sandy side wall.
            foreach(var p in Water.Keys.ToArray())
            {
                int side=SandReturn(p.X,p.Y);
                if(side>=0)Water[p]=Id("beach",side==260?370:372);
            }
            Fit(frames.Where(f=>f.Number<370),p=>!BesideDeck(p.X,p.Y));
            Fit(frames.Where(f=>f.Number>=370),p=>BesideDeck(p.X,p.Y));
            return;
        }
        if(label=="River mouth")
        {
            AddMouth(13);
            Entrance=(End-2,aisle-4);
            AddMouth(17);
            return;
        }
        // Make room for a broad turn followed by a full north-facing bank.
        if(label=="Forest")
        {
            var lake=(string[])pond.Clone();
            lake[2]=".~~~~~~~~~...";
            lake[4]="~~~~~~~~~~~~~";
            Add(lake);
        }
        else Add(pond);
        Entrance=(End-2,aisle-pond.Length/2);
        Add(river);
        var places=Water.Keys.ToLookup(p=>Role(Edges(p.X,p.Y)));
        if(label=="Forest")
        {
            // Continue the peninsula down to the narrow foot of the
            // grassy shoulder. Its two banks cannot share a tile.
            var fork=lagoon.Append("................~~~.............").ToArray();
            fork[4]=fork[5]="~~~~....~~~~~~~~~~~~.~~~...~~~~~";
            fork[6]="~~~~~...~~~~~..~~~~~.~~~...~~~~~";
            Add(fork);
        }
        else if(frames.GroupBy(f=>Role(f.Mask)).Any(g=>places[g.Key].Count()<2*g.Count()))
            Add(lagoon);
        if(label is "Forest" or "Farm" or "Mountain" or "Highland")InsideTurns();
        if(label is "Swamp" or "Marsh")WaterPlants(label=="Swamp"?"witchSwampTiles":"bugLandTiles");
        if(label is "Farm" or "Mountain")WideningBanks();
        if(label=="Island")
        {
            // Keep the dark northern overhang in its own coves. Its
            // horizontal face and the two inset turns form one feature.
            AddInlet();
            AddInlet();
            frames=frames.Where(f=>(f.Family!=Extra || f.Number>=1072) && f.Number is not (275 or 276)).ToArray();
        }
        Fit(frames,_=>true);
        if(label is "Farm" or "Mountain")
            sand.UnionWith(Water.Keys);
    }

    void AddInlet()
    {
        int start=End,y=aisle-10;
        Add(new[]{
            "..~~~~~~~~~~~~~.","..~~~~~~~~~~~~~~",".~~~~~~~~~~~~~~~","~~~~~~~~~~~~~~~~",
            "~~~~~~~~~~~~~~~~","~~~~~~~~~~~~~~~.","~~~~~~~~~~~~~~~.",".~~~~~~~~~~~~~..",
            "..~~~~~~~~~~~...","....~~~~~~~~...."
        });
        int[] rim={608,609,545,546,545,546,545,546,545,546,545,547};
        for(int i=0;i<rim.Length;i++)Water[(start+2+i,y)]=Id(Extra,rim[i]);
        Water[(start+2,y+1)]=Id(Extra,551);
        Water[(start+1,y+2)]=Id(Extra,550);
        Water[(start+2,y+2)]=Id(Extra,565);
        Water[(start+1,y+3)]=Id(Extra,566);
        Water[(start+7,y+9)]=Id("island_tilesheet_1",275);
        Water[(start+8,y+9)]=Id("island_tilesheet_1",276);
    }

    // Transition frames change material at one end. Keep them in order
    // between the corresponding grass and sandy runs, as on the Forest.
    void AddMouth(int width)
    {
        int left=End+2,right=left+width-1,top=aisle-6;
        // The waterfall lip is a single two-frame span. It belongs in
        // the neck between pools, never on opposite sides of a lake.
        for(int i=0;i<4;i++)
        {
            Water.Add((left+2+i,top-4),Id(Extra,i==0?536:i==3?538:537));
            Water.Add((left+2+i,top-3),i is 0 or 3?Id(Extra,i==0?584:586):"");
        }
        Water.Add((left+3,top-2),Id(Extra,602));
        Water.Add((left+4,top-2),Id(Extra,600));
        Water.Add((left+3,top-1),Id(Extra,417));
        Water.Add((left+4,top-1),Id(Extra,418));
        int[] west={0,0,-1,-2,-2,-1,1},east={0,0,1,2,2,1,-1};
        for(int j=0;j<west.Length;j++)
        for(int x=left+west[j];x<=right+east[j];x++)
            Water.Add((x,top+j),"");
        for(int j=0;j<west.Length;j++)
        for(int x=left+west[j];x<=right+east[j];x++)
        {
            int y=top+j,number=0;
            string sheet=Extra;
            if(y==top)
            {
                if(x==left)number=536;
                else if(x<=left+2)number=537;
                else if(x<=left+4)number=617;
                else if(x==left+5)number=633;
                else if(x==right){number=185;sheet=Outdoors;}
                else if(x==right-3)number=632;
                else if(x==right-2)number=537;
                else if(x==right-1)number=633;
                else {number=(x-left)%2==0?184:211;sheet=Outdoors;}
                if(x>=left+6 && x<right-3 || x==right)sand.Add((x,y));
            }
            else if(j==west.Length-1)
            {
                if(x==left+west[j])number=699;
                else if(x==right+east[j])number=698;
                else if(x==left+west[j]+1)number=683;
                else if(x==right+east[j]-1)number=682;
                else {number=259;sheet=Outdoors;sand.Add((x,y));}
            }
            else number=Role(Edges(x,y)) switch
            {
                Dry.W=>568,Dry.E=>j==1?665:570,Dry.N=>537,Dry.S=>585,Dry.NW=>618,Dry.NE=>616,
                Dry.N|Dry.W=>536,Dry.N|Dry.E=>538,
                Dry.S|Dry.W=>(Edges(x,y-1)&Dry.W)!=0?584:699,
                Dry.S|Dry.E=>(Edges(x,y-1)&Dry.E)!=0?586:698,_=>0
            };
            if(number!=0)Water[(x,y)]=Id(sheet,number);
        }
        End=right+6;
    }

    // Each native soil family has its own set of grass transitions. Adjacent
    // dry cells agree on the material at each corner. Beyond the single rim
    // every Back cell is seasonal grass, including the paths and islands.
    internal int Ground(int x,int y)
    {
        if(Sandy)return Label=="Beach"?24:39; // seasonal sand that continues the painted lip
        bool Soil(int u,int v)=>sand.Contains((u,v)) || sand.Contains((u-1,v)) ||
            sand.Contains((u,v-1)) || sand.Contains((u-1,v-1));
        int mask=(Soil(x,y)?1:0)|(Soil(x+1,y)?2:0)|(Soil(x+1,y+1)?4:0)|(Soil(x,y+1)?8:0);
        if(mask==0)return 175;
        int frame=mask switch
        {
            1=>253,2=>250,3=>251,4=>200,6=>225,7=>252,
            8=>203,9=>228,11=>178,12=>201,13=>177,14=>202,_=>226
        };
        return Label=="Mountain"?frame+454:frame;
    }

    // These native wetland tiles are objects in the middle of the pool.
    // A dry neighbour in one map does not turn a reed into a rock bank.
    void WaterPlants(string family)
    {
        var open=Water.Keys.Where(p=>Edges(p.X,p.Y)==0).ToHashSet();
        var stacks=open.Where(p=>open.Contains((p.X,p.Y+1))).OrderBy(p=>p.X).ThenBy(p=>p.Y).ToArray();
        foreach(var (x,y) in new[]{stacks.First(),stacks.Last()})
        {
            Water[(x,y)]=Id(family,14);
            Water[(x,y+1)]=Id(family,22);
        }
        var singles=open.Where(p=>Water[p]=="" && Role(Edges(p.X,p.Y+1))==Dry.S)
            .OrderBy(p=>p.X).ThenBy(p=>p.Y).ToArray();
        foreach(var p in new[]{singles.First(),singles.Last()})
            Water[p]=Id(family,family=="witchSwampTiles"?15:31);
    }

    // The extra sheet has two different starts for each wide side.
    // After an inset use the one-pixel entry and the corresponding taper.
    void WideningBanks()
    {
        foreach(var side in new[]{Dry.W,Dry.E})
        {
            var (head,tail)=(Label,side) switch
            {
                ("Farm",Dry.W)=>(884,930),("Farm",Dry.E)=>(885,978),
                (_,Dry.W)=>(886,934),_=>(887,982)
            };
            var turns=Water.Keys.Where(p=>Role(Edges(p.X,p.Y))==side &&
                Role(Edges(p.X,p.Y+1))==side && (Role(Edges(p.X,p.Y-1))&side)==0)
                .OrderBy(p=>Role(Edges(p.X,p.Y+2))==side).Take(2).ToArray();
            foreach(var (x,y) in turns)
            {
                Water[(x,y)]=Id(Extra,head);
                Water[(x,y+1)]=Id(Extra,tail);
            }
        }
    }

    // Native inside turns use either a narrow inside overlay or a broad
    // shoulder made of three tiles. The latter only fits a full straight
    // beyond the bend. A grassy spur beside a receding bank likewise needs
    // the wide middle and the taper below it.
    void InsideTurns()
    {
        Dry At(int x,int y)=>Water.ContainsKey((x,y))?Role(Edges(x,y)):0;
        var (above,turn,exit)=Label switch
        {
            "Forest"=>(968,984,1067),"Farm"=>(960,976,1058),
            "Mountain"=>(964,980,1063),_=>(909,925,924)
        };
        bool west=Label=="Highland";
        int dx=west?-1:1,placed=0;
        foreach(var (x,y) in Water.Keys.ToArray())
        {
            if(At(x,y)==(west?Dry.NW:Dry.NE) && At(x,y-1)==(Dry.N|(west?Dry.W:Dry.E)) &&
               At(x+dx,y)==(west?Dry.N|Dry.W:Dry.N) && Water[(x,y-1)]=="" && Water[(x+dx,y)]=="")
            {
                Water[(x,y-1)]=Id(Extra,above);
                Water[(x,y)]=Id(Extra,turn);
                Water[(x+dx,y)]=Id(Extra,Label=="Farm"?exit+placed++%2:exit);
            }
            if(Label=="Forest" && At(x+1,y-1)==(Dry.S|Dry.E) && At(x,y)==Dry.E &&
               At(x,y+1)==Dry.E && At(x,y+2)==Dry.E && At(x,y+3)==(Dry.S|Dry.E))
            {
                Water[(x+1,y-1)]=Id(Extra,At(x+1,y-2)==Dry.E?586:698);
                Water[(x,y)]=Id(Extra,893);
                Water[(x,y+1)]=Id(Extra,970);
                Water[(x,y+2)]=Id(Extra,986);
                Water[(x,y+3)]=Id(Extra,586);
            }
        }
    }

    void Fit(IEnumerable<Frame> source,Func<(int X,int Y),bool> include)
    {
        var frames=source.ToDictionary(f=>f.Id);
        // Leave already assembled turns intact. A few straight cutoffs
        // and tapers are also used by the long three-frame runs below.
        var reserved=Water.Values.Where(id=>id!="").GroupBy(id=>id)
            .Where(g=>g.Count()>=2).Select(g=>g.Key).ToHashSet();
        var choices=frames.Values.Where(f=>f.Family!=Extra || !reserved.Contains(f.Id) ||
            f.Number is 586 or 698 or 930 or 934 or 970 or 978 or 982 or 986)
            .ToLookup(f=>Role(f.Mask));
        var movable=new List<(int X,int Y)>();
        var places=Water.Keys.Where(p=>Water[p].Length==0 && include(p)).ToLookup(p=>Role(Edges(p.X,p.Y)));
        foreach(var group in places)
        {
            if(group.Key==0)continue;
            var pool=choices[group.Key].ToArray();
            // Several sheets have no diagonal overlay. The normal coast
            // solver still connects the neighbouring shores over water.
            if(pool.Length==0)continue;
            var remaining=group.OrderBy(p=>p.X).ThenBy(p=>p.Y).ToList();
            // Keep multi-frame shoulder and toe runs in their authored
            // order. Never scatter the middle of a run among plain sides.
            var used=new HashSet<string>();
            foreach(var head in pool)
            {
                if(head.Family!=Extra || head.Number is not
                    (898 or 902 or 906 or 946 or 950 or 954 or 1024 or 1028 or 1032 or 1036 or 1072 or 1074))continue;
                int step=group.Key==Dry.S?1:16;
                var mid=Id(Extra,head.Number+step);
                var tail=Id(Extra,head.Number+2*step);
                if(!pool.Any(f=>f.Id==mid) || !pool.Any(f=>f.Id==tail))continue;
                int dx=step==1?1:0,dy=1-dx;
                for(int copy=0;copy<2;copy++)
                {
                    var starts=remaining.Where(p=>remaining.Contains((p.X+dx,p.Y+dy)) &&
                        remaining.Contains((p.X+dx*2,p.Y+dy*2)));
                    // Straight shoulders begin under a bank, never under
                    // open water when the sheet has a matching start.
                    var at=starts.OrderByDescending(p=>dy==0 ||
                        (Role(Edges(p.X,p.Y-1))&group.Key)!=0).FirstOrDefault();
                    if(at==default)break;
                    foreach(string id in new[]{head.Id,mid,tail})
                    {
                        remaining.Remove(at);
                        Water[at]=id;
                        at=(at.X+dx,at.Y+dy);
                    }
                    if(copy==1)used.UnionWith(new[]{head.Id,mid,tail});
                }
            }
            var singles=pool.Where(f=>!used.Contains(f.Id)).ToArray();
            if(singles.Length==0)singles=pool;
            if(singles.Length>1)movable.AddRange(remaining);
            // Show each variant twice, then favour adjoining frames that
            // actually occur together instead of cycling through accents.
            int Score(Frame frame,(int X,int Y) p)
            {
                int score=Edges(p.X,p.Y)==frame.Mask?4:0;
                for(int j=0;j<9;j++)
                    if(frame.Patch[j] is {Length:>0} neighbour &&
                        Water.GetValueOrDefault((p.X+j%3-1,p.Y+j/3-1))==neighbour)score+=6;
                return score;
            }
            for(int i=0;remaining.Count!=0;i++)
            {
                var frame=singles[i%singles.Length];
                var at=remaining.MaxBy(p=>Score(frame,p));
                if(i>=2*singles.Length)
                    frame=singles.MaxBy(f=>Score(f,at))!;
                Water[at]=frame.Id;
                remaining.Remove(at);
            }
        }
        if(movable.Count>0 && frames.Values.All(f=>f.Widths?.Length==4))MatchWidths(frames,movable);
    }

    // A direction alone does not identify which end of a transition
    // belongs here. Minimize the discontinuity in painted land across
    // each seam, keeping complete runs fixed and two copies per variant.
    void MatchWidths(Dictionary<string,Frame> frames,List<(int X,int Y)> movable)
    {
        var counts=Water.Values.GroupBy(id=>id).ToDictionary(g=>g.Key,g=>g.Count());
        int Cost((int X,int Y) p,string id)
        {
            var widths=frames[id].Widths!;
            int Edge(int x,int y,int side)
            {
                int adjacent=!Water.TryGetValue((x,y),out var other)?16:other==""?0:
                    frames[other].Widths![side^2];
                int d=widths[side]-adjacent;
                return d*d;
            }
            return Edge(p.X,p.Y-1,0)+Edge(p.X+1,p.Y,1)+Edge(p.X,p.Y+1,2)+Edge(p.X-1,p.Y,3);
        }
        // Only compare alternative tiles for the same bank direction.
        // A swap keeps rare transitions represented even after all
        // surplus copies of that frame have been replaced.
        foreach(var group in movable.GroupBy(p=>Role(frames[Water[p]].Mask)))
        {
            var cells=group.ToArray();
            var variants=cells.Select(p=>Water[p]).Distinct().ToArray();
            bool improved;
            do
            {
                improved=false;
                foreach(var p in cells)
                {
                    var old=Water[p];
                    int score=Cost(p,old);
                    if(score==0)continue;
                    if(counts[old]>2)
                    {
                        var best=variants.MinBy(id=>Cost(p,id))!;
                        if(Cost(p,best)<score)
                        {
                            Water[p]=best;
                            counts[old]--;counts[best]++;
                            improved=true;
                            continue;
                        }
                    }
                    foreach(var q in cells)
                    {
                        var other=Water[q];
                        if(old==other || Math.Abs(p.X-q.X)+Math.Abs(p.Y-q.Y)==1)continue;
                        if(Cost(p,other)+Cost(q,old)>=score+Cost(q,other))continue;
                        Water[p]=other;
                        Water[q]=old;
                        improved=true;
                        break;
                    }
                }
            }while(improved);
        }
    }

    internal (int X,int Y)? TileAt(float x,float projectedY)
    {
        var tile=((int)MathF.Floor(x/16),(int)MathF.Floor(projectedY/16));
        return Water.TryGetValue(tile,out var id) && id.Length>0?tile:null;
    }
}
