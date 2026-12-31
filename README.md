# Kusic

2027 年 1 月 1 日 · 发布 Windows 本地播放器源码

Kusic 是一款 Windows 个人音乐播放器。你可以导入本地音乐，搜索曲目，整理收藏和歌单，更换封面，查看歌词，也可以切换到迷你播放器。

[官网](https://kusic.stream/) · [播放器介绍](https://kusic.stream/player/)

## 从源码运行

需要 64 位 Windows、Windows PowerShell 5.1、.NET Framework 4.8 和 Windows 媒体组件。构建使用系统自带的 C# 编译器。

1. 点击 **Code → Download ZIP**，完整解压或克隆到本机可写的短路径，例如用户目录下的 `Kusic`。目录层级太深时，Windows 可能无法复制封面。
2. 在包含 `Build.ps1` 的文件夹打开 Windows PowerShell。
3. 运行以下两行命令。

```powershell
$player = powershell.exe -NoProfile -File .\Build.ps1
if ($LASTEXITCODE -eq 0) { & $player }
```

以后直接打开该次构建目录中的 `Kusic.LocalEdition.exe`。每次编译都会生成一个新的 `build-…` 文件夹，建议为常用的那一份创建快捷方式。

## 本地资料

- 点击「导入音乐」会复制文件，原文件留在原处。支持选择 MP3、WAV、M4A、AAC、FLAC 和 WMA，实际播放取决于系统解码器。
- 右键点击曲目可加入歌单。用「更换封面」为歌曲或歌单选择 PNG、JPEG 或 BMP 图片，用「恢复原封面」撤下自选图片。
- 在「音乐服务」中为当前歌曲导入 LRC 歌词。展开播放器后可以调整歌词时间，在「设置」中切换浅色和深色外观。
- 音乐副本、封面和资料库保存在程序旁边的 `Kusic.LocalEdition.Data` 文件夹里。删除整个构建目录会一并删除其中的资料。备份前先退出播放器，保留完整资料文件夹。请勿直接分享这个文件夹，其中可能留有已换下的图片。
- 本版用于本地播放，独立保存资料，不连接服务器或在线音乐平台。

## 离线检查

在源码根目录运行以下命令，使用单独的构建目录和临时样本检查导入、歌单、收藏、封面、歌词、播放栏、资料重读和目录迁移。

```powershell
powershell.exe -NoProfile -File .\tests\Check.ps1
```

## 插件来源

网易云音乐 2.1.3 和 QQ 音乐 2.0.1 插件来自 [Rhine Plugin Market](https://github.com/Rhine-Music-Database/Rhine-Plugin-Market/tree/fd7b522eb9ff1e98fff8a6d5dfff8b0e525d8c4a)。本次发布不包含这两个插件。

## 许可

Kusic 项目代码采用 [MIT 许可证](LICENSE)。Copyright (c) 2027 LisanqianXD。

界面图标选自 [Microsoft Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons/tree/9eb184e96268d3293462f9d9d19225b4c7b07774)，Copyright (c) 2020 Microsoft Corporation。所选 SVG 路径已转为 WPF 几何图形并按主题着色。见[图标许可](third_party/fluent-system-icons/LICENSE)和[第三方说明](third_party/fluent-system-icons/NOTICE)。

建议将 Kusic 用于个人或小范围交流，避免用于大规模收费服务。此建议不改变 MIT 许可条款。

[参与开发](CONTRIBUTING.md) · [反馈问题](FEEDBACK.md)
