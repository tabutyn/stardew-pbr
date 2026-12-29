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
              !stock.ContainsKey("tree:1:4") && stock.Values.All(entry=>
                  entry.ReviewedRevision==null?entry.ReviewedUtc==null &&
                  (entry.RevokedUtc==null || entry.RevokedUtc.Value.Kind==DateTimeKind.Utc):
                  !string.IsNullOrWhiteSpace(entry.ReviewedRevision) && entry.ReviewedUtc?.Kind==DateTimeKind.Utc &&
                  entry.RevokedUtc==null),
            "the packaged inventory permits explicit dated approvals alongside the stock registries");

        string[] yard={"crop:472","(O)390","(O)294","(O)450","tree:1:5","(O)24",
            "(O)388","(O)382","(O)922","(O)771","(O)92","(O)535","(O)93","(O)343"};
        var picks=SpriteInventory.PickupQueue(yard,id=>id,id=>id=="(O)382"?SpriteReview.Approved:SpriteReview.NewRevision);
        check(picks.SequenceEqual(new[]{"(O)390","(O)388","(O)92","(O)771","(O)535","(O)24"}),
            "loose materials precede harvested crops and skip approved stacks, trees, mine nodes, boxes and placed equipment");
        check(stock.Keys.Count(DropGeometry.Collectible)>=643 &&
            new[]{"(O)Moss","(O)Carrot","(O)386","(O)709","(O)749"}.All(DropGeometry.Collectible),
            "both stock object sheets contribute to the loose pickup walk");

        string directory=Path.Combine(Path.GetTempPath(),"stardew-pbr-inventory-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string path=Path.Combine(directory,SpriteInventory.FileName);
            var now=DateTime.UtcNow.AddDays(-1);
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

            string sharedPath=Path.Combine(directory,"shared",SpriteInventory.FileName);
            var packaged=new Dictionary<string,SpriteEntry>{
                ["item"]=new("Latest","Objects",GeometryRevision:"r2",ReviewedRevision:"r2",ReviewedUtc:now)
            };
            var stale=new Dictionary<string,SpriteEntry>{
                ["item"]=new("Earlier","Objects",GeometryRevision:"r1")
            };
            var oldLauncher=new SpriteInventory(sharedPath,stale);
            var shared=new SpriteInventory(sharedPath,packaged);
            check(oldLauncher.Approve("item","r1",now.AddMinutes(-1)) &&
                  shared.Load()["item"]==packaged["item"],
                "an old checkout cannot hide a newer approval packaged with the game");
            check(shared.Revoke("item","r2") && shared.Load()["item"] is
                    {ReviewedRevision:null,ReviewedUtc:null,RevokedUtc:not null,GeometryRevision:"r2"} &&
                  oldLauncher.Load()["item"] is {ReviewedRevision:null,GeometryRevision:"r1"},
                "an explicit removal survives reopening a build that contains the original approval");
            var undo=shared.Load()["item"];
            var after=undo.RevokedUtc!.Value.AddSeconds(1);
            check(shared.Approve("item","r2",after) &&
                  oldLauncher.Load()["item"] is {ReviewedRevision:"r2",GeometryRevision:"r1",RevokedUtc:null} &&
                  shared.Load()["item"].ReviewedUtc==after,
                "a later approval wins without relabelling the other machine's geometry");
            var unreviewed=stale["item"];
            check(unreviewed.MergeReview(packaged["item"]).ReviewedRevision=="r2" &&
                  packaged["item"].MergeReview(unreviewed)==packaged["item"] &&
                  unreviewed.MergeReview(unreviewed).ReviewedRevision==null,
                "a blank inventory entry neither erases an approval nor grants one");

            var destination=Path.Combine(directory,"target",SpriteInventory.FileName);
            var destStock=new Dictionary<string,SpriteEntry>{
                ["item"]=new("Newest","Objects",GeometryRevision:"r3"),
                ["untouched"]=new("Other","Objects",GeometryRevision:"r1")
            };
            var dest=new SpriteInventory(destination,destStock);
            dest.Approve("item","r3",now.AddMinutes(-2));
            dest.Approve("untouched","r1",now);
            string source=Path.Combine(directory,"source",SpriteInventory.FileName);
            var sender=new SpriteInventory(source,stale);
            sender.Approve("item","r1",now.AddMinutes(-1));
            check(SpriteInventory.MergeApprovals(source,destination)==1 &&
                  SpriteInventory.MergeApprovals(source,destination)==0 &&
                  dest.Load()["untouched"].ReviewedRevision=="r1",
                "merging two inventories changes only the fresher review and is repeatable");
            using(var data=File.OpenRead(destination))
            {
                var item=SpriteInventory.Read(data)["item"];
                check(item is {Name:"Newest",GeometryRevision:"r3",ReviewedRevision:"r1"} &&
                      item.Status(false,false)==SpriteReview.NewRevision,
                    "an imported approval keeps the reviewed revision and the receiving checkout's newer geometry");
            }
            check(sender.Revoke("item","r1") &&
                  SpriteInventory.MergeApprovals(source,destination)==1 &&
                  dest.Load()["item"] is {ReviewedRevision:null,RevokedUtc:not null},
                "a second handoff also carries an explicit approval removal");

            string firstRun=Path.Combine(directory,"new-install","sprite-inventory.json");
            var standalone=new SpriteInventory(firstRun,upgraded);
            check(standalone.Approve("shipped","r3",now) &&
                  SpriteInventory.Status("shipped",standalone.Load(),comments)==SpriteReview.Approved,
                "an installation can save and reload approval without a checkout");
        }
        finally {Directory.Delete(directory,true);}
    }
}
