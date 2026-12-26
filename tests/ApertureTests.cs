using System.Numerics;
using StardewPBR;

internal static class ApertureTests
{
    static float Width(ApertureMap map, int x, int y)
    {
        int start = y * map.Columns + x;
        float width = 1 << map.Levels;
        for (int i = map.Levels - 1; i >= 0; i--)
        {
            float amount = (map.Mask[start + i * map.Columns * map.Rows] >> 24) / 255f;
            width = width * amount + (1 - amount) * (i == 0 ? 0 : 1 << i);
        }
        return width;
    }

    public static void Run(Action<bool,string> check)
    {
        var subject = new Vector3(160,90,14);
        var lens = CameraFocus.At(160,90,720,subject);
        check(lens.Blur(subject) == 0 && lens.Blur(new Vector3(160,90,15)) > 0,
            "depth of field starts at the subject without a flat band");
        var axis = Vector3.Normalize(new Vector3(0,1,1));
        float At(float d) => lens.Blur(lens.Eye - d * axis);
        var samples = Enumerable.Range(0,151).Select(i => (float)i).ToArray();
        check(samples.All(i => At(lens.Distance+i+1)>At(lens.Distance+i)
            && At(lens.Distance-i-1)>At(lens.Distance-i)),
            "sharpness falls off smoothly in front of and behind the subject");
        check(At(lens.Distance-48)>At(lens.Distance+48) && lens.Blur(lens.Eye)<lens.Limit,
            "near objects defocus faster and the maximum stays bounded");
        check(Math.Abs(At(160) - lens.Blur(lens.Eye + 160 * Vector3.UnitX)) < .0001f,
            "equal camera range gives equal blur in different screen rows");
        check(CameraFocus.MaxBlur(180)==4 && CameraFocus.MaxBlur(720)==11.25f &&
            CameraFocus.MaxBlur(2160)==24, "maximum filter size scales with resolution and is capped");
        check(Enumerable.Range(0,3201).All(n => {
            float w=n/100f, result=32;
            for(int scale=32;scale>=2;scale/=2)
            {
                float a=CameraFocus.Weight(w,scale)/255f;
                result=result*a+(scale==2?0:scale/2)*(1-a);
            }
            return Math.Abs(w-result)<.032f;
        }), "pyramid blends continuously across all five filter levels");

        const int w=320,h=180;
        var frame = new Frame(w,h,new byte[w*h*3],new int[w*h],
            new[]{new Sprite(Kind.Ground,0,0,w,h)},Array.Empty<Vector2>());
        var scene = new Scene(frame);
        var view = new FocusView(0,0,subject);
        var map = new ApertureMap(1280,720);
        var empty = Array.Empty<Cutout>();
        const float dt = 1/60f;
        int row=90;
        scene.Height[row*w+130]=32;
        scene.Height[row*w+131]=-8;
        map.Update(scene,empty,view,dt);
        float Sample(int x,int y)=>Width(map,x+1,y+1);
        check(Sample(130,row)>Sample(189,row)+1 && Sample(131,row)>Sample(188,row),
            "a raised ledge, lower water and flat ground differ on the same screen row");
        check(Sample(30,row)>Sample(159,row)+.5f && Sample(159,row+1)>0,
            "lateral camera distance changes focus away from the centre ray");
        check(!map.Update(scene,empty,view,dt), "a stationary scene reuses its aperture mask");
        float original=Sample(160,row);
        var actor=new Cutout(160,133,4,44);
        actor.Paint(160,row);
        var actors=new[]{actor};
        map.Update(scene,actors,view,dt);
        check(Sample(160,row)>original+1 && Sample(159,row)==original,
            "only opaque current actor pixels override static depth");
        map.Update(scene,empty,view,dt);
        check(Sample(160,row)==original, "moving away leaves no focus trail");
        scene.Height[row*w+160]=64;
        map.Update(scene,actors,view,dt);
        check(Math.Abs(Sample(160,row)-lens.Blur(scene.Pick(160,row).Point)) < .04f,
            "a hidden actor does not steal focus from the cliff in front");
        var odd = new ApertureMap(1279,719);
        odd.Update(scene,empty,view with { X=-3,Y=5 },dt);
        check(odd.OffsetX==1.25f && odd.OffsetY==1.25f && Width(odd,1,1)==0,
            "negative crop and odd viewport retain subpixel alignment and a sharp outside margin");
        var shifted = new CameraFocus(lens.Eye+new Vector3(96,-48,0),lens.Distance,lens.Limit);
        check(shifted.Blur(subject+new Vector3(96,-48,0))==lens.Blur(subject),
            "rebasing camera and subject together preserves focus");
        var newView=view with { Subject=new Vector3(160,145,48) };
        map.Update(scene,empty,newView,dt);
        var initial=Sample(159,row);
        for(int i=0;i<90;i++)map.Update(scene,empty,newView,dt);
        check(Sample(159,row)>initial && !map.Update(scene,empty,newView,dt),
            "the lens settles after an elevation change and stops uploading");
        var large = new ApertureMap(3840,2160);
        // Position the same small map in the centre of a larger viewport.
        var wide = new FocusView(-1280,-720,new Vector3(160,90,0));
        large.Update(scene,empty,wide,dt);
        check(large.Pitch==2 && large.Columns==483 &&
            Width(large,241,136)>Width(large,240,136)+1,
            "the 4K mask keeps a one-pixel foreground ledge in a 2x2 footprint");
        check(Width(large,1,1)==0 && Width(large,large.Columns-1,large.Rows-1)==0,
            "regions outside a small map remain unblurred at 4K");
    }
}
