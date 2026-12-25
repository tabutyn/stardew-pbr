using StardewPBR;

static void Check(bool ok, string label)
{
    if (!ok) throw new Exception(label);
    Console.WriteLine("PASS " + label);
}

var steel = Surface.Estimate(Kind.Chest, 140, 148, 156, .3f);
var oak = Surface.Estimate(Kind.Chest, 172, 98, 42, .3f);
Check(steel.Metal > .85 && oak.Metal == 0 && steel.Rough < oak.Rough, "hardware and oak differ");
Check(Surface.Estimate(Kind.Paving, 140, 148, 156, .3f).Metal == 0, "grey stone stays matte");
Check(Surface.Estimate(Kind.Water, 47, 120, 191, .1f).Rough < oak.Rough, "water highlights");
foreach (Kind kind in Enum.GetValues<Kind>())
for (int c = 0; c <= 255; c++) {
    var m = Surface.Estimate(kind, (byte)c, (byte)c, (byte)c, c / 255f);
    if (m.Metal is not (>=0 and <=1) || m.Rough is not (>=0 and <=1)) throw new Exception(kind.ToString());
}
Check(true, "bounds over the full grey ramp");
