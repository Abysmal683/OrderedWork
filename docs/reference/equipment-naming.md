# Equipment naming reference

This is the canonical vocabulary for the equipment UI and Core models. It is a
guide for internal names; persisted JSON/Scribe keys are compatibility contracts
and must not be renamed without a migration.

## Domain

| Concept | Canonical name | Current persisted/legacy names |
|---|---|---|
| Clothing cell | `ApparelCell` / `ApparelCells` | `EquipmentSet.Cells`, `CellRule`, `ApparelSlotKey` |
| Primary weapon/tool | `Primary` | `PrimaryEquipmentAlternatives`, `EquipmentEntryKind.Weapon`, UI `Weapon` |
| Inventory | `Inventory` | `InventoryTarget`, `EquipmentEntryKind.InventoryItem` |
| Execution order | `ExecutionOrder` | unchanged |

## Surfaces

| Surface | Canonical prefix | Current files |
|---|---|---|
| Pawn workspace | `Pawn` | `Dialog_WorkControlDetails.Equipment.Pawn.*` |
| Set editor | `SetEditor` | `Dialog_EquipmentEditor.*` |

Do not use `Personal`; both actual and required pawn inventory are personal.

## Views

| View | Meaning |
|---|---|
| `ApparelCells` | Clothing body/layer cells |
| `PrimaryAlternatives` | Weapon/tool priority list |
| `InventoryCards` | Editor inventory cards |
| `InventoryLocal` | Editor inventory local rows |
| `InventoryActual` | Pawn carried inventory |
| `InventoryRequired` | Pawn set/override target inventory |
| `AddedGlobal` | Editor added entries across the set |
| `AddedLocal` | Editor added entries for the selected cell/context |
| `Available` | Candidate pool to add |

`Added` and `Available` are view names, not item categories.

## Compatibility rule

Keep these stable unless a dedicated schema migration exists:

```text
EquipmentSet.Cells
EquipmentSet.PrimaryEquipmentAlternatives
EquipmentSet.Inventory
EquipmentSet.ExecutionOrder
PawnWorkOrder.equipmentOverrides
PawnWorkOrder.inventoryOrder
EquipmentEntryKind numeric values
Scribe keys and localization keys
```

## Rename workflow

1. `codegraph sync -q <repo>`.
2. Inspect the symbol with `codegraph explore`/`query`.
3. Check references with `codegraph callers`/`impact`/`affected`.
4. Use `rg` for serialized strings, localization and docs.
5. Apply one coherent rename group.
6. Run `pwsh scripts/verify.ps1`.
7. Update this file and the file ownership notes.
