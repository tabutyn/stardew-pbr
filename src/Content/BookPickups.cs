using System.Numerics;
using Ring = StardewPBR.PickupVessel.Ring;
using static System.MathF;

namespace StardewPBR;

internal static class BookPickups
{
    internal static ForageForm Frame(int slot)=>slot switch
    {
        79=>ForageForm.SecretNote,102=>ForageForm.LostBook,842=>ForageForm.JournalScrap,
        _=>ForageForm.None
    };

    // These are object covers on the second sheet. The title must match
    // the registered asset as well as the exact source rectangle.
    internal static (int Slot,ForageForm Form) Modern(string? id)=>id switch
    {
        "(O)PurpleBook"=>(89,ForageForm.OrnateBook),
        "(O)SkillBook_0"=>(90,ForageForm.FieldJournal),
        "(O)SkillBook_2"=>(91,ForageForm.FieldJournal),
        "(O)SkillBook_1"=>(92,ForageForm.FieldJournal),
        "(O)SkillBook_3"=>(93,ForageForm.FieldJournal),
        "(O)SkillBook_4"=>(94,ForageForm.FieldJournal),
        "(O)Book_Trash"=>(102,ForageForm.Guidebook),
        "(O)Book_Crabbing"=>(103,ForageForm.Guidebook),
        "(O)Book_Bombs"=>(104,ForageForm.Guidebook),
        "(O)Book_Roe"=>(105,ForageForm.OrnateBook),
        "(O)Book_WildSeeds"=>(106,ForageForm.Guidebook),
        "(O)Book_Woodcutting"=>(107,ForageForm.Guidebook),
        "(O)Book_Defense"=>(108,ForageForm.ReferenceBook),
        "(O)Book_Friendship"=>(109,ForageForm.Guidebook),
        "(O)Book_Void"=>(110,ForageForm.OrnateBook),
        "(O)Book_Speed"=>(111,ForageForm.Guidebook),
        "(O)Book_Marlon"=>(112,ForageForm.ReferenceBook),
        "(O)Book_PriceCatalogue"=>(114,ForageForm.ReferenceBook),
        "(O)Book_QueenOfSauce"=>(115,ForageForm.ReferenceBook),
        "(O)Book_Diamonds"=>(116,ForageForm.OrnateBook),
        "(O)Book_Mystery"=>(117,ForageForm.OrnateBook),
        "(O)Book_AnimalCatalogue"=>(118,ForageForm.ReferenceBook),
        "(O)Book_Speed2"=>(119,ForageForm.Guidebook),
        "(O)Book_Artifact"=>(140,ForageForm.ReferenceBook),
        "(O)Book_Horse"=>(141,ForageForm.Guidebook),
        "(O)Book_Grass"=>(145,ForageForm.FieldJournal),
        _=>(-1,ForageForm.None)
    };

    readonly record struct Binding(float HalfWidth,float HalfDepth,float Spine,float Thick,float Yaw,float Board);

    static Binding Cover(ForageForm form)=>form switch
    {
        ForageForm.LostBook=>new(6.13f,4.85f,1.25f,3.29f,-.17f,.48f),
        ForageForm.FieldJournal=>new(5.92f,4.37f,.76f,1.70f,.02f,.24f),
        ForageForm.ReferenceBook=>new(6.41f,4.71f,1.13f,3.33f,-.03f,.45f),
        ForageForm.OrnateBook=>new(6.27f,4.65f,1.02f,2.72f,.01f,.49f),
        _=>new(6.01f,4.46f,.91f,2.20f,0,.36f)
    };

