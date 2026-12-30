using StardewPBR;

internal static class DeveloperChecks
{
    internal static void Run(Action<bool,string> check)
    {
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
            var trial=before.AdjustOcclusion(425).AdjustIndirect(650).WithTime(1260) with {Fixtures=false};
            var favorite=initial.Save(path,toggle:Inspection.Shadows);
            var fromDisk=DeveloperSettings.Read(path,initial);
            check(fromDisk.Defaults.Rendering==before && fromDisk.Next(Inspection.Occlusion,true)==Inspection.Shadows &&
                fromDisk.Next(Inspection.Roughness,false)==Inspection.RGB,
                "starring a GPU channel preserves defaults and skips unsupported favorites on software");
            var updated=initial.Save(path,GraphicsDefaults.Capture(trial,null,initial.Defaults));
            check(updated.Defaults.Effective is {Occlusion:425,IndirectPercent:650,Fixtures:false,PreviewMinutes:null} &&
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
            File.WriteAllText(path,"{\"Version\":2}");
            bool rejected=false;
            try{initial.Save(path,toggle:Inspection.Mesh);}catch(InvalidDataException){rejected=true;}
            check(rejected && File.ReadAllText(path)=="{\"Version\":2}","newer preference schemas cannot be overwritten accidentally");
        }
        finally {File.Delete(path);}
    }
}
