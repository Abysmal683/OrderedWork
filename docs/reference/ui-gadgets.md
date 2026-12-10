---
title: ui-gadgets
owner: TBD
sources:
  - docs/reference/ui-gadgets.md
verified: 7d9fad6
status: stale
---

# UI gadgets — reference

Last reviewed: **2026-11-24**.


These gadgets are shared by the equipment editor and future Equipment-tab views. Use them instead of ad-hoc rectangles, colors or card loops.

## UiCard

```csharp
bool clicked = UiCard.Draw(
    rect,
    label,
    subLabel: null,
    selected: false,
    icon: null,
    tooltip: null);
```

- Draws the shared card background/border.
- Handles selected state and hover highlight/outline automatically.
- Places an optional icon before the text.
- Uses `Widgets.LabelEllipses`.
- Returns the left-click result.
- Use for apparel cells, candidate rows and set rows.
- Short two-line rows collapse to a readable `label · sublabel` line.

## UiGrid

```csharp
int columns = UiGrid.Columns(area, 54f, 6f);
Rect cell = UiGrid.Cell(area, index, 54f, 6f);
float height = UiGrid.Height(area, count, 54f, 6f);
```

- Keeps cells square.
- Computes columns/rows from the available area.
- Use for the apparel cell matrix.

## UiSearchField

```csharp
search = UiSearchField.Draw(rect, search, tooltip);
```

- Shared text field with optional tooltip.
- Use for candidate/search panels.

## Layout rules

- Build rects with `UiRows`, `UiFlex`, `UiTable`, `UiInset`, `UiGrid`.
- Use `UiButtonBar` for actions.
- Use `UiTabBar` for tabs.
- Use `UiScrollPane` for scrollable content.
- Every scroll pane needs a distinct owner token; sharing `this` between sibling panes lets one scrollbar drag the other.
- Use `UiZebra` for long rows.
- Use `UiColors`; do not add literal colors in screens.
- New repeated visual behavior must become a documented gadget instead of being copied.

Related: `ui-layout-rules.md`.

## Safety and memory

- Do not keep static caches of `Thing`, `Pawn` or def instances across screens. Build them per draw/screen and let them be collected.
- Do not use null-forgiving operators to bypass nullable analysis. Prefer explicit checks and locals.
- Guard a panel's draw path with a bounded `try/catch` and `Log.ErrorOnce`; render a small fallback instead of crashing the window.
- Do not retry an action in a loop after an exception.
## UiSourceIcons

```csharp
UiSourceIcons.Draw(rect, sources, maxVisible: 3, iconSize: 16f);
```

- Right-aligns source item icons.
- Shows `+N` when more than the visible limit.
- Tooltip lists every source def.
- Use beside summary/stat rows; do not put source icons inside the label text.

Safety rules:
- no static `Thing` caches;
- no per-frame disk reads;
- no per-frame debug logging.
