using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using StardewValley.GameData.BigCraftables;
using StardewValley.GameData.Buildings;
using StardewValley.GameData.Crops;
using StardewValley.GameData.Machines;

if (args.Length != 1 || !Directory.Exists(args[0]))
{
    Console.Error.WriteLine("Pass the installed Content directory as the only argument.");
    return 2;
}

string root = Path.GetFullPath(args[0]);
using var content = new ContentManager(new Services(), root);
var sheets = new Dictionary<string, Sheet>();
Sheet Get(string asset)
{
    asset = asset.Replace('\\', '/');
    if (!sheets.TryGetValue(asset, out var sheet))
        sheets[asset] = sheet = Sheet.Read(Path.Combine(root, asset + ".xnb"));
    return sheet;
}

// Premultiplied RGBA from the stock sheets. A palette hit is evidence for
// review. It does not establish that the artist intended a cast shadow.
Console.WriteLine("kind\tid\tname\tasset\tx\ty\twidth\theight\tDrawShadow\tpartial\tcandidates\tcandidatesAtLeast128\tcandidateBounds");
void Scan(string kind, string id, string name, string asset, Rectangle area, string flag = "-")
{
    var sheet = Get(asset);
    if (area.IsEmpty) area = new Rectangle(0, 0, sheet.Width, sheet.Height);
    if (area.Left < 0 || area.Top < 0 || area.Width <= 0 || area.Height <= 0 ||
        area.Right > sheet.Width || area.Bottom > sheet.Height)
        throw new InvalidDataException($"Invalid {kind} frame {id} {area} on {asset}");
    int partial = 0, hits = 0, high = 0;
    int left = area.Width, top = area.Height, right = -1, bottom = -1;
    for (int y = 0; y < area.Height; y++)
    for (int x = 0; x < area.Width; x++)
    {
        int i = 4 * ((area.Y + y) * sheet.Width + area.X + x);
        var p = sheet.Bytes;
        byte r = p[i], g = p[i + 1], b = p[i + 2], a = p[i + 3];
        if (a is 0 or 255) continue;
        partial++;
        bool match = kind switch
        {
            "building" => (r,g,b,a) is (18,0,11,89),
            "machine" => y >= 16 && (r,g,b,a) is
                (0,9,24,105) or (3,11,24,105) or (14,5,13,105) or (0,1,1,105) or
                (15,5,7,163) or (18,0,11,89) or (0,0,0,124) or (0,0,0,128) or
                (0,0,0,87) or (0,0,0,151),
            "crop" => y >= 16 && a == 85 && r <= 20 && g <= 20 && b <= 20,
            "shadow" => (r,g,b,a) is (0,3,14,113),
            _ => false
        };
        if (!match) continue;
        hits++;
        left = Math.Min(left, x);
        top = Math.Min(top, y);
        right = Math.Max(right, x);
        bottom = Math.Max(bottom, y);
        if (a >= 128) high++;
    }
    Console.WriteLine(string.Join("\t", kind, id, name, asset.Replace('\\', '/'), area.X, area.Y,
        area.Width, area.Height, flag, partial, hits, high,
        hits == 0 ? "-" : $"{left},{top}..{right},{bottom}"));
}

Scan("shadow", "-", "Shared oval", "LooseSprites/shadow", default);
foreach (var (id, d) in content.Load<Dictionary<string, BuildingData>>("Data/Buildings"))
    Scan("building", id, id, d.Texture, d.SourceRect, d.DrawShadow.ToString());

var big = content.Load<Dictionary<string, BigCraftableData>>("Data/BigCraftables");
foreach (var id in content.Load<Dictionary<string, MachineData>>("Data/Machines").Keys)
{
    if (!id.StartsWith("(BC)", StringComparison.Ordinal)) continue;
    var d = big[id[4..]];
    string asset = d.Texture ?? "TileSheets/Craftables";
    int cols = Get(asset).Width / 16;
    Scan("machine", id, d.Name, asset, new Rectangle(d.SpriteIndex % cols * 16, d.SpriteIndex / cols * 32, 16, 32));
}

foreach (var (id, d) in content.Load<Dictionary<string, CropData>>("Data/Crops"))
{
    for (int frame = 0; frame < 8; frame++)
        Scan("crop", id, $"slot {frame}", d.Texture ?? "TileSheets/crops",
            new Rectangle(d.SpriteIndex % 2 * 128 + frame * 16, d.SpriteIndex / 2 * 32, 16, 32));
}
return 0;

sealed class Services : IServiceProvider
{
    public object? GetService(Type type) => null;
}

// Read the first Color mip in memory. Loading a Texture2D via ContentManager
// would require a graphics device. Use the installed MonoGame decompressors.
sealed record Sheet(int Width, int Height, byte[] Bytes)
{
    public static Sheet Read(string path)
    {
        using var file = File.OpenRead(path);
        using var header = new BinaryReader(file);
        if (new string(header.ReadChars(3)) != "XNB") throw new InvalidDataException(path);
        header.ReadByte(); // platform
        header.ReadByte(); // version
        int compression = header.ReadByte() & 0xc0;
        int size = header.ReadInt32();
        Stream data = file;
        if (compression != 0)
        {
            int unpacked = header.ReadInt32();
            bool lzx = compression == 0x80;
            string name = lzx ? "LzxDecoderStream" : "Lz4DecoderStream";
            var decoder = typeof(ContentManager).Assembly.GetTypes().Single(t => t.Name == name);
            var arguments = lzx ? new object[] { file, unpacked, size - 14 } : new object[] { file, long.MaxValue };
            data = (Stream)Activator.CreateInstance(decoder,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, arguments, null)!;
        }
        using var reader = new BinaryReader(data);
        string[] readers = new string[reader.Read7BitEncodedInt()];
        for (int i = 0; i < readers.Length; i++)
        {
            readers[i] = reader.ReadString();
            reader.ReadInt32();
        }
        reader.Read7BitEncodedInt(); // shared resource count
        int type = reader.Read7BitEncodedInt() - 1;
        if ((uint)type >= readers.Length ||
            !readers[type].Split(',')[0].EndsWith(".Texture2DReader", StringComparison.Ordinal) ||
            reader.ReadInt32() != 0)
            throw new InvalidDataException($"Expected a Color texture in {path}");
        int width = reader.ReadInt32(), height = reader.ReadInt32();
        if (reader.ReadInt32() < 1 || reader.ReadInt32() != checked(width * height * 4))
            throw new InvalidDataException($"Invalid first mip in {path}");
        var pixels = reader.ReadBytes(width * height * 4);
        if (pixels.Length != width * height * 4) throw new EndOfStreamException(path);
        return new Sheet(width, height, pixels);
    }
}
