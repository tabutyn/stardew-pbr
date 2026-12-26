"""Crop native barn sheets to the building frame, excluding door animation rows."""
import argparse
import base64
import json
import struct
import zlib
from pathlib import Path


def crop_frame(url, width=112, height=112):
    data = base64.b64decode(url.split(",", 1)[1])
    pos, compressed = 8, bytearray()
    while pos < len(data):
        size = struct.unpack_from(">I", data, pos)[0]
        kind, chunk = data[pos + 4:pos + 8], data[pos + 8:pos + 8 + size]
        if kind == b"IHDR":
            w, h, depth, color, comp, filt, interlace = struct.unpack(">IIBBBBB", chunk)
        elif kind == b"IDAT":
            compressed.extend(chunk)
        pos += size + 12
    if w != width or h < height or (depth, color, comp, filt, interlace) != (8, 6, 0, 0, 0):
        raise ValueError("Expected an unscaled, noninterlaced RGBA barn sheet")
    stride = w * 4
    raw = zlib.decompress(compressed)[:height * (stride + 1)]
    mask = bytearray((width * height + 7) // 8)
    previous = bytearray(stride)
    for y in range(height):
        start = y * (stride + 1)
        mode = raw[start]
        row = bytearray(raw[start + 1:start + stride + 1])
        for x in range(stride):
            a = row[x - 4] if x >= 4 else 0
            b = previous[x]
            c = previous[x - 4] if x >= 4 else 0
            if mode == 0:
                predictor = 0
            elif mode == 1:
                predictor = a
            elif mode == 2:
                predictor = b
            elif mode == 3:
                predictor = (a + b) // 2
            elif mode == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                predictor = a if pa <= pb and pa <= pc else b if pb <= pc else c
            else:
                raise ValueError("Unknown PNG filter")
            row[x] = (row[x] + predictor) & 255
        for x in range(width):
            i = y * width + x
            if row[x * 4 + 3] > 24:
                mask[i >> 3] |= 1 << (i & 7)
        previous = row

    def chunk(kind, value):
        return (struct.pack(">I", len(value)) + kind + value +
                struct.pack(">I", zlib.crc32(kind + value) & 0xffffffff))

    png = (b"\x89PNG\r\n\x1a\n" +
           chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)) +
           chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b""))
    return ("data:image/png;base64," + base64.b64encode(png).decode(),
            base64.b64encode(mask).decode())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    data = json.loads(args.input.read_text())
    for model in data["models"]:
        if model["id"] not in ("design-Barn", "design-LargeBarn", "design-DeluxeBarn"):
            continue
        ref = model["reference"]
        source = ref.get("fullImage") or ref["image"]
        ref["image"], ref["mask"] = crop_frame(source)
        ref.pop("fullImage", None)
        ref.update(mode="frame", width=112, height=112)
        model.update(w=112, h=112)
    args.output.write_text(json.dumps(data, ensure_ascii=False, separators=(",", ":")))


if __name__ == "__main__":
    main()
