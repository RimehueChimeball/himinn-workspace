# 希敏工作空间（Himinn Workspace）

![主页](docs/screenshot-home.png)
![设置页](docs/screenshot-settings.png)

Windows 桌面启动器：把常用程序收纳进一个清爽的网格，集合、任务栏与命令片段辅助组成完整的桌面工作台。

- 版本：v0.1.0 beta.1（公开测试版）
- 系统要求：Windows 10 / 11（64 位）
- 官网：https://suzuyukicorridor.pages.dev/works/himinn-workspace/
- 仓库：https://github.com/RimehueChimeball/himinn-workspace

## 发布形式

提供两种形式，功能完全相同：

| 形式 | 说明 |
|---|---|
| 安装版（推荐） | 运行 MSI 安装包（需要管理员权限），自动创建开始菜单/桌面快捷方式，可在设置中卸载；数据保存在 `%LOCALAPPDATA%\HiminnWorkspace\` |
| 便携版（试用） | 解压 zip 直接运行 `HiminnWorkspace.App.exe`，无需安装；数据保存在 exe 同级 `data\` 目录，拷走即可带走全部配置 |

单文件自带 .NET 运行时，两种形式都无需额外安装运行库。

## 功能

### 主页网格
- 拖入文件或从设置添加实例，自动提取 256px 系统图标
- 集合：用标签路径（如 `游戏/ACT`）把程序分组，主页逐级展开，支持拖动整理与嵌套
- 空白处下滑呼出搜索

### 任务栏
- 固定按钮（主页、设置与指定快捷入口），可拖动排序
- 支持添加指定入口：设置（本程序）、此电脑、控制面板、回收站

### 实例管理
- 实例分四类展示：外部实例、内置组件、自定义实例（CLI 指令）、系统入口
- 批量导入：扫描文件夹（递归 + 后缀筛选 + 按目录分组折叠卡片）
- 清单导入：扫描生成候选清单，交给 AI 筛选后导入；也可由 agent 通过命令行自动导入
- 实例历史清单：记录所有添加过的对象，支持勾选导入
- 自定义图标、自定义执行程序、标签筛选、多选批量操作

### CLI 辅助
- 语句块：把常用命令整理成可复用的块，点一下加入输入
- 分类横向折叠手风琴，支持嵌套与拖动整理
- 支持 cmd / PowerShell（pwsh 不存在时自动回退 Windows PowerShell）
- 当前命令可一键存为实例，出现在主页与实例列表

### 外观与设置
- 明暗主题、主题色、自定义配色方案（保存/导入）
- 壁纸背景（选择后复制到数据目录，原图丢失可用副本兜底）
- 中英文界面，支持 Lang 目录自定义语言文件热加载
- 关闭行为：隐藏到托盘 / 直接退出，可设置关闭时询问

### 系统集成
- 开机自启动（写入当前用户注册表，无需管理员权限）
- 全局热键
- 创建桌面 / 开始菜单快捷方式
- 固定到系统任务栏（写入任务栏固定目录；部分系统需手动拖到任务栏）

### 启动与数据
- 单实例运行，重复启动会唤醒已运行窗口
- 导入的快捷方式与脚本复制到数据目录，原文件删除后仍可启动
- 启动时自动同步副本内容（源文件更新后启用新的内容）

## 数据目录

数据位置取决于发布形式：

| 形式 | 数据目录 |
|---|---|
| 安装版 | `%LOCALAPPDATA%\HiminnWorkspace\` |
| 便携版 | exe 同级 `data\` 目录（如 `D:\Tools\HiminnWorkspace\data\`） |

目录内容：

| 文件/目录 | 说明 |
|---|---|
| apps.json | 实例列表 |
| settings.json | 设置 |
| cli.json | CLI 语句块 |
| instance-history.txt | 添加历史清单 |
| imports\ | 导入的快捷方式 / 脚本副本 |
| icons\ | 图标缓存 |
| wallpaper\ | 壁纸副本 |
| schemes\ | 自定义配色方案 |

设置 → 关于中可一键打开数据目录，也可导出/导入数据备份（zip）。安装版与便携版的数据互不相通，切换形式时可在设置 → 关于中导出/导入迁移。

## 使用

**安装版**

1. 运行 `HiminnWorkspace-Setup-0.1.0-beta.1-win-x64.msi` 完成安装
2. 从开始菜单或桌面快捷方式启动
3. 卸载：设置 → 应用 → 希敏工作空间（数据目录保留，可手动删除）

**便携版**

1. 解压 zip 到任意目录
2. 双击 `HiminnWorkspace.App.exe` 运行
3. 迁移：把整个目录（含 `data\`）拷到新位置即可

首次启动显示开始页，进入主页后拖入程序或右键添加。

## 常见问题

- **为什么导入一个程序后，桌面快捷方式可以删除？** 导入时会复制快捷方式/脚本到数据目录，启动使用副本。
- **游戏快捷方式导入后启动失败？** 请确认导入的是 `.lnk` 快捷方式（会保留完整启动语义）；若目标程序需要通过启动器启动，请把 `.lnk` 及其启动参数原样导入。
- **固定到任务栏没有出现？** Windows 不提供公开 API，程序会写入用户固定目录，部分系统需要手动把快捷方式拖到任务栏。
- **便携版和安装版能共用数据吗？** 默认不能（数据目录不同）。可在设置 → 关于中导出数据备份，再在另一种形式中导入。

## 构建（开发者）

需要 .NET 10 SDK。

```powershell
dotnet build src/HiminnWorkspace.App/HiminnWorkspace.App.csproj
```

发布单文件（便携版）：

```powershell
dotnet publish src/HiminnWorkspace.App/HiminnWorkspace.App.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
```

生成 MSI 安装包（WiX Toolset v4+，安装：`dotnet tool install --global wix`）：

```powershell
# 发布产物到 发布\publish（上一条命令的输出目录）后，在 installer 目录执行：
wix build -arch x64 -o ..\HiminnWorkspace-Setup-<版本>.msi HiminnWorkspace.wxs
```

安装包按机器范围安装到 `Program Files\Himinn Workspace`（需要管理员权限），同时创建开始菜单与桌面快捷方式。

## 许可

本项目使用 MIT 许可证开源，详见 [LICENSE](LICENSE)。
