using StardewPBR;

static void Check(bool ok, string label)
{
    if (!ok) throw new Exception(label);
    Console.WriteLine("PASS " + label);
}

var steel = Surface.Estimate(Kind.Chest, 140, 148, 156, .3f);
var oak = Surface.Estimate(Kind.Chest, 172, 98, 42, .3f);
Check(steel.Metal > .85 && oak.Metal == 0 && steel.Rough < oak.Rough, "hardware and oak differ");
Check(Surface.Estimate(Kind.Paving, 140, 148, 156, .3f).Metal == 0, "grey stone stays matte");
Check(Surface.Estimate(Kind.Water, 47, 120, 191, .1f).Rough < oak.Rough, "water highlights");
foreach (Kind kind in Enum.GetValues<Kind>())
for (int c = 0; c <= 255; c++) {
    var m = Surface.Estimate(kind, (byte)c, (byte)c, (byte)c, c / 255f);
    if (m.Metal is not (>=0 and <=1) || m.Rough is not (>=0 and <=1)) throw new Exception(kind.ToString());
}
Check(true, "bounds over the full grey ramp");

// A small painted chest with a steel strap, away from the texture boundaries.
const int w=112,h=108,n=w*h;
var rgb=new byte[3*n];
var owner=new int[n];
for(int i=0;i<n;i++)
{
    int x=i%w,y=i/w;
    bool chest=x>=48&&x<64&&y>=34&&y<52;
    bool band=chest&&x>=54&&x<=57;
    if(chest)owner[i]=1;
    rgb[3*i]=(byte)(band?140:chest?172:125);
    rgb[3*i+1]=(byte)(band?148:chest?98:90);
    rgb[3*i+2]=(byte)(band?156:chest?42:68);
}
var frame=new Frame(w,h,rgb,owner,new[]{new Sprite(Kind.Ground,0,0,w,h),
    new Sprite(Kind.Chest,48,34,16,18)},new[]{new System.Numerics.Vector2(10,20)});
var map=new Scene(frame);
Check(map.Normal.All(v=>Math.Abs(v.Length()-1)<.0001f),"unit normals across all surfaces");
Check(map.Height[40*w+55]>map.Height[50*w+55] && map.Blockers.Max()>8,"raised chest and shadow footprint");
var engine=new Lighting(map);
var options=Options.Default with {Torches=false};
uint[] Draw(Layer layer,int x,int y,Options o)
{
    var result=new uint[n];engine.Render(result,x,y,layer,o);return result;
}
var original=Draw(Layer.Original,0,0,options);
Check(Enumerable.Range(0,n).All(i=>original[i]==(0xff000000u|rgb[3*i]|(uint)rgb[3*i+1]<<8|(uint)rgb[3*i+2]<<16)),"original RGBA bytes preserved");
var left=Draw(Layer.Lit,5,20,options);
var right=Draw(Layer.Lit,104,25,options);
Check(!left.SequenceEqual(right) && left.SequenceEqual(Draw(Layer.Lit,5,20,options)),"lantern moves without retaining trails");
Check(!left.SequenceEqual(Draw(Layer.Lit,5,20,Options.Default)),"torch cache invalidation");
Check(!Draw(Layer.Shadows,56,50,options).SequenceEqual(Draw(Layer.Shadows,56,50,options with {Shadows=false})),"height blocks light");
var noMetal=Draw(Layer.Bounce,56,39,options with {Metal=0});
var reflected=Draw(Layer.Bounce,56,39,options);
Check(!reflected.SequenceEqual(noMetal) && Enumerable.Range(0,n).Where(i=>reflected[i]!=noMetal[i]).All(i=>owner[i]==0),"strap reflects onto ground only");
Check(noMetal.SequenceEqual(Draw(Layer.Bounce,56,39,options with {Bounce=false})),"reflection off");
foreach(var layer in Enum.GetValues<Layer>())
    Check(Draw(layer,0,0,options).All(v=>v>>24==255),"opaque edges in "+layer);
