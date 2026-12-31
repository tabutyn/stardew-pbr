using System.Numerics;
using static System.MathF;

namespace StardewPBR;

internal enum PlantVessel { None, Bowl, Clay, TallPot, PlanterBox, Pedestal }
internal enum HouseGrowth { Sprigs, Rosette, Broadleaf, Rush, Tree, Cactus, Trailing }

internal readonly record struct IndoorPlantLayout(string Sheet,int Slot,int Width,int Height,int Rim,
    PlantVessel Vessel,HouseGrowth Growth,IndoorCactusFrames? Cactus=null)
{
    internal static IndoorPlantLayout? Match(string id,string? sheet,int columns,int x,int y,int width,int height)
    {
        var stock=Stock(id);
        return stock is { } item && columns>0 &&
            string.Equals(item.Sheet,sheet?.Replace('\\','/'),StringComparison.OrdinalIgnoreCase) &&
            x==item.Slot%columns*16 && y==item.Slot/columns*16 &&
            width==item.Width && height==item.Height?item:null;
    }

    internal static IndoorPlantLayout? Stock(string id)=>id switch
    {
        "(F)1362"=>Classic(1362,16,10,PlantVessel.Bowl,HouseGrowth.Sprigs),
        "(F)1363"=>Classic(1363,16,8,PlantVessel.Bowl,HouseGrowth.Rosette),
        "(F)1376"=>Classic(1376,32,23,PlantVessel.Bowl,HouseGrowth.Broadleaf),
        "(F)1377"=>Classic(1377,32,19,PlantVessel.TallPot,HouseGrowth.Tree),
        "(F)1378"=>Classic(1378,32,24,PlantVessel.Bowl,HouseGrowth.Rosette),
        "(F)1379"=>Classic(1379,32,24,PlantVessel.Clay,HouseGrowth.Sprigs),
        "(F)1380"=>Classic(1380,32,26,PlantVessel.Bowl,HouseGrowth.Rush),
        "(F)1381"=>Classic(1381,32,30,PlantVessel.None,HouseGrowth.Trailing),
        "(F)1382"=>Classic(1382,32,23,PlantVessel.Bowl,HouseGrowth.Sprigs),
        "(F)1383"=>Classic(1383,32,22,PlantVessel.Clay,HouseGrowth.Trailing),
        "(F)1384"=>Classic(1384,32,21,PlantVessel.TallPot,HouseGrowth.Rosette),
        "(F)1385"=>Classic(1385,32,22,PlantVessel.Bowl,HouseGrowth.Cactus),
        "(F)1386"=>Classic(1386,32,22,PlantVessel.Clay,HouseGrowth.Rush),
        "(F)1387"=>Classic(1387,32,23,PlantVessel.Bowl,HouseGrowth.Broadleaf),
        "(F)1388"=>Classic(1388,32,21,PlantVessel.TallPot,HouseGrowth.Broadleaf),
        "(F)1389"=>Classic(1389,32,23,PlantVessel.Bowl,HouseGrowth.Cactus),
        "(F)1390"=>Classic(1390,32,20,PlantVessel.Pedestal,HouseGrowth.Tree),
        "(F)1748"=>Classic(1748,32,24,PlantVessel.PlanterBox,HouseGrowth.Tree),
        "(F)984"=>Classic(984,48,39,PlantVessel.Bowl,HouseGrowth.Cactus),
        "(F)PlasticPlant"=>new("TileSheets/joja_furniture",56,16,16,7,PlantVessel.Bowl,HouseGrowth.Rosette),
        "(F)LeafyPlant"=>new("TileSheets/wizard_furniture",95,16,32,22,PlantVessel.Bowl,HouseGrowth.Tree),
        "(F)JunimoPlant"=>new("TileSheets/junimo_furniture",119,32,32,25,PlantVessel.PlanterBox,HouseGrowth.Rush),
        "(F)RetroPlant"=>new("TileSheets/retro_furniture",77,16,32,16,PlantVessel.PlanterBox,HouseGrowth.Sprigs),
        "(F)TallHousePlant"=>Modern(78,16,48,35,PlantVessel.Clay,HouseGrowth.Tree),
        "(F)CornPlant"=>Modern(79,16,48,34,PlantVessel.Clay,HouseGrowth.Rush),
        "(F)FancyTree1"=>Modern(182,32,48,35,PlantVessel.PlanterBox,HouseGrowth.Broadleaf),
        "(F)FancyTree2"=>Modern(221,32,48,35,PlantVessel.PlanterBox,HouseGrowth.Tree),
        "(F)FancyTree3"=>Modern(260,32,48,37,PlantVessel.Bowl,HouseGrowth.Broadleaf),
        "(F)FancyHousePlant3"=>Modern(262,16,32,22,PlantVessel.Bowl,HouseGrowth.Broadleaf),
        "(F)FancyHousePlant1"=>Modern(263,16,32,20,PlantVessel.TallPot,HouseGrowth.Sprigs),
        "(F)FancyHousePlant2"=>Modern(264,16,32,19,PlantVessel.PlanterBox,HouseGrowth.Tree),
        "(F)FancyHousePlant4"=>Modern(269,16,32,17,PlantVessel.TallPot,HouseGrowth.Cactus),
        "(F)FancyHousePlant5"=>Modern(270,16,32,20,PlantVessel.TallPot,HouseGrowth.Rosette),
        _=>null
    };

    static IndoorPlantLayout Classic(int slot,int height,int rim,PlantVessel pot,HouseGrowth growth)=>
        new("TileSheets/furniture",slot,16,height,rim,pot,growth);
    static IndoorPlantLayout Modern(int slot,int width,int height,int rim,PlantVessel pot,HouseGrowth growth)=>
        new("TileSheets/furniture_3",slot,width,height,rim,pot,growth);
}

