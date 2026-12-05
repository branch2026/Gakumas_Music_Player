<img width="1106" height="793" alt="image" src="https://github.com/user-attachments/assets/00c9a90a-637d-4bf1-b11b-b1d1366f19fe" />



# Gakumas Music Player

**THE IDOLM@STER Gakuen Music Player**  
学园偶像大师 本地音乐播放器

## 项目简介

Gakumas Music Player 是一款面向《学園アイドルマスター》（简称 Gakumas）的非官方本地音乐播放器。

本项目基于 [SCSP Music Player](https://github.com/branch2026/SCSP_Music_Player) V0.3.7-dev 进一步开发与适配，并结合 [Gakumas Resource Indexer](https://github.com/branch2026/Gakumas_Resource_Indexer) 获取的游戏资源索引，从 DMM 版游戏的本地资源中读取音乐及原版歌曲封面，提供音乐浏览、播放、分类筛选及 WAV 导出功能。

也支持使用定向资源下载功能，而无需下载游戏

项目采用 C#、.NET 9、Windows Forms 和 Python 开发，使用 NAudio 进行音频处理与播放，无需安装 Unity 编辑器。

**当前版本：V0.1.4.4-dev**

## 主要功能

- 偶像演唱歌曲、伴奏音乐、背景音乐（BGM）播放。
- PNG 歌曲封面自动关联、BGM 公共封面显示。
- 音乐分类、资源名称搜索、封面网格浏览。
- 播放 / 暂停、进度拖动、音量调节、单曲循环。
- 播放中单击其他歌曲封面即可切换并播放。
- 平滑鼠标滚轮、原生垂直滚动条及自适应封面布局。
- 单首 WAV 导出与当前筛选列表的批量导出。
- 定向资源下载、文件大小与 MD5 校验、跳过已校验资源。
- 支持 1、2、4 任务并发下载（默认4），自动管理 HTTP 连接，显示实时及平均下载速度。
- 本地游戏资源与独立下载目录合并读取。
- 独立资源目录、索引路径、音量及单曲循环等设置记忆。
- 便携式配置与本地缓存，尽量减少对系统目录的写入。

## 本版变更 · V0.1.4.4-dev

- 参考并复用 SCSP Music Player V0.4.2.5.1-dev 的下载传输、任务控制及速度统计机制。
- 并发任务数可选 1、2、4，默认4；自动选择直连复用或原有代理传输方式。
- 显示下载进度、实时及平均速度、已用时间和预计剩余时间。
- 优化下载重试及取消处理，保留原有 MD5 校验、独立目录、便携式配置和三个路径默认留空。

### 历史版本变更

- **V0.1.4.3-dev**：配置文件、音频临时缓存及构建缓存本地化，优化便携性与系统环境清洁。

- **V0.1.4.2-dev**：定向下载窗口三个路径输入框均默认留空，不再自动填入历史路径或默认下载目录；保留主界面设置记忆及下载完成后的目录同步。

- **V0.1.4.1-dev**：移除演示按钮及相关运行功能，测试资源仅保留在开发测试目录。
- **V0.1.4-dev**：新增音乐分类筛选，支持 BGM 公共封面。
- **V0.1.3-dev**：修复部分歌曲封面缺失及循环播放问题，新增设置记忆。
- **V0.1.2-dev**：新增定向资源下载、独立资源目录及完整性校验。
- **V0.1.1-dev**：适配 Gakumas 资源索引，支持 MP3 播放及 PNG 封面关联。
- **V0.3.7-dev 兼容性测试版**：基于 SCSP Music Player 进行初始适配测试。

完整开发记录见 [DEVELOPMENT_HISTORY_zh-CN.md](DEVELOPMENT_HISTORY_zh-CN.md)。

## 资源支持

| 类型 | 格式 | 支持情况 |
| --- | --- | --- |
| 偶像演唱歌曲 | MP3 | 支持下载、播放 |
| 伴奏音乐 | MP3 | 支持下载、播放 |
| 背景音乐（BGM） | MP3 | 支持下载、播放 |
| 歌曲封面 | PNG | 支持下载、显示 |
| CRI 音频 | ACB + AWB | 支持下载，解码播放仍为实验性功能 |
| Unity 封面 | AssetBundle | 支持下载，暂不支持封面提取 |

推荐使用前四类资源（MP3 + PNG）。以 DMM 索引 `705100-rev0093` 为例，共包含 316 项演唱、92 项伴奏、71 项 BGM 及 333 张 PNG 封面。音乐资源数量包含不同演唱版本，并非不同歌曲的数量；实际数量随资源索引版本变化。

## 运行环境

- Windows x64（主要历史测试环境：Windows 10 22H2）。
- [.NET 9 SDK x64](https://dotnet.microsoft.com/download/dotnet/9.0)：用于源码编译。
- [Python 3.11+](https://www.python.org/downloads/)：用于资源索引及下载处理，确保 `python` 命令可用。
- Gakumas 资源索引 JSON：可使用 [Gakumas Resource Indexer](https://github.com/branch2026/Gakumas_Resource_Indexer) 获取。
- [vgmstream](https://github.com/vgmstream/vgmstream)（可选）：仅用于实验性 ACB/AWB 音频解码。

## 使用方法

### 启动播放器

1. 下载源码并解压到独立目录，建议保留旧版，不覆盖旧版 `app` 目录。
2. 安装所需的 .NET SDK 和 Python（已有则无需重复安装）。
3. 双击 `Build_and_Start.bat`。首次构建将通过 NuGet 获取依赖并生成 `app\GakumasMusicPlayer.exe`。
4. 首次构建成功后，可直接双击 `Start.bat` 或 `app\GakumasMusicPlayer.exe` 启动。

当前为源码版，不含预编译 EXE；正常运行需要对应的 .NET Desktop Runtime。

### 定向资源下载

1. 使用 Gakumas Resource Indexer 获取 `gakumas-resource-index.json`。
2. 在播放器中点击【定向下载…】，手动选择资源索引 JSON 和独立下载目录。游戏目录可留空；若指定，可检查并跳过游戏中已有且通过校验的资源。
3. 勾选偶像演唱歌曲（MP3）、伴奏音乐（MP3）、背景音乐（MP3）及歌曲封面（PNG）。BGM 需要手动勾选。
4. 选择并发任务数（默认4），点击【检查下载计划】，确认资源数量及下载容量，再点击【开始下载】。首次可勾选【仅测试下载 1 项】验证下载功能。
5. 下载完成后关闭窗口，按提示刷新音乐列表。

独立下载目录应与游戏资源目录分开。取消下载后，已完成且通过校验的文件仍保留，下次下载时自动跳过；未完成的单个文件暂不支持断点续传。正常取消会尝试清理临时文件；网络阻塞导致强制退出时可能残留 `.part` 文件。

### 导入音乐与播放

1. 如需读取本地游戏资源，在主界面选择 `<游戏安装目录>\octo\v1\400`；仅使用独立下载资源时，游戏资源目录可留空。
2. 点击【独立资源目录…】选择已下载资源所在的目录。
3. 勾选【提取封面】，导入资源索引 JSON。
4. 选择歌曲并播放，可使用分类、搜索、单曲循环和 WAV 导出功能。

从旧版本升级时，可继续使用原来的独立资源目录，无需重新下载音乐及封面。

## 便携性与系统环境清洁

配置及主要运行、构建缓存保存在软件自身目录中，尽量减少对 Windows 系统目录的写入。以下为源码版构建并运行后的主要目录（按需生成）：

```text
Gakumas Music Player/
├── config/
│   └── settings.json
├── cache/
│   ├── temp/
│   └── build-temp/
├── .dotnet/
├── .nuget/
└── app/
```

- 不再主动向 AppData 写入播放器设置，不主动向注册表写入播放器配置，也不修改永久环境变量。
- 不同软件目录中的配置相互独立。软件目录需要具有写入权限。
- 新版不会自动读取、迁移或删除旧版 `%LOCALAPPDATA%\GakumasMusicPlayer\settings.json`。如需保留旧设置，可关闭播放器后手动复制该文件至新版 `config/` 目录。
- 移动软件目录后，若原有外部资源路径失效，需要重新选择。音乐下载及 WAV 导出仍保存至用户指定目录。

Windows、运行库及第三方组件仍可能产生自身记录，因此不能保证绝对零系统痕迹。异常退出也可能在软件目录内留下临时缓存。

## 当前限制与后续开发

- 官方日文曲名及偶像名称关联尚未实现，目前显示原始资源代码。
- 后续计划研究游戏原始 Master Data，实现可更新、可验证的音乐元数据关联。
- ACB/AWB 音频播放仍存在兼容性问题，AssetBundle 封面提取暂未实现。
- Gakumas Resource Indexer 作为独立工具维护，暂不集成到播放器。

## 验证范围

历史版本已进行 MP3 定向下载、播放及 PNG 封面显示测试。V0.1.4.4-dev 重制版的 48 项 Python 回归测试及静态检查全部通过；真实索引四类离线下载计划识别 812 项资源。本地模拟 HTTP 测试验证并发、连接复用、校验及取消保护，尚未进行游戏 CDN 联网测速、Windows 编译、C# 自测及 GUI 实机验收。

详细记录见 [VALIDATION.md](VALIDATION.md)。

## 关联项目

- [SCSP Music Player](https://github.com/branch2026/SCSP_Music_Player) — 本项目基于其 V0.3.7-dev 版本进一步开发与适配。
- [Gakumas Resource Indexer](https://github.com/branch2026/Gakumas_Resource_Indexer) — 配套的 Gakumas 游戏资源索引获取工具。

## 相关开源项目与致谢

- [SCSP Resource Downloader](https://github.com/patchouliwxy/SCSP-Resource-Downloader) — 资源解析与下载功能的开发参考。
- [NAudio](https://github.com/naudio/NAudio) — 音频处理及播放。
- [AssetsTools.NET](https://github.com/nesrak1/AssetsTools.NET) — Unity 资源处理相关依赖。
- [vgmstream](https://github.com/vgmstream/vgmstream) — 可选的游戏音频解码工具。

感谢以上开源项目及其开发者。

## License

[GNU General Public License v3.0 (GPL-3.0)](LICENSE)

## 免责声明

本仓库不包含游戏原始资源索引、游戏音乐或游戏封面。所有游戏音乐、角色、图片及相关资源的版权归各自权利人所有。请在具有相应访问权限的情况下使用本工具，并遵守适用法律、版权及服务条款。
