using Foundation;
using Security;
using System.Text.Json;
using System.Text.RegularExpressions;

// Only the trusted device installer writes this single-use transfer file.
// The HTML never has access to a network credential.
sealed record Pairing(string Endpoint,string Token,string RequestId)
{
    static SecRecord Query()=>new(SecKind.GenericPassword){Service="SpriteAtlas",Account="R2"};

    internal static Pairing? Open(string cache)
    {
        string file=Path.Combine(cache,"AtlasSetup.json");
        if(File.Exists(file))
        {
            var bytes=File.ReadAllBytes(file);
            var config=JsonSerializer.Deserialize<Pairing>(bytes)!;
            if(!Uri.TryCreate(config.Endpoint,UriKind.Absolute,out var endpoint) ||
               (endpoint.Scheme!="https" && !Simulator(endpoint)) || !string.IsNullOrEmpty(endpoint.UserInfo) ||
               !Regex.IsMatch(config.Token,"^[a-zA-Z0-9_-]{32,128}$"))throw new InvalidDataException("Invalid pairing");
            using var query=Query();
            using var dataToSave=NSData.FromArray(bytes);
            query.ValueData=dataToSave;
            query.Accessible=SecAccessible.WhenUnlockedThisDeviceOnly;
            var result=SecKeyChain.Add(query);
            if(result==SecStatusCode.DuplicateItem)
            {
                using var existing=Query();
                using var update=new SecRecord{ValueData=dataToSave};
                result=SecKeyChain.Update(existing,update);
            }
            if(result!=SecStatusCode.Success)throw new IOException("Unable to pair the iPad ("+result+")");
            File.Delete(file);
            return config;
        }
        using var record=Query();
        using var data=SecKeyChain.QueryAsData(record,false,out var code);
        return code==SecStatusCode.Success && data!=null?JsonSerializer.Deserialize<Pairing>(data.ToArray()):null;
    }

    static bool Simulator(Uri endpoint)
    {
#if DEBUG
        return ObjCRuntime.Runtime.Arch==ObjCRuntime.Arch.SIMULATOR && endpoint.IsLoopback;
#else
        return false;
#endif
    }
}
