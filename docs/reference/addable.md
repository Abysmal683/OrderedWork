---
title: addable
owner: TBD
sources:
  - docs/reference/addable.md
verified: 7d9fad6
status: stale
---

# Addable module

Last reviewed: **2026-11-27**.

## Modes

- `Wear`: no selected cells; map apparel only.
- `Primary`: primary weapon/tool candidates.
- `Inventory`: map items that can be taken into inventory.
- `CellFilter`: apparel compatible with selected cells.

## Interaction

- Left click executes the mode action on the exact Thing.
- Right click opens Info card / Use / Consume.
- Shift/Ctrl toggles cell selection; Inventory has no shift selection.
- Forbidden items are shown and unforbidden on selection.
- Reserved or unreachable copies are excluded.
- Identical copies are grouped by def, stuff, quality, HP, style and graphic index; the count is the number of free copies.

## Performance

- Source lists come from `listerThings.ThingsInGroup`.
- The scan is incremental: 96 Things per UI batch.
- Results are cached for 30 ticks and invalidated by mode, cell, plan, catalog or click.
- The UI shows `Scanning x/y` while a batch scan is in progress.