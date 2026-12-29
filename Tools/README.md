# Tools

Python 3 helpers for generating bundled maps and for the Doom WAD geometry experiment.
Run them from the project root.

## Map generators

These scripts write editable JSON into `Assets/Maps/`.

| Script | Output | Purpose |
| --- | --- | --- |
| `cinder_meridian.py` | `Assets/Maps/CinderMeridian.json` | Rebuild the Cinder Meridian sample. |
| `hangar.py` | `Assets/Maps/HangarNine.json` | Rebuild Hangar Nine. |
| `e1m1.py` | `Assets/Maps/E1M1Hangar.json` | Rebuild the E1M1 hangar adaptation from the supplied plan. |
| `sector_map.py` | none | Shared room, window, door, sprite and save helpers used by the generators. |

```sh
python Tools/cinder_meridian.py
python Tools/hangar.py
python Tools/e1m1.py
```

`sector_map.py` is a library. The generators import it and call `save()`.

## WAD conversion prototype

`wad_convert.py` is the Python prototype used to work out Doom map geometry conversion.
It reads `Assets/DOOM2.WAD` by default, converts MAP01 through MAP32, and prints a
per-map summary: output sectors, extracted faces, holed faces, failed faces, missing
source sectors, closed sectors, and a simplified overlap/crossing check.

```sh
python Tools/wad_convert.py
python Tools/wad_convert.py /path/to/DOOM2.WAD
```

The WAD is not part of the repository. Place a legitimate copy at `Assets/DOOM2.WAD`
before running the prototype. The editor loads maps through `Game/Maps/WadFile.cs`
and `Game/Maps/DoomMap.cs`; this script is the earlier conversion sketch, not the
runtime path.

## PDF extractor

`pdf_extractor.py` renders selected PDF pages to PNG images, one page per file.
It needs `pdftoppm` from poppler, and `pdfinfo` or the `pypdf` package to count pages.
Unless you pass `--output`, images are written to the current directory.

```sh
python Tools/pdf_extractor.py book.pdf 1-10
python Tools/pdf_extractor.py book.pdf 1-10 --name chapter-1
python Tools/pdf_extractor.py book.pdf 1-10 --name chapter-1 --output ./pages
```

`--name chapter-1` writes `chapter-1-1.png`, `chapter-1-2.png`, and so on.
Without `--name`, the PDF file name is the prefix.
