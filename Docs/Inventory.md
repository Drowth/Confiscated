# Inventory and item controls (full game only)

Reworked 2026-12-19 after Lee's playtest: the hotbar felt inconsistent (a key per item, right click dropping the duck by accident, T for the torch). The demo keeps its old keys; everything here is behind `!DemoBuild.On`.

## Controls

| Input | Does |
| --- | --- |
| 1 to 5, mouse wheel | Select a hotbar square. Its own number again puts it away. Pad: bumpers. |
| Left click | Use the selected item: drop the duck, glue the corridor, throw the ball, drive the RC car (again to let go), torch on/off. Pad: right trigger. |
| G | Put one of the selected item down on the floor. F picks it back up. Pad: d-pad down. |
| F | World interaction only: pickups, lockers, doors. Left click no longer interacts. Pad: Y. |
| Right click | Nothing (it still steps out of a viewer's locker). |
| TAB | Bag. At the locker, drag items or Shift-click to send one straight across. |

Squares are fixed: 1 duck, 2 glue, 3 ball, 4 RC car, 5 torch. Sweets have a square but no number (they are spent by the chatterbox). A square appears when the item is first picked up and is never selected for you. A selected square stays selected when it runs out, so a ball fetched back is ready to throw again.

## Code

- `ItemHotbar` (on the player, added by `PlayerInventory`) owns the selection and reads all item input. The item components (`ClockworkDecoy`, `GlueDeployer`, `BallThrower`, `RcCarDriver`, `PlayerTorch`) only read their own keys in the demo.
- The torch stays in the satchel; it shines while it is the selected square (`PlayerTorch.InHand`). The IN HAND square in the locker screen is no longer used by the torch.
- `DroppedItem` is what G leaves on the floor (trigger on the Ignore Raycast layer, silent, no lure).
- `PlayerInventory.QuickMove` is the Shift-click move.
- Hints: `QuickAccessBar` (key caps, amber edge on the selected square), `ControlCallouts`, `ContextualControlHints` (Select / Use / Drop), `PauseMenu` key rows, pickup prompts, `ItemCatalogue` use lines.
