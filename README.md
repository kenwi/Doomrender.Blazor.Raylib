# Doomrender

Draw a map in plan view, press **P** to fly through it, and press **P** again to keep editing.
The native and Blazor WebAssembly hosts run the same Rayforge game. The renderer uses
depth-tested triangle meshes, not raycasting. The sample and generated pixel art are original.

## Start

Use .NET 10 (10.0.4xx) with `wasm-tools`. `NuGet.config` expects Rayforge 0.1.0-preview.2
in `../Rayforge/nuget-local`. Run `./scripts/pack.sh` in the adjacent Rayforge checkout
if the packages are missing.

```sh
dotnet build
DOOMRENDER_FULLSCREEN=1 dotnet run --project Desktop
dotnet run --project Web --urls http://127.0.0.1:5276
```

Open the printed URL in a WebGL-capable browser. Click the canvas for keyboard focus.
Desktop starts at 1280x720 without the fullscreen option. F11 toggles fullscreen.

## Edit

- **New** starts a blank map. Ctrl+Z restores the previous map.
- **V** selects. Click a sector to change floor, ceiling, sky or surface materials.
  Drag a corner to reshape both sides of a shared boundary.
- **D** starts a polygon. Click corners, then the first corner or Enter to close.
  Backspace removes the last point. Escape or right-click cancels.
  Use both endpoints of an existing edge to join a new room. Crossings, partial
  overlaps and stacked rooms are invalid. Floors and ceilings are flat.
- Hover an edge and press **I** to split it at the pointer, or select it for a midpoint split.
  Split twice to define the width of a window. Select the middle shared segment,
  add a window and adjust its sill and lintel. Both heights must fit both rooms.
  Shared segments without a window open wherever the rooms overlap vertically.
- **B** places a sprite. Choose an image, click to place, then adjust its elevation
  (absolute base height), horizontal and vertical image offsets (world units).
  Drag the marker to move the anchor. Positive offsets shift the image right and up.
- Wheel zooms at the pointer. Pan with the arrows (Shift for faster scrolling),
  middle drag or Space + left drag. **F** fits the map.
  **G** toggles half-unit snapping. Hold Shift for free placement.
- Delete removes the selection. Ctrl+Z undoes, Ctrl+Y or Ctrl+Shift+Z redoes.

## Play, split view and lighting

**R** starts Play in the first room with standing space. WASD moves and strafes,
Shift runs, and the mouse or arrows turn the view. Click in the browser to capture
the mouse. Home respawns. R or Escape returns to the editor. The player slides
along walls, steps up ledges up to 0.55 units and falls off higher drops.
Windows block movement. Sprites are decorative. In the courtyard sample, turn
right at spawn and follow the angled passage to the outdoor steps.

**Tab** or **Split** opens a live view to the right. Hover that pane to fly
with WASD and Q/E, look with right drag or arrows, and press Home to reset.
Edits, valid drag positions, undo and redo update the view without moving the camera.

**L** switches between the original shading and stepped distance lighting in any
mode. Select a sector and change **Light** (0-255, default 192) to set its
brightness. Directional contrast makes perpendicular walls easier to distinguish.

## Free flight

**P** enters 3D. Click in the browser to capture the mouse. Use mouse or arrows to
look, WASD to fly, Q/E to descend/ascend, and Shift for speed. Home resets the view
inside the first sector. The camera can fly through walls. Press P to return.

## Maps

Both hosts start with `Assets/Maps/Courtyard.json`. Use **Save** and **Open** or
Ctrl+S and Ctrl+O. The browser downloads and imports JSON. Desktop writes to
`$XDG_DATA_HOME/Doomrender/map.json` (normally `~/.local/share/Doomrender/map.json`
on Linux). Set `DOOMRENDER_MAP_PATH` to choose another file. Save replaces that
file. Opening a valid map replaces the current map and clears history.

`Game/Play` owns player movement and collision. `Game/Editing` owns drawing and
edit history, `Game/Rendering` owns flight, lighting and GPU
resources, and `Game/Storage` connects to host file operations. `Game/Maps` contains
the versioned document, validation and triangulation shared by these features.
Map X/Y correspond to world X/Z. Every pair of consecutive vertex indices, including
the last and first, defines an edge. Sharing the indices shares the edge.

## Checks

Run `dotnet run --project Tests` for headless checks. For the optional fullscreen
exchange test, start Web on port 5276, install `playwright-core` for Node and use
Chromium (`CHROMIUM` overrides `/usr/bin/chromium`). From this directory run:

```sh
node Tests/browser.cjs
dotnet run --project Tests -- --fullscreen
DOOMRENDER_MAP_PATH=artifacts/desktop.json node Tests/browser.cjs
```

The tests write only to `artifacts/` for screenshots and exchanged maps.
