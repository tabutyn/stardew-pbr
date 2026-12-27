"""Generate editable contour candidates from a local SMAPI terrain survey."""
import argparse
import collections
import itertools
import json
import math
from pathlib import Path
import struct
from urllib.parse import quote, unquote

import numpy as np
from PIL import Image, ImageDraw

CELL = 4
TELEMETRY = np.dtype([("z","<f4"),("flags","u1"),("rock","u1"),("nx","i1"),("ny","i1"),("art","<u4")])
INK = {0:(255,205,57), 1:(84,221,250), 2:(128,245,128)}
BAD = 4 | 8 | 16 | 32 | 64

def load(path):
    with path.open("rb") as s:
        w,h,x,y,W,H,scale = struct.unpack("<iiiiiif",s.read(28))
        pixels = np.fromfile(s,TELEMETRY,w*h).reshape(h,w)
        levels = np.fromfile(s,"<f4").reshape((h+1)//CELL,(w+1)//CELL)
        return x,y,W,H,scale,pixels,levels

def distance(size, start, total):
    at = np.arange(size,dtype=np.int32)
    return np.minimum(at if start else np.full_like(at,4096), size-1-at if start+size < total else np.full_like(at,4096))

def mosaic(paths):
    pixels = levels = score = plan_score = None
    for path in paths:
        x,y,W,H,scale,chunk,plan = load(path)
        h,w = chunk.shape
        if pixels is None:
            pixels = np.zeros((H,W),dtype=TELEMETRY)
            pixels["flags"] = 32
            levels = np.zeros(((H+1)//CELL,(W+1)//CELL),dtype=np.float32)
            score = np.full((H,W),-1,dtype=np.int16)
            plan_score = np.full(levels.shape,-1,dtype=np.int16)
        confidence = np.minimum(distance(w,x,W)[None,:],distance(h,y,H)[:,None])
        old = score[y:y+h,x:x+w]
        best = confidence > old
        np.copyto(pixels[y:y+h,x:x+w],chunk,where=best)
        np.copyto(old,confidence,where=best)
        q = confidence[CELL//2::CELL,CELL//2::CELL]
        ph,pw = plan.shape
        u,v = x//CELL,y//CELL
        old = plan_score[v:v+ph,u:u+pw]
        best = q > old
        np.copyto(levels[v:v+ph,u:u+pw],plan,where=best)
        np.copyto(old,q,where=best)
    if score is None or (score<0).any() or (plan_score<0).any():
        raise ValueError("Incomplete map capture")
    return pixels,levels,scale

def ranges(mask):
    changes=np.flatnonzero(np.diff(np.r_[False,mask,False]))
    return zip(changes[::2],changes[1::2])

def bridge_authored_vines(p):
    # The map can replace a portion of an outdoor cliff sprite with an
    # ascendable vine tile. Carry a course through it only when both
    # visible ends have the same native plan depth.
    covered=(p["flags"] & (128|4|8|16|64))==128
    visible=(p["flags"] & (BAD|2))==2
    visible &= (p["rock"]!=0) & (p["ny"]>=32)
    height,width=covered.shape
    for y in range(height):
        for a,b in ranges(covered[y] & ~visible[y]):
            if a==0 or b==width or b-a>16 or not (visible[y,a-1] and visible[y,b]):continue
            left,right=float(p["z"][y,a-1]),float(p["z"][y,b])
            if abs(left-right)>5:continue
            t=np.arange(1,b-a+1)/(b-a+1)
            p["z"][y,a:b]=left+(right-left)*t
            p["rock"][y,a:b]=min(p["rock"][y,a-1],p["rock"][y,b])
            p["ny"][y,a:b]=min(p["ny"][y,a-1],p["ny"][y,b])
            p["flags"][y,a:b]=128|2

def pair_tracks(p):
    dry_face = (p["flags"] & (BAD | 2)) == 2
    rock = p["rock"] != 0
    ny = p["ny"]
    likely = dry_face & rock & (ny>=32)
    planes = np.arange(p.shape[0],dtype=np.float32)[:,None] + p["z"] + .5
    # Fill a skipped stone sample only when the underlying face remains
    # dry and the two samples still lie on the same plane.
    for gap in (1,2,3):
        gap += 1
        joins = likely[:-gap] & likely[gap:] & (abs(planes[:-gap]-planes[gap:])<=5)
        for step in range(1,gap):
            likely[step:step-gap] |= joins & dry_face[step:step-gap]
    columns=[]
    for x,col in enumerate(likely.T):
        samples = []
        for start,end in ranges(col):
            if end-start<8: continue
            cuts = np.r_[start,np.flatnonzero(abs(np.diff(planes[start:end,x]))>10)+start+1,end]
            for a,b in zip(cuts[:-1],cuts[1:]):
                if b-a<8: continue
                y0,y1 = int(a),int(b)
                depth = planes[y0:y1,x]
                mid = float(np.median(depth))
                spread = abs(depth-mid)
                if np.count_nonzero(spread<=max(4,(y1-y0)*.18)) < (y1-y0)*.64: continue
                # Follow the actual rock cap and foot around the vertical sample.
                for _ in range(3):
                    above=y0-1
                    if above<0 or not (rock[above,x] and dry_face[above,x]) or abs(planes[above,x]-mid)>8:break
                    y0=above
                for _ in range(3):
                    if y1>=len(col) or not (rock[y1,x] and dry_face[y1,x]) or abs(planes[y1,x]-mid)>8:break
                    y1+=1
                if y1-y0>=8:samples.append((x,y0,y1,mid))
        columns.append(samples)
    return link_courses(columns)

def link_courses(columns,minimum=12,can_join=None):
    tracks=[]
    active=[]
    for x,samples in enumerate(columns):
        links=[]
        for i,track in enumerate(active):
            x0,a,b,plane=track[-1]
            gap=x-x0
            for j,(_,c,d,depth) in enumerate(samples):
                dm, dn, dp = abs(a-c),abs(b-d),abs(plane-depth)
                if dm<=4*gap and dn<=5*gap and dp<=7*gap:
                    links.append((dm+dn+dp*.8+(gap-1)*5,i,j))
        used_tracks,used_samples=set(),set()
        for _,i,j in sorted(links):
            if i in used_tracks or j in used_samples:continue
            if can_join and not can_join(active[i][-1],samples[j]):continue
            track=active[i]
            sample=samples[j]
            previous=track[-1]
            gap=x-previous[0]
            for dx in range(1,gap):
                f=dx/gap
                _,a,b,depth=previous
                _,c,d,plane=sample
                track.append((previous[0]+dx,round(a+(c-a)*f),round(b+(d-b)*f),depth+(plane-depth)*f))
            track.append(sample)
            used_tracks.add(i);used_samples.add(j)
        next_active = []
        for i,track in enumerate(active):
            if x-track[-1][0]<=2:next_active.append(track)
            elif len(track)>=minimum:tracks.append(track)
        active=next_active+[[sample] for j,sample in enumerate(samples) if j not in used_samples]
    tracks.extend(t for t in active if len(t)>=minimum)
    return tracks

def cave_masks(p):
    dry=p["flags"] & BAD == 0
    wall=dry & (p["flags"]&2!=0) & (p["rock"]!=0)
    floor=dry & (p["flags"]&1!=0) & ~wall
    return wall,floor

def cave_tracks(p,wall,floor):
    # Stone and floor ownership come from the cave's native atlas layers.
    # Start at the solid floor contact and follow the exposed rock above.
    h,w=p.shape
    columns=[]
    for x in range(w):
        samples=[]
        for top,toe in ranges(wall[:,x]):
            if toe-top<9 or toe==h or not floor[toe,x]:continue
            near=p[max(top,toe-7):toe,x]
            if ((near["ny"]>=26) & (near["ny"]>=abs(near["nx"]))).sum()<3:continue
            samples.append((x,top,toe,float(toe+p["z"][toe,x])))
        columns.append(samples)

    def joins(before,after):
        left,a,b,_=before
        right,c,d,_=after
        gap=right-left
        if gap==1:return True
        if gap!=2:return False
        top=(a+c)//2
        base=(b+d)//2
        return base>top and wall[top:base,left+1].mean()>.90 and floor[base,left+1]

    return link_courses(columns,minimum=8,can_join=joins)

def refit_rock_caps(p,tracks):
    # The first pass needs a strong vertical core to establish a wall. Its
    # rounded or flat painted cap can start much earlier in the source art.
    # Measure the whole rock rim once that core is known.
    solid=(p["flags"] & (BAD | 2)==2) & (p["rock"]!=0)
    z=p["z"]
    h,w=solid.shape
    rgba=p["art"]
    red=(rgba&255).astype(np.int16)
    green=(rgba>>8&255).astype(np.int16)
    blue=(rgba>>16&255).astype(np.int16)
    snow=(red>=225) & (green>=238) & (blue>=244)
    cold=(blue>=130) & (blue-red>=30) & (green-red>=18) & ~snow
    snow_rock=solid & cold
    extent=collections.defaultdict(list)
    for i,track in enumerate(tracks):
        for x,top,toe,_ in track:
            extent[x].append((top,toe,i))
    def boundary(x,row,way,floor,ceiling,reach):
        step=-1 if way<0 else 1
        best=row
        start=row if way<0 else row-1
        if not (0<=start<h and solid[start,x]):return row
        for distance in range(1,reach+1):
            k=start+distance*step
            if k<floor or k>=ceiling:break
            if not solid[k,x]:
                if distance>=2 and solid[k-step,x]:
                    following=k+step
                    if not (floor<=following<ceiling and solid[following,x]):
                        best=k+1 if way<0 else k
                        return best
                break
        return best

    next_tracks=[]
    for i,track in enumerate(tracks):
        options=[]
        for x,top,toe,plane in track:
            floor=0
            ceiling=h
            for a,b,index in extent[x]:
                if i==index:continue
                if b<=top:floor=max(floor,b)
                if a>=toe:ceiling=min(ceiling,a)
            crest=boundary(x,top,-1,floor,ceiling,32)
            # The atlas marks whole cap tiles as rock. On a snowy cape,
            # use the transition in its actual paint to cut through those
            # tiles instead of tracing their rectangular outer bounds.
            cap_start=max(floor,crest-2)
            cap_limit=min(toe-4,crest+20) if top-crest>=5 else cap_start
            for turn in range(cap_start,cap_limit):
                if turn<3 or turn+4>=h:continue
                if (snow[turn-3:turn,x].sum()>=2 and snow_rock[turn,x]
                    and snow_rock[turn:turn+4,x].sum()>=3):
                    crest=turn
                    break
            base=boundary(x,toe,1,floor,ceiling,16)
            if base-crest<8:
                crest,base=top,toe
            options.append((crest,base))
        # A new rim has to continue on the same nearby painted course.
        # Keep a measured core where a rear face or a single art shard
        # opens a sharp one-column jump into another course.
        def choose(j,role):
            value=options[j][role]
            raw=track[j][role+1]
            if raw==value:return value
            support=0
            for n in (j-2,j-1,j+1,j+2):
                if not (0<=n<len(track)):continue
                other=options[n][role]
                if abs(value-other)<=max(2,abs(n-j)*3):
                    support+=1
            return value if support>=2 else raw
        result=[]
        for j,(x,top,toe,plane) in enumerate(track):
            a,b=choose(j,0),choose(j,1)
            # Use the actual native crest elevation at its visible lip.
            # The initial core's plane is valid only on the steep wall.
            if a!=top and 0<=a<h:
                cap=float(z[a,x])
                if math.isfinite(cap):
                    plane=a+cap
            result.append((x,a,b,plane))
        next_tracks.append(result)
    return next_tracks

def painted_turf(p):
    art=p["art"]
    r=(art&255).astype(np.int16)
    g=(art>>8&255).astype(np.int16)
    b=(art>>16&255).astype(np.int16)
    return (g-r>=18) & (g-b>=12)

def trace_turf_caps(p,tracks,turf):
    # The native shape can name an entire tile "cliff" even where turf
    # continues several pixels down its painted diagonal lip.
    solid=(p["flags"]&(BAD|2)==2) & (p["rock"]!=0)
    h,w=turf.shape
    best=turf[:-1] & ~turf[1:] & solid[1:]

    def joins(track,candidates,i,j):
        return abs(candidates[i]-track[j][1])<=max(3,abs(track[i][1]-track[j][1]))

    result=[]
    for track in tracks:
        candidates=[]
        for x,crest,toe,plane in track:
            choice=None
            if 0<x<w and crest>=7:
                start=max(7,crest-20)
                limit=min(h-5,toe-6,crest+17)
                for y in range(start,limit+1):
                    if not best[y-1,x] or turf[y-7:y,x].sum()<5:continue
                    if (solid[y:y+5,x] & ~turf[y:y+5,x]).sum()<4:continue
                    # A spot of moss inside the stone is not a new cap.
                    # When climbing above the fitted lip, follow this wall
                    # without crossing a floor gap or another course.
                    if y<crest:
                        span=solid[y:crest+1,x]
                        if len(span)-span.sum()>2:continue
                        projected=np.arange(y,crest+1)+p["z"][y:crest+1,x]
                        if (abs(np.diff(projected))>8).any():continue
                    choice=y
                    break
            candidates.append(choice)
        supported=[]
        for i,y in enumerate(candidates):
            support=0 if y is None else sum(candidates[j] is not None and abs(candidates[j]-y)<=2*abs(j-i)+1
                for j in range(max(0,i-2),min(len(track),i+3)) if j!=i)
            supported.append(support>=2)
        for i in range(len(track)-1):
            if supported[i] and supported[i+1] and abs(candidates[i+1]-candidates[i])>max(
                3,abs(track[i+1][1]-track[i][1])):
                supported[i]=False
        for first,last in ranges(np.logical_not(supported)):
            if first==0 or last==len(track) or last-first>3:continue
            left,right=candidates[first-1],candidates[last]
            gap=last-first+1
            if abs(right-left)>2*gap:continue
            join=[]
            for i in range(first,last):
                x,old,toe,_=track[i]
                y=round(left+(right-left)*(i-first+1)/gap)
                if not (0<y<toe-5 and old-20<=y<=old+17 and solid[y,x]):break
                join.append(y)
            if len(join)==last-first:
                candidates[first:last]=join
                supported[first:last]=[True]*len(join)
        fitted=list(track)
        for first,last in ranges(supported):
            # The painted correction must rejoin the measured run.
            # Keep a sharp step only where the native course already has it.
            while first<last and first>0 and not joins(track,candidates,first,first-1):first+=1
            while last>first and last<len(track) and not joins(track,candidates,last-1,last):last-=1
            if last-first<4:continue
            for i in range(first,last):
                x,crest,toe,plane=track[i]
                y=candidates[i]
                fitted[i]=(x,y,toe,float(y+p["z"][y,x]))
        result.append(fitted)
    return result

def xy_edge(x,y,along):
    return {"X":x,"Y":y,"AlongX":along}

def point_piece(edge,line,a,b):
    return dict(Edge=xy_edge(*edge),Line=line,AX=int(a[0]),AY=int(a[1]),BX=int(b[0]),BY=int(b[1]))

def pieces(edge,line,points):
    if len(points)<2:return []
    start=before=points[0]
    result=[]
    for p in points[1:]:
        dx,dy=before[0]-start[0],before[1]-start[1]
        if (dx or dy) and dx*(p[1]-before[1])!=dy*(p[0]-before[0]):
            result.append(point_piece(edge,line,start,before))
            start=before
        before=p
    if start!=before:result.append(point_piece(edge,line,start,before))
    return result

def interior_crests(p,track):
    # A gradual change in wall pitch can cross the core detector's normal
    # threshold halfway down the face. It does not define a second crest.
    matches=[]
    for x,top,_,_ in track:
        if not 4<=top<p.shape[0]-4:
            matches.append(False)
            continue
        strip=p[top-4:top+5,x]
        y_normal=strip["ny"]
        heights=strip["z"]
        matches.append(((strip["flags"] & (BAD|2|128))==2).all() and
            (strip["rock"]!=0).all() and 20<=y_normal[4]<=56 and
            y_normal.min()>=12 and np.ptp(y_normal)<=22 and np.ptp(strip["nx"])<=24 and
            abs(float(heights[8]+heights[0]-2*heights[4]))<=1.2)
    return {j for a,b in ranges(matches) if b-a>=8 for j in range(a,b)}

def unique_front_pieces(strokes,occupied):
    # Two depth courses can share part of a painted rim. Keep that ink
    # once while preserving both courses' distinct crests or bases.
    for stroke in strokes:
        ax,ay,bx,by=(stroke[k] for k in ("AX","AY","BX","BY"))
        dx,dy=bx-ax,by-ay
        steps=math.gcd(dx,dy)
        edge=edge_key(stroke["Edge"])
        role=stroke["Line"]
        run=[]
        for i in range(steps):
            a=(ax+i*dx//steps,ay+i*dy//steps)
            b=(ax+(i+1)*dx//steps,ay+(i+1)*dy//steps)
            segment=(role,*sorted((a,b)))
            if segment in occupied:
                yield from pieces(edge,role,run)
                run=[]
                continue
            occupied.add(segment)
            if not run:run.append(a)
            run.append(b)
        yield from pieces(edge,role,run)

def join_front_pieces(strokes,added,owner):
    combined=[]
    for role in (0,1):
        course=[piece for piece in strokes if piece["Line"]==role]
        covered={x for piece in course for x in range(piece["AX"],piece["BX"])}
        for piece in added:
            if piece["Line"]!=role:continue
            ax,ay,bx,by=(piece[k] for k in ("AX","AY","BX","BY"))
            for first,last in ranges([x not in covered for x in range(ax,bx)]):
                a=(ax+first,round(ay+(by-ay)*first/(bx-ax)))
                b=(ax+last,round(ay+(by-ay)*last/(bx-ax)))
                course.append(point_piece(owner,role,a,b))
                covered.update(range(a[0],b[0]))
        course.sort(key=lambda stroke:stroke["AX"])
        for left,right in zip(course,course[1:]):
            if left["BX"]==right["AX"] and abs(left["BY"]-right["AY"])<=2:
                left["BY"]=right["AY"]=round((left["BY"]+right["AY"])/2)
        combined.extend(course)
    strokes[:]=combined

def front_guides(tracks,scale,height,pixels=None):
    guides={}
    occupied=set()
    painted_fronts=collections.defaultdict(list)
    front_samples=collections.defaultdict(list)
    # Prefer full painted courses if a thin fragment resolves to the same cut.
    for track in sorted(tracks,key=len,reverse=True):
        inside=interior_crests(pixels,track) if pixels is not None else set()
        for col,group in itertools.groupby(range(len(track)),key=lambda j:track[j][0]//CELL):
            ids=list(group)
            if len(ids)<2:continue
            block=[track[i] for i in ids]
            tops=[track[j][1] for j in ids if track[j][1]>0 and j not in inside]
            toes=[b for _,_,b,_ in block if b<height]
            if not tops and not toes:continue
            crest=float(np.median(tops)) if tops else None
            toe=float(np.median(toes)) if toes else None
            plane=float(np.median([z for *_,z in block]))
            row=round(plane/CELL)
            edge=(col,row,True)
            if edge in guides:continue
            high=max(-24/scale,min(144/scale,plane-(crest if crest is not None else block[0][1])))
            mark=dict(Edge=xy_edge(*edge),Crest=crest,Toe=toe,CrestDrawn=crest is not None,ToeDrawn=toe is not None,
                      CrestSnap=crest is not None,ToeSnap=toe is not None)
            if crest is not None:mark["TargetHeight"]=round(high*scale,3)
            strokes=[]
            for role in (0,1):
                def visible(j):
                    return 0<track[j][role+1]<height and (role!=0 or j not in inside)

                points=[]
                for j in ids:
                    px,y=track[j][0],track[j][role+1]
                    if not visible(j):
                        if points:
                            points.append((points[-1][0]+1,points[-1][1]))
                            strokes.extend(pieces(edge,role,points))
                            points=[]
                        continue
                    points.append((px,y))
                if points:
                    end=ids[-1]+1
                    next_y=track[end][role+1] if end<len(track) and visible(end) else points[-1][1]
                    points.append((points[-1][0]+1,next_y))
                    strokes.extend(pieces(edge,role,points))
            strokes=list(unique_front_pieces(strokes,occupied))
            if not strokes:continue
            roles={piece["Line"] for piece in strokes}
            if 0 not in roles:
                mark.update(Crest=None,CrestDrawn=False,CrestSnap=False)
                mark.pop("TargetHeight",None)
            if 1 not in roles:mark.update(Toe=None,ToeDrawn=False,ToeSnap=False)
            owner=None
            if roles=={0,1}:
                owner=next((prior for prior in painted_fronts[col]
                    if abs(guides[prior][0]["Crest"]-crest)<=2.5 and abs(guides[prior][0]["Toe"]-toe)<=2.5),None)
            if owner is not None:
                join_front_pieces(guides[owner][2],strokes,owner)
            else:
                guides[edge]=(mark,round(high,3),strokes)
                if roles=={0,1}:painted_fronts[col].append(edge)
            for j in ids:
                x,a,b,depth=track[j]
                front_samples[x].append((a,b))
    return guides,front_samples

def side_guides(p,levels,fronts,front_samples):
    h,w=p.shape
    dry=(p["flags"] & BAD) == 0
    rock=p["rock"]!=0
    # A steep normal on continuous soil is still a grade. Measure a
    # side only at exposed wall, a material seam, or a real height jump.
    side=(abs(p["nx"])>=42) & (abs(p["ny"])<=62) & (p["flags"]&2!=0)
    paint=rock & dry
    options=[]
    for along in (False,True):
        below = levels[1:,:] if along else levels[:,1:]
        above = levels[:-1,:] if along else levels[:,:-1]
        diff = below-above
        mask = (diff>=10 if along else abs(diff)>=10) & (np.minimum(above,below)>=-4)
        for gy,gx in zip(*np.nonzero(mask)):
            a,b=float(above[gy,gx]),float(below[gy,gx])
            high=max(a,b)
            if along:
                gy+=1
                x,y=gx*CELL+2,round(gy*CELL-high)
                normal_x,normal_y=0,1
                a0,a1=(x-2,y),(x+2,y)
            else:
                gx+=1
                x,y=gx*CELL,round(gy*CELL+2-high)
                normal_x,normal_y=(1 if b>a else -1),0
                a0,a1=(x,y-2),(x,y+2)
            edge=(int(gx),int(gy),along)
            if edge in fronts or not (5<=x<w-5 and 5<=y<h-5):continue
            # Do not draw a third line close to the front crest or base.
            nearby=front_samples.get(x,())
            if any(abs(y-top)<=4 or abs(y-toe)<=4 for top,toe in nearby):continue
            best=None
            for dt in range(-4,5):
                u,v=x+normal_x*dt,y+normal_y*dt
                uu,vv=u-normal_x,v-normal_y
                if not dry[v,u] or not dry[vv,uu]:continue
                line=paint[v,u] and not paint[vv,uu] or paint[vv,uu] and not paint[v,u]
                side_wall=side[v,u] or side[vv,uu]
                step=abs(float(p["z"][v,u])-float(p["z"][vv,uu]))>=8
                if not (line or side_wall or step):continue
                z=max(float(p["z"][v,u]),float(p["z"][vv,uu]))
                error=abs(z-high)
                if error>14:continue
                cost=abs(dt)+error/3+(0 if line else 2)
                if best is None or cost<best[0]:best=cost,dt
            if best is None:continue
            _,dt=best
            def move(pt):return (pt[0]+dt*normal_x,pt[1]+dt*normal_y)
            options.append((edge,high,move(a0),move(a1)))
    # Join contiguous side/backs at their measured endpoints. Sparse one- or
    # two-cell hits at art seams are insufficient evidence for a guide.
    pending={e:(high,a,b) for e,high,a,b in options}
    links=collections.defaultdict(list)
    for edge,(high,a,b) in pending.items():
        x,y,along=edge
        links[(x,y)].append((edge,0))
        links[(x+int(along),y+int(not along))].append((edge,1))
    def near(a,b):return sum((x-y)**2 for x,y in zip(a,b))
    relations=collections.defaultdict(list)
    for group in links.values():
        if len(group)!=2:continue
        (e,i),(f,j)=group
        h0,*points=pending[e]
        h1,*other=pending[f]
        if abs(h0-h1)>5 or near(points[i],other[j])>40:continue
        relations[e].append(f)
        relations[f].append(e)
        center=tuple(round((a+b)/2) for a,b in zip(points[i],other[j]))
        points[i]=center;other[j]=center
        pending[e]=(h0,*points)
        pending[f]=(h1,*other)
    def refine(edge,a,b,high):
        along=edge[2]
        d=b[0]-a[0],b[1]-a[1]
        length=abs(d[0] if along else d[1])
        if length<=2:return [a,b]
        normal=(0,1) if along else (1,0)

        def sample(point):
            x,y=point
            q,r=x-normal[0],y-normal[1]
            if not (0<=x<w and 0<=y<h and 0<=q<w and 0<=r<h):return -10
            if not (dry[y,x] and dry[r,q]):return -10
            if abs(high-max(float(p["z"][y,x]),float(p["z"][r,q])))>14:return -6
            if paint[y,x]!=paint[r,q]:return 4
            if abs(float(p["z"][y,x])-float(p["z"][r,q]))>=8:return 3
            return 1 if side[y,x] or side[r,q] else -1

        def contacts(path):
            return sum(sample(point)>=3 for point in path[1:-1])

        points=[(round(a[0]+d[0]*i/length),round(a[1]+d[1]*i/length)) for i in range(length+1)]
        prior=contacts(points)
        if prior==length-1:return [a,b]
        rows=[[(0,points[0],0,None)]]
        for i in range(1,length+1):
            anchor=points[i]
            moves=(0,) if i==length else range(-2,3)
            row=[]
            for move in moves:
                point=(anchor[0]+move*normal[0],anchor[1]+move*normal[1])
                prev=min(range(len(rows[-1])),key=lambda j:rows[-1][j][2]+1.3*abs(rows[-1][j][0]-move))
                previous=rows[-1][prev]
                cost=previous[2]+1.3*abs(previous[0]-move)+abs(move)*.9-sample(point)
                row.append((move,point,cost,prev))
            rows.append(row)
        best=0
        refined=[]
        for row in rows[::-1]:
            _,point,_,best=row[best]
            refined.append(point)
        refined.reverse()
        return refined if contacts(refined)>prior else [a,b]

    def traversed(strokes):
        spans=collections.Counter()
        for stroke in strokes:
            a=(stroke["AX"],stroke["AY"])
            b=(stroke["BX"],stroke["BY"])
            dx,dy=b[0]-a[0],b[1]-a[1]
            count=math.gcd(dx,dy)
            if not count:continue
            ux,uy=dx//count,dy//count
            for i in range(count):
                left=(a[0]+i*ux,a[1]+i*uy)
                right=(left[0]+ux,left[1]+uy)
                spans[tuple(sorted((left,right)))]+=1
        return spans

    seen=set()
    results={}
    proposals={}
    for edge in pending:
        if edge in seen:continue
        run=[edge]
        seen.add(edge)
        for item in run:
            for other in relations[item]:
                if other not in seen:
                    seen.add(other);run.append(other)
        if len(run)<3:continue
        for item in run:
            high,a,b=pending[item]
            if a==b:continue
            previous=[point_piece(item,2,a,b)]
            results[item]=(None,round(high,3),previous)
            candidate=pieces(item,2,refine(item,a,b,high))
            if candidate!=previous:proposals[item]=candidate

    # Keep adjoining contours from drawing over each other after a
    # sub-cell adjustment. Shorter pieces also count if they traverse
    # part of a longer segment at the same position.
    occupied=collections.Counter()
    for _,_,strokes in results.values():occupied.update(traversed(strokes))
    for edge,candidate in sorted(proposals.items()):
        _,high,previous=results[edge]
        old=traversed(previous)
        new=traversed(candidate)
        if any(count!=1 or occupied[key]>old[key] for key,count in new.items()):continue
        occupied.subtract(old)
        occupied.update(new)
        results[edge]=(None,high,candidate)
    return results

def rim_guides(p):
    # A shallow native rim can end at a void or turn edge-on. Trace the
    # exposed source silhouette and keep it unpaired where no base is shown.
    dry=p["flags"] & BAD == 0
    void=(p["flags"] & 32 != 0) | (p["art"]==0)
    rim=dry & (p["flags"] & 2 != 0)
    return silhouette_guides((void[:-1,:] & rim[1:,:]) | (rim[:-1,:] & void[1:,:]),
        (void[:,:-1] & rim[:,1:]) | (rim[:,:-1] & void[:,1:]))

def silhouette_guides(horizontal,vertical,minimum=10):
    limits=collections.defaultdict(list)
    links=collections.defaultdict(set)
    for along,border in ((True,horizontal),(False,vertical)):
        for y,x in zip(*np.nonzero(border)):
            x,y=int(x),int(y)
            a=(x+(0 if along else 1),y+(1 if along else 0))
            b=(a[0]+int(along),a[1]+int(not along))
            links[a].add(b);links[b].add(a)

    def ordered_rim(a,b):
        course=[a,b]
        walked.add(frozenset((a,b)))
        while len(links[b])==2:
            c=next(n for n in links[b] if n!=a)
            edge=frozenset((b,c))
            if edge in walked:break
            walked.add(edge)
            course.append(c)
            a,b=b,c
        return course

    walked=set()
    paths=[]
    for start in sorted(links,key=lambda q:(len(links[q])==2,q[1],q[0])):
        for end in sorted(links[start]):
            if frozenset((start,end)) in walked:continue
            course=ordered_rim(start,end)
            if len(course)>=minimum:paths.append(course)
    for course in paths:
        # Merge pixel-sized stairs into short diagonals when both pixels
        # are steps around the same corner, keeping all larger turns.
        segment_index=0
        while segment_index<len(course)-1:
            a,b=course[segment_index:segment_index+2]
            next_index=segment_index+1
            if next_index+1<len(course):
                c=course[next_index+1]
                if abs(c[0]-a[0])==abs(c[1]-a[1])==1:
                    b=c
                    next_index+=1
            d=(b[0]-a[0],b[1]-a[1])
            along=abs(d[0])>=abs(d[1])
            x,y=min(a[0],b[0]),min(a[1],b[1])
            gx=x//CELL if along else round(x/CELL)
            gy=round(y/CELL) if along else y//CELL
            edge=(gx,gy,along)
            limits[edge].append((a,b))
            segment_index=next_index
    return {edge:(None,0,[point_piece(edge,2,a,b) for a,b in pairs])
        for edge,pairs in limits.items()}

def load_model(path,key):
    if not path or not path.exists():
        return dict(Version=1,Map=key,Pins=[],Edges=[])
    obj=json.loads(path.read_text(encoding="utf-8-sig"))
    if obj["Version"] != 1 or obj["Map"] != key:
        raise ValueError(f"Wrong draft format or map: {path}")
    return obj

def edge_key(edge):return edge["X"],edge["Y"],edge["AlongX"]

def merge(key,model,fronts,sides):
    def contained(edge, points):
        gx,gy,along=edge
        x=gx*CELL+CELL*.5 if along else gx*CELL
        return any(abs(x-px)<=5 and abs(y-py)<=6
                   for px,py in protected.get(round(x)//CELL,()) for y in points)
    edges=list(map(edge_key,model["Edges"]))
    old=set(edges)
    relevant=set(old)|{edge_key(edge) for edge in model.get("ErasedJoins") or ()}
    protected=collections.defaultdict(list)
    def protect(x,y):
        for col in range(round(x)//CELL-2,round(x)//CELL+3):protected[col].append((x,y))
    for mark in model.get("Fronts") or ():
        edge=mark["Edge"]
        x=edge["X"]*CELL+CELL/2
        for role in ("Crest","Toe"):
            if mark.get(role+"Drawn") and mark.get(role) is not None:
                protect(x,mark[role]+mark.get(role+"Nudge",0))
    for piece in model.get("Stencils") or ():
        protect(piece["AX"],piece["AY"])
        protect(piece["BX"],piece["BY"])
    heights=model.get("CliffGuideHeights") or [None]*len(edges)
    for edge,level in zip(edges,heights):
        if level is not None:
            x,y,along=edge
            protect(x*CELL+(2 if along else 0),y*CELL-level+(0 if along else 2))
    accepted={}
    for edge,candidate in (fronts | sides).items():
        mark,_,ink=candidate
        if edge in relevant or not ink:continue
        points = [y for y in (mark["Crest"],mark["Toe"]) if y is not None] if mark else [(ink[0]["AY"]+ink[0]["BY"])/2]
        if contained(edge,points):continue
        accepted[edge]=candidate
    order=sorted(accepted,key=lambda p:(p[1],p[0],p[2]))
    new_fronts=[f for e in order if (f:=accepted[e][0]) is not None]
    new_sides=[xy_edge(*e) for e in order if accepted[e][0] is None]
    added=list(map(lambda e:xy_edge(*e),order))
    result=model.copy()
    if not order:return result,0,0
    result.update(Edges=model["Edges"]+added,
        CliffGuideHeights=heights+[accepted[e][1] for e in order],
        Fronts=(model.get("Fronts") or [])+new_fronts,
        SingleEdges=(model.get("SingleEdges") or [])+new_sides,
        NativeGuides=(model.get("NativeGuides") or [])+added,
        Stencils=(model.get("Stencils") or [])+[piece for e in order for piece in accepted[e][2]])
    return result,len(new_fronts),len(new_sides)

def preview(p,path,model):
    # Local QA only. The repo stores coordinates, with no native art.
    packed=p["art"]
    rgb=np.stack([packed&255,(packed>>8)&255,(packed>>16)&255],axis=-1).astype("u1")
    image=Image.fromarray(rgb)
    d=ImageDraw.Draw(image)
    for piece in model.get("Stencils") or ():
        d.line((piece["AX"],piece["AY"],piece["BX"],piece["BY"]),fill=INK[piece["Line"]],width=1)
    image.save(path)

def run(data,out,base,csv_out,only,caves,turf_reference=None):
    out.mkdir(parents=True,exist_ok=True)
    previews=out/"previews"
    previews.mkdir(exist_ok=True)
    maps=collections.defaultdict(list)
    for path in sorted(data.glob("*.bin")):
        asset,*_=path.name.rsplit(".",3)
        key=unquote(asset)
        if not only or key in only:maps[key].append(path)
    summary=[]
    for key,paths in sorted(maps.items()):
        p,levels,scale=mosaic(paths)
        bridge_authored_vines(p)
        if key in caves:
            wall,floor=cave_masks(p)
            tracks=cave_tracks(p,wall,floor)
            fronts,_=front_guides(tracks,scale,p.shape[0],p)
            # The north-facing floor contact is already the front's base.
            sides=silhouette_guides(floor[:-1] & wall[1:],
                (floor[:,:-1] & wall[:,1:]) | (wall[:,:-1] & floor[:,1:]),minimum=14)
            sides={edge:guide for edge,guide in sides.items() if edge not in fronts}
        else:
            tracks=refit_rock_caps(p,pair_tracks(p))
            if turf_reference:
                reference=paths if turf_reference==data else sorted(
                    turf_reference.glob(quote(key,safe="")+".*.bin"))
                if reference:
                    ref=p if reference==paths else mosaic(reference)[0]
                    if ref.shape!=p.shape:raise ValueError(f"Turf reference size changed for {key}")
                    tracks=trace_turf_caps(p,tracks,painted_turf(ref))
            fronts,front_samples=front_guides(tracks,scale,p.shape[0],p)
            sides=side_guides(p,levels,fronts,front_samples)
            if key=="maps/summit":sides.update(rim_guides(p))
        filename="map-"+quote(key,safe="")+".json"
        original=load_model(base/filename if base else None,key)
        model,counts_front,count_side=merge(key,original,fronts,sides)
        summary.append(dict(map=key,w=p.shape[1],h=p.shape[0],windows=len(paths),fronts=counts_front,
                    edges=count_side,runs=len(tracks),stencils=len(model.get("Stencils") or ())))
        if model["Edges"] or model.get("Surfaces") or model.get("Pins"):
            (out/filename).write_text(json.dumps(model,indent=2)+"\n",encoding="utf-8")
            preview(p,previews/(filename[:-5]+".png"),model)
        print(key,len(paths),counts_front,count_side,len(tracks),flush=True)
    csv_out.write_text(json.dumps(summary,indent=2)+"\n",encoding="utf-8")

if __name__ == "__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("native",type=Path)
    parser.add_argument("output",type=Path)
    parser.add_argument("--base",type=Path)
    parser.add_argument("--map",action="append",default=[])
    parser.add_argument("--cave",action="append",default=[],
        help="Fit the exposed rock and floor seams for this native cave map")
    parser.add_argument("--turf-reference",type=Path,
        help="Use the native spring atlas capture to trace grass-covered cliff crests")
    args=parser.parse_args()
    run(args.native,args.output,args.base,args.output/"survey-summary.json",set(args.map),set(args.cave),args.turf_reference)
