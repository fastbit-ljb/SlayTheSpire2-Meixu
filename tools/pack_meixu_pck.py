#!/usr/bin/env python3
"""Multi-core Godot 4.5 PCK v3 packer for Meixu with Lanczos card scaling & mipmaps.

Keeps master 1000x760 / 606x852 card portraits untouched on disk while packing:
  - images/card_portraits/*.png -> 500x380 (standard) / 500x703 (Ancient)
  - Full premultiplied-alpha-safe Lanczos mipmap chains for textures >= 64 px
  - Verified Godot 4.5 GST2 lossless WebP format:
      0x0C800000 = lossless WebP with mipmaps
      0x0D000000 = lossless WebP without mipmaps
"""
from __future__ import annotations

import argparse
import concurrent.futures
import hashlib
import io
import os
import struct
import sys
import tempfile
import time
from pathlib import Path

try:
    from PIL import Image, ImageFilter
except ImportError:
    print(
        "[pack_meixu_pck] Pillow is required. Install it with `python -m pip install Pillow`.",
        file=sys.stderr,
    )
    raise SystemExit(2)

PROJECT_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_SOURCE_DIR = PROJECT_ROOT / "Meixu"
DEFAULT_OUTPUT_PCK = PROJECT_ROOT / "Meixu.pck"
EXCLUDED_NAMES = {".gen_sprite.log"}
UNSUPPORTED_EXT = {".gdextension", ".gdscript", ".gdshader"}


def _prepare_premultiplied_source(image: Image.Image) -> tuple[Image.Image, bool]:
    """Return (source_for_resize, is_premultiplied). Fully opaque images skip premultiplication."""
    alpha = image.getchannel("A")
    if alpha.getextrema() == (255, 255):
        return image, False

    w0, h0 = image.size
    buf = bytearray(image.tobytes())
    for i in range(0, len(buf), 4):
        a = buf[i + 3]
        if a == 0:
            buf[i] = 0
            buf[i + 1] = 0
            buf[i + 2] = 0
        elif a < 255:
            buf[i] = (buf[i] * a + 127) // 255
            buf[i + 1] = (buf[i + 1] * a + 127) // 255
            buf[i + 2] = (buf[i + 2] * a + 127) // 255
    return Image.frombytes("RGBA", (w0, h0), bytes(buf)), True


