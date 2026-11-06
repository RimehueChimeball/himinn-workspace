# 希敏工作空间 Himinn Workspace

希敏工作空间是一个仅支持 Windows 的桌面启动器。它用一个网格主页替代杂乱的桌面，
通过自定义标签整理应用快捷方式，让壁纸可见，并计划发展成一个可保存命令
片段的启动器。

英文名来自古诺斯语 *himinn*（天空）；中文名"希敏"取"希"（希望）与"敏"
（敏捷），同时作为 Himinn 的音译。

## 功能

当前：

- 应用主页网格：拖入 `.exe` / `.lnk` / `.url` 或点击"添加"按钮添加应用，
  图标通过 Windows 外壳自动提取。
- 自定义标签：为每个应用设置任意标签，并通过标签胶囊栏筛选网格；未设置
  标签的应用归入"未分类"。
- 按应用名称或路径即时搜索。
- 单击即启动。
- 本地持久化：`%LOCALAPPDATA%\HiminnWorkspace\apps.json`。
- 自定义窗口：原生 Fluent 窗口（非透明）+ 40 像素自绘厚标题栏；标题栏
  拖动、双击最大化、边缘调整大小、系统阴影与系统动画均由系统通过
  WindowChrome 处理。
- 四档主题：浅色 / 深色 / 跟随系统 / 自定义背景。
- 自定义背景模式：控件配色（浅色方案/深色方案/自定义颜色）、控件背景色
  （不允许透明度）、页面字体、标题栏纯色覆盖与透明度、标题栏字体。
- 背景板：纯色或壁纸图片（内容区透明时壁纸可见；图片模式下内容区使用
  半透明蒙层保证可读）。
- 本地化：界面文案集中存放在 `Resources/Strings.zh-CN.xaml`，当前为简体中文。

规划中：

- 命令片段库：保存 cmd / pwsh 命令预设，带自定义字段拼接，点击即用。
- 工作空间页面与布局预设。
- 自定义卡片与面板的插件系统。
- 便携版发布与 GitHub Releases 分发。

## 运行要求

- Windows 10（1809+）或 Windows 11
- 构建需要 .NET 10 SDK；运行需要 .NET 10 Desktop Runtime

## 构建与运行

```powershell
dotnet build
dotnet run --project src/HiminnWorkspace.App
```

## 项目结构

```text
src/
  HiminnWorkspace.App/          WPF 应用
    Models/                     数据模型
    Services/                   外壳图标提取、启动、持久化
    Helpers/                    设置、主题与调色板管理
    Views/                      主页、设置页
    Dialogs/                    标签编辑对话框
    Styles/                     控件样式（标题栏、导航、标签胶囊、卡片）
    Resources/                  本地化字符串
```

## 技术栈

- WPF / .NET 10
- WPF UI 4.x（Fluent 控件与主题）+ 自定义资源字典（调色板与 40 像素标题栏）。

## 许可证

MIT，详见 [LICENSE](LICENSE)。
