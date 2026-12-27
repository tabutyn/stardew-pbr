using System.Numerics;

namespace StardewPBR;

internal static class MenuReliefChecks
{
    internal static void Run(Action<bool,string> check)
    {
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
                new(222,187+58*frame),new(74,58),1,MenuLayer.Panel,Coin:MenuCoin.TitleIcon));
        int iconRow=232-187;
        var metal=exit.Cells[iconRow*exit.Width+258-222];
        var hover=exit.Cells[iconRow*exit.Width+74+258-222];
        var board=exit.Cells[iconRow*exit.Width+246-222];
        var ribbon=exit.Cells[(223-187)*exit.Width+257-222];
        var highlight=MenuRelief.Light(metal,Vector2.Zero,140);
        var offAxis=MenuRelief.Light(metal,new Vector2(90,0),140);
        check(metal.Coin && hover==metal && metal.Material.Metal==1 && metal.Material.Rough<.2f &&
            !board.Coin && !ribbon.Coin && board.Depth==metal.Depth &&
            highlight.Shine>.6f && highlight.Shine>MenuRelief.Light(board,Vector2.Zero,140).Shine &&
            offAxis.Shine<highlight.Shine,
            "the title gold icon reflects the cursor more strongly than its board and ribbon in both button states");
        title.Stamp(Layer(MenuLayer.Icon,new(40,0),new(8,8)) with {Coin=MenuCoin.Gold});
        check(title.Cells[10].Coin && title.Cells[10].Material==metal.Material && !title.Cells[9].Coin,
            "standalone currency uses the same polished gold without affecting neighboring sprites");
    }
}
