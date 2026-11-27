# How to use the pawn Equipment tab

Last reviewed: **2026-11-26**.

## Open it

1. Select a pawn.
2. Open `Details`.
3. Open the `Equipment` tab.
4. You can also use the pawn inspect-pane `Profile` tab or the Equipment gizmo
   right-click menu.

## Layout

```text
[ header: portrait, weight, active Work/set, worn/forced/plan counts ]
[ Cells        ] [ Addable ] [ Sets ]
[ Weapons      ] [ Summary ] [      ]
```

- **Cells**: worn icon plus planned color/blocker. `P` marks a planned item that
  is not worn; `L` marks a forced/locked item.
- **Addable**: map apparel and primary weapons. With no cell selected it lists
  everything; selecting cells filters apparel. Selecting the primary row filters
  weapons.
- **Weapons & equipables**: current primary weapon and actual inventory.
- **Summary**: effects of the **currently worn** apparel only.
- **Sets**: assigned sets by role. `Job` lists every WorkType with an assigned
  set; the current WorkType is marked `Active`.

## Selection

- Click a cell: select one.
- Shift/Ctrl click: add or remove a cell.
- Right-click a cell: remove/move the worn item or lock/unlock the real item.
- Right-click an inventory weapon square: equip exactly one weapon.
- Right-click the primary row: move it to inventory or drop it.
- Drag inventory squares to reorder the visual pickup order.

## Forced and planned

- A **worn** item can be locked through vanilla `OutfitForcedHandler`.
- A **planned** item can be forced through Ordered Work overrides; it is not
  treated as worn.
- `P` means planned only. `L` means forced/locked.
- Removing a worn item queues a vanilla `RemoveApparel` job and only moves it to
  inventory after the job ends.

## Equip now

`Equip now` resolves every assigned role, not the selected set. It skips items
already worn/equipped and does not cancel a pawn's current work.

## Debugging

- Equipment debug category: see the mod logging settings.
- Runtime validation: `docs/how-to/validate-equipment-runtime.md`.
- If the workspace seems inconsistent, read
  `docs/explanation/equipment-technical-debt.md` before adding another cache.
