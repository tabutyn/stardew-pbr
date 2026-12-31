namespace StardewPBR;

internal enum SprinklerMount { Bare, Enricher, Nozzle }

internal readonly record struct SprinklerStyle(Design Base,SprinklerMount Mount)
{
    internal bool Native=>Base!=Design.None;
    internal int Lift=>Mount==SprinklerMount.Enricher?5:0;
    internal int PaintHeight=>16+Lift;
    internal Design Model=> (Base,Mount) switch {
        (Design.Sprinkler,SprinklerMount.Enricher)=>Design.EnrichedSprinkler,
        (Design.Sprinkler,SprinklerMount.Nozzle)=>Design.NozzleSprinkler,
        (Design.QualitySprinkler,SprinklerMount.Enricher)=>Design.EnrichedQualitySprinkler,
        (Design.QualitySprinkler,SprinklerMount.Nozzle)=>Design.NozzleQualitySprinkler,
        (Design.IridiumSprinkler,SprinklerMount.Enricher)=>Design.EnrichedIridiumSprinkler,
        (Design.IridiumSprinkler,SprinklerMount.Nozzle)=>Design.NozzleIridiumSprinkler,
        _=>Base
    };
}

internal static class IrrigationArt
{
    internal static SprinklerStyle Style(string? item,string? held)
    {
        Design root=item switch {
            "(O)599"=>Design.Sprinkler, "(O)621"=>Design.QualitySprinkler, "(O)645"=>Design.IridiumSprinkler,
            _=>Design.None
        };
        return held switch {
            null=>new(root,SprinklerMount.Bare),
            "(O)913"=>new(root,SprinklerMount.Enricher),
            "(O)915"=>new(root,SprinklerMount.Nozzle),
            _=>default
        };
    }

    internal static SprinklerStyle Mounted(Design model)=>model switch {
        Design.EnrichedSprinkler=>new(Design.Sprinkler,SprinklerMount.Enricher),
        Design.NozzleSprinkler=>new(Design.Sprinkler,SprinklerMount.Nozzle),
        Design.EnrichedQualitySprinkler=>new(Design.QualitySprinkler,SprinklerMount.Enricher),
        Design.NozzleQualitySprinkler=>new(Design.QualitySprinkler,SprinklerMount.Nozzle),
        Design.EnrichedIridiumSprinkler=>new(Design.IridiumSprinkler,SprinklerMount.Enricher),
        Design.NozzleIridiumSprinkler=>new(Design.IridiumSprinkler,SprinklerMount.Nozzle),
        _=>default
    };

    internal static bool Model(Design d)=>Mounted(d).Native;
    internal static bool BaseModel(Design d)=>d is Design.Sprinkler or Design.QualitySprinkler or Design.IridiumSprinkler;

    internal static bool BaseFrame(SprinklerStyle style,int columns,int x,int y)=>Cell(columns,x,y,style.Base switch {
        Design.Sprinkler=>599,Design.QualitySprinkler=>621,Design.IridiumSprinkler=>645,_=>-1
    });

    internal static bool MountFrame(SprinklerStyle style,int columns,int x,int y)=>Cell(columns,x,y,style.Mount switch {
        SprinklerMount.Enricher=>914,SprinklerMount.Nozzle=>916,_=>-1
    });

    static bool Cell(int columns,int x,int y,int index)=>
        index>=0 && columns==24 && x==index%columns*16 && y==index/columns*16;

    internal static uint[] Paint(SprinklerStyle style,ReadOnlySpan<uint> sprinkler,ReadOnlySpan<uint> mount)
    {
        var samples=new uint[16*style.PaintHeight];
        sprinkler.CopyTo(samples.AsSpan(16*style.Lift));
        for(int i=0;i<mount.Length;i++)
            if(mount[i]>>24>=128)samples[i]=mount[i];
        return samples;
    }

    internal static PropShape? Fit(SprinklerStyle style,bool flip,ReadOnlySpan<uint> sprinkler,ReadOnlySpan<uint> mount)=>
        style.Native && sprinkler.Length==256 && mount.Length==(style.Mount==SprinklerMount.Bare?0:256)
            ?PlacedShape.Fit(Kind.Prop,style.Model,0,0,16,style.PaintHeight,flip,Paint(style,sprinkler,mount))
            :null;
}

internal sealed partial class Builder
{
    void MountedSprinkler(SprinklerStyle style)
    {
        // The extra native rows belong to the attachment. Keep the
        // original sprinkler head height as the adapter is installed.
        bool standard=style.Base==Design.Sprinkler;
        if(standard)BasicSprinkler();
        else SprinklerHead(style.Base==Design.IridiumSprinkler?15:14,style.Base==Design.IridiumSprinkler);
        if(standard)
        {
            var slide=System.Numerics.Vector3.UnitX;
            for(int i=0;i<faces.Count;i++)
            {
                var f=faces[i];
                faces[i]=(f.A+slide,f.B+slide,f.C+slide,f.Out);
            }
        }
        float deck=standard?5.7f:4.4f;
        float d=standard?3.1f:5.12f;
        if(style.Mount==SprinklerMount.Enricher)
        {
            Turn(8,d,2.4f,1.95f,18,(deck-1.18f,.79f),(deck,.98f),(deck+.45f,.94f),
                (deck+1.05f,.74f),(deck+1.7f,.83f));
            Turn(8,d,3.8f,3.12f,22,(deck+1.4f,.72f),(deck+2.65f,.98f),
                (deck+5.8f,1),(deck+6.65f,.9f),(deck+7.45f,.88f),
                (deck+7.85f,.78f),(deck+7.85f,.61f),(deck+7.16f,.57f));
        }
        else
        {
            Nozzle(1.6f,d,deck-.82f,1.53f);
            Nozzle(14.4f,d,deck-.82f,1.53f);
            Nozzle(8,1.55f,deck-.35f,1.77f);
            Nozzle(8,8.9f,deck-.5f,1.73f);
            Box(1.4f,14.6f,d-.62f,d+.6f,deck-1.68f,deck-.43f);
            Box(7.4f,8.6f,1.4f,9.1f,deck-1.55f,deck-.32f);
        }

        void Nozzle(float x,float depth,float bottom,float width)
        {
            Turn(x,depth,width,width*.73f,16,(bottom,.68f),(bottom+.63f,1),
                (bottom+1.47f,.97f),(bottom+1.8f,.74f),(bottom+1.8f,.42f),(bottom+1.37f,.38f));
        }
    }
}
