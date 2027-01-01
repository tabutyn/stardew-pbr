using System.Numerics;

namespace StardewPBR;

internal static class MenuReliefChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var splash=TitleShot.Frame(true,4000,2000,true,false);
        var white=TitleShot.Frame(false,2000,2000,true,false);
        var flight=TitleShot.Frame(false,1000,2000,true,false);
        check(splash.Focus==0 && splash.Allows(MenuLayer.Publisher) && !splash.Allows(MenuLayer.Bird) &&
            !white.Allows(MenuLayer.Bird) && white.Visibility==0,"publisher and white hold hide background normals");
        check(flight.Focus==-300 && flight.Visibility==.5f && flight.Allows(MenuLayer.Bird) &&
            TitleShot.Frame(false,0,2000,true,true).Focus==0 && TitleShot.Frame(false,0,2000,false,false).Focus==null,
            "intro follows the fading flight, then the title, and releases focus outside these shots");
        check(!default(TitleShot).UseLens && !TitleShot.Frame(false,0,0,true,true).UseLens &&
            flight.UseLens && splash.UseLens,"in-game hover text and interactive title menus stay sharp after the world lens");
        // Two adjacent expressions with a transparent hole. Exercise
        // MonoGame's inset UVs at the same 4x scale as a dialogue box.
        var faces=new uint[128*64];
        for(int y=0;y<64;y++)for(int x=0;x<64;x++)
        {
            faces[y*128+x]=0xff123456;
            if(x>=8 && x<56 && y>=4 && y<60 && !(x==20 && y==28))
                faces[y*128+x+64]=x==30 && y<40?0xff303030:0xff80b8d8;
        }
        var face=new PortraitMesh(faces,128,64,0,64,64);
        var portrait=new MenuRelief(256,256,true);
        var pose=new MenuSprite(faces,128,64,Vector2.Zero,new(256,0),new(0,256),
            new(64.001f,.001f),new(63.998f,63.998f),1,MenuLayer.Icon);
        portrait.Stamp(pose,face);
        var left=portrait.Cells[128*256+36];
        var center=portrait.Cells[128*256+128];
        check(face.Indices.Length==6*(48*56-1) && face.Heights.Length==65*65 &&
            portrait.Cells.Count(c=>c.Portrait)==16*(48*56-1) && !portrait.Cells[112*256+80].Portrait,
            "dialogue relief uses two indexed triangles per opaque texel and respects silhouette holes");
        check(center.Depth>left.Depth && left.Normal.X<-.1f && center.Material.Metal==0 &&
            portrait.Cells.Where(c=>c.Portrait).All(c=>Math.Abs(c.Normal.LengthSquared()-1)<.0001f),
            "portrait height and unit normals follow the curved opaque silhouette");
        Array.Fill(faces,0xffffffff,0,64);
        var isolated=new PortraitMesh(faces,128,64,0,64,64);
        check(isolated.Heights.SequenceEqual(face.Heights) && isolated.Normals.SequenceEqual(face.Normals) &&
            face.Sample(64+29,31).Normal.X>.1f,"painted detail affects depth without importing another expression");
        portrait.Clear();
        portrait.Stamp(pose with {Uv=new(127.999f,.001f),Span=new(-63.998f,63.998f),Clip=new(0,40,256,256)},face);
        var flip=portrait.Cells[128*256+219];
        check(Math.Abs(left.Normal.X+flip.Normal.X)<.001f && Math.Abs(left.Depth-flip.Depth)<.001f &&
            !portrait.Cells[25*256+128].Portrait,"portrait normals mirror with the sprite and respect UI clipping");
        var key=MenuRelief.Light(left,new(-80,0),256);
        var shade=MenuRelief.Light(left,new(80,0),256);
        check(key.Scale+key.Shine>shade.Scale+shade.Shine+.08f,"dialogue light reveals relief from different sides");
        portrait.Stamp(pose with {Layer=MenuLayer.Ink});
        check(MenuRelief.Light(portrait.Cells[128*256+219],new(0,0),256)==(1,0),
            "later dialogue ink masks portrait lighting");

        var field=new MenuRelief(33,17);
        var atlas=new uint[64];
        for(int y=0;y<8;y++)
        for(int x=0;x<8;x++)atlas[y*8+x]=x<3?0xff404040:0xffcccccc;
        MenuSprite Layer(MenuLayer layer,Vector2 at,Vector2 size)=>new(atlas,8,8,
            at,new(size.X,0),new(0,size.Y),Vector2.Zero,new(8,8),1,layer);
        field.Stamp(Layer(MenuLayer.Backdrop,Vector2.Zero,new(33,17)));
        field.Stamp(Layer(MenuLayer.Panel,new(4,4),new(16,8)));
        field.Stamp(Layer(MenuLayer.Icon,new(8,4),new(8,8)));
        var backdrop=field.Cells[1*field.Width];
        var panel=field.Cells[1*field.Width+1];
        var icon=field.Cells[1*field.Width+2];
        check(field.HasSurface && icon.Normal.X<-.1f && icon.Normal.Z>0 &&
            icon.Material.Metal>panel.Material.Metal &&
            panel.Material.Rough>icon.Material.Rough && icon.Depth>panel.Depth &&
            panel.Depth>backdrop.Depth,
            "menu material maps use native texel relief, different metal and roughness, and ordered sprite depths");

        var lit=MenuRelief.Light(icon,new Vector2(-12,0),140);
        var away=MenuRelief.Light(icon,new Vector2(300,0),140);
        check(lit.Scale>away.Scale && lit.Shine>0 && away.Shine==0,
            "menu lamp motion changes real diffuse and specular terms");

        field.Stamp(Layer(MenuLayer.Ink,new(8,4),new(8,8)) with {Clip=new(8,4,12,12)});
        check(field.Cells[1*field.Width+2].Ink && !field.Cells[1*field.Width+3].Ink &&
            MenuRelief.Light(field.Cells[1*field.Width+2],Vector2.Zero,140)==(1,0),
            "clipped menu type stays legible and leaves neighboring material alone");
        var lens=new ApertureMap(33,17);
        float focus=field.Focus(6,6);
        check(field.DepthAt(0,1,focus)<-800 && field.DepthAt(2,1,focus)==0 &&
            lens.UpdateMenu(field,field.Focus(6,6)) && lens.Range>800 && lens.Count>0 &&
            !lens.UpdateMenu(field,field.Focus(6,6)) && lens.UpdateMenu(field,field.Focus(2,6)),
            "the aperture converges on the hovered menu plane while distant art shifts across its edge");
        check(new MenuRelief(3840,2160).Cells.Length<=400*240,
            "menu material cell count stays bounded at 4K");

        var title=new MenuRelief(48,32);
        title.Stamp(Layer(MenuLayer.Backdrop,Vector2.Zero,new(48,32)));
        title.Stamp(Layer(MenuLayer.Cloud,new(4,4),new(24,16)));
        title.Stamp(Layer(MenuLayer.Panel,new(20,8),new(20,20)));
        float cloudFocus=title.Focus(10,10),panelFocus=title.Focus(22,10);
        var titleLens=new ApertureMap(48,32);
        check(MenuRelief.TitleCloudFrame(0,337) && MenuRelief.TitleCloudFrame(471,66) &&
            !MenuRelief.TitleCloudFrame(543,153) && !MenuRelief.TitleCloudFrame(849,153) &&
            title.Focus(2,10)<cloudFocus && cloudFocus<panelFocus-700 &&
            title.Focus(6,10)==title.Focus(18,10),
            "the native title cloud frames share a distant plane without moving foreground atlas art");
        check(titleLens.UpdateMenu(title,cloudFocus) && ApertureTests.Front(titleLens,10,10)==0 &&
            ApertureTests.Front(titleLens,22,10)>700 &&
            titleLens.UpdateMenu(title,panelFocus) && ApertureTests.Front(titleLens,10,10)<-700 &&
            ApertureTests.Front(titleLens,22,10)==0,
            "hovering a cloud and hovering a menu panel converge at different aperture distances");

        const int buttonsWide=400,buttonsHigh=303;
        var buttons=Enumerable.Repeat(0xff67b8efU,buttonsWide*buttonsHigh).ToArray();
        var exit=new MenuRelief(592,232);
        for(int frame=0;frame<2;frame++)
            exit.Stamp(new(buttons,buttonsWide,buttonsHigh,new(frame*296,0),new(296,0),new(0,232),
                new(222,187+58*frame),new(74,58),1,MenuLayer.Panel,Art:MenuArt.TitleButtons));
        int iconRow=232-187;
        var chicken=exit.Cells[iconRow*exit.Width+258-222];
        var hover=exit.Cells[iconRow*exit.Width+74+258-222];
        check(!chicken.Coin && hover==chicken && chicken.Material==new Material(0,1) &&
            MenuRelief.Light(chicken,Vector2.Zero,140).Shine==0,
            "Exit chicken stays matte in both title button states");
        buttons[32*buttonsWide+96]=0xffb8c6e0;
        title.Stamp(new(buttons,buttonsWide,buttonsHigh,Vector2.Zero,new(12,0),new(0,12),
            new(95,31),new(3,3),1,MenuLayer.Panel,Art:MenuArt.TitleButtons));
        var nail=title.Cells[title.Width+1];
        check(nail.Material.Metal>.9f && title.Cells[0].Material.Metal<.2f &&
            MenuRelief.Light(nail,Vector2.Zero,140).Shine>.3f,
            "title nails reflect the pointer without turning the lettering metallic");
        title.Stamp(Layer(MenuLayer.Icon,new(40,0),new(8,8)) with {Art=MenuArt.Gold});
        foreach(int scale in new[]{3,4})
        {
            var coin=Layer(MenuLayer.Icon,new(103,62),new(8*scale)) with {Art=MenuArt.Gold,Clip=new(103,64,136,100)};
            atlas[0]=atlas[63]=0;
            var patch=MenuRelief.CurrencyPatch(coin,1920,1080)!;
            patch.Over(coin);
            patch.Over(Layer(MenuLayer.Panel,new(103,62),new(scale,8*scale)) with {Pixels=Enumerable.Repeat(0xffffffffu,64).ToArray()});
            check(patch.X==103 && patch.Y==62 && patch.Image.Step==1 && patch.Image.Width==8*scale &&
                patch.Image.Cells.Count(c=>c.Coin && !c.Ink)==7*scale*(8*scale-2)-scale*scale,
                $"file-slot coin at {scale}x follows exact ink, scrolling and later layers");
        }
        var gold=title.Cells[title.Width+11];
        check(MenuRelief.CurrencyFrame(193,373,9,9) && MenuRelief.CurrencyFrame(193,373,9,10) &&
            !MenuRelief.CurrencyFrame(193,374,9,9) && gold.Coin && gold.Material==new Material(1,.13f) &&
            !title.Cells[9].Coin && MenuRelief.Light(gold,Vector2.Zero,140).Shine>
            MenuRelief.Light(nail,Vector2.Zero,140).Shine,
            "save-slot and shop coins use polished gold with stronger reflection than the nails");
    }
}
