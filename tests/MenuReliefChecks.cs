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
    }
}
