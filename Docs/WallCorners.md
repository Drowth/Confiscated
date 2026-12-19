# Wall corners

Full game only (`DemoBuild.On` skips it). `Assets/Scripts/Confiscated/WallCorners.cs` runs once when `SchoolLayout` loads and
builds three collider-free, shadow-free meshes under a runtime object called `Wall corners (runtime)`. Nothing is saved into
the scene, so hand edits to walls are picked up on the next Play.

It reads the bounds of every renderer wearing `M_Wall_Corridor`, turns them into a grid of solid cells and looks at each
vertical edge that runs from the floor to at least 2 m:

- **Notch fillers.** Two walls meeting at a corner each stop on the other's centre line, which left a 7.5 cm step on the
  outside of the corner. Each notch (up to 20 cm) is filled in the wall's own material with the same world-space UVs, so the
  paint and the dado band carry round.
- **Corner beads.** Each outside corner gets an L-shaped bead in the door-frame trim (`M_Painted_Trim_Pencil`, borrowed from
  a scene renderer): 6 cm up each wall, 12 mm proud, floor to ceiling. Skipped within 5 cm of a door post (`PostL`/`PostR`).
- **Inside-corner shade.** Each inside corner gets a 16 cm strip on both walls that multiplies the wall by a grey ramp
  (`Resources/Shaders/WallCornerShade.shader`), so it works under any lighting.

Corners with no `Ceiling` overhead on their open side are outdoors (brick skin) and are left alone. The console logs the
counts on load: `[WallCorners] 69 notches filled, 72 corner beads, 89 shaded inside corners.` (figures for the 2026-12-19 scene).

Tuning is the constants at the top of the class: `Proud`, `Arm`, `ShadeWidth`, `ShadeDark`, `ShadeMid`.
