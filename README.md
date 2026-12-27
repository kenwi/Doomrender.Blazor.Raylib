# Doomrender

Draw a map in plan view, press **P** to fly through it, and press **P** again to keep editing.
The native and Blazor WebAssembly hosts run the same Rayforge game. The renderer uses
depth-tested triangle meshes, not raycasting. The sample and generated pixel art are original.

## Start

Use .NET 11 (11.0.1xx) with `wasm-tools`. `NuGet.config` expects Rayforge 0.1.0-preview.2
in `../Rayforge/nuget-local`. Run `./scripts/pack.sh` in the adjacent Rayforge checkout
if the packages are missing.

```sh
dotnet build
DOOMRENDER_FULLSCREEN=1 dotnet run --project Desktop
dotnet run --project Web --urls http://127.0.0.1:5276
```

Open the printed URL in a WebGL-capable browser. Click the canvas for keyboard focus.
The web canvas fills the browser window. Desktop starts at 1280x720 without the fullscreen option. F11 toggles fullscreen.

The published web build is at https://kenwi.github.io/Doomrender.Blazor.Raylib/.
Pushes to `main` deploy it through the Pages workflow.

## Edit

- **New** opens a blank map without closing your current work. F2 cycles between open maps.
- **V** selects. Click a sector to change floor, ceiling, sky or surface materials.
  Drag a corner to reshape both sides of a shared boundary.
- **D** starts a polygon. Click corners, then the first corner or Enter to close.
  Backspace removes the last point. Escape cancels.
  Use both endpoints of an existing edge to join a new room. Crossings, partial
  overlaps and stacked rooms are invalid. Floors and ceilings are flat.
- To divide a sector, press **D** and click an existing boundary vertex.
  Optionally add bends inside the sector. Hover another boundary vertex until
  **SPLIT** appears, then click it. Both sides inherit the original properties;
  the new sector is selected. **Ctrl+Z** undoes the whole cut.
- Hover an edge and press **I** to insert a vertex at the amber marker. Both
  insertion and midpoint splits snap to the nearest grid line crossing the
  edge without bending it. Hold **Shift** to bypass snapping once, or select
  an edge and turn **Snap inserts** off to keep snapping only for other tools.
  Split twice to define the width of a window. Select the middle shared segment,
  add a window and adjust its sill and lintel. Both heights must fit both rooms.
  **Auto depth** extends the sill and lintel to a parallel wall within 2 units,
  otherwise 0.25 units toward the sky sector or the second sector. Adjust
  **Depth** in 0.125-unit steps: positive extends into the second sector in
  map order, negative into the first, and zero is flat. The amber outline
  shows the footprint. **Reset to auto depth** restores automatic alignment.
  Unmarked shared segments open wherever the rooms overlap vertically.
- Select a shared segment and choose **Add door**. The pink outline shows
  the door centered on the edge. **Depth** sets its total thickness from
  0.125 to 2 units (default 0.5). Split the edge first to set the width.
  In Play, stand within 0.8 units of either face, look toward the door and
  press **Space**. The panels close automatically once the doorway is clear
  and at least 2.5 seconds have elapsed since activation.
- Select a sector and choose **Lift settings → Enable lift**. Choose **Up**
  or **Down** and set **Travel** in 0.25-unit steps. Only the floor moves.
  For example, to reach a landing at height 3 from floor 1, choose Up and
  travel 2. Leave at least 1.8 units of clearance above the higher stop.
  Stand on the floor in Play and press **Space**. A nearby door you're
  facing takes priority. With **Auto return** off, press Space again at the
  destination to go back. With it on, **Wait (s)** starts on arrival and
  the lift returns even if you step off. Home resets lifts to their start.
- **B** places a sprite. Choose an image, click to place, then adjust its elevation
  (absolute base height), horizontal and vertical image offsets (world units).
  Drag the marker to move the anchor. Positive offsets shift the image right and up.
- Wheel zooms at the pointer. Pan with the arrows (Shift for faster scrolling),
  right drag, middle drag or Space + left drag. **F** fits the map.
  Press **[** for a finer grid or **]** for a coarser grid, or use the **- / +**
  buttons at the bottom left. Snap sizes range from 0.125 to 8 units (default
  0.5). **G** or the size label toggles snapping. Hold Shift for free placement.
