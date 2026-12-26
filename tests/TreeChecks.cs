namespace StardewPBR;
internal static class TreeChecks
{
    public static void Run(Action<bool,string> check)
    {
        TreeState At(bool stump,bool falling,int tile=3)
        {
            var state=new TreeState();
            state.Add(tile,11,stump,falling);
            state.Add(9,10,true,false);
            return state;
        }
        var standing=At(false,false);
        var falling=At(true,true);
        var settled=At(true,false);
        check(standing!=settled && !settled.Falling,"a tree becoming a stump in place invalidates its old canopy");
        check(falling.Falling && falling!=settled,"falling branches cannot become a permanent lighting snapshot");
        check(At(true,false,4)!=settled,"stumps at different positions produce distinct updates");
        var reversed=new TreeState();
        reversed.Add(9,10,true,false);
        reversed.Add(3,11,true,false);
        check(reversed==settled,"reordering terrain without changing the tree does not trigger a new capture");
    }
}
