using Microsoft.Xna.Framework;
using StardewValley;

namespace StardewPBR;

internal sealed partial class LiveObjects
{
    readonly Dictionary<Vector2,Machine> petters=new();
    readonly ObjectSheets petterSheets=new();
    readonly PropShape?[] petterFrames=new PropShape?[PetterMotion.Phases];
    uint[]? petterPixels;
    bool pettersDirty;
    int petterPhase=-1;

    bool AddPetter(Vector2 tile,Machine machine)
    {
        if(machine.Source.QualifiedItemId!="(BC)272" || !PetterAtlas())return false;
        machine.Design=Design.AutoPetter;
        if(!SetBody(tile,machine,1))
        {
            machine.Design=Design.None;
            return false;
        }
        petters[tile]=machine;
        pettersDirty=true;
        return true;
    }

    bool PetterAtlas()
    {
        if(petterPixels!=null)return true;
        var data=ItemRegistry.GetData("(BC)272");
        var texture=Game1.bigCraftableSpriteSheet;
        if(data?.GetTexture()!=texture || texture==null || Atlas(texture) is not { } atlas)return false;
        var source=data.GetSourceRect(2,272);
        if(source!=new Rectangle(32,1088,16,32) || !texture.Bounds.Contains(source))return false;
        machineArt.Track(texture.Name);
        var art=new uint[16*32];
        for(int y=0;y<32;y++)
        for(int x=0;x<16;x++)
            art[y*16+x]=atlas[(source.Y+y)*texture.Width+source.X+x].PackedValue;
        if(!Array.Exists(art,c=>c>>24>=128))return false;
        petterPixels=art;
        return true;
    }

    bool SyncPetters(ref bool bodies)
    {
        if(petters.Count==0)
        {
            if(pettersDirty)petterSheets.Replace(Array.Empty<Cutout>());
            pettersDirty=false;
            return false;
        }
        int phase=PetterMotion.Phase((float)Game1.currentGameTime.TotalGameTime.TotalSeconds);
        if(!pettersDirty && petterPhase==phase)return false;
        petterPhase=phase;
        pettersDirty=false;
        if(!PetterAtlas() || (petterFrames[phase]??=PetterMotion.Fit(petterPixels!,phase)) is not { } arm)
        {
            foreach(var (tile,machine) in petters)
            {
                machine.Body=null;
                bodies|=pickups.Remove(tile);
            }
            petters.Clear();
            petterSheets.Replace(Array.Empty<Cutout>());
            return true;
        }
        petterSheets.Replace(Arms(arm));
        return false;
    }

    IEnumerable<Cutout> Arms(PropShape arm)
    {
        foreach(var (tile,machine) in petters)
        {
            if(machine.Body is not { } body || machine.Hidden)continue;
            int left=(int)tile.X*16-area.X,top=(int)tile.Y*16-area.Y;
            yield return arm.Place(left,top,support:(body.AnchorX,body.AnchorY));
        }
    }
}
