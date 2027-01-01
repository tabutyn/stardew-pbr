using StardewPBR;

internal static class DeveloperChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var nav=new PanelNavigation();
        nav.Enter(new("By place"));
        nav.First=34;
        nav.Enter(new("Town",Group:"Town"));
        nav.First=2;
        nav.Graphics=true;
        nav.Toggle(PanelSection.Lighting);
        nav.Toggle(PanelSection.Views);
        nav.First=7;
        nav.Compact=true;
        nav.Compact=false;
        check(nav.Expanded(PanelSection.Lighting) && nav.Expanded(PanelSection.Views) && nav.First==7,
            "restoring the compact panel keeps both chosen sections and the viewport");
        nav.Toggle(PanelSection.Views);
        nav.Graphics=false;
        check(nav.Current?.Group=="Town" && nav.First==2 && !nav.Expanded(PanelSection.Views) &&
            nav.Expanded(PanelSection.Lighting),"tabs keep independent offsets and each section folds independently");
        nav.Back();
        check(nav.Current?.Title=="By place" && nav.First==34,"Back returns to the same visible scene entries");
        nav.Home();
        nav.Back();
        check(nav.Current==null && nav.First==0,"travel clears nested scene history");
        var compact=PanelLayout.Fit(1080,6,12);
        check(!compact.Paged && compact.First==0 && compact.Height<400,
            "folded graphics releases the unused world area and hides the pager");
        var longList=PanelLayout.Fit(720,80,0);
        int end=80-longList.Capacity;
        check(longList.Paged && longList.FromThumb(-50)==0 && longList.FromThumb(900)==end &&
            PanelLayout.Fit(720,80,end).ThumbY==longList.Rail-longList.Thumb,
            "dragging beyond either rail end reaches the first and last pages");
        check(longList.Reveal(6,6+longList.Capacity-1)==6 && longList.Reveal(2,30)==2 &&
            longList.Reveal(3,6)==0,"new controls stay visible with their header when space allows");
        check(new[]{360,540,720,900,1080,1440}.All(h=>Enumerable.Range(0,160).All(n=>{
            var fit=PanelLayout.Fit(h,n,200);
            return fit.Height<=h-24 && fit.First+fit.Visible==n && fit.Paged==(fit.Visible<n) &&
                fit.FromThumb(fit.ThumbY)==fit.First;
        })),"menu height, paging and scrollbar agree across UI scales including empty lists");

        var grids=Enum.GetValues<Inspection>().Where(v=>v.ProbeGrid()).ToArray();
        var cycle=new DeveloperSettings{Favorites=grids};
        check(grids.Length==RadianceCascades.Levels && grids.All(view=>view.Available(true) &&
            !view.Available(false) && view.Surface()==DisplayMode.Lit &&
            view.Light()-LightInspection.Grid0==view-Inspection.Grid0) &&
            cycle.Next(Inspection.Grid0,true)==Inspection.Grid1 && cycle.Next(Inspection.Grid2,false)==Inspection.RGB,
            "X and C reach all live probe grids without the indoor study, retaining the lit camera");
        var landmarks=ReviewDestination.Landmarks().ToArray();
        foreach(var (name,visits) in new[]{("Water",CliffVisit.WaterStops),("Cliffs",CliffVisit.Stops)})
            check(landmarks.Where(d=>d.Topic==name).Select(d=>d.Map).SequenceEqual(visits),
                $"X indexes every {name} position, including variants and overlapping routes");
        check(landmarks.Where(d=>d.Topic=="Stairs").Select(d=>d.Stair!.Value).SequenceEqual(StairVisit.Stops) &&
            TownStreet.Stops.All(s=>landmarks.Any(d=>d.Id==s.Id && d.Map is { } v && v.X==s.X && v.Y==s.Y)),
            "the catalog preserves the stair and Town subject coordinates");
        var byTopic=landmarks.Where(d=>d.Topic=="Water").Single(d=>d.Title=="Town north falls");
        var byPlace=landmarks.Where(d=>d.Place=="Town").Single(d=>d.Title=="Town north falls" && d.Topic=="Water");
        check(ReferenceEquals(byTopic,byPlace) &&
            landmarks.Where(s=>s.Title=="South pond" && s.Place=="Farm").Select(s=>s.Id).Distinct().Count()==1,
            "place and topic indexes share one waterfall and one Farm pond address");
        check(landmarks.Where(d=>d.Camera!=null).Select(d=>d.Camera).Distinct().Count()==23 &&
            landmarks.Single(d=>d.Camera=="mountain-north-orbit") is { Place:"Mountain",Map:{ X:10,Y:5 } } &&
            landmarks.Single(d=>d.Camera=="mountain-robin-orbit") is { Place:"Mountain",Map:{ X:12,Y:10 } },
            "the former startup views and Robin’s house are selectable destinations");
        check(Enum.GetValues<Inspection>().All(v=>InspectionViews.Current(v.Surface(),v.Light())==v),
            "every X diagnostic selects an unambiguous shared surface and light pass");
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".json");
        try
        {
            var initial=new DeveloperSettings();
            var before=RenderSettings.Current;
            var trial=before.AdjustOcclusion(425).WithTime(1260) with {Ceiling=new(){Shape=CeilingShape.Ring,Power=150},IsolateCeiling=true,Fixtures=false,LevelingPercent=65,LevelLimit=11};
            var favorite=initial.Save(path,toggle:Inspection.Shadows);
            var fromDisk=DeveloperSettings.Read(path,initial);
            check(fromDisk.Defaults.Rendering==before && fromDisk.Next(Inspection.Occlusion,true)==Inspection.Shadows &&
                fromDisk.Next(Inspection.Roughness,false)==Inspection.RGB,
                "starring a GPU channel preserves defaults and skips unsupported favorites on software");
            var updated=initial.Save(path,GraphicsDefaults.Capture(trial,null,initial.Defaults));
            check(updated.Defaults.Effective is {Occlusion:425,Ceiling:{Shape:CeilingShape.Ring,Power:150},IsolateCeiling:false,Fixtures:false,LevelingPercent:65,LevelLimit:11,PreviewMinutes:null} &&
                updated.Favorites.Contains(Inspection.Shadows),"saving defaults excludes the clock and retains other favorite edits");
            var reset=favorite.Save(path,toggle:Inspection.Shadows);
            reset.Defaults.Apply(null);
            check(RenderSettings.Current.Occlusion==425 && !reset.Favorites.Contains(Inspection.Shadows) &&
                reset.Next(Inspection.Occlusion,true)==Inspection.RGB,"reset applies saved defaults including after another favorite edit");
            RenderSettings.Current=before;
            check((reset with {Favorites=Array.Empty<Inspection>()}).Next(Inspection.Metal,true)==Inspection.RGB,
                "empty favorite list has a safe RGB return");
            var menu=initial with {Favorites=new[]{Inspection.RGB,Inspection.Mesh,Inspection.Shadows,Inspection.Metal}};
            check(menu.Next(Inspection.RGB,true)==Inspection.Mesh && menu.Next(Inspection.RGB,false,true)==Inspection.Metal,
                "native menus follow favorites while skipping world-only views");
            File.WriteAllText(path,"{\"Defaults\":{\"Probes\":\"Volume\",\"Air\":\"Shafts\",\"IndirectPercent\":250}}");
            var migrated=DeveloperSettings.Read(path,initial);
            migrated.Save(path,toggle:Inspection.Bounce);
            check(migrated.Defaults is {Air:AirMode.Shafts} && !File.ReadAllText(path).Contains("\"Probes\""),
                "old probe preferences retire without resetting scattering ");
            File.WriteAllText(path,"{\"Defaults\":{\"Rendering\":{\"Geometry3D\":false,\"SoftShadows\":false,\"OrbBrightnessPercent\":55}},\"Favorites\":[\"RGB\",\"AreaError\",\"Roughness\"]}");
            var older=DeveloperSettings.Read(path,initial);
            check(older.Favorites.SequenceEqual(new[]{Inspection.RGB,Inspection.Roughness}) &&
                older.Defaults.Rendering.OrbBrightnessPercent==55,"retired study views do not reset other graphics preferences");
            File.WriteAllText(path,"{\"Version\":2}");
            bool rejected=false;
            try{initial.Save(path,toggle:Inspection.Mesh);}catch(InvalidDataException){rejected=true;}
            check(rejected && File.ReadAllText(path)=="{\"Version\":2}","newer preference schemas cannot be overwritten accidentally");
        }
        finally {File.Delete(path);}
    }
}
