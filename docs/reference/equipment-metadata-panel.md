# Equipment metadata panel — reference

Last reviewed: **2026-11-25**.


Mounted in the neutral equipment editor and the pawn Equipment tab.

## Sections

- Body: body group · layer, armor S/B/H.
- Global: insulation per active item.
- Equipment: actual primary when pawn context exists, otherwise set primary; approximate expected weight (first alternative per cell, first weapon, inventory counts).
- Inventory: actual carried stacks when pawn context exists, otherwise set targets.
- Detail / Compare: filtered stat sections per item type (weapon / melee / ranged, apparel, basics, drug / addiction), no description; quality and material preview buttons.
- Source icons: right-aligned with `+N` overflow.
- Summary and detail render as two separate framed panels (30/70) using the shared `UiPanel` chrome; compare panes are 35/35; the expected-weight row is single-line.

## Behavior

- Neutral editor starts from Normal quality and the default material; the pawn tab starts from the worn item's quality and material.
- Quality uses a simple float menu; material uses a searchable dialog.
- Detail stats come from `StatRequest` (def + stuff + quality), so weapons never need a Thing.
- Long values scroll horizontally; sections are spaced for readability.
- `Info card` opens `Dialog_InfoCard`.
- Expected weight is approximate and never blocks equipment; it turns yellow when it exceeds the pawn's carrying capacity. The neutral editor uses a baseline colono capacity as reference.
- No static game-object caches.
- Draw failures are bounded by `Log.ErrorOnce`.
