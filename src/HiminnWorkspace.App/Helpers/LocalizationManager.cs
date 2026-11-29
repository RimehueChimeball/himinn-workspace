using System.IO;
using System.Text.Json;
using System.Windows;

namespace HiminnWorkspace.App.Helpers;

/// <summary>可选语言。</summary>
public sealed record LanguageOption(string Code, string Name);

/// <summary>本地化：内置中文/英文，外部 Lang 目录 JSON 可覆盖并热加载。</summary>
public static class LocalizationManager
{
    public static string CurrentLanguage { get; private set; } = "zh-CN";
    public static event Action? LanguageChanged;

    private static readonly Dictionary<string, string> ZhCn = new()
    {
        ["App_Title"] = "希敏工作空间",
        ["Nav_Home"] = "主页",
        ["Nav_Settings"] = "设置",
        ["Home_AddApp"] = "添加应用",
        ["Home_SearchPlaceholder"] = "搜索应用…",
        ["Home_StatusFormat"] = "{0} 个应用",
        ["Tag_All"] = "全部",
        ["Tag_Unclassified"] = "未分类",
        ["Ctx_EditTags"] = "编辑标签…",
        ["Ctx_Remove"] = "从主页移除",
        ["Ctx_OpenLocation"] = "打开文件所在位置",
        ["Ctx_OpenLocationFailed"] = "目标所在位置不存在（原件与数据目录副本均缺失）：\n{0}",
        ["Ctx_RenameCollection"] = "重命名集合…",
        ["Ctx_RenameCollectionHint"] = "输入新的集合名称",
        ["Ctx_CleanCollection"] = "清空集合（移出到当前页）",
        ["Nav_Run"] = "运行",
        ["Tip_Minimize"] = "最小化",
        ["Tip_Maximize"] = "最大化",
        ["Tip_Close"] = "关闭",
        ["Tip_Settings"] = "设置",
        ["Tip_Back"] = "返回主页",
        ["Settings_Title"] = "设置",
        ["Settings_Theme"] = "主题模式",
        ["Settings_Theme_Light"] = "浅色模式",
        ["Settings_Theme_Dark"] = "深色模式",
        ["Settings_Theme_System"] = "跟随系统",
        ["Settings_Theme_Custom"] = "自定义模式",
        ["Settings_AccentColor"] = "主题色",
        ["Settings_Reset"] = "恢复默认",
        ["Settings_CustomScheme"] = "控件配色",
        ["Settings_Scheme_Light"] = "浅色方案",
        ["Settings_Scheme_Dark"] = "深色方案",
        ["Settings_Scheme_Custom"] = "自定义颜色",
        ["Settings_ControlBg"] = "控件背景色",
        ["Settings_Font"] = "字体",
        ["Settings_FontColor"] = "字体颜色",
        ["Settings_Opacity"] = "透明度",
        ["Settings_TitleBar"] = "标题栏",
        ["Settings_TitleBarOverlay"] = "纯色覆盖",
        ["Settings_TitleBarOpacity"] = "覆盖透明度",
        ["Settings_Background"] = "背景板",
        ["Settings_BackgroundColor"] = "背景颜色",
        ["Settings_Background_Solid"] = "纯色",
        ["Settings_Background_Image"] = "图片",
        ["Settings_Background_Browse"] = "浏览…",
        ["Settings_FontDefault"] = "（默认）",
        ["Settings_Schemes"] = "自定义模式方案",
        ["Settings_Scheme_Save"] = "保存当前为方案",
        ["Settings_Scheme_Import"] = "导入方案",
        ["Settings_Scheme_Open"] = "打开方案文件夹",
        ["Settings_TaskBar"] = "任务栏",
        ["Settings_TaskBar_Show"] = "隐藏任务栏",
        ["Settings_TaskBar_Items"] = "任务栏固定按钮",
        ["Settings_TaskBar_Name"] = "按钮名称",
        ["Settings_TaskBar_Add"] = "添加",
        ["Settings_TaskBar_AddApp"] = "添加程序…",
        ["Settings_TaskBar_Delete"] = "删除",
        ["Settings_TaskBar_Hint"] = "半成品：主页按钮常驻不可删除；拖动右侧把手可调整顺序；添加程序后点击任务栏按钮即可运行。",
        ["Settings_HomeLabel"] = "主页实例显示名称",
        ["Settings_HomeLabel_System"] = "使用系统样式",
        ["Settings_HomeLabel_Personalized"] = "跟随个性化样式",
        ["Settings_Tab_About"] = "关于",
        ["Settings_Tab_System"] = "通用",
        ["Settings_Tab_Instances"] = "实例",
        ["About_Restart"] = "重启",
        ["About_ExitDirect"] = "直接退出",
        ["Settings_Startup"] = "启动",
        ["Settings_SkipStartPage"] = "跳过开始页",
        ["Settings_StartupShortcut"] = "启动与快捷",
        ["Settings_AutoStart"] = "开机自启动",
        ["Settings_Hotkey"] = "全局热键",
        ["Settings_Apply"] = "应用",
        ["Settings_HotkeyPress"] = "点击后按下组合键",
        ["Settings_HotkeyHint"] = "点击输入框后直接按下组合键（需包含 Ctrl/Alt/Shift/Win 与一个字母、数字或 F1-F12；按退格清除）。",
        ["Settings_HotkeyInvalid"] = "热键格式无效。",
        ["Settings_HotkeyApplied"] = "热键已应用。",
        ["Settings_CreateDesktopShortcut"] = "创建桌面快捷方式",
        ["Settings_CreateStartMenuShortcut"] = "创建开始菜单快捷方式",
        ["Settings_PinTaskBar"] = "固定到系统任务栏",
        ["Settings_PinTaskBarHint"] = "向系统任务栏固定目录写入快捷方式；Windows 可能忽略该目录，如未出现请手动把快捷方式拖到任务栏。",
        ["Settings_PinTaskBarDone"] = "已写入任务栏固定目录；如未显示，请手动把快捷方式拖到任务栏。",
        ["Settings_ShortcutCreated"] = "快捷方式已创建：\n{0}",
        ["Settings_ShortcutCreateFailed"] = "快捷方式创建失败。",
        ["Start_Title1"] = "希敏工作空间",
        ["Start_Title2"] = "快速上手",
        ["Start_Notice"] = "把常用的程序收进一个网格，随时点开。集合整理、任务栏与命令片段辅助都在这里。\r\n\r\n不需要此页时，可在设置-启动中勾选「跳过开始页」。",
        ["Start_Notice1"] = "把常用的程序收进一个网格，随时点开。集合整理、任务栏与命令片段辅助都在这里。\r\n\r\n不需要此页时，可在设置-启动中勾选「跳过开始页」。",
        ["Start_Notice2"] = "几个常用操作：\r\n\r\n· 主页：拖入程序，或右键添加。\r\n· 集合：用标签路径整理程序，主页逐级展开。\r\n· 任务栏：把常用入口固定住。\r\n· CLI 辅助：常用命令存成语句块，点一下就用。",
        ["Start_Tip"] = "进入主页",
        ["Start_Menu"] = "菜单",
        ["Settings_Tab_Personalization"] = "个性化",
        ["Settings_Instances_Filter"] = "筛选",
        ["Filter_All"] = "全部",
        ["Filter_Primary"] = "主要",
        ["Filter_Secondary"] = "次要",
        ["Settings_Language"] = "语言",
        ["About_Name"] = "希敏工作空间 Himinn Workspace",
        ["About_Version"] = "版本 0.1.0 beta.1",
        ["About_Desc"] = "仅支持 Windows 的桌面启动器。",
        ["EditTag_Title"] = "编辑标签",
        ["EditTag_Add"] = "添加",
        ["EditTag_Confirm"] = "确定",
        ["EditTag_Cancel"] = "取消",
        ["Ctx_SetPrimary"] = "设置主标签…",
        ["Ctx_AddApp"] = "添加应用…",
        ["Input_Title"] = "设置主标签",
        ["Input_Hint"] = "输入集合路径（如：游戏/FPS），留空恢复顶层主页。",
        ["TagEditor_Title"] = "编辑标签",
        ["TagEditor_Primary"] = "主标签",
        ["TagEditor_ClearPrimary"] = "清除主标签",
        ["TagEditor_PrimaryHint"] = "点击下方标签池中的标签按顺序搭建主标签路径；被选为路径的标签会从次标签中移除。",
        ["TagEditor_TagPool"] = "标签池",
        ["TagEditor_Secondary"] = "次标签",
        ["Tag_RuleHint"] = "标签命名规则：不能包含 / \\ : * ? \" < > | 等字符，不能为空。",
        ["Filter_Title"] = "编辑筛选",
        ["Filter_Primary"] = "主标签筛选",
        ["Filter_PrimaryHint"] = "语法：/ 没有主标签；/* 全部；/游戏 仅该主标签；/游戏/* 该主标签下的全部。",
        ["Filter_Tags"] = "标签条件（同时满足）",
        ["Filter_Edit"] = "编辑筛选",
        ["Instance_SearchPlaceholder"] = "搜索实例…",
        ["Instance_Add"] = "添加实例…",
        ["InstanceEdit_Title"] = "编辑实例详情",
        ["InstanceEdit_DisplayName"] = "备注（显示名称）",
        ["InstanceEdit_Path"] = "目标文件路径",
        ["InstanceEdit_UseCustomIcon"] = "使用自定义图标",
        ["InstanceEdit_CustomRunner"] = "自定义执行程序（可选）",
        ["AddInstance_Menu"] = "添加实例",
        ["AddInstance_Single"] = "添加单实例",
        ["AddInstance_Batch"] = "批量添加实例",
        ["AddInstance_Cli"] = "通过 CLI 辅助添加指令实例",
        ["AddInstance_History"] = "导入历史清单添加实例",
        ["History_Title"] = "导入历史清单",
        ["History_Hint"] = "清单记录所有曾添加过的对象（同一对象只保留一条记录）。勾选条目后点击「导入选中」添加实例；非可执行文件（.url / 文件夹等）需要固化字符串，可直接编辑清单文件补充。",
        ["History_Empty"] = "暂无历史记录",
        ["History_OpenFile"] = "打开清单文件",
        ["History_Import"] = "导入选中",
        ["History_NeedSelection"] = "请先勾选要导入的条目。",
        ["History_Missing"] = "目标缺失",
        ["History_ImportSkipped"] = "以下非可执行条目缺少固化字符串，已跳过：\n{0}\n\n可在清单文件中补充固化字符串后重新导入。",
        ["History_Type_File"] = "文件",
        ["History_Type_Folder"] = "文件夹",
        ["Import_CleanupTitle"] = "清理已导入的文件",
        ["Import_CleanupHint"] = "以下文件已复制到数据目录，启动时使用副本。勾选后点击「删除勾选文件」删除原位置文件（如桌面快捷方式）；脚本默认不删除。",
        ["Import_CleanupDelete"] = "删除勾选文件",
        ["Import_CleanupNone"] = "未勾选任何文件。",
        ["Import_CleanupDone"] = "已删除 {0} 个文件。",
        ["Import_CleanupFailed"] = "部分文件删除失败：\n{0}",
        ["Import_Type_Lnk"] = "快捷方式",
        ["Import_Type_Url"] = "网址快捷方式",
        ["Import_Type_Bat"] = "批处理脚本",
        ["Import_Type_Cmd"] = "命令脚本",
        ["Import_Type_Ps1"] = "PowerShell 脚本",
        ["Batch_GroupRoot"] = "（根目录）",
        ["Batch_GroupCount"] = "{0} 项",
        ["Batch_SelectGroup"] = "全选本组",
        ["Batch_Expand"] = "展开",
        ["Batch_Collapse"] = "折叠",
        ["Instance_DuplicateHint"] = "该对象已在实例列表中，已跳过。",
        ["Instance_SaveAsCommand"] = "存为指令",
        ["Instance_SaveAsCommandAsk"] = "将历史备份保存为 CLI 指令执行实例？\n\n{0}",
        ["Instance_SaveAsCommandDone"] = "已保存为 CLI 指令执行实例。",
        ["Instance_MissingHint"] = "目标文件缺失：{0}\n\n如果该对象曾成功执行过，可在“设置 → 实例”中把它存为 CLI 指令执行实例。",
        ["BatchAdd_Title"] = "批量添加实例",
        ["BatchAdd_Folder"] = "文件夹",
        ["BatchAdd_Suffix"] = "目标后缀",
        ["BatchAdd_Runner"] = "自定义执行程序（可选）",
        ["BatchAdd_Recursive"] = "递归搜索",
        ["BatchAdd_Scan"] = "扫描",
        ["BatchAdd_Add"] = "添加选中",
        ["BatchAdd_Empty"] = "请先填写文件夹与后缀",
        ["Batch_ExportList"] = "导出清单",
        ["Batch_LetAiFilter"] = "让 AI 筛选",
        ["Batch_ImportList"] = "导入清单",
        ["Batch_ExportListEmpty"] = "请先扫描，再导出清单。",
        ["Batch_ExportListDone"] = "候选清单已导出。",
        ["Batch_Scanning"] = "扫描中…",
        ["AIFilter_Title"] = "让 AI 筛选",
        ["AIFilter_Hint"] = "把下面的提示词复制给 AI 或 agent：让它从候选清单中筛选出需要导入的程序入口，按标准格式输出清单；然后用「导入清单」导入，或让 agent 执行 HiminnWorkspace.App.exe --import-list \"清单.txt\"。",
        ["AIFilter_Copy"] = "复制提示词",
        ["AIFilter_Copied"] = "提示词已复制到剪贴板。",
        ["Batch_ImportListEmpty"] = "清单中没有可导入的条目。",
        ["Batch_ImportListDone"] = "清单导入完成：新增 {0} 个实例，跳过 {1} 个不存在的文件。",
        ["BatchSetRunner"] = "全部设置执行程序",
        ["Ctx_EditDetails"] = "编辑详细…",
        ["Ctx_MoveToCollection"] = "移动到集合…",
        ["Input_MoveHint"] = "输入集合路径（如 /游戏/FPS），留空移回根目录。",
        ["Ctx_EditCollection"] = "编辑集合",
        ["Home_EditModeHint"] = "编辑集合模式：拖动实例到集合图标即可自动分类，再次点击编辑集合退出。",
        ["Ctx_RunAsAdmin"] = "以管理员身份运行",
        ["Instance_MultiSelect"] = "多选",
        ["Instance_BatchDelete"] = "全部删除",
        ["Instance_BatchAddTag"] = "全部添加次标签",
        ["Instance_BatchRemoveTag"] = "全部排除次标签",
        ["Instance_BatchSetPrimary"] = "全部修改主标签",
        ["Instance_SelectHint"] = "请先勾选要操作的实例。",
        ["Home_EmptyState"] = "主页还是空的\r\n拖入程序或右键添加，开始整理你的桌面。",
        ["Instance_Missing"] = "文件缺失",
        ["Instance_FilterType"] = "文件类型",
        ["Instance_FilterType_Placeholder"] = "如 .exe，留空=无后缀",
        ["Filter_TypeEnable"] = "启用类型筛选",
        ["Home_UpPage"] = "上级页面",
        ["Accent_Blue"] = "浅蓝（默认）",
        ["Accent_FluentBlue"] = "Fluent 蓝",
        ["Accent_SkyBlue"] = "天蓝",
        ["Accent_Teal"] = "青绿",
        ["Accent_Purple"] = "紫色",
        ["Accent_Green"] = "绿色",
        ["Accent_Orange"] = "橙色",
        ["Settings_CloseBehavior"] = "关闭行为",
        ["Settings_CloseWhen"] = "关闭窗口时",
        ["Settings_CloseBehavior_Hide"] = "隐藏到托盘",
        ["Settings_CloseBehavior_Exit"] = "直接退出",
        ["Settings_AskOnClose"] = "关闭时询问",
        ["CloseAsk_Title"] = "关闭希敏工作空间",
        ["CloseAsk_Message"] = "关闭窗口时隐藏到托盘，还是直接退出？",
        ["CloseAsk_Cancel"] = "取消",
        ["Dialog_Yes"] = "是",
        ["Dialog_No"] = "否",
        ["Dialog_SaveSuccess"] = "保存成功",
        ["Dialog_SchemeSaved"] = "方案已保存到：\n{0}",
        ["Instance_TagHint"] = "输入次标签名称（留空取消）。",
        ["Instance_SelectAll"] = "全选",
        ["Instance_InvertSelection"] = "反选",
        ["Instance_External"] = "外部实例",
        ["Instance_BuiltIn"] = "内置组件",
        ["Instance_All"] = "全部对象",
        ["Instance_Cli"] = "CLI 辅助",
        ["Cli_Title"] = "CLI 辅助",
        ["Cli_Execute"] = "执行",
        ["Cli_BlocksTitle"] = "语句块（点击加入输入）",
        ["Cli_InputPlaceholder"] = "输入命令或点击下方语句块…",
        ["Cli_ShellCmd"] = "cmd",
        ["Cli_ShellPwsh"] = "pwsh",
        ["Cli_EmptyBlocks"] = "暂无语句块",
        ["Cli_AddBlock"] = "添加语句块",
        ["Cli_Manage"] = "管理语句块",
        ["Cli_BlockName"] = "名称",
        ["Cli_BlockText"] = "命令文本",
        ["Cli_BlockPrefix"] = "开头空格数",
        ["Cli_BlockSuffix"] = "结尾空格数",
        ["Cli_SaveAsInstance"] = "存为实例",
        ["Cli_SaveAsInstanceHint"] = "输入实例名称",
        ["Cli_SaveAsInstanceDone"] = "已保存为实例（主页与实例列表可见）。",
        ["Cli_EmptyCommand"] = "请先输入命令。",
        ["Instance_Custom"] = "自定义实例",
        ["Instance_System"] = "系统入口",
        ["Instance_AddSystem"] = "系统入口",
        ["Instance_Preset_Computer"] = "此电脑",
        ["Instance_Preset_ControlPanel"] = "控制面板",
        ["Instance_Preset_Settings"] = "设置（本程序）",
        ["Instance_Preset_RecycleBin"] = "回收站",
        ["Settings_TaskBar_AddPreset"] = "添加按钮",
        ["Preset_TaskBarTitle"] = "添加任务栏按钮",
        ["Preset_SystemTitle"] = "添加系统入口",
        ["Cli_BlockCategory"] = "分类（如 网络/诊断）",
        ["Ctx_Edit"] = "编辑",
        ["Ctx_Delete"] = "删除",
        ["Cli_CollapseAll"] = "全部折叠",
        ["Cli_ExpandAll"] = "全部展开",
        ["About_OpenDataDir"] = "打开用户数据目录",
        ["About_Website"] = "官网",
        ["About_Github"] = "Github 仓库",
        ["About_ExportData"] = "导出数据备份",
        ["About_ImportData"] = "导入数据备份",
        ["About_ExportDone"] = "数据备份已导出。",
        ["About_ImportDone"] = "数据已导入（建议重启程序生效）。",
        ["About_ImportConfirm"] = "导入将覆盖现有实例/设置/CLI 语句块/历史清单。继续？",
        ["Launch_Failed"] = "无法启动应用:\n{0}\n\n{1}",
        ["Launch_RunAsAdminFailed"] = "无法以管理员身份启动应用:\n{0}\n\n{1}",
    };