def _resize_from_prepared(
    original: Image.Image,
    prepared: Image.Image,
    is_premultiplied: bool,
    target_size: tuple[int, int],
) -> Image.Image:
    """Resize to target_size with Lanczos; unpremultiply alpha when needed to avoid dark fringes."""
    if original.size == target_size:
        return original
    resized = prepared.resize(target_size, Image.Resampling.LANCZOS)
    if not is_premultiplied:
        return resized

    rbuf = bytearray(resized.tobytes())
    for i in range(0, len(rbuf), 4):
        a = rbuf[i + 3]
        if a == 0:
            rbuf[i] = 0
            rbuf[i + 1] = 0
            rbuf[i + 2] = 0
        elif a < 255:
            rbuf[i] = min(255, (rbuf[i] * 255 + (a >> 1)) // a)
            rbuf[i + 1] = min(255, (rbuf[i + 1] * 255 + (a >> 1)) // a)
            rbuf[i + 2] = min(255, (rbuf[i + 2] * 255 + (a >> 1)) // a)
    return Image.frombytes("RGBA", target_size, bytes(rbuf))


def _target_dimensions_for_asset(relative: str, width: int, height: int) -> tuple[int, int]:
    """Scale 1000x760 / 606x852 master card portraits to 2x inspect resolution (500x380 / 500x703)."""
    if relative.startswith("images/card_portraits/") and width > 500:
        return (500, round(height * 500 / width))
    return (width, height)


def _encode_png_to_ctex_entry(args: tuple[str, str, str]) -> list[tuple[str, bytes]]:
    """Worker: convert one PNG into Godot 4.5 lossless WebP GST2 .ctex (with full mipmap chain for >=64px)."""
    path_str, relative, prefix = args
    path = Path(path_str)
    resource_path = f"res://{prefix}/{relative}"
    digest = hashlib.md5(resource_path.encode("utf-8")).hexdigest()
    ctex_name = f"{path.name}-{digest}.ctex"
    ctex_entry = f".godot/imported/{ctex_name}"
    import_entry = f"{prefix}/{relative}.import"
    ctex_path = f"res://{ctex_entry}"

    with Image.open(path) as source:
        master = source.convert("RGBA")
        src_w, src_h = master.size
        width, height = _target_dimensions_for_asset(relative, src_w, src_h)
        # Generate premultiplied-alpha-safe Lanczos mipmaps for all textures >=64px (including Spine 1.0x atlases)
        generate_mipmaps = max(width, height) >= 64

        mip_sizes: list[tuple[int, int]] = [(width, height)]
        if generate_mipmaps:
            mw, mh = width, height
            while mw > 1 or mh > 1:
                mw = max(1, mw // 2)
                mh = max(1, mh // 2)
                mip_sizes.append((mw, mh))

        is_spine = relative.startswith("spine/")
        prepared, is_premul = _prepare_premultiplied_source(master)
        chunks: list[bytes] = []
        for mip_idx, (mw, mh) in enumerate(mip_sizes):
            mip_img = _resize_from_prepared(master, prepared, is_premul, (mw, mh))
            if is_spine and mip_idx in (1, 2) and mw >= 256:
                r, g, b, a = mip_img.split()
                rgb = Image.merge("RGB", (r, g, b))
                sharp_rgb = rgb.filter(ImageFilter.UnsharpMask(radius=0.85, percent=65, threshold=3))
                # Apply sharpening strictly inside opaque interior so alpha silhouette edges stay halo-free
                interior_mask = a.filter(ImageFilter.MinFilter(3))
                final_rgb = Image.composite(sharp_rgb, rgb, interior_mask)
                r2, g2, b2 = final_rgb.split()
                mip_img = Image.merge("RGBA", (r2, g2, b2, a))
            encoded = io.BytesIO()
            mip_img.save(encoded, format="WEBP", lossless=True, quality=85, method=4)
            payload = encoded.getvalue()
            chunks.append(struct.pack("<I", len(payload)) + payload)

    mipmap_count = len(mip_sizes) - 1
    flags = 0x0C800000 if mipmap_count > 0 else 0x0D000000
    header = b"".join(
        [
            b"GST2",
            struct.pack("<I", 1),
            struct.pack("<I", width),
            struct.pack("<I", height),
            struct.pack("<I", flags),
            struct.pack("<i", -1),
            bytes(12),
            struct.pack("<I", 2),
            struct.pack("<I", (height << 16) | width),
            struct.pack("<I", mipmap_count),
            struct.pack("<I", 5),
        ]
    )
    mip_flag_str = "true" if mipmap_count > 0 else "false"
    import_txt = (
        '[remap]\n\nimporter="texture"\ntype="CompressedTexture2D"\n'
        f'path="{ctex_path}"\nmetadata={{\n"vram_texture": false\n}}\n\n'
        f'[deps]\n\nsource_file="{resource_path}"\n'
        f'dest_files=["{ctex_path}"]\n\n[params]\n\ncompress/mode=0\n'
        "compress/high_quality=false\ncompress/lossy_quality=1.0\n"
        f"mipmaps/generate={mip_flag_str}\nmipmaps/limit=-1"
    ).encode("utf-8")
    return [(ctex_entry, header + b"".join(chunks)), (import_entry, import_txt)]


def pack_pck_parallel(source_dir: Path, res_prefix: str, output_path: Path) -> None:
    """Multi-core Godot 4.5 PCK v3 packer matching modmaker/scripts/pack_pck.py byte layout."""
    t0 = time.time()
    source_dir = source_dir.resolve()
    if not source_dir.is_dir():
        raise RuntimeError(f"Asset directory not found: {source_dir}")
    prefix = res_prefix.strip("/\\")
    if not prefix:
        raise RuntimeError("res prefix must not be empty")

    files = sorted(
        p for p in source_dir.rglob("*") if p.is_file() and p.name not in EXCLUDED_NAMES
    )
    bad = [
        p.relative_to(source_dir).as_posix()
        for p in files
        if p.suffix.lower() in UNSUPPORTED_EXT
    ]
    if bad:
        raise RuntimeError("Unsupported Godot asset(s): " + ", ".join(bad))

    entries: dict[str, bytes] = {}
    png_jobs: list[tuple[str, str, str]] = []
    for p in files:
        rel = p.relative_to(source_dir).as_posix()
        if p.suffix.lower() == ".png":
            png_jobs.append((str(p), rel, prefix))
        else:
            entries[f"{prefix}/{rel}"] = p.read_bytes()

    workers = max(1, min(os.cpu_count() or 4, 12))
    card_count = sum(1 for _p, rel, _pf in png_jobs if rel.startswith("images/card_portraits/"))
    print(
        f"[pack_meixu_pck] encoding {len(png_jobs)} PNG(s) "
        f"({card_count} card portraits -> max 500px wide + mipmaps) "
        f"+ {len(entries)} raw asset(s) across {workers} workers..."
    )
    with concurrent.futures.ProcessPoolExecutor(max_workers=workers) as ex:
        for pair in ex.map(_encode_png_to_ctex_entry, png_jobs, chunksize=4):
            for k, v in pair:
                entries[k] = v

    ordered = [(k, entries[k]) for k in sorted(entries)]
    header_size = 112
    align = 32
    indexed: list[tuple[str, bytes, int, bytes]] = []
    data_size = 0
    for path_k, data_v in ordered:
        rem = (header_size + data_size) % align
        if rem:
            data_size += align - rem
        indexed.append((path_k, data_v, data_size, hashlib.md5(data_v).digest()))
        data_size += len(data_v)

    output_path = output_path.resolve()
    output_path.parent.mkdir(parents=True, exist_ok=True)
    tmp_path: Path | None = None
    try:
        with tempfile.NamedTemporaryFile(
            mode="wb", dir=output_path.parent, suffix=".pck.tmp", delete=False
        ) as out:
            tmp_path = Path(out.name)
            out.write(b"GDPC")
            out.write(struct.pack("<I", 3))
            out.write(struct.pack("<III", 4, 5, 1))
            out.write(struct.pack("<I", 2))
            out.write(struct.pack("<q", header_size))
            out.write(struct.pack("<q", header_size + data_size))
            out.write(bytes(64))
            out.write(bytes(8))
            for _pk, data_v, rel_off, _dig in indexed:
                pad = (header_size + rel_off) - out.tell()
                if pad > 0:
                    out.write(bytes(pad))
                out.write(data_v)
            out.write(struct.pack("<I", len(indexed)))
            for pk, data_v, rel_off, dig in indexed:
                pb = pk.encode("utf-8")
                ppad = (4 - (len(pb) % 4)) % 4
                out.write(struct.pack("<I", len(pb) + ppad))
                out.write(pb)
                if ppad:
                    out.write(bytes(ppad))
                out.write(struct.pack("<q", rel_off))
                out.write(struct.pack("<q", len(data_v)))
                out.write(dig)
                out.write(struct.pack("<I", 0))
        os.replace(tmp_path, output_path)
        tmp_path = None
    finally:
        if tmp_path is not None:
            tmp_path.unlink(missing_ok=True)

    mb = output_path.stat().st_size / (1024 * 1024)
    print(
        f"[pack_meixu_pck] packed {len(ordered)} entries ({mb:.2f} MB) "
        f"-> {output_path} in {time.time() - t0:.1f}s"
    )


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Pack Meixu assets with Lanczos card portrait scaling and mipmaps"
    )
    parser.add_argument("--source-dir", type=Path, default=DEFAULT_SOURCE_DIR)
    parser.add_argument("--res-prefix", default="Meixu")
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT_PCK)
    args = parser.parse_args(argv)
    pack_pck_parallel(args.source_dir, args.res_prefix, args.output)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
