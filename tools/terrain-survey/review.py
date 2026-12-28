"""Create a local review sheet of matching color, height and orbit windows."""
from pathlib import Path
from urllib.parse import unquote
import argparse
import gzip
import json
import struct

import numpy as np
from PIL import Image, ImageDraw
from fit import INK, TELEMETRY


def source(path):
    with path.open("rb") as stream:
        w, h, x, y, _, _, _ = struct.unpack("<6if", stream.read(28))
        result = np.fromfile(stream, dtype=TELEMETRY, count=w * h).reshape(h, w)
    return x, y, w, h, result


def guides(directory, key, season):
    name = "map-" + key + ".json"
    fitted = directory / (season + "-" + name + ".gz")
    raw = directory / name
    if fitted.is_file():
        return json.loads(gzip.decompress(fitted.read_bytes()))
    if raw.is_file():
        return json.loads(raw.read_bytes())
    return {}


def app():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("capture", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--season", choices=("spring", "summer", "fall", "winter"), required=True)
    parser.add_argument("--guides", type=Path, default=Path("src/TerrainSeeds"))
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    for path in sorted(args.capture.glob("*.bin")):
        key = path.name.rsplit(".", 3)[0]
        x, y, w, h, pixels = source(path)
        captured = path.with_name(f"{path.name}.camera-guides.json")
        strokes = json.loads(captured.read_bytes()) if captured.is_file() else guides(args.guides, key, args.season)
        packed = pixels["art"]
        rgb = np.stack([packed & 255, (packed >> 8) & 255, (packed >> 16) & 255], -1)
        color = Image.fromarray(rgb.astype(np.uint8))
        z = pixels["z"]
        valid = np.isfinite(z) & (pixels["flags"] & 32 == 0)
        shade = np.where(valid, np.clip((np.nan_to_num(z) + 136) * (240 / 360) + 8, 8, 248), 0)
        relief = Image.fromarray(shade.astype(np.uint8)).convert("RGB")
        fit = ImageDraw.Draw(color)
        contour = ImageDraw.Draw(relief)
        for line in strokes.get("Stencils") or ():
            points = (line["AX"] - x, line["AY"] - y, line["BX"] - x, line["BY"] - y)
            ink = INK[line["Line"]]
            fit.line(points, fill=ink, width=1)
            contour.line(points, fill=ink, width=1)
        mismatches = path.with_name(f"{path.name}.camera-errors.json")
        if mismatches.is_file():
            for sample in json.loads(mismatches.read_bytes()):
                point = (sample["X"] - x, sample["Y"] - y)
                contour.point(point, fill="#ff2857")
        for stair in strokes.get("Stairs") or ():
            points = (stair["AX"] - x, stair["AY"] - y, stair["BX"] - x, stair["BY"] - y)
            color_code = "#b7eb8c" if stair["Top"] else "#ff894e"
            fit.line(points, fill=color_code, width=2)
            contour.line(points, fill=color_code, width=2)
        panels = [("Native color and guides", color), ("Projected height and guides", relief)]
        for yaw, name in ((0, "Game angle"), (36, "Right orbit"), (324, "Left orbit")):
            raw = path.with_name(f"{path.name}.{yaw}.rgba")
            if raw.is_file():
                panels.append((name, Image.frombytes("RGBA", (w, h), raw.read_bytes()).convert("RGB")))
        size = (min(680, w), min(520, round(min(680, w) * h / w)))
        tile_w, tile_h = size[0], size[1] + 21
        sheet = Image.new("RGB", (tile_w * 3 + 8, tile_h * ((len(panels) + 2) // 3) + 34), "#1d2431")
        pen = ImageDraw.Draw(sheet)
        pen.text((8, 7), f"{unquote(key)}   {args.season}   source window ({x}, {y})", fill="#e4e9f2")
        for k, (label, panel) in enumerate(panels):
            u = 4 + (k % 3) * tile_w
            v = 26 + (k // 3) * tile_h
            pen.text((u + 4, v), label, fill="#e4e9f2")
            panel.thumbnail(size, Image.Resampling.NEAREST)
            sheet.paste(panel, (u, v + 17))
        sheet.save(args.output / (path.stem + ".png"))


if __name__ == "__main__":
    app()
