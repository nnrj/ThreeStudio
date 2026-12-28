[English](./layout.md) | [简体中文](../zh-Hans/layout.md) | [繁體中文](../zh-Hant/layout.md) | [日本語](../ja/layout.md) | [Français](../fr/layout.md) | [Русский](../ru/layout.md)

# ThreeStudio · Control layout

## Select and move controls

Drag from empty space in any direction to select every control the rectangle touches. Ctrl+click or Shift+click toggles a control. Hold either key while drawing another rectangle to extend the selection. Ctrl+A selects every control on the current form. Drag any member to move the group up to the form edge. Use an arrow key for one pixel or Shift+Arrow for eight. Esc cancels a drag. Ctrl+Z undoes one edit.

A purple dashed line shows a match as you drag a control or resize it by the lower-right handle. Groups snap by their outer bounds. Smart guides take precedence over the eight-pixel grid. Turn either option off below the canvas, or hold Alt to bypass both.

## Arrange a row of buttons

1. Select the button at the correct height first, then add the others. A solid outline marks the reference. You can change it in **Properties**.
2. Align the top edges and match the width, height or both as needed. With at least three controls, choose horizontal equal spacing. The two outer buttons stay in place. Gaps are measured between edges, even when widths differ. If space runs out, move the outer buttons farther apart.
3. Center the selection on the form to move the group without changing its internal spacing.

Use the context menu or Ctrl+C / X / V to copy, cut and paste between forms in one project. The designer keeps its own clipboard and leaves Windows clipboard text intact. Ctrl+D duplicates the selection. Copies get new IDs and keep the same handlers. Pasting a cut control reuses its ID when available. Invalid window links such as a link to the destination itself are cleared. Deleting controls leaves source files intact, so check references to their IDs.

## Resize anchors

Open [LineTidy](../../Examples/LineTidy/project.three), switch to `Options`, press F4 and resize the window. Watch the button in the lower right. To try this on your own controls, select one or more, set each axis under **Resize anchors** and click **Apply**. You can change just one axis in a mixed selection.

- `anchorX` accepts `left`, `center`, `right` or `stretch`. `anchorY` accepts `top`, `center`, `bottom` or `stretch`.
- Edge anchors preserve the corresponding margin. Center keeps the current offset from the form center. Stretch preserves both margins. To put a button exactly in the middle, center it on the form first.
- Existing `stretchX` and `stretchY` settings still work. Anchors apply when you change the form dimensions in the designer, in native preview and in the built program.

## Reproduce the layout from PowerShell

Open PowerShell beside `three.exe`. Choose a fresh directory for `LayoutDemo`. Preview works without Rust. Make the window taller and check the bottom margins.

```powershell
$p = Join-Path $HOME "LayoutDemo"
.\three.exe new $p --name LayoutDemo --lang rust
.\three.exe add $p --kind Button --id save  --text Save  --x 24  --y 316
.\three.exe add $p --kind Button --id clear --text Clear --x 175 --y 310
.\three.exe add $p --kind Button --id more  --text More  --x 448 --y 316
.\three.exe arrange $p --ids "save,clear,more" --action top
.\three.exe arrange $p --ids "save,clear,more" --action spaceX
.\three.exe anchor $p --ids "save,clear,more" --anchorY bottom
.\three.exe preview $p
```

Close the preview. The buttons should be at X coordinates 24, 236 and 448, all at Y 316. Use the following array as [`args.commands` in `project.check`](./automation.md) with the path of the new project. It previews an eight-pixel move up and sets horizontal anchors for the middle and right buttons.

```json
[
  {"op":"layout.move","args":{"ids":["save","clear","more"],"dy":-8}},
  {"op":"layout.anchor","args":{"ids":["clear"],"anchorX":"center"}},
  {"op":"layout.anchor","args":{"ids":["more"],"anchorX":"right"}}
]
```

`layout.arrange`, `layout.move`, `layout.copy`, `layout.anchor` and `layout.remove` take an `ids` array from one form. The first ID sets the alignment and size reference. Use `move --form` to transfer controls to another existing form and keep their IDs, or `copy --form` for new copies. Supply `--x` and `--y` together for the upper-left corner of the group. Run `.\three.exe discover --json` for all actions and arguments.

[All guides](../README.md) · [Your first tool](./README.md) · [CLI and AI automation](./automation.md) · [Building and publishing](./publishing.md) · [Multiple forms](./forms.md) · **Control layout**