    private static readonly Dictionary<string, string> EnUs = new()
    {
        ["App_Title"] = "Himinn Workspace",
        ["Nav_Home"] = "Home",
        ["Nav_Settings"] = "Settings",
        ["Home_AddApp"] = "Add App",
        ["Home_SearchPlaceholder"] = "Search apps…",
        ["Home_StatusFormat"] = "{0} apps",
        ["Tag_All"] = "All",
        ["Tag_Unclassified"] = "Unclassified",
        ["Ctx_EditTags"] = "Edit tags…",
        ["Ctx_Remove"] = "Remove from home",
        ["Ctx_OpenLocation"] = "Open File Location",
        ["Ctx_OpenLocationFailed"] = "Target location does not exist (neither the original nor the data-folder copy):\n{0}",
        ["Ctx_RenameCollection"] = "Rename Collection…",
        ["Ctx_RenameCollectionHint"] = "Enter the new collection name",
        ["Ctx_CleanCollection"] = "Empty Collection (move items here)",
        ["Nav_Run"] = "Run",
        ["Tip_Minimize"] = "Minimize",
        ["Tip_Maximize"] = "Maximize",
        ["Tip_Close"] = "Close",
        ["Tip_Settings"] = "Settings",
        ["Tip_Back"] = "Back to home",
        ["Settings_Title"] = "Settings",
        ["Settings_Theme"] = "Theme Mode",
        ["Settings_Theme_Light"] = "Light Mode",
        ["Settings_Theme_Dark"] = "Dark Mode",
        ["Settings_Theme_System"] = "System",
        ["Settings_Theme_Custom"] = "Custom Mode",
        ["Settings_AccentColor"] = "Accent Color",
        ["Settings_Reset"] = "Reset",
        ["Settings_CustomScheme"] = "Control Scheme",
        ["Settings_Scheme_Light"] = "Light",
        ["Settings_Scheme_Dark"] = "Dark",
        ["Settings_Scheme_Custom"] = "Custom Color",
        ["Settings_ControlBg"] = "Control Background",
        ["Settings_Font"] = "Font",
        ["Settings_FontColor"] = "Font Color",
        ["Settings_Opacity"] = "Opacity",
        ["Settings_TitleBar"] = "Title Bar",
        ["Settings_TitleBarOverlay"] = "Solid Overlay",
        ["Settings_TitleBarOpacity"] = "Overlay Opacity",
        ["Settings_Background"] = "Background Board",
        ["Settings_BackgroundColor"] = "Background Color",
        ["Settings_Background_Solid"] = "Solid",
        ["Settings_Background_Image"] = "Image",
        ["Settings_Background_Browse"] = "Browse…",
        ["Settings_FontDefault"] = "(Default)",
        ["Settings_Schemes"] = "Custom Mode Schemes",
        ["Settings_Scheme_Save"] = "Save as Scheme",
        ["Settings_Scheme_Import"] = "Import Scheme",
        ["Settings_Scheme_Open"] = "Open Schemes Folder",
        ["Settings_TaskBar"] = "Task Bar",
        ["Settings_TaskBar_Show"] = "Hide Task Bar",
        ["Settings_TaskBar_Items"] = "Pinned Task Bar Buttons",
        ["Settings_TaskBar_Name"] = "Button name",
        ["Settings_TaskBar_Add"] = "Add",
        ["Settings_TaskBar_AddApp"] = "Add App…",
        ["Settings_TaskBar_Delete"] = "Delete",
        ["Settings_TaskBar_Hint"] = "Work in progress: the Home button is always pinned and cannot be deleted; drag the right handle to reorder; pinned apps launch when clicked.",
        ["Settings_HomeLabel"] = "Home Instance Display Name",
        ["Settings_HomeLabel_System"] = "Use System Style",
        ["Settings_HomeLabel_Personalized"] = "Follow Personalization",
        ["Settings_Tab_About"] = "About",
        ["Settings_Tab_System"] = "General",
        ["Settings_Tab_Instances"] = "Instances",
        ["About_Restart"] = "Restart",
        ["About_ExitDirect"] = "Exit Directly",
        ["Settings_Startup"] = "Startup",
        ["Settings_SkipStartPage"] = "Skip start page",
        ["Settings_StartupShortcut"] = "Startup & Shortcuts",
        ["Settings_AutoStart"] = "Start with Windows",
        ["Settings_Hotkey"] = "Global hotkey",
        ["Settings_Apply"] = "Apply",
        ["Settings_HotkeyPress"] = "Click, then press keys",
        ["Settings_HotkeyHint"] = "Click the box and press a key combination (Ctrl/Alt/Shift/Win plus a letter, digit or F1-F12; Backspace clears).",
        ["Settings_HotkeyInvalid"] = "Invalid hotkey format.",
        ["Settings_HotkeyApplied"] = "Hotkey applied.",
        ["Settings_CreateDesktopShortcut"] = "Create Desktop Shortcut",
        ["Settings_CreateStartMenuShortcut"] = "Create Start Menu Shortcut",
        ["Settings_PinTaskBar"] = "Pin to Taskbar",
        ["Settings_PinTaskBarHint"] = "Writes a shortcut to the user pinned folder. Windows may ignore it; drag the shortcut onto the taskbar manually if it does not appear.",
        ["Settings_PinTaskBarDone"] = "Written to the pinned folder. If it does not appear, drag the shortcut onto the taskbar manually.",
        ["Settings_ShortcutCreated"] = "Shortcut created:\n{0}",
        ["Settings_ShortcutCreateFailed"] = "Failed to create shortcut.",
        ["Start_Title1"] = "Himinn Workspace",
        ["Start_Title2"] = "Quick Start",
        ["Start_Notice"] = "Put your frequently used programs into one grid and open them anytime. Collections, the task bar and command-block helper all live here.\r\n\r\nTo skip this page, enable \"Skip start page\" in Settings > Startup.",
        ["Start_Notice1"] = "Put your frequently used programs into one grid and open them anytime. Collections, the task bar and command-block helper all live here.\r\n\r\nTo skip this page, enable \"Skip start page\" in Settings > Startup.",
        ["Start_Notice2"] = "A few common actions:\r\n\r\n· Home: drag a program in, or right-click to add.\r\n· Collections: organize programs with tag paths; browse them level by level.\r\n· Task bar: pin frequently used entries.\r\n· CLI Helper: save frequent commands as blocks and reuse them with one click.",
        ["Start_Tip"] = "Enter Home",
        ["Start_Menu"] = "Menu",
        ["Settings_Tab_Personalization"] = "Personalization",
        ["Settings_Instances_Filter"] = "Filter",
        ["Filter_All"] = "All",
        ["Filter_Primary"] = "Primary",
        ["Filter_Secondary"] = "Secondary",
        ["Settings_Language"] = "Language",
        ["About_Name"] = "Himinn Workspace",
        ["About_Version"] = "Version 0.1.0 beta.1",
        ["About_Desc"] = "A Windows-only desktop launcher.",
        ["EditTag_Title"] = "Edit Tags",
        ["EditTag_Add"] = "Add",
        ["EditTag_Confirm"] = "OK",
        ["EditTag_Cancel"] = "Cancel",
        ["Ctx_SetPrimary"] = "Set Primary Tag…",
        ["Ctx_AddApp"] = "Add App…",
        ["Input_Title"] = "Set Primary Tag",
        ["Input_Hint"] = "Enter the collection path (e.g. Games/FPS), leave empty to return to the top level.",
        ["TagEditor_Title"] = "Edit Tags",
        ["TagEditor_Primary"] = "Primary Tag",
        ["TagEditor_ClearPrimary"] = "Clear Primary",
        ["TagEditor_PrimaryHint"] = "Click tags in the pool in order to build the primary path; selected tags are removed from secondary tags.",
        ["TagEditor_TagPool"] = "Tag Pool",
        ["TagEditor_Secondary"] = "Secondary Tags",
        ["Tag_RuleHint"] = "Tag naming: cannot contain / \\ : * ? \" < > |, or be empty.",
        ["Filter_Title"] = "Edit Filter",
        ["Filter_Primary"] = "Primary Tag Filter",
        ["Filter_PrimaryHint"] = "Syntax: / = no primary tag; /* = all; /Games = exact primary tag; /Games/* = everything under Games.",
        ["Filter_Tags"] = "Tag Conditions (all must match)",
        ["Filter_Edit"] = "Edit Filter",
        ["Instance_SearchPlaceholder"] = "Search instances…",
        ["Instance_Add"] = "Add Instance…",
        ["InstanceEdit_Title"] = "Instance Details",
        ["InstanceEdit_DisplayName"] = "Note (Display Name)",
        ["InstanceEdit_Path"] = "Target File Path",
        ["InstanceEdit_UseCustomIcon"] = "Use Custom Icon",
        ["InstanceEdit_CustomRunner"] = "Custom Runner (optional)",
        ["AddInstance_Menu"] = "Add Instance",
        ["AddInstance_Single"] = "Add Single Instance",
        ["AddInstance_Batch"] = "Batch Add Instances",
        ["AddInstance_Cli"] = "Add Command Instance via CLI",
        ["AddInstance_History"] = "Import Add-History List",
        ["History_Title"] = "Import History",
        ["History_Hint"] = "History of every object ever added (one record per object). Check entries and click \"Import Selected\" to add them as instances; non-executable targets (.url / folder, etc.) need a frozen string, which can be added by editing the history file directly.",
        ["History_Empty"] = "No history yet",
        ["History_OpenFile"] = "Open History File",
        ["History_Import"] = "Import Selected",
        ["History_NeedSelection"] = "Please check the entries to import first.",
        ["History_Missing"] = "Missing",
        ["History_ImportSkipped"] = "These non-executable entries were skipped because they lack a frozen string:\n{0}\n\nAdd the frozen string to the history file and import again.",
        ["History_Type_File"] = "File",
        ["History_Type_Folder"] = "Folder",
        ["Import_CleanupTitle"] = "Clean Up Imported Files",
        ["Import_CleanupHint"] = "The following files were copied to the data folder and the copies are used at launch. Check the ones to delete from their original location (e.g. desktop shortcuts); scripts are unchecked by default.",
        ["Import_CleanupDelete"] = "Delete Checked Files",
        ["Import_CleanupNone"] = "No file is checked.",
        ["Import_CleanupDone"] = "Deleted {0} file(s).",
        ["Import_CleanupFailed"] = "Some files could not be deleted:\n{0}",
        ["Import_Type_Lnk"] = "Shortcut",
        ["Import_Type_Url"] = "URL shortcut",
        ["Import_Type_Bat"] = "Batch script",
        ["Import_Type_Cmd"] = "Command script",
        ["Import_Type_Ps1"] = "PowerShell script",
        ["Batch_GroupRoot"] = "(root)",
        ["Batch_GroupCount"] = "{0} item(s)",
        ["Batch_SelectGroup"] = "Select All in Group",
        ["Batch_Expand"] = "Expand",
        ["Batch_Collapse"] = "Collapse",
        ["Instance_DuplicateHint"] = "This object is already in the instance list; skipped.",
        ["Instance_SaveAsCommand"] = "Save as Command",
        ["Instance_SaveAsCommandAsk"] = "Save the history backup as a CLI command instance?\n\n{0}",
        ["Instance_SaveAsCommandDone"] = "Saved as a CLI command instance.",
        ["Instance_MissingHint"] = "Target file is missing: {0}\n\nIf this object was executed before, you can save it as a CLI command instance from Settings → Instances.",
        ["BatchAdd_Title"] = "Batch Add Instances",
        ["BatchAdd_Folder"] = "Folder",
        ["BatchAdd_Suffix"] = "Target extension",
        ["BatchAdd_Runner"] = "Custom runner (optional)",
        ["BatchAdd_Recursive"] = "Search recursively",
        ["BatchAdd_Scan"] = "Scan",
        ["BatchAdd_Add"] = "Add Selected",
        ["BatchAdd_Empty"] = "Please fill in folder and extension",
        ["Batch_ExportList"] = "Export List",
        ["Batch_LetAiFilter"] = "Let AI Filter",
        ["Batch_ImportList"] = "Import List",
        ["Batch_ExportListEmpty"] = "Scan first, then export the list.",
        ["Batch_ExportListDone"] = "Candidate list exported.",
        ["Batch_Scanning"] = "Scanning…",
        ["AIFilter_Title"] = "Let AI Filter",
        ["AIFilter_Hint"] = "Copy the prompt below to your AI or agent: have it pick the program entries that should be imported from the candidate list, output a standard list, then use \"Import List\" or run HiminnWorkspace.App.exe --import-list \"list.txt\".",
        ["AIFilter_Copy"] = "Copy Prompt",
        ["AIFilter_Copied"] = "Prompt copied to clipboard.",
        ["Batch_ImportListEmpty"] = "The list contains no importable entries.",
        ["Batch_ImportListDone"] = "List import finished: {0} instance(s) added, {1} missing file(s) skipped.",
        ["BatchSetRunner"] = "Set Runner for All",
        ["Ctx_EditDetails"] = "Edit Details…",
        ["Ctx_MoveToCollection"] = "Move to Collection…",
        ["Input_MoveHint"] = "Enter the collection path (e.g. /Games/FPS), empty to move back to root.",
        ["Ctx_EditCollection"] = "Edit Collection",
        ["Home_EditModeHint"] = "Edit collection mode: drag an instance onto a collection icon to categorize it; click Edit Collection again to exit.",
        ["Ctx_RunAsAdmin"] = "Run as Administrator",
        ["Instance_MultiSelect"] = "Multi-select",
        ["Instance_BatchDelete"] = "Delete All",
        ["Instance_BatchAddTag"] = "Add Tag to All",
        ["Instance_BatchRemoveTag"] = "Remove Tag from All",
        ["Instance_BatchSetPrimary"] = "Set Primary Tag for All",
        ["Instance_SelectHint"] = "Please select instances first.",
        ["Home_EmptyState"] = "Home is empty\r\nDrag programs here or right-click to add.",
        ["Instance_Missing"] = "File missing",
        ["Instance_FilterType"] = "File type",
        ["Instance_FilterType_Placeholder"] = "e.g. .exe, empty = no extension",
        ["Filter_TypeEnable"] = "Enable type filter",
        ["Home_UpPage"] = "Go Up",
        ["Accent_Blue"] = "Light Blue (Default)",
        ["Accent_FluentBlue"] = "Fluent Blue",
        ["Accent_SkyBlue"] = "Sky Blue",
        ["Accent_Teal"] = "Teal",
        ["Accent_Purple"] = "Purple",
        ["Accent_Green"] = "Green",
        ["Accent_Orange"] = "Orange",
        ["Settings_CloseBehavior"] = "Close Behavior",
        ["Settings_CloseWhen"] = "When closing the window",
        ["Settings_CloseBehavior_Hide"] = "Hide to Tray",
        ["Settings_CloseBehavior_Exit"] = "Exit Directly",
        ["Settings_AskOnClose"] = "Ask when closing",
        ["CloseAsk_Title"] = "Close Himinn Workspace",
        ["CloseAsk_Message"] = "Hide the window to the tray, or exit directly?",
        ["CloseAsk_Cancel"] = "Cancel",
        ["Dialog_Yes"] = "Yes",
        ["Dialog_No"] = "No",
        ["Dialog_SaveSuccess"] = "Saved",
        ["Dialog_SchemeSaved"] = "Scheme saved to:\n{0}",
        ["Instance_TagHint"] = "Enter tag name (empty to cancel).",
        ["Instance_SelectAll"] = "Select All",
        ["Instance_InvertSelection"] = "Invert",
        ["Instance_External"] = "External Apps",
        ["Instance_BuiltIn"] = "Built-in Components",
        ["Instance_All"] = "All Objects",
        ["Instance_Cli"] = "CLI Helper",
        ["Cli_Title"] = "CLI Helper",
        ["Cli_Execute"] = "Run",
        ["Cli_BlocksTitle"] = "Blocks (click to append)",
        ["Cli_InputPlaceholder"] = "Type a command or click a block below…",
        ["Cli_ShellCmd"] = "cmd",
        ["Cli_ShellPwsh"] = "pwsh",
        ["Cli_EmptyBlocks"] = "No blocks yet",
        ["Cli_AddBlock"] = "Add Block",
        ["Cli_Manage"] = "Manage Blocks",
        ["Cli_BlockName"] = "Name",
        ["Cli_BlockText"] = "Command text",
        ["Cli_BlockPrefix"] = "Prefix spaces",
        ["Cli_BlockSuffix"] = "Suffix spaces",
        ["Cli_SaveAsInstance"] = "Save as Instance",
        ["Cli_SaveAsInstanceHint"] = "Enter instance name",
        ["Cli_SaveAsInstanceDone"] = "Saved as instance (visible on Home and Instance list).",
        ["Cli_EmptyCommand"] = "Enter a command first.",
        ["Instance_Custom"] = "Custom Instances",
        ["Instance_System"] = "System Entries",
        ["Instance_AddSystem"] = "System Entry",
        ["Instance_Preset_Computer"] = "This PC",
        ["Instance_Preset_ControlPanel"] = "Control Panel",
        ["Instance_Preset_Settings"] = "Settings (app)",
        ["Instance_Preset_RecycleBin"] = "Recycle Bin",
        ["Settings_TaskBar_AddPreset"] = "Add Button",
        ["Preset_TaskBarTitle"] = "Add Task Bar Button",
        ["Preset_SystemTitle"] = "Add System Entry",
        ["Cli_BlockCategory"] = "Category (e.g. Network/Diag)",
        ["Ctx_Edit"] = "Edit",
        ["Ctx_Delete"] = "Delete",
        ["Cli_CollapseAll"] = "Collapse All",
        ["Cli_ExpandAll"] = "Expand All",
        ["About_OpenDataDir"] = "Open Data Folder",
        ["About_Website"] = "Website",
        ["About_Github"] = "GitHub Repository",
        ["About_ExportData"] = "Export Data Backup",
        ["About_ImportData"] = "Import Data Backup",
        ["About_ExportDone"] = "Data backup exported.",
        ["About_ImportDone"] = "Data imported (restart to apply).",
        ["About_ImportConfirm"] = "Import will overwrite the existing instances/settings/CLI blocks/history list. Continue?",
        ["Launch_Failed"] = "Failed to launch:\n{0}\n\n{1}",
        ["Launch_RunAsAdminFailed"] = "Failed to launch as administrator:\n{0}\n\n{1}",
    };

