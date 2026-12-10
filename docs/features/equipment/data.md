---
title: Equipment — data
owner: TBD
sources:
  - Source/OrderedWork.Core/EquipmentModels.cs
  - Source/OrderedWork.Core/EquipmentExecutionModels.cs
  - Source/Game/PolicyModels.cs
verified: 7d9fad6
status: draft
---

# Equipment — data

## Entities

```mermaid
erDiagram
  EquipmentSet ||--o{ CellRule : has
  EquipmentSet ||--o{ InventoryTarget : has
  EquipmentSet ||--o{ EquipmentEntry : executionOrder
  PawnWorkOrder ||--o{ PawnEquipmentOverride : has
```

## Data dictionary

| Entity | Field | Type | Meaning |
|---|---|---|---|
| EquipmentSet | Id | string (GUID) | Unique set id |
| EquipmentSet | Name | string | Display name |
| EquipmentSet | Role | EquipmentSetRole | Mandatory/Emergency/Principal/Work/Default |
| EquipmentSet | WorkTypeDefName | string? | WorkType key (null for pawn sets) |
| EquipmentSet | PrimaryEquipmentAlternatives | List<string> | Def names for primary weapon |
| EquipmentSet | Cells | List<CellRule> | Apparel cell rules |
| EquipmentSet | Inventory | List<InventoryTarget> | Inventory targets |
| EquipmentSet | ExecutionOrder | List<EquipmentEntry> | Ordered execution plan |
| PawnEquipmentOverride | (see PolicyModels) | — | Per-pawn overrides |

## Open questions

- TBD (owner: maintainer): full field list for CellRule, InventoryTarget, EquipmentEntry.
- TBD (owner: maintainer): PawnEquipmentOverride fields.
