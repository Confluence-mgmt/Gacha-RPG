# Equipment: what units wear, items, growing them, selling

Built out of the pages of `Units/README.md`, which also has the table beside the recording.

- **ColumnsPage** (`UnitPlaces.Columns`, with the number of a team): every change goes to the server at once. Auto equip and Reset are many calls in a
  row, because the server takes one slot in a call. Leaving the page or a refusal ends Auto equip, and what was done stays. A step that is with the
  server keeps the page until its answer.
- **Reset** puts back what the server said was worn when the page opened, also at a unit of another team that lost something. The old item goes straight
  into its slot, and only what was empty is emptied. It runs to its end, never behind another page: Finish and the phone's own way back wait for it (`MayLeave`), without the net it goes on after Retry, and an item that
  does not go is told while the others come back.
- **Auto equip** takes most stars, then level, then breaks, only from what nobody wears. It never takes anything from another unit.
- **WearPage**: what the slot can never take is not there; what it cannot take now is dull and says why. The values are those of the whole unit.
- **ItemBreakPage** takes stones or copies. "Use what I have" never takes a copy that has grown or has five stars.
- **SellPage**: at most `SellRequest.Most` at once. The question names five stars, what has grown and the last of a kind, out of the preview of the server.
- Crafting, and the switch for selling by itself, belong to T-081.
