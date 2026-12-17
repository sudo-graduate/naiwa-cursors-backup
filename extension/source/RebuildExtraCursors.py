"""Rebuild the extra CUR files from the included masters and hotspot manifest.

Requires Python 3, Pillow and NumPy. Use --verify to compare with the package,
or --output DIRECTORY to write regenerated files to a separate directory.
"""
import argparse
import json
from pathlib import Path
import struct

import numpy as np
from PIL import Image


EXTENSION = Path(__file__).resolve().parent.parent
SIZES = (32, 48, 64, 72, 96, 128, 256)


def frame(image, size):
    rgba = np.array(image.resize((size, size), Image.Resampling.LANCZOS).convert('RGBA'))
    alpha = rgba[:, :, 3].copy()
    rgba[alpha == 0, :3] = 0
    bgra = rgba[:, :, [2, 1, 0, 3]][::-1].copy()
    mask = np.packbits((alpha == 0).astype(np.uint8), axis=1)
    row_bytes = ((size + 31) // 32) * 4
    if mask.shape[1] < row_bytes:
        mask = np.pad(mask, ((0, 0), (0, row_bytes - mask.shape[1])))
    mask = mask[::-1].copy()
    header = struct.pack('<IiiHHIIiiII', 40, size, size * 2, 1, 32, 0,
                         size * size * 4 + mask.nbytes, 0, 0, 0, 0)
    return header + bgra.tobytes() + mask.tobytes()


def cursor(image, hotspot):
    frames = []
    for size in SIZES:
        x, y = (max(0, min(size - 1, round(value * size / 1024))) for value in hotspot)
        frames.append((size, x, y, frame(image, size)))
    offset = 6 + 16 * len(frames)
    table, body = [], bytearray()
    for size, x, y, data in frames:
        table.append(struct.pack('<BBBBHHII', size % 256, size % 256, 0, 0, x, y, len(data), offset))
        body.extend(data)
        offset += len(data)
    return struct.pack('<HHH', 0, 2, len(frames)) + b''.join(table) + body


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument('--verify', action='store_true')
    mode.add_argument('--output', type=Path)
    args = parser.parse_args()
    manifest = json.loads((EXTENSION / 'asset-manifest.json').read_text(encoding='utf-8'))
    if args.output:
        args.output.mkdir(parents=True, exist_ok=True)
    for item in manifest:
        image = Image.open(EXTENSION / item['master']).convert('RGBA')
        if image.size != (1024, 1024):
            raise ValueError(f'Unexpected master size: {item["master"]}')
        result = cursor(image, item['hotspot_1024'])
        if args.verify:
            if result != (EXTENSION / 'cursors' / item['file']).read_bytes():
                raise ValueError(f'The regenerated file differs: {item["file"]}')
        else:
            destination = args.output / item['file']
            if destination.exists():
                raise FileExistsError(destination)
            destination.write_bytes(result)
    print(f'{"Verified" if args.verify else "Rebuilt"} {len(manifest)} extra cursor files.')


if __name__ == '__main__':
    main()
