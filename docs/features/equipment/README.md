---
title: Equipment — feature
owner: TBD
sources:
  - Source/Services/Equipment*.cs
  - Source/OrderedWork.Core/Equipment*.cs
  - Source/UI/Dialogs/Dialog_EquipmentEditor*.cs
  - Source/UI/Dialogs/Dialog_WorkControlDetails.Equipment*.cs
verified: 7d9fad6
status: draft
---

# Equipment

Apparel, weapons and inventory management per pawn and per WorkType.

## Components (C4 level 3)

- **Equipment sets** (`EquipmentSet`, `EquipmentSetStore`) — named selections of apparel/primary/inventory.
- **Editor** (`Dialog_EquipmentEditor*`) — neutral editor with cells, addable, weapons, inventory, summary, sets.
- **Pawn workspace** (`Dialog_WorkControlDetails.Equipment.Pawn.*`) — compact header, cells, addable, weapons, inventory, summary, sets.
- **Execution** (`EquipmentExecutionService*`) — vanilla Wear/Equip jobs; Equip now uses every assigned role.
- **Pre-work** (`EquipmentPreWorkService`, `EquipmentPreWorkRules`) — dress before work; skips emergency givers.
- **Anchors** (`DressingAnchorService`) — map-scoped storage reference for search.
- **Cleanup** (`InventoryCleanupService`, `JobDriver_CleanInventory`) — releases non-required inventory on Equip Now/autonomous.

## External dependencies

- RimWorld/Verse (jobs, apparel, storage).
- Optional: Pick Up And Haul (PUAH), Simple Sidearms.

## Open questions

- TBD (owner: maintainer): runtime validation of UI and jobs.
- TBD (owner: maintainer): post-work restore and session-end cleanup (pending).
