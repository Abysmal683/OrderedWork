---
title: Equipment system settings — reference
owner: TBD
sources:
  - Source/Config/OrderedWorkSettings.cs
verified: 7d9fad6
status: stale
---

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
## Biocoded items

- `CompBiocodable` is checked for apparel, equipped primary and inventory stock.
- A biocoded item only counts as available for its coded pawn; other pawns see it
  as unavailable and do not satisfy Required targets with it.
- Actual Inventory, Primary and Required tooltips show the coded owner.

## Inventory cleanup

Equip Now and autonomous Equip Now release inventory items that the current
equipment plan does not require.

- No configuration toggle: PUAH is auto-detected.
- With PUAH: items are registered as PUAH-hauled and PUAH queues its unload job.
- Without PUAH: one `OrderedWork_CleanInventory` job per accepted destination
  cell walks there, reserves the cell, and places the inventory stack directly.
- WorkType-sourced items go to the nearest compatible anchor and are stored
  inside its radius; if no compatible anchor exists they are kept.
- Other items go to the nearest anchor with `Allow cleanup drops at this anchor`,
  then to accepted storage inside its radius, then map-wide accepting storage;
  storage includes stockpile zones, storage buildings/shelves, and compatible
  `IHaulDestination` containers such as mannequins and bookcases; only then to
  the ground. Items transferred to a container use its `ThingOwner`.
- Pre-work cleanup runs only when PUAH is absent; with PUAH the handoff remains
  PUAH-only. A stale PUAH type is ignored unless the pawn actually has the comp.
- Worn pieces are targeted only when a queued removal job exists, preventing
  unreplaced clothing from being retried forever.
- Cleanup runs after dress jobs; with PUAH the unload request is queued after
  those jobs. A per-pawn 2500-tick cooldown and a 16-item cap bound cleanup jobs.
- Cleanup is skipped while working, with queued work, drafted, downed, in a
  mental state, or under a player-forced job.
- Post-work/session-end cleanup is not implemented yet; see
  `docs/explanation/post-work-cleanup-plan.md`.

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

Dressing anchor configuration and navigation:

- activating an inactive anchor opens a non-pausing combined configuration dialog;
- the dialog has a live 5–80 radius slider and a searchable WorkType checklist, with bottom `Accept` and `Default`; the X/Esc is the cancel;
- moving the slider previews the selected anchor area; X/Esc restores the previous radius/WorkTypes and the cleanup-drop switch, and cancels a just-activated anchor;
- `Allow cleanup drops at this anchor` makes it a release point for non-WorkType cleanup items; compatible WorkType items can use it regardless;
- anchor states are: cleanup-only (switch on, no WorkTypes), hybrid (switch on + WorkTypes), or normal WorkTypes (switch off);
- WorkType rows support click-and-drag painting; the editor allows an empty list as a draft;
- `Accept` validates the final combination: at least one WorkType or the cleanup switch must be active; otherwise a rejection message appears and the dialog stays open;
- `Default` applies the global default radius and an explicit standard all-WorkTypes set, then closes;
- X/Esc discards the draft and restores the previous configuration;
- right-click any anchor → `Configure anchor...`; on an inactive anchor it activates and opens the dialog;
- right-click an active anchor → `Copy anchor page`; `Paste anchor page` applies radius, cleanup switch and WorkTypes to another anchor;
- `Search anchors...` opens a searchable panel using the anchor label, storage group name, WorkTypes and position; rows show the live building icon, a tooltip and a border, and selecting one jumps to it;
- `Next active anchor` cycles through active anchors and wraps to the first.

Pre-work timing:

- direct and queued work jobs both reserve their thing targets before dressing, so two pawns cannot dress for the same table/job;
- the equipment jobs are inserted before the work job in the queue, so the first work tick already has the primary/tool that the plan selected;
- this is what lets force/mandatory primary choices take effect before hunting, mining, construction or bills begin.

Hunting compatibility:

