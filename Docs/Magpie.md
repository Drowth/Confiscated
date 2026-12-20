# The Magpie, called Maggie in the game

Renamed 2026-12-20 at Lee's request: every line the player reads calls her MAGGIE (subtitles, Smith's thoughts, the
objective slip, the empty-box prompt). Code, file and clip names keep `Magpie`. None of her recordings says the name.

A pupil who steals from the player, and the one threat that is chased rather than run from. `MagpieStudent.cs`
(`MagpieStudent`, `MagpieDrop`). She is in the demo too (since 2026-12-20), where the run ends at the second belonging, so there she only ever takes a ball, a duck or a sweet.

## What she does

- From the start of the chase round she wanders the corridors (the staff patrol points, never the office or the
  library) at 1.5 m/s, humming the magpie rhyme. The hum is how you hear her coming.
- She notices a pupil within 9 m with a clear line, roughly in front of her (220 degree view): "Ooh, shiny!", a
  0.9 s wind-up, then she runs at him at 3.5 m/s. A walk is 2.4 and a sprint is 4.0, so she catches a walker.
- Reaching him (1.05 m) she takes his newest belonging, never the phone. With no belonging to take she takes a ball,
  then a duck, then a sweet. With nothing at all: "You've got nothing good." and she leaves him alone for 30 s.
- "Finders keepers!" and she keeps hold of it. There is no nest (removed 2026-12-20 at Lee's request): she runs to
  whichever wander point is farthest from him at 3.3 m/s, picking a new one as he closes, and after 45 s she flags to
  2.1 m/s. The snatch is a small noise (12 m) staff can hear.
- While she has a belonging the objective slip reads "MAGGIE has your X. Hit her with a BALL and she'll drop it."
- Hit her with a thrown ball that is still moving (within 0.5 m of her): "All right, all right! Have it back." (`MagpieGiveBack`), the ball bounces off her, and the thing lands on the floor beside her as its own 3D model
  (`MagpieDrop`, copied from the pickup; ball and duck from their toy models; a gold block for a sweet). F picks it up.
  The objective slip reads "She dropped your X. Pick it up before she comes back."
- She then runs away from him for 10 s (`Phase.Bolt`), goes back to her rounds, and snatches again if she sees him.
- Touching her does nothing (removed 2026-12-20: Lee found players brushed her by accident as she turned away and got
  the item straight back). The photographer's flash still makes her drop it.
- No dead end: if she takes a belonging while he has no ball and none is lying about, a ball falls out of her pocket
  beside him; and if she still has it after 120 s she loses interest and puts it down herself.
- A ball that hits her while she is running at him stops the attempt for 20 s: "Ow! That hurt!" (`MagpieOw`, subtitle
  only until recorded).
- If he is caught or sent to detention while she has it, she drops it where she is.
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
- Chat's X-ray specs point at anything she has dropped instead of the empty box (`PickupEsp`).

## Where things are

- She is made in code from `SchoolRunController.Awake`; the scene is not touched.
- Art, all in `Assets/Resources/Art/`: `MagpieWalk.png` and `MagpieRearWalk.png` (two walk cells side by side, same
  layout as `CopycatWalk.png`).
- Voice, optional mono mp3 in `Assets/Resources/Audio/`: `MagpieRhyme` (loop), `MagpieShiny`, `MagpieFindersKeepers`,
  `MagpieLosersWeepers`, `MagpieGiveBack`, `MagpieAww`, `MagpieNothing`, `MagpieToy`, `MagpieStuck`, `MagpieMyEyes`. Without a clip
  the line is a subtitle only. `MagpieLosersWeepers` is no longer played (it was the line at the nest). `MagpieOw`
  ("Ow! That hurt!") is wanted and not yet recorded.
- Footsteps: `MagpieStep1`..`MagpieStep5.wav` (up to 8 are picked up), one played each time her run frame flips, only
  while she is running at the player, away with something, or bolting after a hit. She is silent on her feet while wandering.