internal static class IndoorPlantGeometry
{
    internal static bool Solid(uint ink)=>ink>>24>=128;

    internal static PropShape? Placeable(IndoorPlantLayout layout,ReadOnlySpan<uint> pixels)
    {
        var art=new Cutout(layout.Width/2,layout.Height,layout.Width,layout.Height);
        var mask=new byte[pixels.Length];
        for(int i=0;i<pixels.Length;i++)
        {
            if(!Solid(pixels[i]))continue;
            art.Paint(i%layout.Width,i/layout.Width,pixels[i]);
            mask[i]=1;
        }
        if(art.Top==0)return null;
        var mesh=Fit(layout,mask);
        var sprite=new Sprite(Kind.Furniture,0,0,layout.Width,layout.Height,layout.Height,16,Design.FurniturePlant);
        return new(art,new Proxy(sprite,Form.Shrub,layout.Height,mesh.RearDepth,mesh),foliage:true,ownPaint:true);
    }

    internal static Structure Fit(IndoorPlantLayout layout,byte[] mask)
    {
        int w=layout.Width,h=layout.Height;
        int first=Array.FindIndex(mask,p=>p!=0),last=Array.FindLastIndex(mask,p=>p!=0);
        int top=first/w,toe=last/w;
        int rim=Math.Clamp(layout.Rim,top+1,Math.Max(top+1,toe-1));
        var faces=new List<Facet>();
        float shootWidth=w*.36f;
        int left=w,right=0;
        // The lower lip and base determine vessel girth. Upper foliage
        // may hang outside both sides of a much smaller pot.
        for(int y=Math.Min(toe,rim+2);y<=toe;y++)
        for(int x=0;x<w;x++)
        {
            if(mask[y*w+x]==0)continue;
            left=Math.Min(left,x);
            right=Math.Max(right,x+1);
        }
        float cx=(left+right)*.5f,span=Math.Max(2,right-left),potWidth=span*.47f;
        float potDepth=potWidth*(layout.Vessel==PlantVessel.PlanterBox?.61f:.77f);
        float rise=layout.Vessel==PlantVessel.None?0:Math.Max(2,(toe-rim+.5f)*.81f);
        // A floor plant gets one tile of depth, even under a Front
        // layer. The last painted row is the near edge of the vessel,
        // not its axis. Aim the shoots from the seated pot.
        var foot=new Vector3(cx,Min(toe+.22f-h,-potDepth),0);
        var soil=foot+Vector3.UnitZ*(rise*.85f);
        float stem=layout.Growth switch
        {
            HouseGrowth.Tree=>span*.12f,
            HouseGrowth.Cactus=>span*(layout.Cactus?.Body%8 is 2 or 4 ? .108f : .15f),
            HouseGrowth.Trailing=>span*.062f,
            _=>span*.071f
        };
        stem=Math.Max(.42f,stem);
        float above=Max(3,(rim-top)*.83f);
        var crown=Target(.5f,.12f,.37f);
        var joint=Vector3.Lerp(soil,crown,.57f);
        Pot();
        switch(layout.Growth)
        {
            case HouseGrowth.Cactus when layout.Cactus is { } styled:StyledCactus(styled);break;
            case HouseGrowth.Cactus:Cactus();break;
            case HouseGrowth.Tree:Branches();break;
            case HouseGrowth.Sprigs:Sprigs();break;
            case HouseGrowth.Rush:Rush();break;
            case HouseGrowth.Trailing:Trailing();break;
            default:Leaves(layout.Growth==HouseGrowth.Broadleaf);break;
        }
        PlantGeometry.Seat(faces);
        // Broad leaves may reach beyond the rim. Use any spare space at
        // the back of the tile before allowing a canopy to overhang it.
        float near=0,back=0;
        foreach(var f in faces)
        {
            near=Max(near,Max(f.A.Y,Max(f.B.Y,f.C.Y)));
            back=Min(back,Min(f.A.Y,Min(f.B.Y,f.C.Y)));
        }
        float inset=Min(near,16+back);
        if(inset>0)
        {
            var shift=Vector3.UnitY*inset;
            for(int i=0;i<faces.Count;i++)
            {
                var f=faces[i];
                faces[i]=f with {A=f.A-shift,B=f.B-shift,C=f.C-shift};
            }
        }
        return PlantGeometry.Stencil(faces,w,h,mask,.125f,separateShadowParts:true,physicalStencil:layout.Slot==1376);

        // Follow the painted row from the soil's real vertical axis.
        // Vary shoot depth around that axis without changing projection.
        Vector3 Target(float u,float v,float depth)
        {
            float row=top+(rim-top)*v-h;
            return ArtCamera.Surface(cx+(u-.5f)*2*shootWidth,row,Max(.3f,soil.Y+depth-row));
        }

        static Vector3 ShiftDepth(Vector3 point,float distance)=>point+new Vector3(0,distance,distance);

        void Pot()
        {
            if(rise==0)return;
            bool box=layout.Vessel==PlantVessel.PlanterBox;
            int sides=box?4:20;
            void RingBody(params PickupVessel.Ring[] rings)=>
                PickupVessel.Turn(faces,foot,potWidth,potDepth,sides,box,rings);
            switch(layout.Vessel)
            {
                case PlantVessel.Bowl:
                    RingBody(new(0,.58f),new(rise*.24f,.80f),new(rise*.70f,.98f),
                        new(rise*.89f,1),new(rise,.94f));
                    break;
                case PlantVessel.PlanterBox:
                    RingBody(new(0,.86f),new(rise*.13f,.93f),new(rise*.84f,.97f),
                        new(rise*.92f,1),new(rise,1));
                    break;
                case PlantVessel.Pedestal:
                    RingBody(new(0,.91f),new(rise*.16f,.93f),new(rise*.26f,.54f),
                        new(rise*.61f,.68f),new(rise*.92f,1),new(rise,.97f));
                    break;
                default:
                    float baseWidth=layout.Vessel==PlantVessel.TallPot?.77f:.59f;
                    RingBody(new(0,baseWidth),new(rise*.13f,baseWidth+.08f),
                        new(rise*.83f,.88f),new(rise*.86f,1),new(rise,1));
                    break;
            }
        }

        void Stalk(Vector3 a,Vector3 b,float r,float tip)=>
            PlantGeometry.Stem(faces,a,b,Max(.20f,r),Max(.12f,tip));
        void Leaf(Vector3 a,Vector3 b,float width,float arch)
        {
            width=Max(.40f,width);
            PlantGeometry.Blade(faces,a,b,width,arch);
            // The tapered leaf envelope follows the rib. It gives the
            // blade a rounded cross-section in side view without filling
            // the openings between separately oriented leaves.
            var start=Vector3.Lerp(a,b,.23f)+Vector3.UnitZ*(arch*.40f);
            var end=Vector3.Lerp(a,b,.89f)+Vector3.UnitZ*(arch*.19f);
            float length=Vector3.Distance(start,end);
            if(length>.20f)
                PickupVessel.Bottle(faces,start,end,width*.80f,width*.31f,
                    new(0,.36f),new(length*.37f,1),new(length*.78f,.64f),new(length,.18f));
        }
        void Root()
        {
            Stalk(soil,joint,stem,stem*.77f);
            Stalk(joint,crown,stem*.77f,stem*.44f);
        }

        void Leaves(bool broad)
        {
            Root();
            for(int i=0;i<7;i++)
            {
                float t=i/6f;
                var node=Vector3.Lerp(soil,crown,.31f+t*.56f);
                float u=i%2==0?.03f+t*.18f:.97f-t*.13f;
                var tip=Target(u,.11f+(1-t)*(broad?.91f:.60f),i%3==0?1.75f:.4f);
                float depth=(i%3-1)*shootWidth*(broad?.72f:.52f);
                tip=ShiftDepth(tip,depth);
                Leaf(node,tip,shootWidth*(broad?.27f:.19f),broad?1.37f:.91f);
            }
            Leaf(joint,Target(.52f,.01f,1.1f),shootWidth*.16f,1.0f);
        }

        void Branches()
        {
            Root();
            for(int i=0;i<7;i++)
            {
                float a=i*Tau/7;
                var node=Vector3.Lerp(soil,crown,.56f+(i%3)*.15f);
                var leaf=Target(.5f+Cos(a)*.48f,.10f+(i%3)*.23f,Sin(a)*1.31f);
                leaf=ShiftDepth(leaf,Sin(a)*shootWidth*.53f);
                var elbow=Vector3.Lerp(node,leaf,.54f)+Vector3.UnitZ*.65f;
                Stalk(node,elbow,stem*.49f,stem*.31f);
                Leaf(elbow,leaf,shootWidth*.16f,1.11f);
                PlantGeometry.Lobe(faces,leaf+new Vector3(0,0,.29f),
                    new(shootWidth*.29f,shootWidth*.25f,Max(.8f,above*.102f)));
            }
        }

        void Cactus()
        {
            Stalk(soil,joint,stem,stem*.94f);
            Stalk(joint,crown,stem*.94f,stem*.67f);
            PlantGeometry.Lobe(faces,crown,new(stem*.69f,stem*.69f,stem*.72f));
            for(int side=-1;side<=1;side+=2)
            {
                var elbow=joint+new Vector3(side*shootWidth*.48f,side*.53f,above*.05f);
                var tip=elbow+new Vector3(side*shootWidth*.12f,.25f,above*.27f);
                Stalk(joint,elbow,stem*.62f,stem*.51f);
                Stalk(elbow,tip,stem*.51f,stem*.41f);
                PlantGeometry.Lobe(faces,tip,new(stem*.42f,stem*.42f,stem*.49f));
            }
        }

        void StyledCactus(IndoorCactusFrames frames)
        {
            var head=Target(.5f,.19f,.12f);
            var trunk=Vector3.Lerp(soil,head,.60f);
            Stalk(soil,trunk,stem,stem*.97f);
            Stalk(trunk,head,stem*.97f,stem*.79f);
            PlantGeometry.Lobe(faces,head,new(stem*.93f,stem*.91f,stem*1.04f));

            // Inspect just the middle of the native body for lateral
            // arms. The painted pot and crown do not seed an arm.
            for(int side=-1;side<=1;side+=2)
            {
                int outer=-1,upper=rim;
                float extent=stem*1.66f;
                for(int row=17;row<rim-1;row++)
                for(int x=0;x<w;x++)
                {
                    float distance=(x+.5f-cx)*side;
                    if(distance<extent || mask[row*w+x]==0)continue;
                    extent=distance;outer=x;upper=row;
                }
                if(outer<0)continue;
                var tip=ArtCamera.Surface(outer+.5f,upper+.5f-h,Max(.3f,soil.Y-upper-.5f+h+side*.45f));
                var origin=soil+new Vector3(side*stem*.62f,side*.31f,Max(0,tip.Z-soil.Z)*.60f);
                var bend=Vector3.Lerp(origin,tip,.70f)-Vector3.UnitZ*(above*.09f);
                Stalk(origin,bend,stem*.63f,stem*.55f);
                Stalk(bend,tip,stem*.55f,stem*.41f);
                PlantGeometry.Lobe(faces,tip,new(stem*.45f,stem*.45f,stem*.55f));
            }

            var accent=Target(.51f,.04f,.29f);
            if(frames.Crown is 1 or 5 or 9 or 10)
            {
                Stalk(head,accent,stem*.38f,stem*.22f);
                PlantGeometry.Lobe(faces,accent,new(stem*.78f,stem*.68f,stem*.55f));
                for(int i=0;i<4;i++)
                {
                    float a=i*Tau/4;
                    PlantGeometry.Lobe(faces,accent+new Vector3(Cos(a),Sin(a),.13f)*stem*.70f,
                        new(stem*.41f,stem*.36f,stem*.39f));
                }
            }
            else
            {
                var cap=Vector3.Lerp(head,accent,.72f);
                Stalk(head,cap,stem*.66f,stem*.49f);
                PlantGeometry.Lobe(faces,cap,new(stem*.76f,stem*.59f,stem*.72f));
            }
        }

        void Sprigs()
        {
            for(int i=0;i<5;i++)
            {
                float u=.10f+i*.195f;
                var tip=Target(u,.05f+Abs(i-2)*.15f,(i%2)*1.24f);
                tip=ShiftDepth(tip,(i%2*2-1)*shootWidth*.36f);
                var fork=Vector3.Lerp(soil,tip,.54f);
                Stalk(soil,fork,stem*.58f,stem*.42f);
                Stalk(fork,tip,stem*.42f,stem*.28f);
                Leaf(fork,Vector3.Lerp(fork,tip,.76f)+new Vector3((i%2*2-1)*shootWidth*.31f,.38f,.12f),
                    shootWidth*.10f,.55f);
                PlantGeometry.Lobe(faces,tip,new(shootWidth*.21f,shootWidth*.17f,shootWidth*.17f));
                for(int petal=0;petal<4;petal++)
                {
                    float angle=petal*Tau/4;
                    var center=tip+new Vector3(Cos(angle),Sin(angle),.13f)*(shootWidth*.23f);
                    PlantGeometry.Lobe(faces,center,new(shootWidth*.13f,shootWidth*.12f,shootWidth*.11f));
                }
            }
        }

        void Rush()
        {
            int count=w>=32?9:6;
            for(int i=0;i<count;i++)
            {
                float u=(i+.7f)/(count+.35f);
                var root=soil+new Vector3((u-.5f)*potWidth*1.60f,(i%3-1)*potDepth*.41f,0);
                var tip=Target(u,.16f+i%3*.24f,.52f+1.16f*(i%2));
                tip=ShiftDepth(tip,(i%3-1)*shootWidth*.35f);
                Stalk(root,Vector3.Lerp(root,tip,.57f),stem*.65f,stem*.39f);
                Leaf(root,tip,shootWidth*.12f,1.04f);
            }
        }

        void Trailing()
        {
            Root();
            for(int side=-1;side<=1;side+=2)
            {
                var hub=Vector3.Lerp(joint,crown,.59f)+new Vector3(side*shootWidth*.45f,side*.72f,-.15f);
                Stalk(joint,hub,stem*.67f,stem*.51f);
                var tip=Target(.5f+side*.47f,.98f,0);
                var end=Vector3.Lerp(hub,tip,.60f)+new Vector3(side*.35f,-side*.90f,-1.5f);
                Stalk(hub,end,stem*.53f,stem*.39f);
                Leaf(hub,end,shootWidth*.18f,1.12f);
                Leaf(end,tip,shootWidth*.12f,.54f);
                Leaf(hub,Target(.5f+side*.42f,.22f,.65f),shootWidth*.16f,.89f);
            }
        }
    }
}
