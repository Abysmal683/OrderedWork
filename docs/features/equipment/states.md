---
title: Equipment — states
owner: TBD
sources:
  - Source/Services/EquipmentExecutionService*.cs
  - Source/Services/EquipmentAutonomyService.cs
verified: 7d9fad6
status: draft
---

# Equipment — states

## Equip Now flow (simplified)

```mermaid
stateDiagram-v2
  [*] --> Idle
  Idle --> Preparing: Equip now requested
  Preparing --> Dressing: plan built
  Dressing --> Cleanup: dress jobs done
  Cleanup --> Idle: cleanup done
  Dressing --> Failed: dress failure
  Failed --> Idle: retry/abort
```

## Transitions

| From | To | Trigger | Guard |
|---|---|---|---|
| Idle | Preparing | Equip now | pawn not drafted/downed |
| Preparing | Dressing | plan built | plan non-empty |
| Dressing | Cleanup | dress jobs done | — |
| Cleanup | Idle | cleanup done | — |
| Dressing | Failed | exception | — |

## Open questions

- TBD (owner: maintainer): full state machine for anchors and pre-work.
- TBD (owner: maintainer): failure recovery paths.
