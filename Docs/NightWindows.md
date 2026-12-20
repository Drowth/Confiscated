# Night outside the windows

Full game only. While the power is off (Dark Mode, or a Twitch lights-out vote) the windows look out on a moonlit garden.

- `NightOutside` (runtime, nothing saved in the scene) raises the shader global `_OutdoorMoonlit` when a blackout begins and
  drops it when it ends. The demo never raises it and keeps the old flat dark background.
- `Confiscated/Pencil Scenery` (lawn, treelines, shrubs, birches, ivy) is no longer swapped for a lit copy in a blackout. It
  keeps its own cutout and dims itself to moonlight, plus whatever lamps reach it (the torch), through `SchoolLampLight` in
  `DarkModeLighting.hlsl`. The lit copies are the likely source of the stretched smears behind the glass (the cards' transparent parts
  being drawn; not confirmed in the editor).
- `Confiscated/Pencil Sky` stays as the camera background and turns deep blue with stars, a moon (low in the north-west,
  `MoonDirection`) and a halo. `Confiscated/Pencil Glass` loses most of its pale sheen so the strokes don't glow.
- Brick, render and the porch furniture are unchanged: still lit copies, dark until the torch finds them.
- The final escape's night (`WindowWatchers`, `_OutdoorNight`) is unchanged in normal mode.

Tuning: moonlight strength is the `half3(.05,.075,.15)` in `PencilScenery.shader`; sky colours, star density (`step(.983,h)`)
and the moon's size (`.040,.044` radians) are in `PencilSky.shader`.
