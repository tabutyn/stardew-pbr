using System.Numerics;

namespace StardewPBR;

internal enum ChipForm { None, Metal, Coal, Wood, Gravel, Rock, Timber, Fork }

internal static class ResourceChip
{
    internal static ChipForm Frame(int index)=>index switch
    {
        0 or 1 or 2 or 3 or 6 or 7 or 10 or 11=>ChipForm.Metal,
        4 or 5=>ChipForm.Coal,
        12 or 13=>ChipForm.Wood,
        14 or 15=>ChipForm.Gravel,
        32 or 33=>ChipForm.Rock,
        34=>ChipForm.Timber,
        35=>ChipForm.Fork,
        _=>ChipForm.None
    };

    internal static Form Surface(ChipForm chip)=>
        chip is ChipForm.Wood or ChipForm.Timber or ChipForm.Fork?Form.Branch:Form.Stone;

    internal static Structure Build(ChipForm chip,byte[] mask)
    {
        int left=16,right=0,top=16,bottom=0;
        for(int i=0;i<mask.Length;i++)
        {
            if(mask[i]==0)continue;
            int x=i%16,y=i/16;
            left=Math.Min(left,x);right=Math.Max(right,x+1);
            top=Math.Min(top,y);bottom=Math.Max(bottom,y+1);
        }

        var faces=new List<Facet>();
        float w=right-left,h=bottom-top,cx=(left+right)*.5f,cy=(top+bottom)*.5f;
        Vector3 At(float u,float v,float z)=>ArtCamera.Surface(left+w*u,top+h*v-16,z);
        if(chip is ChipForm.Wood or ChipForm.Timber or ChipForm.Fork)
        {
            float radius=chip==ChipForm.Wood?Math.Min(w,h)*.21f:w*.19f;
            var basePoint=At(chip==ChipForm.Fork?.24f:.71f,.81f,radius);
            var knot=At(.49f,.50f,radius*1.16f);
            var crown=At(chip==ChipForm.Fork?.83f:.25f,.17f,radius*1.24f);
            Branch(basePoint,knot,1.03f,.94f);
            Branch(knot,crown,.95f,.70f);
            if(chip==ChipForm.Fork)
            {
                Branch(knot,At(.23f,.21f,radius*1.27f),.85f,.48f);
                Branch(knot,At(.81f,.78f,radius*.86f),.75f,.52f);
            }

            void Branch(Vector3 a,Vector3 b,float start,float end)
            {
                float len=Vector3.Distance(a,b);
                PickupVessel.Bottle(faces,a,b,radius,radius*.83f,
                    new(0,start*.86f),new(len*.17f,start),new(len*.79f,end),new(len,end*.89f));
            }
            PlantGeometry.Seat(faces);
        }
        else
        {
            float rise=h*(chip switch {ChipForm.Rock=>.57f,ChipForm.Metal=>.49f,ChipForm.Coal=>.41f,_=>.36f});
            int sides=chip switch {ChipForm.Rock=>11,ChipForm.Coal=>6,ChipForm.Metal=>5,_=>7};
            var foot=ArtCamera.Surface(cx,cy+h*.20f-16,0);
            PickupVessel.Turn(faces,foot,w*.46f,h*.36f,sides,false,
                new(0,.69f),new(rise*.19f,.91f),new(rise*.45f,1),
                new(rise*.78f,chip==ChipForm.Metal?.86f:.70f),new(rise,.36f));
        }
        return PlantGeometry.Stencil(faces,16,16,mask,.125f,separateShadowParts:true);
    }
}
