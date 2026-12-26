using StardewPBR;

internal static class WorldNotesChecks
{
    internal static void Run(Action<bool, string> check)
    {
        string directory = Path.Combine(Path.GetTempPath(), "stardew-pbr-notes-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new WorldNotes(Path.Combine(directory, "notes.json"));
            check(store.Load().Count == 0, "missing notes file starts empty");
            var first = new WorldNote { Save = "42", Map = "Farm", X = 12.5f, Y = 91, Z = 60, Text = "Raise this bank" };
            var second = new WorldNote { Save = "43", Map = "Farm", X = 12.5f, Y = 91, Z = -8, Text = "Check water" };
            store.Save(first, false);
            store.Save(second, false);
            var restored = store.Load();
            check(restored.Count == 2 && restored.Any(n => n.Id == first.Id && n.X == 12.5f &&
                n.Y == 91 && n.Z == 60 && n.Save == "42" && n.Text == first.Text),
                "notes retain coordinates, save, map and text");
            first.Text = "Fix the cliff";
            store.Save(first, false);
            check(store.Load().Count == 2 && store.Load().Any(n => n.Id == first.Id && n.Text == first.Text),
                "editing a note preserves other notes");
            store.Save(first, true);
            check(store.Load().Count == 1 && store.Load()[0].Id == second.Id, "deleting removes only the selected note");
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
