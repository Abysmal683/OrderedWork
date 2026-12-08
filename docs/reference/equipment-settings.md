# Equipment system settings — reference

Last reviewed: **2026-11-24**.


## Enable/disable

`OrderedWorkSettings.equipmentEnabled` (default `true`).

When off:

- the Work Control `Equipment` button is hidden;
- the pawn `Equipment` tab is hidden;
- `Equip now` does not queue jobs;
- WorkType `EquipmentSetId` is inert;
- no equipment search or resolver execution runs.

This is the real fallback to vanilla apparel policy/other mods.

## Search area

`equipmentSearchAreaEnabled` requires `equipmentEnabled`.

When enabled, `Equip now` filters available apparel/equipment by distance from:

- the current job worktable, if the current job targets one;
- otherwise the pawn position.

When disabled, search uses the whole map. It still finds stockpiles, outfit stands and ground items.

The editor catalog is not radius-filtered.

## Pre-work dressing

Automatic dressing runs through a `StartJob` prefix for the v1 allowlist only. It preserves existing queued jobs and prepends `[dress]` before them and before the original work.

Before a work job exists there is no current worktable target, so the search center is the pawn. A true pre-work worktable area needs an explicit WorkType/workstation anchor; vanilla has no reliable WorkType-to-worktable mapping.
3. Trigger dressing only after a worktable job is assigned.

Do not invent a worktable mapping.

## Debug

`OrderedWorkLogCategory.Equipment` logs plan and assignment summaries.
## Gizmo search widening

Selected pawns get one compact Equipment gizmo on the first selected pawn.

Float menu:

- `Equip now · radius current`;
- `Equip now · radius 100`;
- `Equip now · radius 200`;
- `Equip now · whole map`;
- `Open Equipment`.

Search radius setting:

- min 5;
- max 80;
- default 16;
- configurable range starts at 5 and allows up to 80.
- The 100 and 200 values are quick gizmo overrides, not settings writes.

The gizmo applies to all selected colonists; downed pawns are ignored.

Dressing anchor radius and navigation:

- right-click an anchor gizmo;
- `Adjust search radius...` opens a 5–80 slider;
- `Use default radius` follows the global setting;
- the per-anchor radius is saved with the anchor and drives its search area, overlay and gizmo description;
- the same right-click menu lists active anchors and offers `Next active anchor`, which cycles and wraps to the first.

Anchor exploration:

- `Anchors explored` is a 1–10 slider, default 3;
- anchors are ranked by path cost, proximity to the current work target, and the number of distinct apparel defs stored in the anchor (def presence, not quality);
- the top N anchors contribute their wall-aware areas to the same search, so more anchors can be kept without a hard anchor-count limit.
