[English](./layout.md) | [简体中文](../zh-Hans/layout.md) | [繁體中文](../zh-Hant/layout.md) | [日本語](../ja/layout.md) | [Français](../fr/layout.md) | [Русский](../ru/layout.md)

# ThreeStudio · Control layout

## Select and move controls

Drag from empty space in any direction to select every control the rectangle touches. Ctrl+click or Shift+click toggles a control. Hold either key while drawing another rectangle to extend the selection. Ctrl+A selects siblings in the current container on the same page. Drag any member to move the group up to the form edge. Use an arrow key for one pixel or Shift+Arrow for eight. Esc cancels a drag. Ctrl+Z undoes one edit.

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

## Containers, tabs and bars

Open [ListMaker](../../Examples/ListMaker/project.three) and select `tabs`. Click a page heading to edit that page. This leaves **Initial tab** unchanged. The project tree also reveals a control’s page when you select it. Drag a control from the toolbox into a container, or select the container first and click a toolbox item. Use **Container** in Properties to move an existing control.

`Panel`, `GroupBox` and `TabControl` can contain other controls. `parent` names a container on the same form. Positions are relative to its content area. A panel reserves 2 pixels per side, a group box reserves 8 with 24 at the top, and tabs reserve 6 with 32 at the top. `page` on a direct child and `value` on the tab control start at zero. Anchors follow the parent. Copying, moving or deleting a container includes all its pages and descendants. `move --parent "@form"` returns a child to the form.

Each form can have one `MenuBar`, `ToolBar` and `StatusBar`. They dock outside the design area. Enter one item per line in Properties, using `File>Open` for a menu entry, `File>-` for a menu separator and `-` for a toolbar separator. CLI and JSON use `|` between items. The menu supports one level of commands. Each menu bar or toolbar has one click handler. Read `value` for the zero-based command index, including separators, or `text` for its caption. Use the text setter for status messages. Programmatic tab changes preserve input and skip the selection handler.

Try the following commands in a new directory from PowerShell beside `three.exe`. Preview shows the controls without running handlers. [ListMaker’s tests](../../Examples/ListMaker/steps.json) show how `setValue` selects a tab, `click` takes a command `index` and `expect` checks `visible`.

```powershell
$p = Join-Path $HOME "TabsDemo"
.\three.exe new $p --name TabsDemo --lang rust
.\three.exe add $p --kind TabControl --id tabs --text "Input|Result" --width 540 --height 340
.\three.exe add $p --kind TextArea --id input --parent tabs --page 0 --text Hello
.\three.exe add $p --kind Label --id output --parent tabs --page 1 --text Result
.\three.exe add $p --kind MenuBar --id menu --text "File>Open|File>-|File>Save"
.\three.exe add $p --kind ToolBar --id tools --text "Open|-|Save"
.\three.exe add $p --kind StatusBar --id status --text Ready
.\three.exe preview $p
```

[All guides](../README.md) · [Your first tool](./README.md) · [CLI and AI automation](./automation.md) · [Building and publishing](./publishing.md) · [Multiple forms](./forms.md) · **Control layout**
