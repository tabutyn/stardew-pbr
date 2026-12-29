using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    // Stock flat-top supports in source pixels, including the validated
    // contact heights for the square tables. A new crop, texture or turn
    // must not lift the object attached to the same tabletop.
    internal static int FixedTableRise(Design design)=>design switch
    {
        Design.FurniturePlankTable=>12,
        Design.FurnitureStoneSlab=>8,
        Design.FurnitureModernTeaTable=>5,
        Design.FurnitureClothTable=>12,
        Design.FurnitureFeastTable=>14,
        Design.FurnitureSquareTable=>11,
        Design.FurnitureShortTable=>9,
        Design.FurnitureLowEndTable=>6,
        Design.FurnitureJunimoTable=>12,
        Design.FurnitureJunimoEndTable=>10,
        _=>0
    };

    internal static bool TableModel(Design design)=>FixedTableRise(design)>0 || design is Design.FurniturePlankTable or Design.FurnitureEndTable or
        Design.FurnitureCoffeeTable or Design.FurnitureDiningTable or Design.FurnitureSteelDiningTable or
        Design.FurniturePubTable or Design.FurnitureLuxuryTable or Design.FurnitureTeaTable or Design.FurnitureMahoganyTeaTable;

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
        if(top==0)return FitCurvedTable(design,template,mask);

        // The feet touch the floor at the bottom of the crop. Recover
        // each visible leg's X profile independently at each height.
        // Alpha-tested paint excludes the original translucent drop shadow.
        var backEdge=TableRun(mask,w,0,0,w);
        var frontEdge=TableRun(mask,w,h-top-1,0,w);
        var skirtEdge=TableRun(mask,w,h-apron-1,0,w);
        if(backEdge.Right-backEdge.Left<w-6 || frontEdge!=(0,w) || skirtEdge.Right-skirtEdge.Left<w-4)return null;
        int rear=h-top;
        if(rear>d)return null;

        var legs=new ((int Left,int Right) Left,(int Left,int Right) Right)[apron];
        for(int z=0;z<apron;z++)
        {
            int y=h-1-z;
            var left=TableRun(mask,w,y,0,w/2);
            var right=TableRun(mask,w,y,w/2,w);
            if(left.Right-left.Left is <2 or >7 || right.Right-right.Left is <2 or >7)return null;
            legs[z]=(left,right);
        }

        var b=new Builder();
        // Use the painted rear bevel and a planar tabletop. Axis-aligned
        // faces stay planar when the inspector turns or a lantern moves.
        // Place the diagonal just outside the centers of the clipped
        // texels. An exact tie would also hit the neighboring blank row.
        float leftBevel=backEdge.Left==0?0:backEdge.Left+.125f;
        float rightBevel=backEdge.Right==w?0:w-backEdge.Right+.125f;
        float[] xs={0,leftBevel,w-rightBevel,w};
        b.Extrude(0,rear,top-1,0,xs.Distinct().Select(x=>(x,(float)top)).ToArray(),
            backAt:x=>x==0?rear-leftBevel:x==w?rear-rightBevel:rear);

        // The apron is a ring of vertical boards. Leave the middle empty
        // below the solid top so side light can cross between the legs.
        b.Box(0,w,0,1,apron+1,top-1);
        b.Box(skirtEdge.Left,skirtEdge.Right,0,1,apron,apron+1);
        b.Box(0,1,1,rear-backEdge.Left,apron,top-1);
        b.Box(w-1,w,1,rear-(w-backEdge.Right),apron,top-1);
        b.Box(backEdge.Left,backEdge.Right,rear-1,rear,apron,top-1);
        b.TableLeg(legs.Select(p=>p.Left).ToArray(),rear);
        b.TableLeg(legs.Select(p=>p.Right).ToArray(),rear);

        return b.SkinMeasuredFurniture(w,h,d,mask,flatTop:design==Design.FurniturePlankTable?top:0);
    }

    static (int Left,int Right) TableRun(byte[] mask,int width,int row,int left,int right)
    {
        while(left<right && mask[row*width+left]==0)left++;
        if(left==right)return default;
        while(right>left && mask[row*width+right-1]==0)right--;
        for(int x=left;x<right;x++)if(mask[row*width+x]==0)return default;
        return (left,right);
    }

    Structure SkinMeasuredFurniture(int w,int h,int d,byte[] mask,bool compareGlass=true,int forward=0,bool stencil=false,int flatTop=0)
    {
        var facets=new List<Facet>(faces.Count);
        for(int i=0;i<faces.Count;i++)
        {
            var (a,c,e,outside)=faces[i];
            var cross=Vector3.Cross(c-a,e-a);
            if(cross.LengthSquared()<1e-10f)continue;
            var normal=Vector3.Normalize(cross);
            facets.Add(new(a,c,e,Vector3.Dot(normal,outside)<0?-normal:normal,
                CastsShadow:transparentFaces?.Contains(i)!=true));
        }
        var solid=new Structure(facets.ToArray(),w,h,d,raisedParts:true,forwardDepth:forward,separateShadowParts:true);
        // A complete oak slab is already its own stencil. Avoid smoothing
        // the top into the apron at the last painted row in the art view.
        if(flatTop!=0 && Enumerable.Range(0,mask.Length).All(i=>
            solid.Hit(i%w,i/w,out _,out _)==(mask[i]!=0)))
        {
            solid.UsePaintedContacts();
            return solid;
        }
        var fitted=SpriteSkin.Shape(solid,mask,false,preserveSolid:!stencil,measuredContacts:compareGlass && !stencil,
            stenciledShadowGaps:stencil,compactRuns:stencil);
        if(!compareGlass)
            fitted.CopyPaintedContacts(new Structure(facets.Where(face=>face.CastsShadow).ToArray(),w,h,d),mask);
        return fitted;
    }

    void TableLeg((int Left,int Right)[] profile,int rear)
    {
        int size=profile[^1].Right-profile[^1].Left;
        int max=profile.Max(row=>row.Right);
        for(int left=profile.Min(row=>row.Left);left<max;)
        {
            int levels=Levels(left),right=left+1;
            while(right<max && Levels(right)==levels)right++;
            int Levels(int x)
            {
                int bits=0;
                for(int z=0;z<profile.Length;z++)
                    if(x>=profile[z].Left && x<profile[z].Right)bits|=1<<z;
                return bits;
            }

            for(int low=0;low<profile.Length;)
            {
                if((levels & (1<<low))==0){low++;continue;}
                int high=low+1;
                while(high<profile.Length && (levels & (1<<high))!=0)high++;
                if(high==profile.Length)
                {
                    Box(left,right,0,size,low,high);
                    Box(left,right,rear-size,rear,low,high);
                }
                else
                {
                    // The wide bands below the shaft have bevels. A full
                    // square ring would project into the narrow painted
                    // rows above and cast an extra lip at grazing angles.
                    float inset=Math.Min(size,high-low-.125f);
                    TableLegBevel(left,right,0,inset,low,high);
                    TableLegBevel(left,right,rear,rear-inset,low,high);
                }
                low=high;
            }
            left=right;
        }
    }

    void TableLegBevel(int left,int right,float edge,float inset,int low,int high)
    {
        var a=P(left,edge,high);var b=P(right,edge,high);
        var c=P(right,inset,high-Math.Abs(inset-edge));var d=P(left,inset,c.Z);
        var e=a with {Z=low};var f=b with {Z=low};
        var g=c with {Z=low};var h=d with {Z=low};
        var normal=Vector3.UnitY*Math.Sign(inset-edge);
        Quad(a,b,c,d,Vector3.UnitZ);
        Quad(e,h,g,f,-Vector3.UnitZ);
        Quad(a,e,f,b,normal);
        Quad(c,g,h,d,-normal);
        Quad(a,d,h,e,-Vector3.UnitX);
        Quad(b,f,g,c,Vector3.UnitX);
    }
}
