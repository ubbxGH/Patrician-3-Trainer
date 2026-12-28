# 大航海家 3 单机修改器 2.1

[English](README.md) · **简体中文** · [Deutsch](README.de.md)

适用于 Windows 上的 **Patrician III 英文 Steam 版**。面板提供 21 个独立开关和 14 个可调数值。

[**下载 2.1 安装包**](release/P3Trainer-Steam-v2.1.zip) · [SHA-256 校验值](release/SHA256SUMS.txt) · [完整使用说明](P3Trainer/Guide.zh-CN.txt)

> **请先另存一份进度。** 安装包默认开启 20 项，只有“仓库货物”关闭。要保留原来的现金、武器、船员或施工进度，请在读档前点击“全部关闭”，再按需开启。

![简体中文面板的默认设置](screenshots/panel-zh-CN.png)

## 安装与升级

1. 退出游戏和修改器。将[发布压缩包](release/P3Trainer-Steam-v2.1.zip)解压到 `Patrician3.exe` 所在目录，保留 `Win32` 子目录。**升级时跳过覆盖已有的 `P3Trainer.ini`**，即可沿用原来的设置。
2. 读档前双击 `P3Trainer.exe`。点击右上角的 **简体中文**、**English** 或 **Deutsch** 即可切换。检查各项开关，它们会自动保存。
3. 从 Steam 启动游戏并进入单人局。修改数字后按 **Enter** 或点击“应用数值”。回到游戏，让时间继续推进以同步设置。

2.1 新增英语和德语。首次启动跟随 Windows 显示语言，中文和德语以外的系统默认使用英语。手动选择会写入 `P3Trainer.ini`，切换语言时保留尚未提交的输入。

## 功能

- **玩家与船队**　现金、声望、船只无敌、满员、士气、货舱、大地图航速、海战航速、装填速度和视野。
- **城镇与商会**　仓库容量、货物、武器、免租、瞬间建造、产能、拆除其他业主的建筑和会议表决。
- **市长城防**　守军伤害，以及海防炮和陆防炮各自的射程与伤害。

关闭面板后，已开启的功能仍然有效。关闭扩舱前请先卸下超量货物。已经随游戏保存的变化不会因停用修改器而撤销。

## 兼容性与卸载

语言切换只影响修改器。插件沿用 2.0 版，启动时检查游戏版本和 125 处代码。其他游戏版本（包括德语版主程序）未经验证。多人模式停用修改。[支持版本的游戏文件校验值](P3Trainer/Source/BUILD.txt)位于文件末尾。

卸载时退出游戏和面板，移出 `P3Trainer.exe`、`P3Trainer.ini`、`Win32/P3Trainer.asi` 和 `P3Trainer` 文件夹。请保留 `Win32` 内的其他文件。

## 源码与测试

发布包包含[默认配置](defaults/P3Trainer.ini)、三语说明和[源码](P3Trainer/Source)。从仓库根目录打开 Windows PowerShell，使用 .NET Framework 4 编译面板并运行离线测试。

```powershell
Set-Location .\P3Trainer\Source
.\build.ps1 -CheckPanel
```

插件编译需要 Zig 0.13.0，离线验证需要 Python 3、pefile 2024.8.26 和 unicorn 2.1.4。详见[构建说明](P3Trainer/Source/BUILD.txt)与[三语文本](P3Trainer/Source/PanelText.cs)。