    private static ResourceDictionary? _strings;
    private static FileSystemWatcher? _watcher;

    private static string LangDirectory => Path.Combine(AppContext.BaseDirectory, "Lang");

    public static void Initialize()
    {
        var settings = SettingsManager.LoadSettings();
        var language = settings.Language;
        if (string.IsNullOrWhiteSpace(language))
        {
            // 首次启动：识别系统语言；无对应翻译时回退到英语
            language = DetectSystemLanguage();
            SettingsManager.SaveLanguage(language);
        }

        LoadLanguage(language);
        StartWatcher();
    }

    /// <summary>系统语言识别：中文→zh-CN，英文→en-US，其他有翻译文件→对应语言，否则英语。</summary>
    public static string DetectSystemLanguage()
    {
        try
        {
            var name = System.Globalization.CultureInfo.CurrentUICulture.Name;
            if (name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            {
                return "zh-CN";
            }

            if (name.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            {
                return "en-US";
            }

            var file = Path.Combine(LangDirectory, name + ".json");
            return File.Exists(file) ? name : "en-US";
        }
        catch
        {
            return "en-US";
        }
    }

    /// <summary>可用语言列表：内置中英 + Lang 目录里的翻译文件。</summary>
    public static List<LanguageOption> GetLanguageOptions()
    {
        var list = new List<LanguageOption>
        {
            new("zh-CN", "简体中文"),
            new("en-US", "English"),
        };

        try
        {
            if (Directory.Exists(LangDirectory))
            {
                foreach (var file in Directory.GetFiles(LangDirectory, "*.json"))
                {
                    var code = Path.GetFileNameWithoutExtension(file);
                    if (list.All(l => !string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase)))
                    {
                        list.Add(new LanguageOption(code, code));
                    }
                }
            }
        }
        catch
        {
            // 忽略扫描失败
        }

        return list;
    }

    public static void LoadLanguage(string language)
    {
        CurrentLanguage = language;
        Apply();
        LanguageChanged?.Invoke();
    }

    private static void Apply()
    {
        var merged = new Dictionary<string, string>(StringComparer.Ordinal);
        var baseDict = CurrentLanguage == "zh-CN" ? ZhCn : EnUs;
        foreach (var kv in baseDict)
        {
            merged[kv.Key] = kv.Value;
        }

        // 外部语言文件（Lang/{language}.json）覆盖内置
        try
        {
            var file = Path.Combine(LangDirectory, CurrentLanguage + ".json");
            if (File.Exists(file))
            {
                var overrides = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file));
                if (overrides is not null)
                {
                    foreach (var kv in overrides)
                    {
                        merged[kv.Key] = kv.Value;
                    }
                }
            }
        }
        catch
        {
            // 外部文件无效时忽略
        }

        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        var dict = new ResourceDictionary();
        foreach (var kv in merged)
        {
            dict[kv.Key] = kv.Value;
        }

        app.Dispatcher.Invoke(() =>
        {
            if (_strings is not null)
            {
                app.Resources.MergedDictionaries.Remove(_strings);
            }

            app.Resources.MergedDictionaries.Add(dict);
            _strings = dict;
        });
    }

    private static void StartWatcher()
    {
        try
        {
            Directory.CreateDirectory(LangDirectory);
            _watcher = new FileSystemWatcher(LangDirectory, "*.json")
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                EnableRaisingEvents = true,
            };
            _watcher.Changed += OnFileChanged;
            _watcher.Created += OnFileChanged;
            _watcher.Renamed += OnFileChanged;
        }
        catch
        {
            // 监视失败不影响使用
        }
    }

    private static void OnFileChanged(object? sender, FileSystemEventArgs e)
    {
        var language = CurrentLanguage;
        Application.Current?.Dispatcher.BeginInvoke(() => LoadLanguage(language));
    }
}