- Delete removes the selection. Ctrl+Z undoes, Ctrl+Y or Ctrl+Shift+Z redoes.
- **H** hides the toolbar, status bar and inspector navigation help. Press **H**
  again to restore them. The map, inspector and split view keep working.

## Play, split view and lighting

**R** starts Play in the first room with standing space. WASD moves and strafes,
Shift runs, and the mouse or arrows turn the view. Click in the browser to capture
the mouse. Home respawns. R or Escape returns to the editor. The player slides
along walls, steps up ledges up to 0.55 units and falls off higher drops.
Windows block movement. Sprites are decorative. In the courtyard sample, turn
right at spawn and follow the angled passage to the outdoor steps.

**Tab** or **Split** opens a live view to the right. Hover that pane to fly
with WASD and Q/E, look with right drag or arrows, and press Home to reset.
Click a wall, floor or ceiling in that view to select the face. The inspector
then changes its texture and **Offset X** / **Offset Y** in 0.125-unit steps.
Edits, valid drag positions, undo and redo update the view without moving the camera.

**L** switches between the original shading and stepped distance lighting in any
mode. Select a sector and change **Light** (0-255, default 192) to set its
brightness. Directional contrast makes perpendicular walls easier to distinguish.

## Free flight

**P** enters 3D. Click in the browser to capture the mouse. Use mouse or arrows to
look, WASD to fly, Q/E to descend/ascend, and Shift for speed. Home resets the view
inside the first sector. The camera can fly through walls. Click to select the
face under the crosshair, then change its texture and offsets in the panel.
**Look** recaptures the mouse. Escape clears the face, then returns. Press P to return.

## Maps

Both hosts start in **Cinder Meridian**. Press **M** or Ctrl+O to open **Maps**.
Click an open map to resume its editor, or a bundled or saved map to open a new
copy. Open maps retain separate selections, zoom levels and undo histories.
An asterisk marks edits. Close a changed map with **Close**, then **Discard**.
Save before quitting or reloading: open documents exist only for this session.

**Ctrl+S** saves the current map under its existing name. The first save, and
**Save**, open the naming dialog. Type a name and press Enter, or select an
existing save and confirm replacement. Use 1-32 letters, digits, spaces, `_`
or `-`. Bundled examples are read-only. Browser saves are local to the current
browser profile and site (including the port). Desktop saves live in
`~/.local/share/Doomrender/Maps` on a default Linux setup.

Use **Import JSON** / **Export JSON** in Maps (Ctrl+Shift+O / Ctrl+Shift+S)
to exchange files. The browser uses a file picker and downloads. Desktop uses
`$XDG_DATA_HOME/Doomrender/map.json`, including for pre-library saves.
`DOOMRENDER_MAP_PATH` overrides that exchange file; the library uses a sibling
`Maps` folder. Export replaces the exchange file, not the named saves.

### Exploring E1M1 - Hangar

Press **M**, choose **E1M1 - Hangar**, then press **R**. Turn left for the
raised lookout or follow the passage ahead through the computer room to the
zigzag causeway. Use **Space** up close to open doors. The slime is decorative and the
exit console is a landmark. This adaptation uses estimated heights and lighting.
Run `python Tools/e1m1.py` to regenerate the map.

### Exploring Hangar Nine

Press **M**, choose **Hangar Nine**, then press **R**. From the turbine hall,
climb the north stairs to the control room or follow the runway east to the
open apron. The sunken fuel depot loops back to arrivals. To regenerate the
bundled map from the project root, run `python Tools/hangar.py`.

### Exploring Cinder Meridian

Press **R** at the crystal shrine. Facing the crystal, go straight through the
golden passage to reach the forge and the basalt gorge beyond it. The gorge
loops south toward the cathedral. Turn left at spawn instead for the research
block. Its north stairs lead to the observatory and the path down to the
filtration tanks. West of the lab is the ice grotto. Follow the cargo bays
south toward the generators and the pine cloister. Lava and waste are visual
surfaces, not damage zones.

`Assets/Maps/CinderMeridian.json` is an ordinary editable map, not hardcoded
runtime geometry. `python Tools/cinder_meridian.py` regenerates that bundled
file from its source layout. The smaller **Courtyard** remains in Maps.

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
