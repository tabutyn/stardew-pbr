using System.Numerics;

namespace StardewPBR;

internal static class NativeStorage
{
    internal static Design DesignFor(string? id,string? name)
    {
        return (id,name) switch
        {
            ("(BC)232",_) or (_,"Stone Chest")=>Design.StoneChest,
            ("(BC)BigStoneChest",_) or (_,"Big Stone Chest")=>Design.BigStoneChest,
            ("(BC)256",_) or (_,"Junimo Chest")=>Design.JunimoChest,
            ("(BC)216",_) or (_,"Mini-Fridge")=>Design.MiniFridge,
            ("(BC)248",_) or (_,"Mini-Shipping Bin")=>Design.MiniShippingBin,
            _=>Design.None
        };
    }

    internal static bool Model(Design design)=>design is Design.StoneChest or Design.BigStoneChest or
        Design.JunimoChest or Design.MiniFridge or Design.MiniShippingBin;

    // Junimo paint uses 253/255 alpha even on solid boards. The
    // darker, much more transparent contact stamps stay on the floor.
    internal static bool SolidColor(uint ink)=>ink>>24>=250;

    internal static int Opening(Design design,int startingLid,int lid)=>
        Math.Clamp(lid-startingLid,0,design switch {Design.MiniFridge=>1,Design.MiniShippingBin=>3,_=>2});

    internal static readonly Vector3 BinHinge=new(8,-10.3f,9.25f);
    internal static float BinAngle(int opening)=>opening switch {1=>.42f,2=>.89f,3=>1.37f,_=>0};

    internal static PropShape? Fit(Design design,int opening,ReadOnlySpan<uint> pixels)
    {
        if(!Model(design) || pixels.Length!=512)return null;
        var art=new Cutout(8,32,16,32);
        var mask=new byte[512];
        for(int i=0;i<pixels.Length;i++)
        {
            if(pixels[i]>>24<128)continue;
            art.Paint(i%16,i/16,pixels[i]|0xff000000u);
            mask[i]=1;
        }
        if(art.Top==0)return null;
        var sprite=new Sprite(Kind.Chest,0,0,16,32,Design:design,Turn:opening);
        var proxy=Proxy.Build(new[]{sprite})[0];
        var exact=SpriteSkin.Shape(proxy.Mesh!,mask,false,preserveSolid:true,
            minimumHeight:.125f,measuredContacts:true);
        return new(art,proxy with {Mesh=exact,Depth=exact.Depth});
    }
}

internal sealed partial class Builder
{
    void StorageCase(Design design,int opening)
    {
        if(design==Design.MiniFridge)
        {
            Refrigerator(opening>0);
            return;
        }

        if(design==Design.MiniShippingBin)
        {
            ShippingCrate(opening);
            return;
        }

        if(design==Design.JunimoChest)
        {
            JunimoCase(opening);
            return;
        }
        bool large=design==Design.BigStoneChest;
        float rear=large?11.45f:10.4f;
        float rim=large?12.2f:9.75f;
        float floor=large?2.9f:2.6f;
        CornerBody(.4f,15.6f,.55f,rear,0,floor,1.45f,1.0f,3,.97f);
        Box(.62f,15.38f,.5f,2.5f,floor,rim);
        Box(.62f,2.45f,2.5f,rear-.6f,floor,rim);
        Box(13.55f,15.38f,2.5f,rear-.6f,floor,rim);
        Box(.7f,15.3f,rear-1.6f,rear,floor,rim);
        Box(6.5f,9.5f,.16f,1.2f,rim-2.6f,rim-.65f);
        Box(1.45f,3.3f,.25f,1.6f,1.2f,rim-.15f);
        Box(12.7f,14.55f,.25f,1.6f,1.2f,rim-.15f);

        int panel=faces.Count;
        CornerBody(.12f,15.88f,.25f,rear+.3f,rim-.05f,rim+2.35f,
            .86f,.72f,3,.99f);
        Box(5.9f,10.1f,.22f,1.8f,rim+.25f,rim+1.55f);
        float angle=opening switch {1=>.68f,2=>1.08f,_=>0};
        RotatePart(panel,P(8,rear,rim),Matrix4x4.CreateRotationX(angle));
    }