    internal static Structure Build(ForageForm art,int width,int height,int left,int top,byte[] mask,bool mirror)
    {
        var faces=new List<Facet>();
        Vector3 At(float x,float row,float z)=>ArtCamera.Surface(x-left,row-top-height,z);
        if(art is ForageForm.SecretNote or ForageForm.JournalScrap)
        {
            bool scrap=art==ForageForm.JournalScrap;
            Vector3[] edge=scrap
                ?new[]{At(3.46f,2.83f,.38f),At(12.73f,3.34f,.65f),At(14.21f,10.60f,.29f),
                    At(11.79f,13.18f,.32f),At(5.56f,14.48f,.58f),At(2.94f,12.89f,.38f),At(2.36f,6.22f,.22f)}
                :new[]{At(2.89f,2.0f,.83f),At(13.97f,2.42f,.62f),At(13.25f,6.54f,.44f),
                    At(13.81f,13.14f,.29f),At(11.95f,14.93f,.69f),At(2.69f,14.12f,.47f),At(3.47f,10.33f,.36f)};
            var center=At(8.11f,8.57f,scrap?.86f:.68f);
            for(int i=0;i<edge.Length;i++)
                PickupVessel.ThinTriangle(faces,center,edge[i],edge[(i+1)%edge.Length],scrap?.15f:.18f);
            if(!scrap)PickupVessel.ThinTriangle(faces,edge[0],edge[1],At(7.85f,4.90f,.96f),.16f);
        }
        else
        {
            var cover=Cover(art);
            var foot=At(8.14f,12.25f,0);
            var xAxis=new Vector3(Cos(cover.Yaw),Sin(cover.Yaw),0);
            var yAxis=new Vector3(-xAxis.Y,xAxis.X,0);
            Vector3 P(float x,float y,float z)=>foot+xAxis*x+yAxis*y+Vector3.UnitZ*z;

            Board(cover.HalfWidth,cover.HalfDepth,0,cover.Board,.55f);
            Board(cover.HalfWidth-.32f,cover.HalfDepth-.29f,cover.Board*.89f,
                cover.Thick-cover.Board*.88f,.38f);
            Board(cover.HalfWidth,cover.HalfDepth,cover.Thick-cover.Board,cover.Thick,.57f);

            // The sewn edge rounds away from the page block. The same
            // spine continues through the bottom and top boards.
            var a=P(-cover.HalfWidth+.32f,-cover.HalfDepth+.30f,cover.Thick*.50f);
            var b=P(-cover.HalfWidth+.32f,cover.HalfDepth-.30f,cover.Thick*.50f);
            float length=Vector3.Distance(a,b);
            PickupVessel.Bottle(faces,a,b,cover.Spine,cover.Thick*.48f,
                new Ring(0,.83f),new Ring(.43f,1),new Ring(length-.43f,1),new Ring(length,.88f));
            if(art is ForageForm.LostBook or ForageForm.ReferenceBook)
            {
                var bookmark=P(cover.HalfWidth-.38f,-cover.HalfDepth+.06f,cover.Thick*.68f);
                PickupVessel.ThinTriangle(faces,bookmark,P(cover.HalfWidth+.22f,-cover.HalfDepth+.01f,cover.Thick*.68f),
                    P(cover.HalfWidth+.61f,-cover.HalfDepth-.72f,cover.Thick*.39f),.19f);
            }

            void Board(float w,float d,float bottom,float topZ,float clip)
            {
                Vector2[] edges={new(w,d-clip),new(w-clip,d),new(-w+clip,d),new(-w,d-clip),
                    new(-w,-d+clip),new(-w+clip,-d),new(w-clip,-d),new(w,-d+clip)};
                for(int i=0;i<edges.Length;i++)
                {
                    var e=edges[i];var next=edges[(i+1)%edges.Length];
                    var p=P(e.X,e.Y,bottom);var q=P(next.X,next.Y,bottom);
                    var r=P(next.X,next.Y,topZ);var s=P(e.X,e.Y,topZ);
                    SpriteProfiles.Quad(faces,p,q,r,s);
                    PickupVessel.Cap(faces,P(0,0,bottom),q,p);
                    PickupVessel.Cap(faces,P(0,0,topZ),s,r);
                }
            }
        }
        PlantGeometry.Seat(faces);
        if(mirror)PlantGeometry.Mirror(faces,16-2*left);
        return PlantGeometry.Stencil(faces,width,height,mask,minimumHeight:.125f,separateShadowParts:true);
    }
}
