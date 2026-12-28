using StardewPBR;

internal static class SpriteInventoryChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var entries=new Dictionary<string,SpriteEntry>
        {
            ["approved"]=new("Approved","Objects",GeometryRevision:"r1",ReviewedRevision:"r1"),
            ["untouched"]=new("Untouched","Objects"),
            ["fresh"]=new("Fresh","Objects",GeometryRevision:"r1"),
            ["changed"]=new("Changed","Objects",GeometryRevision:"r2",ReviewedRevision:"r1"),
            ["commented"]=new("Commented","Objects",GeometryRevision:"r2",ReviewedRevision:"r2"),
            ["fixed"]=new("Fixed","Objects",GeometryRevision:"r2")
        };
        var comments=SpriteInventory.Comments(new[]{
            new WorldNote{ModelId="commented",Resolved=true},new WorldNote{ModelId="commented"},
            new WorldNote{ModelId="fixed",Resolved=true},new WorldNote{Map="Farm"}
        });
        string[] pool={"(F)1122","(O)100","(O)450","(BC)8","(O)294","grass:1",
            "crop:472","tree:1:5","clump:600","fence:323:True","(F)0"};
        var backlog=pool.ToDictionary(id=>id,id=>new SpriteEntry(id,"Objects",GeometryRevision:"r1"));
        var prioritized=SpriteInventory.Queue(pool,id=>id,backlog,comments).ToArray();
        check(prioritized.SequenceEqual(new[]{"grass:1","(O)294","(O)450","clump:600","tree:1:5",
            "fence:323:True","(BC)8","crop:472","(F)0","(F)1122","(O)100"}),
            "yard puts mixed farm essentials, early crops and common fixtures before catalog variants");
        backlog["grass:1"]=backlog["grass:1"] with {ReviewedRevision="r1"};
        backlog["(O)100"]=backlog["(O)100"] with {ReviewedRevision="old"};
        var refresh=SpriteInventory.Queue(pool,id=>id,backlog,comments).ToArray();
        check(refresh[0]=="(O)100" && refresh[1]=="(O)294" && refresh[^1]=="grass:1",
            "revision and approval status outrank first-look priority when the queue refreshes");
        string[] aisles={"a","b","c","d"},world={"shoreline-banks-forest","other","cliffs-map-Farm","cliffs-map-Farm_Mining"};
        check(SpriteInventory.Pages(SpriteReview.ReadyToReview,aisles,world,k=>k)
            .SequenceEqual(new[]{"a","b","c",world[0],world[2],world[3],"d","other"}) &&
            SpriteInventory.Pages(SpriteReview.ReadyToReview,aisles.Take(1),world,k=>k)
            .SequenceEqual(new[]{"a",world[0],world[2],world[3],"other"}),
            "early river and cliff assemblies move once and stay whole even with a short backlog");
        check(SpriteInventory.Pages(SpriteReview.Approved,aisles,world,k=>k).SequenceEqual(aisles.Concat(world)),
            "the last approved page stays reachable by wrapping left");
        var order=SpriteInventory.Queue(entries.Keys,id=>id,entries,comments).ToArray();
        check(order.SequenceEqual(new[]{"changed","fixed","fresh","untouched","commented","approved"}),
            "the sprite queue orders revised models, first reviews, work and approvals");
        check(SpriteInventory.Status("commented",entries,comments)==SpriteReview.NeedsWork &&
              SpriteInventory.Status("fixed",entries,comments)==SpriteReview.NewRevision &&
              SpriteInventory.Status("untouched",entries,comments)==SpriteReview.NeedsWork,
            "unresolved feedback takes priority and a fixed comment requests a review");

        using var embedded=typeof(SpriteInventoryChecks).Assembly.GetManifestResourceStream(SpriteInventory.ResourceName)!;
        var stock=SpriteInventory.Read(embedded);
        check(stock.Count>=1751 && stock["(O)388"].GeometryRevision!=null &&
              stock["(BC)13"].GeometryRevision!=null && stock.ContainsKey("(F)FreeCactus") &&
              stock.ContainsKey("tree:1:3") && stock.ContainsKey("tree:1:5") &&
              !stock.ContainsKey("tree:1:4") && stock.Values.All(entry=>entry.ReviewedUtc==null && entry.ReviewedRevision==null),
            "the packaged inventory includes stock registries and does not infer user approvals");

        string directory=Path.Combine(Path.GetTempPath(),"stardew-pbr-inventory-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string path=Path.Combine(directory,SpriteInventory.FileName);
            var now=new DateTime(2026,12,27,12,0,0,DateTimeKind.Utc);
            File.WriteAllText(path,System.Text.Json.JsonSerializer.Serialize(new {schemaVersion=1,sprites=entries},
                new System.Text.Json.JsonSerializerOptions {PropertyNamingPolicy=System.Text.Json.JsonNamingPolicy.CamelCase}));
            var store=new SpriteInventory(path,entries);
            check(!store.Approve("changed","r1",now) && store.Approve("changed","r2",now),
                "the inventory refuses to approve a revision other than the one displayed");
            var saved=store.Load();
            check(saved["changed"].ReviewedRevision=="r2" && saved["changed"].ReviewedUtc==now &&
                  saved["fresh"]==entries["fresh"] && saved.Count==entries.Count,
                "an approval persists its revision and UTC time while preserving the other entries");

            check(store.Revoke("changed","r2") &&
                  store.Load()["changed"] is {ReviewedRevision:null,ReviewedUtc:null} &&
                  store.Load()["approved"]==entries["approved"] &&
                  !store.Revoke("changed","r2") && store.Approve("changed","r2",now),
                "removing an approval persists, preserves other models and permits a fresh review");
            check(store.Revoke("commented","r2") &&
                  SpriteInventory.Status("commented",store.Load(),comments)==SpriteReview.NeedsWork,
                "an approval can be removed even when a new comment is open");

            var upgraded=new Dictionary<string,SpriteEntry>(entries)
            {
                ["changed"]=entries["changed"] with {GeometryRevision="r3"},
                ["shipped"]=new("Shipped","Objects",GeometryRevision:"r3")
            };
            var installed=new SpriteInventory(path,upgraded);
            var newBuild=installed.Load();
            check(newBuild.ContainsKey("shipped") && newBuild["changed"].ReviewedRevision=="r2" &&
                  SpriteInventory.Status("changed",newBuild,comments)==SpriteReview.NewRevision &&
                  !installed.Approve("changed","r2",now) && installed.Approve("changed","r3",now),
                "a new build keeps local approvals and requeues models whose shipped revision changed");

            check(!store.Revoke("changed","r2") && installed.Load()["changed"].ReviewedRevision=="r3",
                "an older running reviewer cannot remove another revision's approval");
            using(var data=File.OpenRead(path))
            {
                var tracked=SpriteInventory.Read(data);
                check(tracked["changed"].GeometryRevision=="r2" && tracked["changed"].ReviewedRevision=="r3" &&
                      !tracked.ContainsKey("shipped") && Directory.GetFiles(directory).Length==1,
                    "a review saved to a checkout preserves that checkout's geometry metadata");
            }

            string firstRun=Path.Combine(directory,"new-install","sprite-inventory.json");
            var standalone=new SpriteInventory(firstRun,upgraded);
            check(standalone.Approve("shipped","r3",now) &&
                  SpriteInventory.Status("shipped",standalone.Load(),comments)==SpriteReview.Approved,
                "an installation can save and reload approval without a checkout");
        }
        finally {Directory.Delete(directory,true);}
    }
}