- `Allow melee/unarmed hunting` is opt-in and off by default;
- a designated hunt can then start without a valid ranged weapon so pre-work can equip the WorkType hunting weapon;
- the WorkType Hunting set's primary ranged alternative is promoted ahead of the normal primary plan; if it is unavailable, a valid ranged weapon already in inventory is used;
- if no hunting weapon exists, the pawn may hunt with melee or unarmed, depending on the vanilla job driver.

Simple Sidearms compatibility:

- optional API bridge, no hard dependency;
- when Simple Sidearms is loaded and the setting is on, Ordered Work leaves **all hand/primary weapon and tool choice** to Simple Sidearms; Ordered Work still records and displays the requirement, but does not fight it with equip jobs;
- an explicit Simple Sidearms forced weapon/unarmed intent also suppresses Ordered Work primary changes;
- without Simple Sidearms, the normal Ordered Work primary rules apply;
- without Sidearms, the work-tool pass runs before forced/mandatory/tag primary, checks inventory-only items for positive equipped offsets using the same dynamic `StatIndex` as Work Control, keeps a qualifying tool already in hand, and otherwise equips the highest relevant score;
- normal cooking removes `Butcher*`/`Meat*` stats from the scoring set, while `DoBillsButcher*` jobs keep them, so a butcher cleaver is not chosen for ordinary meals;
- when no work tool applies, forced/mandatory/tag primary resumes; after work, the normal non-work primary path restores the forced choice;
- the Sidearms guard Harmony patch also yields when the setting is on, so it cannot keep blocking Sidearms' automatic switch.

Missing mods and Defs:

- saved assignments keep the Def name untouched when a mod is unloaded;
- runtime lookups use `DefDatabase.GetNamedSilentFail`, so the missing item is skipped instead of creating a broken job;
- when the mod and Def are loaded again, the saved name resolves and the normal equipment plan can use it.

Anchor overlap:

- warning requires the same passable region;
- the warning also requires the two anchor radii to intersect, so two anchors can be close but not warn when their actual areas do not touch;
- two category-compatible anchors warn when they share at least one function: both are cleanup baskets, or their WorkType sets intersect. A cleanup-only basket and a WorkType-only anchor do not warn unless one is hybrid.

Anchor exploration and debug:

- `Anchors explored` is a 1–10 slider, default 3;
- anchor centers must be within the pawn's current search/vision radius plus the anchor search margin before ranking; the distance is measured by the actual pawn path, not Euclidean distance;
- this only moves the candidate range, while each anchor's own radius still controls its search area;
- `Anchor search margin` is 0–100%: 0 keeps the base range (16), 100 doubles it (32); it does not enlarge the pawn area or any anchor area;
- route proximity, target proximity, path cost and stored apparel defs then rank those visible anchors;
- with `wholeMap` explicitly enabled, the pawn-local selection filter is skipped;
- anchors are ranked by path cost, route proximity, target proximity and the number of distinct apparel defs stored in the anchor (def presence, not quality);
- the top N anchors contribute their wall-aware areas to the same search, so more anchors can be kept without a hard anchor-count limit;
- if fewer anchors are relevant, fewer are selected and drawn; debug shows the actual centers used by the current top-N plan.
- anchors are a WorkType dressing/undressing feature only; casual/other set dressing skips anchors and uses the pawn's local search radius, or the whole map when `Search whole map outside work` is enabled.

Diagnostics:

- enable `Diagnostics → Equipment / anchors` in Mod Settings to write candidate, selected-anchor, route, work-tool and autonomy lines to `Player.log`;
- every candidate logs work-type match, reachability, route distance, score and acceptance;
- every selected set logs the final anchor list, so a full-candidate count mismatching the debug rings is obvious;
- work tools log relevant stats, current tool, actual carried inventory, inventory scores and keep/equip decisions; inventory planning logs target/current/remaining and candidate counts; autonomy logs why it skipped an active or queued work job.
