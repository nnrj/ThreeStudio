# ThreeStudio 1.0 beta

[English](../README.md) · [简体中文](../README.zh.md)

本地验收记录。版本号表示检查点。每项功能以编译结果和可重放的测试为准。发布范围仅限本地构建。

| 版本 | 交付范围 | 验收 |
| --- | --- | --- |
| 0.5 | 窗体、容器、布局、菜单和事件，多文件，预览、构建、调试、打包，六种界面语言，8 种编程语言 | 已通过窗口、生成程序和便携包检查 |
| 0.6 | 代码和 JSON 编辑器，语法、补全、缩进、括号、折叠、事件与诊断跳转 | 全套回归已通过，含中文、混合换行、撤销及跨模块定位 |
| 0.7 | 经典 VB 事件语法与工程，语言工具链、运行时接口和错误定位 | 已跑通 CaseTools、跨窗体事件和错误行映射。支持常用语法子集，详见 [VB 指南](./zh-Hans/classic-basic.md) |
| 0.8 | 2D 绘图、3D 渲染和常用开放模型的本地导入 | 已通过原生窗口像素检查，含图表、旋转缩放、遮挡、OBJ、GLB、glTF、复制及损坏输入 |
| 0.9 | CLI、JSON、程序接口、助手配置和审阅流程，核对设计及调试操作 | 已通过 JSON Lines、Python 客户端、按控件断点、单步、停止、断线回收、工程恢复及本机模拟供应商检查 |
| 1.0 Beta 1 | 示例菜单、IDE 运行测试、窄窗口布局、可复制的模型资源、两种发行包与校验文件 | 验收项目见下表，可运行 `build.ps1 -Test` 重放 |

## 1.0 Beta 1 验收范围

| 检查 | 操作和判断依据 |
| --- | --- |
| 窗体与编辑器 | 在六种界面语言下，编辑控件、选项卡和嵌套容器，撤销后保存再打开。检查缩进、折叠、括号、补全、混合换行、中文和错误跳转。 |
| 原生应用 | 对九个语言选项编译示例，向真实窗口输入中文和表情，检查响应、跨窗体事件和故意引入错误后的源文件行号。 |
| 图形 | 从 Win32 绘图表面读取像素，检查填色、文字、遮挡和旋转。分别载入 OBJ、glTF、GLB，拒绝截断文件与越界路径。 |
| 自动化 | 使用临时配置、本机模拟 HTTP 服务和 Python 客户端，验证提案预检、审批写入、版本冲突、工程恢复、事件单步和进程回收。 |
| 可分发性 | 用 ZIP 的新解压目录启动 IDE、运行五个示例及文档中的命令，制作应用 ZIP 和安装包。核对发行清单和哈希。在两个真实安装向导中修改目标目录，然后取消。 |

## 选择与边界

- IDE 使用 WPF，目标工具使用 Windows x64 原生窗口。跨平台准备集中在工程描述、命令和语言绑定，当前未安排其他系统的运行时。
- 使用可编辑的 JSON 声明界面，并允许一个主文件容纳全部事件或按窗体拆分。无需再实现浏览器、脚本引擎或另一门通用语言。
- 从窗体和控件行为出发验证经典 VB 的兼容范围。对未覆盖的语言特性、工具依赖和运行平台明确说明。
- 本机验证不涵盖全新系统、不同 DPI 实机、代码签名、安装后升级与卸载、真实第三方 AI 服务。发布前还需在目标环境中复核。
- 调试在事件前后暂停。编辑器使用词法补全，三维查看器支持静态网格。没有源代码逐行断点、全语言语义服务、ActiveX、完整 VB6 工程迁移或三维动画。

## Reproducible checks

Beta 1 targets Windows x64. The release checks compare the ZIP and the installer input list, launch the extracted IDE, run all five examples, test the packaged Python client and edit the destination in both setup wizards. They cancel before installation. Fresh-machine and upgrade tests, signing, physical multi-DPI testing and real provider access remain outside this local run. Event debugging pauses at control boundaries. Classic VB is a documented subset, code completion is lexical and models are static.

Run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test` from the repository root with the toolchains listed in the [build guide](../README.md). The suite exercises the designer, generated Windows programs and a fresh extraction of the portable distribution. Keep test output and private settings out of commits.
