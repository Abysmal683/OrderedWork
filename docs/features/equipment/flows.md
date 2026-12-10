---
title: Equipment — flows
owner: TBD
sources:
  - Source/Services/EquipmentExecutionService*.cs
  - Source/Services/EquipmentPreWorkService.cs
verified: 7d9fad6
status: draft
---

# Equipment — flows

## Equip Now (happy path)

```mermaid
sequenceDiagram
  participant UI
  participant Exec as EquipmentExecutionService
  participant Plan as EquipmentJobPlanner
  participant Rim as RimWorld
  UI->>Exec: Equip now(pawn, set)
  Exec->>Plan: build plan
  Plan-->>Exec: jobs
  Exec->>Rim: queue Wear/Equip
  Rim-->>Exec: done
  Exec->>Exec: cleanup non-required inventory
```

## Failure path

- If dress fails, `EquipmentDressTracker` cancels the attempt and logs.
- If cleanup destination is full, items stay on ground (no deletion).

## Open questions

- TBD (owner: maintainer): retry policy and idle grace.
- TBD (owner: maintainer): PUAH bridge ordering.
