from pathlib import Path
import gzip
import json
import argparse

cli=argparse.ArgumentParser()
cli.add_argument("source",type=Path)
cli.add_argument("destination",type=Path)
cli.add_argument("--layout-audit",type=Path,
    help="Omit side pieces the editor audit found on internal front connectors")
cli.add_argument("--season",choices=("spring","summer","fall","winter"),
    help="Package the season's alternate contours as compressed resources")
args=cli.parse_args()
args.destination.mkdir(parents=True,exist_ok=True)

def edge_key(edge):
    return edge["X"],edge["Y"],edge["AlongX"]

hidden={}
if args.layout_audit:
    for row in args.layout_audit.read_text(encoding="utf-8-sig").splitlines():
        if not row.startswith("hidden\t"):continue
        _,key,x,y,along,role=row.split("\t")
        if args.season:
            suffix=f" ({args.season})"
            if not key.endswith(suffix):continue
            key=key[:-len(suffix)]
        elif key.endswith(")"):
            continue
        if role!="Single":
            raise ValueError(f"Resolve the hidden {role} before packaging {key}.")
        hidden.setdefault(key,set()).add((int(x),int(y),along=="True"))

for file in sorted(args.source.glob("map-*.json")):
    model=json.loads(file.read_text(encoding="utf-8"))
    if not model.get("Edges"):continue
    model.pop("Surfaces",None)
    remove=hidden.get(model["Map"],set())
    if remove:
        keep=[i for i,edge in enumerate(model["Edges"]) if edge_key(edge) not in remove]
        if len(model["Edges"])-len(keep)!=len(remove):
            raise ValueError(f"The audit does not match {model['Map']}.")
        for field in ("Edges","CliffGuideHeights"):
            model[field]=[model[field][i] for i in keep]
        for field in ("SingleEdges","NativeGuides"):
            model[field]=[edge for edge in model[field] if edge_key(edge) not in remove]
        model["Stencils"]=[piece for piece in model["Stencils"] if edge_key(piece["Edge"]) not in remove]
    if args.season:
        name=args.season+"-"+file.name+".gz"
        with (args.destination/name).open("wb") as stream:
            with gzip.GzipFile(filename="",mode="wb",fileobj=stream,mtime=0) as archive:
                archive.write(json.dumps(model,separators=(",",":")).encode("utf-8"))
        continue
    def encode(obj):return json.dumps(obj, separators=(", ",": "))
    rows=[]
    for key,value in model.items():
        label=f'  "{key}": '
        if isinstance(value,list) and value and isinstance(value[0],dict):
            rows.append(label+"[\n"+",\n".join("    "+encode(item) for item in value)+"\n  ]")
        else:
            rows.append(label+encode(value))
    (args.destination/file.name).write_text("{\n"+",\n".join(rows)+"\n}\n",encoding="utf-8",newline="\n")
