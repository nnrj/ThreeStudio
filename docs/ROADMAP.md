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
| 1.0 beta | 实用工具示例、文档、兼容性与错误场景，全流程回归，核验本机发布包与安装包 | 待验收 |

## 选择与边界

- IDE 使用 WPF，目标工具使用 Windows x64 原生窗口。跨平台准备集中在工程描述、命令和语言绑定，当前未安排其他系统的运行时。
- 使用可编辑的 JSON 声明界面，并允许一个主文件容纳全部事件或按窗体拆分。无需再实现浏览器、脚本引擎或另一门通用语言。
- 从窗体和控件行为出发验证经典 VB 的兼容范围。对未覆盖的语言特性、工具依赖和运行平台明确说明。
- 自动测试使用临时工程。安装包构建和内容校验与真实安装分开记录。远程 AI 的测试使用本地模拟响应。

## Reproducible checks

Run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test` from the repository root with the toolchains listed in the [build guide](../README.md). The suite exercises the designer, generated Windows programs and a fresh extraction of the portable distribution. Keep test output and private settings out of commits.
