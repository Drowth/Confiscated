# Bouncy ball and RC car

Two more things to do when threatened, beside the wind-up duck (1 / right click) and the glue (2 / G), which are unchanged.
Both are in the demo too (since 2026-12-20), with the vent and the padlocked key cabinet.

## Bouncy ball: hotbar square 3, left click throws (see Inventory.md)

- Thrown where you're looking, real physics (`BallThrower`, `BouncyBall` in `BallThrower.cs`).
- From its first bounce until five seconds after its fourth, staff within 22 m go after it. It is the duck's pull
  (`ClockworkDecoy.Lure`, heard by `CaretakerAI.HearLure`), so it works mid-chase and on Mr Reed, and they stamp on it.
- Unlike the duck it moves, so they follow it as it rolls, and it goes off at once, where you throw it, but for less time.
- A ball nobody has stamped on can be picked back up (F) and thrown again. You carry two.

## RC car: hotbar square 4, left click drives, left click again lets go (see Inventory.md)

- Set down in front of you; the view goes into the car (`RcCarDriver.cs`). WASD or the left stick drives.
- The car's view wears the chase's VHS tape look for the whole drive (`HuntVhsEffect.CarView`); F8 scales or removes it.
- Headlights: one warm spot beam from the nose while it is being driven; they go out when the drive ends.
- The car has its own camera. The player's camera is switched off, not moved, and the ears stay with the body.
- Staff within 16 m go after it, same pull as the duck, and keep after it wherever it's driven. A boot to it for three
  seconds flattens it; drive out from under him (1.6 m) and he gives chase again. It is quicker than he is.
- Battery: 20 seconds of driving. Only the motor uses it: sitting still with the headlights on costs nothing. Let go
  early and the car waits where it stopped with the charge it has left; F picks it back up and the next drive carries on
  from there. Staff already after it can still get there first and stamp on it.
- Run flat, or stamped on, and another car is put out on the Classroom 4 teacher's desk, fully charged. There is always
  a car to be had, so the vent below can always be tried again.

## What the car is for: the air vent and the key cabinet (`AirVent.cs`)

- The school office key cabinet (where the STORE key hangs) is under a padlocked steel cover. The cover's key is at the
  far end of an air duct. Its vent is at the foot of the wall under the cabinet, too small for anyone but the car.
- Drive the car up to the vent (within 0.7 m) and it is in the duct, and you are still driving it, on its own camera
  with the tape look. The duct is dark: the headlights are the only light, bar a glimmer at the way out and off the key.
- The duct is a small maze (the `Plan` rows at the top of `AirVent.cs`: `#` wall, `S` way in, `E` way out, `K` key;
  0.8 m squares, 0.5 m high). Touch the key and it hooks onto the car. Drive back to the way out, just behind where you
  came in, and the car is back at the vent with the CABINET KEY, which is yours from then on.
- In the duct the car crawls (2.2 m/s) and the battery runs at half rate. Staff cannot hear it in there, and anyone who
  was after it gives up when it goes in.
- Never stuck: let go, a balloon, or a catch while in the duct rolls the car back out to the vent without the key (the
  key goes back to its spot). Flat in the duct: the key goes back and a new car is in Classroom 4.
- F on the cover then unlocks it and the cabinet works as before (read the tags, wrong key jangles).
- Objective line while the cabinet is shut: fetch the car, then drive it into the vent, then unlock the cabinet.
- Duct textures (Lee's, 20 Dec): `Assets/Resources/Art/Vent/T_Vent_Wall.png`, `T_Vent_Floor.png`, `T_Vent_Ceiling.png`, tiling,
  one tile per 0.8 m square. Overwrite to change; a missing one falls back to plain grey.
- Optional drawn art, picked up by name (prompts: project file story/ArtPrompts_Vent.md): in `Assets/Resources/Art/Vent/`
  `T_Vent_Mouth.png`, `T_Vent_Grille.png`, `T_CabinetCover.png`, `T_Vent_Exit.png`; in `Assets/Resources/Art/Items/`
  `T_Item_CabinetKey.png` (icon, and the key seen in the duct). Each missing one stays as boxes.
- Vent, duct and cover are built in code (primitives, placeholder look). The duct sits 30 m straight down under the
  vent. The scene is untouched. If the vent finds no bare wall or no floor in front of it, nothing is locked.
- Demo: none of this. The cabinet is open as before.
- You are standing in plain sight the whole time. Anyone who isn't after the car can still see and catch you;
  the car view says so ("HE'S SEEN YOU!") when someone is chasing you rather than it.
- It keeps to the NavMesh, so it goes where staff can walk and stops at walls, shut doors and anything solid.
- A catch, detention or a dialogue hands the view back first (`RcCarDriver.Abort`).

## Pickups

Put out in code at the start of a run (`Distractions.SpawnPickups`), so `SchoolLayout.unity` is not touched:

- Balls beside the ducks on the Art Room and Classroom 8 teacher's desks (on the desk where there's room, else the floor by it).
- The RC car on Classroom 4's teacher's desk, in place of that room's duck. That duck is moved, in code and in the
  full game only, to the floor of a dead end in the library maze (`Alcove 9,7`). The demo's library is locked, so there the
  duck stays on the desk and the car stands beside it.

To move one, add an empty object to the scene named `Ball pickup spot`, `Ball pickup spot 2` or `RC car pickup spot`.

## Art and sound, all optional, picked up by name

| What | File | Until it exists |
|---|---|---|
| Ball picture | `Assets/Resources/Art/Items/T_Item_Ball.png` | in, 19 Dec |
| Car picture | `Assets/Resources/Art/Items/T_Item_RCCar.png` | in, 19 Dec |
| Car view frame | `Assets/Resources/Art/UI/T_UI_CarView.png` | in, 19 Dec (two plain bars if missing) |
| Battery | `Assets/Resources/Art/UI/T_UI_CarBattery.png` (empty on top, full below) | in, 19 Dec (plain bar if missing) |
| Ball model | `Assets/Art/Models/SchoolProps/Pickups/BouncyBall.fbx` | FBX in, 19 Dec; stand-in until the menu is run |
| Car model | `Assets/Art/Models/SchoolProps/Pickups/RCCar.fbx` | FBX in, 19 Dec; stand-in until the menu is run |
| Bounce | `Assets/Resources/Audio/BallBounce1.wav`, `2`, `3` (recorded; one is picked per bounce, never the same twice running) | the stand-in thud |

Bounce level: each bounce plays the recording plus a synthesised low thump. Half the sound is not positioned, so it never
drops below half level with distance; the positioned half is full within 10 m and fades to 45 m (`Distractions.Bounce`).
| Motor loop | `Assets/Resources/Audio/RCCarMotor.wav` (the steady middle of the engine take, 2.4 s, seamless; pitch rises a little with speed) | a generated buzz |
| Engine start | `Assets/Resources/Audio/RCCarStart.wav` (the first 1.1 s of the same take; the loop starts on the sample it ends) | the loop starts at once |

After adding either FBX, run `Confiscated > Items > Install Distraction Models`. It builds
`Resources/Distractions/P_Ball` and `P_RCCar` and touches no scene. It finds the car's nose from its shape (the roll
bar and aerial are at the back), so the export axes don't matter. Commit what it makes: the two prefabs, the two
`M_Pickup_*` materials, the extracted textures and the new `.meta` files.

The ball and the car are added to the item catalogue in code (`ItemCatalogue.Merged`), not to the built asset.

Art prompts: project files, `story/ArtPrompts_Distractions.md`.
