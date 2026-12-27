using System.Numerics;

namespace StardewPBR;

internal sealed partial class Builder
{
    internal static bool FurnitureModel(Design shape)=>
        shape is (>=Design.FurnitureSeat and <=Design.FurniturePanel) or Design.StoneFireplace || TableModel(shape) || WoodSeatModel(shape) || StoolModel(shape) || FixedChairModel(shape) || OutdoorSeatModel(shape) || PaddedChairModel(shape) || OrnateChairModel(shape) || GardenChairModel(shape);

    internal static Structure? FitMeasuredFurniture(Sprite sprite,Structure template,byte[] mask,Cutout? art=null)=>
        GardenChairModel(sprite.Design) && art!=null?FitGardenChair(sprite,template,mask,art):
        OrnateChairModel(sprite.Design)?FitOrnateChair(sprite.Design,sprite.Turn,template,mask):
        PaddedChairModel(sprite.Design)?FitPaddedChair(sprite.Design,sprite.Turn,template,mask):
        OutdoorSeatModel(sprite.Design)?FitOutdoorSeat(sprite.Design,sprite.Turn,template,mask):
        FixedChairModel(sprite.Design)?FitFixedChair(sprite.Design,sprite.Turn,template,mask):
        StoolModel(sprite.Design)?FitStool(sprite.Design,sprite.Turn,template,mask):
        WoodSeatModel(sprite.Design)?FitWoodSeat(sprite.Design,sprite.Turn,template,mask):
        FitTable(sprite.Design,template,mask);

    void FurnitureGeometry(Design shape,int turn)
    {
        switch(shape)
        {
            case Design.FurnitureSeat: case Design.FurnitureSlatChair: case Design.FurnitureSlatBench:
            case Design.FurnitureMahoganyChair: case Design.FurnitureMahoganyBench:
            case Design.FurnitureDinerChair: case Design.FurnitureMetalChair:
            case Design.FurnitureLawnChair: case Design.FurnitureModernBench:
            case >=Design.FurnitureCountryChair and <=Design.FurnitureJojaChair:
            case >=Design.FurnitureDarkThrone and <=Design.FurnitureWizardChair:
            case >=Design.FurnitureTropicalChair and <=Design.FurnitureJunimoChair:
            case Design.FurnitureOfficeChair: case Design.FurnitureOfficeStool:
            case Design.FurnitureWoodStool: case Design.FurnitureMetalStool: case Design.FurnitureJojaStool:
            case Design.FurnitureJunimoStool: case Design.FurnitureRetroStool: case Design.FurnitureWizardStool:
                FurnitureLegs(8,10,7,6,28);
                Box(2,98,4,90,28,35);
                Box(9,16,82,93,30,75);
                Box(84,91,82,93,30,75);
                Box(10,90,82,94,62,79);
                break;
            case Design.FurnitureSofa:
                FurnitureLegs(8,12,9,9,11);
                Box(2,98,5,94,11,29);
                Eaves(8,89,6,(9,35),(91,35));
                Box(3,15,7,92,28,49);
                Box(85,97,7,92,28,49);
                Across(7,93,27,(73,45),(85,73),(94,70));
                break;
            case Design.FurnitureTable:
            case Design.FurniturePlankTable: case Design.FurnitureEndTable:
            case Design.FurnitureCoffeeTable: case Design.FurnitureDiningTable: case Design.FurnitureSteelDiningTable:
            case Design.FurniturePubTable: case Design.FurnitureLuxuryTable:
            case Design.FurnitureTeaTable: case Design.FurnitureMahoganyTeaTable:
                FurnitureLegs(7,9,8,7,49);
                Box(7,93,9,91,41,50);
                Box(0,100,0,100,50,57);
                break;
            case Design.FurnitureCabinet:
                Box(4,96,3,97,0,9);
                Box(7,93,6,96,9,86);
                Box(2,98,2,98,86,91);
                break;
            case Design.FurnitureBed:
                FurnitureLegs(7,8,9,9,15);
                Box(2,98,4,96,15,21);
                Box(5,95,7,92,21,35);
                Box(8,92,66,87,35,42);
                Box(2,98,88,96,8,66);
                break;
            case Design.FurnitureTank:
                Box(2,98,3,98,0,21);
                Box(4,96,5,94,21,72);
                Box(0,100,0,99,72,77);
                break;
            case Design.StoneFireplace:
                // The native stone frame widens below the chimney. The
                // mantel has a projecting top and a recessed underside.
                Box(0,100,0,100,0,7);
                Box(0,23,14,100,7,61);
                Box(77,100,14,100,7,61);
                Box(23,77,79,100,7,66);
                Eaves(16,78,6,(14,54),(24,61),(37,66),(63,66),(76,61),(86,54));
                Box(3,97,10,100,59,64);
                Box(0,100,0,100,64,69);
                Box(19,81,51,100,69,100);
                break;
            case Design.FurnitureHearth:
                Box(1,99,2,96,0,10);
                Box(6,28,9,91,10,55);
                Box(72,94,9,91,10,55);
                Box(28,72,63,91,10,58);
                Box(0,100,4,96,54,63);
                Roof(39,83,62,(17,70),(29,100),(71,100),(83,70));
                break;
            case Design.FurniturePlant:
                Turn(50,44,46,43,12,(0,.66f),(8,.76f),(31,1),(35,1));
                Turn(52,48,27,32,10,(29,.58f),(54,.94f),(84,1),(100,.51f));
                break;
            case Design.FurniturePanel:
                Box(0,100,35,65,0,85);
                break;
        }

        if(turn==0)return;
        var pivot=new Vector3(50,-50,0);
        for(int i=0;i<faces.Count;i++)
        {
            var (a,b,c,n)=faces[i];
            faces[i]=(Rotate(a-pivot)+pivot,Rotate(b-pivot)+pivot,Rotate(c-pivot)+pivot,Rotate(n));
        }
        Vector3 Rotate(Vector3 v)=>turn switch
        {
            1=>new(v.Y,-v.X,v.Z),
            2=>new(-v.X,-v.Y,v.Z),
            _=>new(-v.Y,v.X,v.Z)
        };
    }

