---
title: Ordered Work — C4 context
owner: TBD
sources:
  - README.md
  - Source/OrderedWork.csproj
verified: 7d9fad6
status: draft
---

# C4 context

> Inferred: Ordered Work is a RimWorld mod; its only runtime host is the RimWorld game process. It has no standalone service.

## System

- **Ordered Work** (mod) — runs inside RimWorld 1.7, exposes UI tabs, Harmony patches and jobs.

## External systems

- RimWorld / Verse game engine (host process).
- Steam Workshop / mod folder (distribution target, not a runtime dependency).
- Optional mods: Pick Up And Haul (PUAH), Simple Sidearms (bridged via API).

## People

- Player (configures work priorities, equipment sets).
- Colonists/pawns (subjects of work and equipment).

## Open questions

- TBD (owner: maintainer): exact RimWorld version support matrix beyond 1.7.
