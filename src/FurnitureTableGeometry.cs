using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool TableModel(Design design)=>design is Design.FurniturePlankTable or Design.FurnitureEndTable or
        Design.FurnitureCoffeeTable or Design.FurnitureDiningTable or Design.FurnitureSteelDiningTable;

    // Top and apron come from the horizontal seams in the native frames.
    // A quarter turn changes the exposed depth, not either height.
    internal static Structure? FitTable(Design design,Structure template,byte[] mask)
    {
        int w=template.Width,h=template.Height,d=template.RearDepth;
        var (top,apron)=(design,w,h,d) switch
        {
            (Design.FurniturePlankTable,32,39,32)=>(12,8),
            (Design.FurnitureEndTable,16,25,16)=>(13,5),
            (Design.FurnitureCoffeeTable,32,21,16) or (Design.FurnitureCoffeeTable,16,39,32)=>(8,4),
            (Design.FurnitureDiningTable or Design.FurnitureSteelDiningTable,80,44,32) or
                (Design.FurnitureDiningTable or Design.FurnitureSteelDiningTable,31,76,64)=>(14,10),
            _=>(0,0)
        };
        if(top==0)return null;

        // The feet touch the floor at the bottom of the crop. Recover
        // each visible leg's X profile independently at each height.
        // Alpha-tested paint excludes the original translucent drop shadow.
        (int Left,int Right) Run(int y,int left,int right)
        {
            while(left<right && mask[y*w+left]==0)left++;
            if(left==right)return default;
            while(right>left && mask[y*w+right-1]==0)right--;
            for(int x=left;x<right;x++)if(mask[y*w+x]==0)return default;
            return (left,right);
        }

        var backEdge=Run(0,0,w);
        var frontEdge=Run(h-top-1,0,w);
        var skirtEdge=Run(h-apron-1,0,w);
        if(backEdge.Right-backEdge.Left<w-6 || frontEdge!=(0,w) || skirtEdge.Right-skirtEdge.Left<w-4)return null;
        int rear=h-top;
        if(rear>d)return null;

        var legs=new ((int Left,int Right) Left,(int Left,int Right) Right)[apron];
        for(int z=0;z<apron;z++)
        {
            int y=h-1-z;
            var left=Run(y,0,w/2);
            var right=Run(y,w/2,w);
            if(left.Right-left.Left is <2 or >7 || right.Right-right.Left is <2 or >7)return null;
            legs[z]=(left,right);
        }

        var b=new Builder();
        // Use the painted rear bevel and a planar tabletop. Axis-aligned
        // faces stay planar when the inspector turns or a lantern moves.
        float[] xs={0,backEdge.Left,backEdge.Right,w};
        b.Extrude(0,rear,top-1,0,xs.Distinct().Select(x=>(x,(float)top)).ToArray(),
            backAt:x=>x==0?rear-backEdge.Left:x==w?rear-(w-backEdge.Right):rear);

        // The apron is a ring of vertical boards. Leave the middle empty
        // below the solid top so side light can cross between the legs.
        b.Box(0,w,0,1,apron+1,top-1);
        b.Box(skirtEdge.Left,skirtEdge.Right,0,1,apron,apron+1);
        b.Box(0,1,1,rear-backEdge.Left,apron,top-1);
        b.Box(w-1,w,1,rear-(w-backEdge.Right),apron,top-1);
        b.Box(backEdge.Left,backEdge.Right,rear-1,rear,apron,top-1);
        foreach(bool left in new[]{true,false})
        {
            (int Left,int Right) At(int z)=>left?legs[z].Left:legs[z].Right;
            for(int low=0;low<apron;)
            {
                var run=At(low);
                int high=low+1;
                while(high<apron && At(high)==run)high++;
                float legDepth=run.Right-run.Left;
                b.Box(run.Left,run.Right,0,legDepth,low,high);
                b.Box(run.Left,run.Right,rear-legDepth,rear,low,high);
                low=high;
            }
        }

        var faces=new Facet[b.faces.Count];
        for(int i=0;i<faces.Length;i++)
        {
            var (a,c,e,outside)=b.faces[i];
            var normal=Vector3.Normalize(Vector3.Cross(c-a,e-a));
            faces[i]=new(a,c,e,Vector3.Dot(normal,outside)<0?-normal:normal);
        }
        var solid=new Structure(faces,w,h,d,raisedParts:true,separateShadowParts:true);
        return SpriteSkin.Shape(solid,mask,false,preserveSolid:true,measuredContacts:true);
    }
}
