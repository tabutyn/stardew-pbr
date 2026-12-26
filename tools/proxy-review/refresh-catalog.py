"""Refresh proxy meshes from a new catalog, keeping local reference images and IDs."""
import argparse
import json
from pathlib import Path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--previous", required=True, type=Path)
    parser.add_argument("--catalog", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    previous = json.loads(args.previous.read_text(encoding="utf-8"))
    current = json.loads(args.catalog.read_text(encoding="utf-8"))
    new_models = {m["id"]: m for m in current["models"]}
    if len(new_models) != len(current["models"]):
        parser.error("duplicate IDs in the new catalog")
    meshes, indices, models = [], {}, []
    refreshed = changed = retained = 0

    def add_mesh(mesh):
        key = json.dumps(mesh, sort_keys=True, separators=(",", ":"))
        if key not in indices:
            indices[key] = len(meshes)
            meshes.append(mesh)
        return indices[key]

    for old in previous["models"]:
        new = new_models.pop(old["id"], None)
        old_mesh = previous["meshes"][old["mesh"]]
        if new is None:
            model = dict(old)
            mesh = old_mesh
            retained += 1
        else:
            model = {**old, **{k: v for k, v in new.items() if k not in ("reference", "mesh")}}
            mesh = current["meshes"][new["mesh"]]
            refreshed += 1
            changed += mesh != old_mesh
        model["mesh"] = add_mesh(mesh)
        models.append(model)
    result = {**previous, "revision": current["revision"] + "-local-preview",
              "shared": current["shared"], "models": models, "meshes": meshes}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
    print(f"Refreshed {refreshed} models ({changed} changed), retained {retained} local entries; "
          f"{len(new_models)} new entries need references")


if __name__ == "__main__":
    main()
