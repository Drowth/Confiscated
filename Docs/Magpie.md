# The Magpie (full game only)

A pupil who steals from the player, and the one threat that is chased rather than run from. `MagpieStudent.cs`
(`MagpieStudent`, `MagpieNest`). She does not exist in the demo: `MagpieStudent.Install` returns when `DemoBuild.On`.

## What she does

- From the start of the chase round she wanders the corridors (the staff patrol points, never the office or the
  library) at 1.5 m/s, humming the magpie rhyme. The hum is how you hear her coming.
- She notices a pupil within 9 m with a clear line, roughly in front of her (220 degree view): "Ooh, shiny!", a
  0.9 s wind-up, then she runs at him at 3.5 m/s. A walk is 2.4 and a sprint is 4.0, so she catches a walker.
- Reaching him (1.05 m) she takes his newest belonging, never the phone. With no belonging to take she takes a ball,
  then a duck, then a sweet. With nothing at all: "You've got nothing good." and she leaves him alone for 30 s.
- "Finders keepers!" and she runs for her nest at 3.3 m/s. The snatch is a small noise (12 m) staff can hear.
- Touch her (1.25 m) before she gets there and she hands it back, then sulks for 45 s.
- If she gets there, or 45 s pass, it goes in the nest. F on the nest takes everything back. The nest glints while it holds
  anything, and each thing in it turns slowly above it as its own 3D model (copied from the pickup; the ball and the
  duck from their toy models; a gold block only for a sweet or a pickup with no mesh).
- A stolen belonging comes off the checklist (`SchoolRunController.Snatch`), so the main entrance stays locked and
  the staff pressure drops a step until it's back (`HandBack`). Its CONFISCATED box stays empty.
- Once all five are held she is gone (she is one of the faces at the windows).

## Dealing with her

- Outrun her, or break her line of sight for 3.5 s, or get 16 m away: "Aww. Come back!" and 12 s of peace.
- She won't follow into the library, a viewer's locker or under a desk.
- A duck, a thrown ball or the RC car within 12 m pulls her to it for 6 s (the same `ClockworkDecoy` events staff
  hear), unless she is already carrying something.
- The glue holds her for four seconds and is used up (`GluePuddle.Spend`). Stuck while carrying, she can be tagged.
- The photographer's flash roots her for as long as it roots staff (`MagpieStudent.Dazzle`): "Ahhh! I can't see!"
- She won't snatch from a pupil on the floor or held to the spot (the chatterbox, the RC car view): she waits.
- Chat's X-ray specs point at the nest instead of the empty box (`PickupEsp`).

## Where things are

- She and the nest are made in code from `SchoolRunController.Awake`; the scene is not touched.
- The nest goes against the nearest wall to the patrol point farthest from where the player starts. To choose the
  place, put an empty object named `Magpie nest spot` in the scene with its forward (blue arrow) pointing out from
  the wall.
- Art, all in `Assets/Resources/Art/`: `MagpieWalk.png` and `MagpieRearWalk.png` (two walk cells side by side, same
  layout as `CopycatWalk.png`), `MagpieNest.png` (without it a cardboard box stand-in with a KEEP OUT sign is built).
- Voice, optional mono mp3 in `Assets/Resources/Audio/`: `MagpieRhyme` (loop), `MagpieShiny`, `MagpieFindersKeepers`,
  `MagpieLosersWeepers`, `MagpieGiveBack`, `MagpieAww`, `MagpieNothing`, `MagpieToy`, `MagpieStuck`, `MagpieMyEyes`. Without a clip
  the line is a subtitle only.
- Footsteps: `MagpieStep1`..`MagpieStep5.wav` (up to 8 are picked up), one played each time her run frame flips, only
  while she is running at the player or away with something. She is silent on her feet while wandering.
