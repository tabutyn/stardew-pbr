using System.Reflection;
using Microsoft.Xna.Framework.Content;

// Read the first Color mip in memory. Loading a Texture2D via ContentManager
// would require a graphics device. Use the installed MonoGame decompressors.
sealed record Sheet(int Width, int Height, byte[] Bytes)
{
    // xTile can return Windows separators even for asset names inside XNBs.
    public static string Key(string name)=>name.Replace('\\','/');

    public static Sheet Read(string path) => Inspect(path) ??
        throw new InvalidDataException($"Expected a Color texture in {path}");

    // A map and its tilesheets use the same file extension. Read the
    // actual primary type before handing a map to the xTile reader.
    public static Sheet? Inspect(string path)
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
        if ((uint)type >= readers.Length) throw new InvalidDataException(path);
        string nameOfReader = readers[type].Split(',')[0];
        if (nameOfReader == "xTile.Pipeline.TideReader") return null;
        if (!nameOfReader.EndsWith(".Texture2DReader", StringComparison.Ordinal) || reader.ReadInt32() != 0)
            throw new InvalidDataException($"Expected a Color texture in {path}");
        int width = reader.ReadInt32(), height = reader.ReadInt32();
        if (reader.ReadInt32() < 1 || reader.ReadInt32() != checked(width * height * 4))
            throw new InvalidDataException($"Invalid first mip in {path}");
        var pixels = reader.ReadBytes(width * height * 4);
        if (pixels.Length != width * height * 4) throw new EndOfStreamException(path);
        return new Sheet(width, height, pixels);
    }
}
