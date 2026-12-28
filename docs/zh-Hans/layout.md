[English](../en/layout.md) | [简体中文](./layout.md) | [繁體中文](../zh-Hant/layout.md) | [日本語](../ja/layout.md) | [Français](../fr/layout.md) | [Русский](../ru/layout.md)

# ThreeStudio · 控件布局

## 选中和移动控件

从窗体空白处向任意方向拖动，和选框相交的控件都会被选中。按住 Ctrl 或 Shift 单击可以增减选中项，按住其中一个键再框选可以追加。Ctrl+A 全选同一容器、同一页中的同级控件。拖动其中任意一个，整组会一起移动，边界处自动停下。用方向键微调 1 像素，配合 Shift 移动 8 像素。Esc 取消正在进行的拖动，Ctrl+Z 撤销上一次编辑。

移动控件或拖动右下角调整大小时，紫色虚线表示已经贴齐。移动一组控件时按整组外框对齐。智能对齐优先于 8 像素网格，可以分别关闭。按住 Alt 可临时忽略两者。

## 把按钮排齐

1. 先选位置合适的按钮，再选其余按钮。实线框表示参考控件，也可以从**属性**面板的列表中更换。
2. 点**顶端对齐**，按需统一宽度、高度或两者。选中至少三个控件即可点**等距分布 → 水平**。两端保持原位，按钮宽度不同时，计算的是边缘之间的空隙。空间不足时先拉开两端。
3. 用**在窗体内居中**移动整个组合，组内各控件的相对位置不变。

右键菜单和 Ctrl+C / X / V 支持在同一工程的窗体之间复制、剪切和粘贴。设计器使用独立剪贴板，不覆盖系统中的文本。Ctrl+D 直接创建副本。副本使用新 ID，沿用原事件函数。剪切后粘贴会尽量保留原 ID。指向自身等无效的窗体跳转会自动清除。删除控件会保留源码，请检查代码中使用的 ID。

## 窗口缩放锚定

打开 [LineTidy](../../Examples/LineTidy/project.three)，切换到 `Options`，按 F4，拉大窗口观察右下角的“完成”按钮。选中一个或多个控件，在**窗口缩放锚定**中分别设置两个方向，点**应用**。多选时可以只改一个方向。

- `anchorX` 可取 `left`、`center`、`right`、`stretch`，`anchorY` 可取 `top`、`center`、`bottom`、`stretch`。
- 靠边会保持对应边距，居中会保持控件与窗体中心的原有偏移，拉伸会保留两侧边距。要把偏左的按钮移到正中，先让它在窗体内居中。
- 旧工程的 `stretchX` 和 `stretchY` 仍然有效。设计器修改窗体宽高、原生预览和编译后的应用均支持锚定。

## 在命令行中复现

在 `three.exe` 所在目录打开 PowerShell。请使用尚不存在的 `LayoutDemo` 目录。预览无需安装 Rust。放大窗口，检查三个按钮与下边缘的距离。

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

关闭预览后，三个按钮的 X 坐标应为 24、236、448，Y 坐标均为 316。将以下数组放入 [`project.check` 的 `args.commands`](./automation.md)，工程路径改为刚创建的目录。它会预演整体上移 8 像素，并为中间和右侧按钮设置不同的水平锚定。

```json
[
  {"op":"layout.move","args":{"ids":["save","clear","more"],"dy":-8}},
  {"op":"layout.anchor","args":{"ids":["clear"],"anchorX":"center"}},
  {"op":"layout.anchor","args":{"ids":["more"],"anchorX":"right"}}
]
```

`layout.arrange`、`layout.move`、`layout.copy`、`layout.anchor` 和 `layout.remove` 都接受来自同一窗体的 `ids` 数组。第一个 ID 是对齐和统一尺寸时的参考。使用 `move --form` 可把控件移到另一个已有窗体并保留 ID。使用 `copy --form` 可生成副本。可同时指定 `--x` 和 `--y` 设置整组左上角。运行 `.\three.exe discover --json` 查看完整参数和动作。

## 容器、选项卡和栏

打开 [ListMaker](../../Examples/ListMaker/project.three)，选中 `tabs`。单击标签页标题可切换编辑页面，**启动页**设置保持不变。也可以在工程树中选择子控件，设计器会切换到对应页。将工具箱中的控件拖入容器，或先选中容器再单击工具箱。已有控件可以在属性里更换**所属容器**和**所属页**。

面板 `Panel`、分组框 `GroupBox` 和选项卡 `TabControl` 支持嵌套。`parent` 填同一窗体内的容器 ID。坐标从容器内容区的左上角算起。面板四周留 2 像素，分组框四周留 8 像素、顶部留 24 像素，选项卡四周留 6 像素、顶部留 32 像素。选项卡的 `value` 和直接子控件的 `page` 均从 0 开始。锚定相对父容器生效。复制、移动或删除容器会同时处理所有页面及其子控件。使用 `move --parent "@form"` 可将子控件移回窗体。

每个窗体可各有一个菜单栏 `MenuBar`、工具栏 `ToolBar` 和状态栏 `StatusBar`，自动停靠在设计区之外。属性中每行一项。菜单支持一级下拉命令，例如 `文件>打开`，菜单分隔线写作 `文件>-`，工具栏分隔线写作 `-`。命令行和 JSON 中用 `|` 分隔各项。菜单栏和工具栏各绑定一个点击事件。用 `value` 读取从 0 开始的命令索引，分隔线也占一项。用 `text` 读取命令标题，用文本设置函数更新状态栏。代码切换标签页时保留输入内容，不触发选择事件。

在 `three.exe` 所在目录打开 PowerShell，用尚未创建的 `TabsDemo` 目录试验。预览可以切换页面，不执行事件代码。[ListMaker 测试步骤](../../Examples/ListMaker/steps.json)展示了如何通过 `setValue` 切页、用 `click` 和 `index` 触发命令，以及用 `expect` 检查 `visible`。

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

[文档索引](../README.md) · [第一个小工具](./README.md) · [命令行与 AI 自动化](./automation.md) · [编译与发布](./publishing.md) · [多窗体](./forms.md) · **控件布局**
