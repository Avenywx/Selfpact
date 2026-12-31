#!/usr/bin/env python3
"""Draws the Selfpact icon: a 24-hour dial with a five-hour arc marked out of it.

Usage: python tools/make_icon.py src/FiveHourLimit.App/Assets/app.ico

Pure standard library, so the icon can be regenerated on any machine.
"""
import math
import struct
import sys
import zlib
from pathlib import Path

SIZES = [16, 24, 32, 48, 64, 128, 256]
SUPERSAMPLE = 4

BACKGROUND = (0x12, 0x33, 0x2C)
RING = (0xE7, 0xEC, 0xE8)
WEDGE = (0x45, 0xB8, 0x9F)

CORNER_RADIUS = 0.22
RING_INNER = 0.2625
RING_OUTER = 0.3375
WEDGE_RADIUS = 0.20
WEDGE_DEGREES = 75  # five hours of a 24-hour dial


def sample(x, y, size):
    """Colour (r, g, b, a) of one point, coordinates and sizes in pixels."""
    radius = CORNER_RADIUS * size
    nearest_x = min(max(x, radius), size - radius)
    nearest_y = min(max(y, radius), size - radius)
    if (x - nearest_x) ** 2 + (y - nearest_y) ** 2 > radius**2:
        return (0, 0, 0, 0)

    dx = x - size / 2
    dy = y - size / 2
    distance = math.hypot(dx, dy)
    if distance <= WEDGE_RADIUS * size:
        angle = (math.degrees(math.atan2(dx, -dy)) + 360) % 360  # clockwise from 12 o'clock
        if angle <= WEDGE_DEGREES:
            return WEDGE + (255,)
    if RING_INNER * size <= distance <= RING_OUTER * size:
        return RING + (255,)
    return BACKGROUND + (255,)


def render(size):
    """Returns the image as RGBA bytes, top row first."""
    pixels = bytearray()
    samples = SUPERSAMPLE * SUPERSAMPLE
    for y in range(size):
        for x in range(size):
            red = green = blue = alpha = 0
            for sy in range(SUPERSAMPLE):
                for sx in range(SUPERSAMPLE):
                    r, g, b, a = sample(x + (sx + 0.5) / SUPERSAMPLE, y + (sy + 0.5) / SUPERSAMPLE, size)
                    red += r * a
                    green += g * a
                    blue += b * a
                    alpha += a
            if alpha == 0:
                pixels += bytes((0, 0, 0, 0))
            else:
                pixels += bytes((round(red / alpha), round(green / alpha), round(blue / alpha), round(alpha / samples)))
    return bytes(pixels)


def png_bytes(size, rgba):
    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    rows = b"".join(b"\x00" + rgba[y * size * 4:(y + 1) * size * 4] for y in range(size))
    header = struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b"")


def dib_bytes(size, rgba):
    """A 32-bit device-independent bitmap with the transparency mask an icon entry needs."""
    header = struct.pack("<IiiHHIIiiII", 40, size, size * 2, 1, 32, 0, size * size * 4, 0, 0, 0, 0)

    colour_rows = bytearray()
    mask_stride = ((size + 31) // 32) * 4
    mask_rows = bytearray()
    for y in range(size - 1, -1, -1):
        mask = bytearray(mask_stride)
        for x in range(size):
            offset = (y * size + x) * 4
            r, g, b, a = rgba[offset:offset + 4]
            colour_rows += bytes((b, g, r, a))
            if a == 0:
                mask[x // 8] |= 0x80 >> (x % 8)
        mask_rows += mask

    return header + bytes(colour_rows) + bytes(mask_rows)


def ico_bytes(images):
    header = struct.pack("<HHH", 0, 1, len(images))
    offset = 6 + 16 * len(images)
    entries = bytearray()
    blobs = bytearray()
    for size, data in images:
        entries += struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(data), offset)
        blobs += data
        offset += len(data)
    return header + bytes(entries) + bytes(blobs)


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)

    target = Path(sys.argv[1])
    target.parent.mkdir(parents=True, exist_ok=True)

    # The largest entry is stored as PNG; the smaller ones as bitmaps for the widest compatibility.
    images = []
    for size in SIZES:
        rgba = render(size)
        images.append((size, png_bytes(size, rgba) if size == 256 else dib_bytes(size, rgba)))

    target.write_bytes(ico_bytes(images))
    print(f"wrote {target} ({target.stat().st_size} bytes, {len(images)} sizes)")


if __name__ == "__main__":
    main()
