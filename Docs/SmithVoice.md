# Smith's inner voice (full game only)

`SmithVoice.cs` plays a recording for each of Smith's lines when its file is in `Assets/Resources/Audio/` (mono mp3).
Without the file the line is text only, as before. The demo never plays them (`DemoBuild.On`).

| File | Line | Where |
|---|---|---|
| `SmithDiary1` | First, my yo-yo. Apparently it was 'a distraction'. | Opening diary |
| `SmithDiary2` | Then my game. I wasn't even playing it. | Opening diary |
| `SmithDiary3` | The skateboard went next. The wheels hadn't even touched the floor. | Opening diary |
| `SmithDiary4` | Even my robot. He says I'll get them back at the end of term. There's a box in his office from kids who left years ago. | Opening diary |
| `SmithDiary5` | Now my phone. I'm getting them all back today! | Opening diary |
| `SmithClosing1` | Yo-yo. Game. Skateboard. Robot. Phone. That's all five! | Closing diary |
| `SmithClosing2` | He'll be counting his keys all night. | Closing diary |
| `SmithClosing3` | Everything back where it belongs. | Closing diary |
| `SmithClosing4` | Except this. I didn't pack this. | Closing diary |
| `SmithLastStraw` | This is the last straw. | Spoken, after the phone is confiscated (`ComicDialogue.recordedLines`) |
| `SmithTorch` | Perfect. I can get my stuff back in the dark! But first… my torch. It's still in my locker. | Dark Mode, after the power cut |
| `SmithNoTorch` | I really should get my torch from the locker. | Thought, entering the library without it |
| `SmithLegend` | That kid said if I see anything in here... stand still and turn my torch off. | Thought, first time in the library after the rumour |
| `SmithSomeoneElse` | Someone else is in here... Who is she? She's hiding in the shelves? | Thought, the Copycat |
| `SmithMaggie` | That's Maggie. She nicks anything she can reach. Run, or give her something else to look at. | Thought, first time she spots him |
| `SmithStuff` | She's got my stuff! Hit her with a ball and she'll drop it. | Thought, when she takes something |
| `SmithNameTag` | There's a name tag, but it's thick with dust. I know where this belongs. | Thought, the satchel |

A diary page waits for its recording to finish before it turns by itself; a key press still turns it early. The thought
bubble stays up at least as long as its recording. The thought text and its clip are paired in `SmithVoice.thoughts`:
change the wording there and re-record together.
