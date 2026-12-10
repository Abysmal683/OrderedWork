---
title: equipment-metadata-panel
owner: TBD
sources:
  - docs/reference/equipment-metadata-panel.md
verified: 7d9fad6
status: stale
---

# Equipment metadata panel — reference

Last reviewed: **2026-11-25**.


Mounted in the neutral equipment editor. The pawn Equipment tab uses the Cells + Addable workspace instead; it no longer embeds this metadata panel.

## Sections

- General benefits: expected total weight (apparel + weapon + inventory) as one single-line row, then the summed `equippedStatOffsets` of the effective apparel, with contributing icons.
- Features: one compact card per item (the item icon and name) that gathers its verb/tool stats, reloadable/charged charges and other comp special entries in the tooltip.
- Body parts: one compact row per body part group; the first effective piece (execution order) contributes its icon and S/B/H, and source icons plus `+N` show the other pieces; the tooltip lists every piece's S/B/H (no temperature).
- No weapon or inventory rows.
- Detail / Compare: filtered stat sections per item type (weapon / melee / ranged, apparel, basics, equipped stat offsets, drug / addiction), no description; quality and material preview buttons.
- Source icons: right-aligned with `+N` overflow.
- Summary and detail render as two separate framed panels (30/70) using the shared `UiPanel` chrome; compare panes are 35/35; the expected-weight row is single-line.

## Behavior

- Neutral editor starts from Normal quality and the default material; the pawn tab starts from the worn item's quality and material.
- Quality uses a simple float menu; material uses a searchable interactive text list.
- Compare requires a pinned selection; the pin button stays visible but disabled without a pin. Compare puts the fixed blue target on the left and the current green selection on the right; values are yellow when equal, green when different and red when only one side has them.
- Detail stats come from `StatRequest` (def + stuff + quality), so weapons never need a Thing.
- Detail rows and the material list use zebra striping; long values scroll horizontally and sections are spaced for readability.
- `Info card` inherits the preview material (and quality for non-weapons); weapons use the def-based card.
- Expected weight is approximate and never blocks equipment; it turns yellow when it exceeds the pawn's carrying capacity. The neutral editor uses a baseline colono capacity as reference.
- The summary plan tries a cell's alternatives in priority order and presents the first compatible one; a rule with no placeable alternative is a neutral hole. It is rebuilt only when the set changes, from abstract stats (no ThingMaker, no stale cache).
- Footprints keep direct coverage for placement and summary; the interfering groups are stored as blocked cells for the preview warning and tabs, so compatible pieces such as scarf/cap do not false-conflict. Compatibility still comes from `ApparelUtility.CanWearTogether`.
- Leaving Mannequin mode relayouts the header before the Detail-only buttons are indexed, so returning to Detail cannot throw an out-of-range error.
- The Detail pane has a `Detail | Mannequin` mode. The mannequin shows the selected set (the perfect case) on a static Human body; it uses the game's `ApparelGraphicRecordGetter` with a static Apparel (Plan D), falls back to the worn texture via `GraphicDatabase` (Plan A) and then to the item icon. No live Pawn is created; the layer plan (order, head/back flags, graphic) is cached per plan and the Summary stays visible. `EquipmentMannequinMetrics`/`EquipmentUiMetrics` hold tunables and `EquipmentMetadataMode` keeps Detail/Mannequin/Compare exclusive.
- The editor shows persistent cell coverage from the effective plan: green direct, blue fallback alternative, yellow reserved interference, gray free or hole. Yellow is a hard reservation: an earlier selected piece keeps its cells, a failed invader does not turn them red, and a later piece that needs them free fails. A rule with no valid alternative is a hole: it stays neutral gray and is listed in `Holes: N`, not painted red. Piece rows show a green/blue strip (primary or valid alternative). The main cell/Global icon is the local first (primary); blue cells/rows show the substitute in the corner and yellow cells show the reserver. Available rows use the same strip: green can be a primary, blue would be a fallback or is covered, gray has no footprint; the tooltip names the blocker and the check reads the cached plan. Hovering a list item hides the persistent colors and shows only the hovered piece's affected cells. The effective plan is an adapter over the same `EquipmentResolver` used by the real equip and is rebuilt only when the set changes. Selection is an outline, never a fill override.
- Hover preview on cells is a tinted fill, not an outline.
- No static game-object caches.
- Draw failures are bounded by `Log.ErrorOnce`.
