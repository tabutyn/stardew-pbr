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
