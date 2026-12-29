#!/usr/bin/env python3
"""Extract PDF pages to PNG images, one page per file."""

from __future__ import annotations

import argparse
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path


def parse_pages(spec: str, page_count: int) -> list[int]:
    spec = spec.strip()
    if not spec:
        raise ValueError("page range is empty")
    if "-" in spec:
        start_text, end_text = spec.split("-", 1)
        if not start_text.isdigit() or not end_text.isdigit():
            raise ValueError(f"invalid page range: {spec}")
        start, end = int(start_text), int(end_text)
    elif spec.isdigit():
        start = end = int(spec)
    else:
        raise ValueError(f"invalid page range: {spec}")
    if start < 1 or end < 1:
        raise ValueError("pages are numbered from 1")
    if start > end:
        raise ValueError(f"page range starts after it ends: {spec}")
    if end > page_count:
        raise ValueError(f"page {end} is past the last page ({page_count})")
    return list(range(start, end + 1))


def page_count(pdf: Path) -> int:
    if shutil.which("pdfinfo"):
        result = subprocess.run(
            ["pdfinfo", str(pdf)],
            check=True,
            capture_output=True,
            text=True,
        )
        for line in result.stdout.splitlines():
            if line.startswith("Pages:"):
                return int(line.split(":", 1)[1].strip())
    try:
        from pypdf import PdfReader
    except ImportError as exc:
        raise RuntimeError("need pdfinfo or the pypdf package to count pages") from exc
    return len(PdfReader(str(pdf)).pages)


def render_page(pdf: Path, page: int, destination: Path, dpi: int) -> None:
    if shutil.which("pdftoppm") is None:
        raise RuntimeError("pdftoppm is required (install poppler)")
    with tempfile.TemporaryDirectory() as tmp:
        prefix = Path(tmp) / "page"
        subprocess.run(
            [
                "pdftoppm",
                "-png",
                "-r",
                str(dpi),
                "-f",
                str(page),
                "-l",
                str(page),
                str(pdf),
                str(prefix),
            ],
            check=True,
        )
        rendered = sorted(Path(tmp).glob("page*.png"))
        if len(rendered) != 1:
            raise RuntimeError(f"expected one image for page {page}, got {len(rendered)}")
        destination.write_bytes(rendered[0].read_bytes())


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Extract PDF pages to PNG images, one page per file."
    )
    parser.add_argument("pdf", type=Path, help="path to the PDF")
    parser.add_argument("pages", help='page range, for example "1-10" or "4"')
    parser.add_argument(
        "-n",
        "--name",
        help='output name prefix, for example "chapter-1" writes chapter-1-1.png',
    )
    parser.add_argument(
        "-o",
        "--output",
        type=Path,
        default=Path.cwd(),
        help="output directory (default: current directory)",
    )
    parser.add_argument("--dpi", type=int, default=150, help="render resolution (default: 150)")
    args = parser.parse_args(argv)

    pdf = args.pdf.expanduser().resolve()
    if not pdf.is_file():
        print(f"PDF not found: {pdf}", file=sys.stderr)
        return 1
    if args.dpi < 36:
        print("dpi must be at least 36", file=sys.stderr)
        return 1

    try:
        pages = parse_pages(args.pages, page_count(pdf))
    except (ValueError, RuntimeError, subprocess.CalledProcessError) as exc:
        print(exc, file=sys.stderr)
        return 1

    output = args.output.expanduser()
    output.mkdir(parents=True, exist_ok=True)
    prefix = args.name if args.name else pdf.stem

    try:
        for page in pages:
            destination = output / f"{prefix}-{page}.png"
            render_page(pdf, page, destination, args.dpi)
            print(destination)
    except (RuntimeError, subprocess.CalledProcessError) as exc:
        print(exc, file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
