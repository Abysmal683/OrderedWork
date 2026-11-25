# Ordered Work — agent entrypoint

Before changing code, read:

- `docs/how-to/change-safety.md`
- `odd/tasks/clothing-equipment.md`
- the relevant reference doc for the module.

Mandatory defaults:

- plan modularity before writing; keep new UI in a partial or dedicated file;
- reuse `EquipmentEntry`, `ExecutionOrder`, `EquipmentWeaponInfo`, `UiCard`, `UiPanel`, `UiScrollPane`, `UiFlowGrid`;
- no per-frame work, logs or disk reads;
- no static `Pawn`/`Thing` caches;
- no `ThingMaker` for weapon metadata;
- update documentation, localization and test counts with the change;
- run `pwsh scripts/verify.ps1` before reporting done.
