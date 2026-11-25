# Equipment metadata panel — reference

Last reviewed: **2026-11-25**.


Mounted in the neutral equipment editor and the pawn Equipment tab.

## Sections

- Body: body group · layer, armor S/B/H.
- Global: insulation per active item.
- Equipment: actual primary when pawn context exists, otherwise set primary; approximate expected weight (first alternative per cell, first weapon, inventory counts).
- Inventory: actual carried stacks when pawn context exists, otherwise set targets.
- Detail / Compare: selected item stats, material and quality.
- Source icons: right-aligned with `+N` overflow.

## Behavior

- Neutral editor uses default material and Normal quality.
- Pawn tab uses the real worn item when available.
- `Info card` opens `Dialog_InfoCard`.
- Expected weight is approximate and never blocks equipment; it turns yellow when it exceeds the pawn's carrying capacity. The neutral editor uses a baseline colono capacity as reference.
- No static game-object caches.
- Draw failures are bounded by `Log.ErrorOnce`.
