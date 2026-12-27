from collections import Counter, defaultdict
from pathlib import Path
from urllib.parse import quote, unquote
import importlib.util, argparse, json, sys
sys.dont_write_bytecode = True
import numpy as np

def importer(path):
    spec=importlib.util.spec_from_file_location(path.stem,path)
    module=importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module

cli=argparse.ArgumentParser()
cli.add_argument("native",type=Path)
cli.add_argument("seeds",type=Path)
cli.add_argument("output",type=Path)
args=cli.parse_args()
fit=importer(Path(__file__).with_name("fit.py"))
windows=defaultdict(list)
for file in sorted(args.native.glob("*.bin")):
    windows[unquote(file.name.rsplit(".",3)[0])].append(file)

results=[]
problems=[]
for file in sorted(args.seeds.glob("map-*.json")):
    model=json.loads(file.read_text(encoding="utf-8"))
    key=model["Map"]
    if key not in windows:continue
    p,levels,scale=fit.mosaic(windows[key])
    flags=p["flags"]
    h,w=flags.shape
    rock=p["rock"]>0
    dry=flags&fit.BAD==0
    matte=(flags&32!=0) | (p["art"]==0)
    face=dry & (flags&2!=0)
    solid=face & rock
    z=p["z"]
    side_support=(abs(p["nx"])>=42) & face
    lts=np.zeros((3,2),dtype=np.int64)
    discontinuities=Counter()
    exact_samples=Counter()
    for s in model.get("Stencils",[]):
        role=s["Line"]
        ax,ay,bx,by=(s[k] for k in ("AX","AY","BX","BY"))
        dx,dy=bx-ax,by-ay
        n=max(abs(dx),abs(dy),1)
        px=np.floor(ax+(np.arange(n)+.5)*dx/n).astype(int)
        py=np.floor(ay+(np.arange(n)+.5)*dy/n).astype(int)
        # Consider native contact within one source pixel, including
        # genuinely diagonal (one row per source column) joins.
        good=np.zeros(n,dtype=bool)
        for ox,oy in ((0,0),(0,-1),(0,1),(-1,0),(1,0)):
            x=np.clip(px+ox,1,w-2)
            y=np.clip(py+oy,1,h-2)
            if role!=2:
                sign=1 if role==0 else -1
                offset=-1 if sign<0 else 0
                in_y=y+offset
                out_y=in_y-sign
                agree=solid[in_y,x] & ~solid[out_y,x]
            else:
                other_y,other_x=(y-1,x) if s["Edge"]["AlongX"] else (y,x-1)
                # Open rear rims can touch matte instead of a second piece
                # of ground. The stone side must still have native depth.
                rim=(face[y,x] & matte[other_y,other_x]) | (matte[y,x] & face[other_y,other_x])
                side=dry[y,x] & dry[other_y,other_x] & (
                    (face[y,x]!=face[other_y,other_x]) | (rock[y,x]!=rock[other_y,other_x]) |
                    (abs(z[y,x]-z[other_y,other_x])>=8) |
                    side_support[y,x] | side_support[other_y,other_x])
                agree=rim | side
            good |= agree
            if ox==oy==0:exact_samples[role]+=int(agree.sum())
        lts[role]+=(int(good.sum()),n)
        if len(good)>0 and not good.any():
            discontinuities[role]+=1
            problems.append(dict(Map=key,Role=role,Points=(ax,ay,bx,by)))
    stats={name:dict(matches=int(lts[role,0]),samples=int(lts[role,1]),exact=exact_samples[role],
            off_art_spans=discontinuities[role]) for role,name in enumerate(("crest","base","edge"))}
    results.append(dict(map=key,**stats))
    print(key," ".join(f"{name} {p['matches']}/{p['samples']} ({p['off_art_spans']} spans)" for name,p in stats.items()),flush=True)
args.output.write_text(json.dumps(dict(maps=results,off_art=problems),indent=2)+"\n",encoding="utf-8")