    void JunimoCase(int opening)
    {
        // Dark wood runs between the two green end straps. The
        // latch belongs to the body and the crown hinges at the back.
        const float rim=11,hinge=10;
        Box(1,15,2,10.5f,0,3);
        Box(.25f,15.75f,.35f,2,2,rim);
        Box(.25f,15.75f,9,10.5f,2,rim);
        foreach(int x in new[]{0,12})
        {
            Box(x,x+4,1,10,1,rim);
            Box(x+1,x+4,0,1,2,rim);
        }
        Box(6.5f,9.5f,0,1.5f,8.5f,11.8f);
        int panel=faces.Count;
        Across(.25f,15.75f,rim,(.25f,12),(2,15.6f),(5,17),(8,16.5f),(10.5f,16.5f));
        foreach(int x in new[]{1,6,12})
        {
            float end=x==6?10:x+3;
            Across(x,end,rim,(0,12.6f),(2,16.3f),(5,17.6f),(8,17.2f),(10.5f,16.8f));
        }
        foreach(int side in new[]{-1,1})
            Beam(P(8+side*5,8,16),P(8+side*6.78f,9.55f,19.5f),1.85f,1.29f);
        Turn(8,9,2,1.15f,12,(16,1),(19.65f,.92f),(20.4f,.56f));
        RotatePart(panel,P(8,hinge,rim),Matrix4x4.CreateRotationX(opening switch {1=>.68f,2=>1.08f,_=>0}));
    }

    void ShippingCrate(int opening)
    {
        float rim=NativeStorage.BinHinge.Z;
        CornerBody(.33f,15.67f,.4f,11.55f,0,2.65f,1.25f,.85f,3);
        Box(.56f,15.44f,.4f,2.35f,2.5f,rim);
        Box(.66f,2.4f,2.35f,10.75f,2.5f,rim);
        Box(13.6f,15.34f,2.35f,10.75f,2.5f,rim);
        Box(.66f,15.34f,10.05f,11.55f,2.5f,rim);
        Box(2.25f,13.75f,.28f,1.09f,1.1f,2.05f);
        Box(1.65f,3.85f,.24f,1.01f,2.1f,8.55f);
        Box(12.15f,14.35f,.24f,1.01f,2.1f,8.55f);

        int lid=faces.Count;
        CornerBody(.22f,15.78f,.14f,11.25f,rim-.12f,rim+1.9f,.87f,.74f,3);
        // Native rows 13..15, open below the crosspiece.
        foreach(int x in new[]{5,9})Box(x,x+2,5.1f,6.1f,11.15f,12.8f);
        Box(5,11,5.1f,6.1f,12.25f,13);
        RotatePart(lid,NativeStorage.BinHinge,Matrix4x4.CreateRotationX(NativeStorage.BinAngle(opening)));
    }

    void Refrigerator(bool open)
    {
        // A tall shell with separately supported upper door and a lower
        // food compartment. The lower door pivots out from its left stile.
        // Only the first six painted rows are the top. The dark
        // separator at rows 15–16 lies on the front, above the hinge.
        CornerBody(.55f,15.45f,.75f,5.9f,0,1.75f,1.15f,.95f,3);
        Box(.5f,2.4f,.85f,5.85f,1.65f,26);
        Box(13.6f,15.5f,.85f,5.85f,1.65f,26);
        Box(1.9f,14.1f,4.8f,5.85f,1.65f,26);
        CornerBody(0,16,.25f,6,25,26,2,1.85f,4);
        Box(2.1f,13.9f,1.3f,5,14,15);
        Box(2.1f,13.9f,1.3f,5,7.5f,8.2f);
        Box(.55f,15.45f,.38f,2.15f,15,25.8f);
        Box(12,13,.13f,1.1f,20,22);
        int door=faces.Count;
        CornerBody(.6f,15.4f,.50f,2.02f,1.60f,14.6f,.78f,.46f,2);
        Box(12,13,.12f,1.03f,9,11);
        if(open)RotatePart(door,P(1.25f,1.2f,2),Matrix4x4.CreateRotationZ(.35f));
    }

    void RotatePart(int first,Vector3 hinge,Matrix4x4 turn)
    {
        Vector3 Rotate(Vector3 p)=>hinge+Vector3.Transform(p-hinge,turn);
        for(int i=first;i<faces.Count;i++)
        {
            var (a,b,c,n)=faces[i];
            faces[i]=(Rotate(a),Rotate(b),Rotate(c),Vector3.TransformNormal(n,turn));
        }
    }
}