    void FurnitureVolume(int width,int height,int depth,Func<int,int,int,bool> solid,bool exterior=false)
    {
        var cells=new bool[width*height*depth];
        int At(int x,int d,int z)=>(z*depth+d)*width+x;
        for(int z=0;z<height;z++)
        for(int d=0;d<depth;d++)
        for(int x=0;x<width;x++)cells[At(x,d,z)]=solid(x,d,z);

        if(exterior)
        {
            FurnitureSurface(width,height,depth,cells);
            return;
        }

        // Coalesce native silhouette cuts into a few axis-aligned
        // solids. A drawer line or paint texture adds no mesh ridges.
        for(int z=0;z<height;z++)
        for(int d=0;d<depth;d++)
        for(int x=0;x<width;)
        {
            if(!cells[At(x,d,z)]){x++;continue;}
            int right=x+1,back=d+1,top=z+1;
            while(right<width && cells[At(right,d,z)])right++;
            while(back<depth && Row(back,z))back++;
            while(top<height && Layer(top))top++;
            for(int k=z;k<top;k++)
            for(int y=d;y<back;y++)Array.Fill(cells,false,At(x,y,k),right-x);
            Box(x,right,d,back,z,top);

            bool Row(int y,int level)
            {
                for(int u=x;u<right;u++)if(!cells[At(u,y,level)])return false;
                return true;
            }
            bool Layer(int level)
            {
                for(int y=d;y<back;y++)if(!Row(y,level))return false;
                return true;
            }
            x=right;
        }
    }

    void FurnitureSurface(int width,int height,int depth,bool[] cells)
    {
        bool Has(int x,int d,int z)=>(uint)x<width && (uint)d<depth && (uint)z<height &&
            cells[(z*depth+d)*width+x];
        for(int axis=0;axis<3;axis++)
        {
            int cuts=axis==0?width:axis==1?depth:height;
            int w=axis==0?depth:width,h=axis==2?depth:height;
            var panel=new sbyte[w*h];
            bool Occupied(int k,int u,int v)=>axis switch
            {
                0=>Has(k,u,v),1=>Has(u,k,v),_=>Has(u,v,k)
            };
            Vector3 Corner(int k,int u,int v)=>axis switch
            {
                0=>P(k,u,v),1=>P(u,k,v),_=>P(u,v,k)
            };
            Vector3 outside=axis switch {0=>Vector3.UnitX,1=>-Vector3.UnitY,_=>Vector3.UnitZ};
            for(int k=0;k<=cuts;k++)
            {
                for(int v=0;v<h;v++)
                for(int u=0;u<w;u++)
                    panel[v*w+u]=(sbyte)((Occupied(k-1,u,v)?1:0)-(Occupied(k,u,v)?1:0));
                for(int v=0;v<h;v++)
                for(int u=0;u<w;)
                {
                    sbyte face=panel[v*w+u];
                    if(face==0){u++;continue;}
                    int right=u+1,bottom=v+1;
                    while(right<w && panel[v*w+right]==face)right++;
                    while(bottom<h && Matches(bottom))bottom++;
                    for(int y=v;y<bottom;y++)Array.Clear(panel,y*w+u,right-u);
                    Quad(Corner(k,u,v),Corner(k,right,v),Corner(k,right,bottom),Corner(k,u,bottom),outside*face);
                    u=right;

                    bool Matches(int row)
                    {
                        for(int x=u;x<right;x++)if(panel[row*w+x]!=face)return false;
                        return true;
                    }
                }
            }
        }
    }

    void FurnitureLegs(float insetX,float insetY,float width,float length,float height)
    {
        for(int v=0;v<2;v++)
        for(int u=0;u<2;u++)
        {
            float x=u==0?insetX:100-insetX-width;
            float y=v==0?insetY:100-insetY-length;
            Box(x,x+width,y,y+length,0,height);
        }
    }
}
