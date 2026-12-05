# Gakumas Music Player 开发全记录

> 学園アイドルマスター / 学园偶像大师 · DMM Windows 本地音乐播放器  
> 当前开发版本：**V0.1.4.4-dev — 定向下载性能优化版（重制）**  
> 文档范围：V0.3.7-dev 兼容性测试版 → V0.1.1-dev → V0.1.2-dev → V0.1.3-dev → V0.1.4-dev → V0.1.4.1-dev → V0.1.4.2-dev → V0.1.4.3-dev → V0.1.4.4-dev（首次实现、重制）  
> 更新日期：2026-12-06  
> 文档性质：开发历史、技术设计、问题诊断、测试证据、使用与升级手册、后续维护指南。

## 目录

- [1. 项目起源与目标](#1-项目起源与目标)
- [2. 开发基线与版本时间线](#2-开发基线与版本时间线)
- [3. 游戏资源目录与索引](#3-游戏资源目录与索引)
- [4. 第一版：V0.3.7-dev 兼容性测试版](#4-第一版v037-dev-兼容性测试版)
- [5. 第二版：V0.1.1-dev](#5-第二版v011-dev)
- [6. 第三版：V0.1.2-dev](#6-第三版v012-dev)
- [7. 第四版：V0.1.3-dev](#7-第四版v013-dev)
- [8. 第五版：V0.1.4-dev](#8-第五版v014-dev)
- [9. 当前工程结构与内部工作机制](#9-当前工程结构与内部工作机制)
- [10. 资源下载与完整性校验](#10-资源下载与完整性校验)
- [11. 封面及音乐分类规则](#11-封面及音乐分类规则)
- [12. 安装、升级和使用手册](#12-安装升级和使用手册)
- [13. 实机验收与问题排查](#13-实机验收与问题排查)
- [14. 后续开发路线](#14-后续开发路线)
- [15. 证据、许可证与发布注意事项](#15-证据许可证与发布注意事项)
- [16. 第六版：V0.1.4.1-dev](#16-第六版v0141-dev)
- [17. 原始音乐元数据三阶段研究记录](#17-原始音乐元数据三阶段研究记录)
- [18. 当前开发决定与验收](#18-当前开发决定与验收)
- [19. 第七版：V0.1.4.2-dev](#19-第七版v0142-dev)
- [20. 第八版：V0.1.4.3-dev](#20-第八版v0143-dev)
- [21. V0.1.4.4-dev 首次实现归档（已被重制版取代）](#21-v0144-dev-首次实现归档已被重制版取代)
- [22. V0.1.4.4-dev 重制版](#22-v0144-dev-重制版)

---

## 1. 项目起源与目标

Gakumas Music Player 是面向《学园偶像大师》（学園アイドルマスター / Gakuen Idolmaster）的 Windows 音乐播放器开发项目。开发起点并非一个全新 GUI，而是已经完成实机迭代的 SCSP Music Player V0.3.7-dev。借助原有成熟的界面、音频播放与资源浏览架构，集中解决学园偶像大师与 SCSP 在资源清单格式、缓存路径、音频格式、封面命名方面的差异。

### 1.1 核心目标

1. 读取用户合法取得的 Gakumas DMM 版游戏资源索引。
2. 在本地游戏缓存中识别音乐文件，并进行可靠的完整性校验。
3. 支持演唱音乐、伴奏音乐、背景音乐，尽可能直接播放 MP3。
4. 支持 ACB/AWB 音频的识别、配对与外部解码器接入。
5. 读取原版歌曲封面，建立可浏览、可搜索的音乐封面网格。
6. 定向补齐音乐及封面资源，不必为了播放器下载数十 GB 的其他资源。
7. 使用用户自选的独立资源目录，与游戏原始缓存完全分离；可以不设置游戏目录运行。
8. 保留 SCSP 播放器的平滑滚动、原生垂直滚动条、单击切歌、播放/暂停、进度拖动、音量、单曲循环和 WAV 导出。
9. 后续以可信游戏元数据关联官方曲名和演唱角色，不采用臆测的名称映射。

### 1.2 开发边界与用户决策

- 首要平台是 DMM Windows 版；用户环境为 Windows 10，游戏可安装于自定义磁盘位置。
- 默认游戏资源输入框留空，不预填 Unity 用户数据目录，也不强制预设 G 盘。
- 独立资源目录通过按钮设置，不要求在主界面额外显示路径输入框。用户明确说明重启后不直接显示不属于 Bug。
- Gakumas Viewer 暂停开发。当前仅维护音乐播放器，不将角色、服装、舞台浏览等 Viewer 功能加入当前版本。
- 不因新需求破坏成熟模块；每版保留可回退的源码包和验收记录。
- 定向下载仅在拥有资源访问权限时使用，遵守服务器访问规则；不绕过鉴权、限流、访问拒绝或加密保护，不修改游戏原始缓存。

### 1.3 SCSP 基线为什么值得保留

原工程曾经历分页展示、改用纵向滚动、滚轮卡顿、拖动滑块异常等问题。原源码中的 `SOURCE_NOTES.md` 记录了：V0.3.5-dev 改为单画布虚拟绘制、独立 VScrollBar；V0.3.6-dev 改为后台分批预加载 154px 缩略图、滚轮动画与原生滑块定位分离；V0.3.7-dev 在切换选曲前记录播放状态，使播放过程中单击另一封面直接播放。Gakumas 的开发不应重新引入已经解决的性能问题。

## 2. 开发基线与版本时间线

用户指定的正式历史起点是 **Gakumas Music Player V0.3.7-dev 兼容性测试版**，后续使用独立的 Gakumas 版本号。此前曾有资源诊断与 V0.1.0-dev 尝试，但它没有成为后续开发基线，不纳入本次正式版本序列。V0.3.7-dev 到 V0.1.1-dev 的数字变化是项目独立编号，并不是功能倒退或按数值排序。

| 顺序 | 版本 | 开发目的 | 关键证据 | 保留策略 |
|---:|---|---|---|---|
| 1 | V0.3.7-dev 兼容性测试版 | 最小化移植 SCSP；验证索引能否通用 | Windows 成功启动；Gakumas JSON 被旧引擎拒绝 | 历史兼容性实验 |
| 2 | V0.1.1-dev | 专用索引、本地音乐定位、MP3 优先 | 90 项音乐，其中 80 MP3、8 ACB、2 AWB | 首个本地播放回退基线 |
| 3 | V0.1.2-dev | 定向下载与独立资源库 | 演唱 + PNG：649 成功、0 失败 | 下载功能回退基线 |
| 4 | V0.1.3-dev | 封面回退、循环与播放状态、设置记忆 | 三类 MP3 定向下载测试；BGM 播放正常但没有封面 | 当前开发的直接基线 |
| 5 | V0.1.4-dev | BGM 公共封面、分类筛选 | 真实索引名称测试 479/479；Python 22 项通过；用户四类 MP3 + PNG 测试及 BGM 截图 | 当前稳定回退基线 |
| 6 | V0.1.4.1-dev | 删除演示入口及正式发布演示资源 | Python 22 项回归通过；静态核验 | 直接开发基线；未取得完整 Windows 验收记录 |
| 7 | V0.1.4.2-dev | 定向下载窗口三项路径每次留空 | 见第19节 | 直接回退包 |
| 8 | V0.1.4.3-dev | 配置、音频临时缓存及构建环境便携化 | 见第20节 | 直接回退基线 |
| 9 | V0.1.4.4-dev | 定向下载性能优化（重制） | 见第22节 | 当前源码版，待 Windows 验收 |

### 2.1 历史包规模与实际源码差异

对本次可访问的原始 ZIP 逐文件读取并计算内容 SHA-256（忽略各包顶层目录名）。历史包文件数分别为 36、39、42、44；其中 README 的中文文件名在某个旧 ZIP 的元数据中编码显示不一致，应视作同一文档而非功能文件删除。

| 对比 | 新增核心文件 | 主要改动 |
|---|---|---|
| SCSP V0.3.7 → 兼容测试版 | 无 | 7 个文件改动，29 个字节完全一致 |
| 兼容版 → V0.1.1 | `gakumas_index.py`、对应测试、`Run_Index_Tests.bat` | `Audio.cs`、`IndexEngine.cs`、`MainForm.cs`、版本号及文档 |
| V0.1.1 → V0.1.2 | `gakumas_download.py`、对应测试、`DownloadForm.cs` | 双目录扫描、主窗口入口、引擎脚本调度、文档 |
| V0.1.2 → V0.1.3 | `PlaybackEndPolicy.cs`、`PlayerSettings.cs` | 封面回退、Audio、MainForm、C# 测试及文档 |
| V0.1.3 → V0.1.4 | 本开发档案 | BGM 公共封面、分类、测试、版本及文档 |

原有代码中的 `SCSPMusicPlayer` 命名空间、`SCSPMusicPlayer.csproj` 文件名和部分历史引擎文件仍存在。这是源码兼容与最小变更的历史遗留，不表示实际产品名称仍为 SCSP，也不表示现行 Gakumas 导入调用旧 SCSP 引擎。

## 3. 游戏资源目录与索引

### 3.1 三种目录必须区分

| 类型 | 示例 | 用途 |
|---|---|---|
| SCSP 实际资源目录 | `C:\Users\Admin\AppData\LocalLow\BNE\imasscprism\D` | SCSP 的资源文件；与 Gakumas 无关 |
| Gakumas Unity 用户数据目录 | `C:\Users\Admin\AppData\LocalLow\BANDAI NAMCO Entertainment Inc_\gakumas` | Unity 用户数据；不是本项目默认游戏资源根 |
| Gakumas 实际缓存目录 | `G:\DMM\gakumas\octo\v1\400` | 用户实际安装位置下的 Octo 缓存；安装位置可以自定义 |
| Gakumas 清单文件（记录中的来源） | `G:\DMM\gakumas\octo\pdb\400\705100\octocacheevai` | 索引记录指向的原始资源清单 |
| 独立下载目录 | 如 `G:\Gakumas Music Player\Resources` | 仅保存播放器下载的资源；不与游戏缓存重叠 |

最初误将 Gakumas 的 Unity 用户数据目录当作实际资源默认目录。用户纠正之后，开发明确改为默认留空，由用户选择目录。SCSP 的 `D` 子目录约定也不再作为 Gakumas 的硬性要求。

### 3.2 真实索引数据

项目当前使用用户通过 Codex 获得的 `gakumas-dmm-index-705100-rev0093.json`。本次直接读取原 JSON，验证其包含两个资源列表及下列元数据：

| 字段 | 值 |
|---|---|
| `schemaVersion` | 1 |
| `title` | Gakuen Idolmaster |
| `platform` | DMM Windows |
| `applicationId` | 400 |
| `manifestEra` | 705100 |
| `revision` | 93（文件名以 0093 表示） |
| `counts.assetBundleList` | 27,889 |
| `counts.resourceList` | 23,757 |
| `counts.total` | 51,646 |
| JSON 文件大小 | 16,038,355 bytes |
| JSON SHA-256（本次实算） | `45b93c31ece5870c2ad68f19e271660b70b11cd5502a77ae1ac11845fc6210dd` |
| `source.kind` | localOctocache |

原 JSON 的 `source.sha256` 和 `protobufMd5` 是 Codex 导出时记录的原始清单校验值，当前仅能读取这些字段，未获得原始 octocache 文件进行独立验证。因此不能把 JSON 内部结构正常等同于已经证明 100% 还原官方最新清单。游戏版本更新后，应重新获取相应索引，而不是把旧索引强行应用到新缓存。

### 3.3 索引字段的实际含义

`resourceList` 记录普通资源，`assetBundleList` 记录 Unity 包资源。与本项目相关的主要字段：

| 字段 | 用途 |
|---|---|
| `name` | 资源逻辑名称，用于音乐分类和封面关联 |
| `id` | 清单内部资源 ID；不等于歌曲编号 |
| `size` | 期望文件字节数 |
| `md5` | 期望文件内容 MD5，匹配与下载完整性依据 |
| `objectName` | 索引中的资源服务器对象标识 |
| `state`、`generation` | 下载模块只接受目前明确支持的状态与代数 |
| `uploadVersionId` | 上传版本信息 |
| `crc` | AssetBundle 条目可能包含的 CRC；本版不以 CRC 代替 MD5 |
| `urlFormat` | 已知 HTTPS 资源地址模板；不是任意 URL 输入框 |

### 3.4 索引完整与本地资源完整是两回事

原 JSON `localCache` 自报扫描匹配 4,643 项，其中 AssetBundle 3,805、Resource 838。索引总数 51,646 项与本地匹配数不同。V0.1.1 的扫描报告实际扫描 9,446 个文件（包含元数据等），它的扫描口径与 Codex 的匹配统计不同，不可以直接用两者相减来推断新增文件。

同样，479 个通用音乐资源组不是 479 首不同的原创作品。组内 MP3、ACB、AWB 是同一资源代码的不同格式，角色演唱版本、伴奏和 BGM 分别计数。真实索引还存在一个不在通用音乐前缀下的 MP3 `sud_bgm_adv_inst-all-017.mp3`；本项目当前有意保留已验证的 `sud_music_general_` 范围，没有宣称覆盖游戏所有音频。

## 4. 第一版：V0.3.7-dev 兼容性测试版

### 4.1 任务与设计

用户要求直接以 SCSP Music Player V0.3.7-dev 为基础，仅替换名称和默认资源路径，测试已取得的 Gakumas 索引能否直接使用。开发决定尽量不改原资源引擎，目的在于先建立可对照的失败或成功证据，而不是预先猜测所有差异。

实际修改包括：窗口标题与 EXE 名、启动脚本、资源路径留空、解除资源根强制要求 `D` 子目录、文档及验证记录。原 ZIP 36 个文件全部保留，29 个逐字节一致，7 个修改文件为 `Build_and_Start.bat`、`Start.bat`、`src/MainForm.cs`、`src/SCSPMusicPlayer.csproj`、`engine/music_index.py`、README、VALIDATION。

### 4.2 实机过程

用户设置 `G:\DMM\gakumas\octo\v1\400` 并点击导入资源索引。程序先提示找不到 `song-names.json`，询问是否选择名称表；用户曾尝试再次选择资源索引作为名称表。最终弹出：

```text
SCSP 资源引擎失败：
不支持的资源索引格式或缺少版本
```

这证明 Windows UI 可启动，但资源引擎仍不能读取 Gakumas 格式；当时并未进入真实音频匹配阶段。

### 4.3 根因定位

旧 `engine/music_index.py` 的检查：

```python
if index.get('schema') != 1 or not isinstance(index.get('entries'), list) or not all(version(index)):
    raise ValueError('不支持的资源索引格式或缺少版本')
```

两类索引不具有相同 schema：

| SCSP | Gakumas |
|---|---|
| `schema` | `schemaVersion` |
| `entries` | `assetBundleList` + `resourceList` |
| `game_version` / `resource_version` 等版本信息 | `manifestEra` / `revision`（不是简单同义替换） |
| SCSP 专用资源类型与字段 | Gakumas `name`、`id`、`size`、`md5` 等 |
| `music_jacket_<数字>.png` | `img_general_music_jacket_...` |

`song-names.json` 是旧 SCSP 曲名映射文件，不是游戏资源清单；选择错误名称表并不是最先触发的格式拒绝。强制跳过 schema 检查也不能解决实际资源字段、缓存文件名与封面规则不兼容的问题。

### 4.4 历史测试与结论

旧包记录了原 Python 索引 3/3、无 D 子目录模拟索引 3/3、滚动数学模型 3/3。历史模拟测试并未覆盖真实 Gakumas 索引。用户实机证实兼容版不能导入。由此确定必须开发专用 Gakumas 引擎，播放器界面与音频层继续复用。此版保留为历史实验，不建议日常使用。

## 5. 第二版：V0.1.1-dev

### 5.1 新增专用解析引擎

新增 `engine/gakumas_index.py`。`parse()` 严格检查 DMM Windows、applicationId 400、schemaVersion 1、整数版号、两个资源列表。以 `sud_music_general_` 为音乐前缀，去掉扩展名建立资源代码分组；只接受 `.mp3`、`.acb`、`.awb`；同一代码和格式重复时报错。封面只读取 `img_general_music_jacket_*.png`，需有合法 ID、正整数大小、32 位十六进制 MD5。

`match()` 不依赖缓存路径的字符串猜测，而是递归扫描文件、先以大小过滤、再对候选计算真实 MD5；忽略符号链接、目录联接及后续版本的 `.part` 文件。按 `(size, md5)` 定位；文件头用于识别 MP3（ID3 或 MPEG 帧头候选）、ACB（@UTF）、AWB（AFS2）、PNG 签名。签名检查只是格式初筛，不代表音频所有帧都能解码或图片所有像素都正确。

### 5.2 播放格式选择

1. 如果找到校验通过且可识别的 MP3，优先选择 MP3。
2. 否则在 ACB 和同名 AWB 都匹配时，选择 ACB + AWB 组合。
3. 只有 AWB 时，尝试独立 AWB。
4. 缺失或未支持的组合不进入可播放候选。
5. 播放前通过 `prepare` 子命令将经过校验的内容复制至临时目录，以逻辑资源名恢复扩展名；再次验证大小、MD5 与文件头。ACB/AWB 同目录、同 stem 配对。
6. MP3 交由 NAudio；CRI 路线需要用户提供 `vgmstream-cli.exe`，解码成 WAV 再播放。历史默认第一子音轨，不保证是完整混音。

旧 SCSP 的 `song-names.json` 弹窗被取消，标题暂用内部代码，避免将 SCSP 名称表错误套用 Gakumas。

### 5.3 真实索引结果

| 分类 | 组数 | MP3 | ACB | AWB |
|---|---:|---:|---:|---:|
| 偶像演唱 | 316 | 316 | 316 | 316 |
| 伴奏 | 92 | 92 | 92 | 92 |
| BGM | 71 | 71 | 71 | 71 |
| 合计 | 479 | 479 | 479 | 479 |

此外有 333 项 PNG 封面和同名集合的 333 项 AssetBundle 封面；当时只支持 PNG 提取。

### 5.4 用户实机报告的详细结果

原始文件：`Gakumas_index_report_v011.json`，root 为 `G:\DMM\gakumas\octo\v1\400`，索引 705100 / 93。本次再次解析该报告并统计：

| 诊断计数 | 数量 |
|---|---:|
| 全部扫描文件 `files_scanned` | 9,446 |
| 符合候选大小 `size_candidates` | 129 |
| 实际计算 MD5 `hashed_files` | 129 |
| `MP3_verified` | 80 |
| `ACB_verified` | 22 |
| `AWB_verified` | 24 |
| `selected_MP3` | 80 |
| `selected_ACB` | 8 |
| `selected_AWB` | 2 |
| `local_candidates` | 90 |
| `missing_or_unsupported` | 389 |
| 读取错误列表 | 空 |

ACB、AWB 匹配条数不能直接相加当作曲目数量，因为同一音乐组可能同时具备 MP3 和 CRI 文件。实际90组：演唱88、伴奏1、BGM 1。剩余389组中，243组无相同大小 MP3/AWB 候选，146组存在相同大小候选但不能匹配所需 MD5；报告没有记录不支持文件头导致的匹配失败。

截图中 `all-008-hume_game` 播放到 00:27 / 01:53；`all-001-fktn_game` 需要 vgmstream。两者恰好反映 MP3 直接播放和 CRI 回退的区别。报告中的 `all-001-fktn_game` ACB 和 AWB 均通过 MD5，MP3 未匹配。对于未匹配的音乐，不应通过降低 MD5 标准强行关联别的角色版本。

### 5.5 封面问题分析

90 项本地候选中，89 项有对应的 PNG 索引名称但未找到相应大小/MD5 的本地 PNG，1 项 BGM 未建立对应名称。旧引擎仅从 PNG 列表查找，未支持 AssetBundle 中的 Texture2D/Sprite。这时不能断言游戏缓存里完全没有封面；可能存在 AssetBundle 版本，尚未扫描。用户实机看到灰色占位封面。

### 5.6 历史验证及阶段结论

V0.1.1 旧验证记录为 Gakumas Python 6 项、历史 SCSP 3 项、滚动模型 3 项通过。实机证明本地音乐可识别和播放，但 90 项并不等于全量音乐。保留这一版作为第一份成功读取真实 Gakumas 音乐的稳定回退参考。

## 6. 第三版：V0.1.2-dev

### 6.1 为什么开发定向下载

用户在游戏内找到「一括ダウンロード」界面，选项显示全部游戏数据 66.85 GB、排除媒体视频 48.65 GB。两个选项都不是仅下载音乐；第二项排除的是媒体视频内容，并没有独立的音乐勾选项。游戏内置音乐播放器可按 Music、Instrumental、BGM 浏览，但未解锁歌曲只能试听部分内容，截图中没有单独下载按钮。试听是否会持久缓存完整音频并未得到确认。

由于播放器不需要全部模型、场景、视频资源，决定使用现有索引生成音乐与封面定向下载计划。用户明确要求六类资源、跳过已有文件、MD5、下载进度、独立目录。Gakumas Viewer 暂停，减少无关资源下载与功能开发。

### 6.2 新增功能与交互

`engine/gakumas_download.py` 实现计划、校验、下载及报告；`src/DownloadForm.cs` 提供独立窗口，`IndexEngine.cs` 支持不同 Python 脚本；`MainForm.cs` 新增【定向下载…】和【独立资源目录…】入口。资源索引引擎支持主目录与附加目录合并；主目录可以由独立资源目录承担。

窗口三个输入项：资源索引 JSON、游戏目录（可空）、独立下载目录。六个勾选项彼此独立，默认演唱、伴奏、PNG；用户可按需改选。检查计划不会进行网络下载，开始下载会重新计算计划并征求确认；测试模式只尝试第一项缺失资源。下载中可以取消，完成后可提示刷新音乐列表。

### 6.3 真实索引下载容量（十进制 MB = 1,000,000 bytes）

| 类别 | 文件数 | 字节数 | MB |
|---|---:|---:|---:|
| 偶像演唱 MP3 | 316 | 590,364,744 | 590.36 |
| 伴奏 MP3 | 92 | 197,824,808 | 197.82 |
| BGM MP3 | 71 | 92,221,749 | 92.22 |
| PNG 封面 | 333 | 486,395,624 | 486.40 |
| ACB + AWB | 958 | 1,672,040,940 | 1,672.04 |
| AssetBundle 封面 | 333 | 373,149,310 | 373.15 |
| **合计** | **2,103** | **3,411,997,175** | **3,412.00** |

全部 MP3 + PNG 共 812 项，1,366,806,925 字节。演唱 + PNG 共 649 项，1,076,760,368 字节。以上是完整计划，不扣除已匹配资源。即使选了某种音乐，PNG 分类仍然下载全部333张，而不是只下载该类歌曲所需的子集，这是当前分类设计。

### 6.4 首次 Windows 真机下载成功

用户先创建独立 `D` 文件夹，选择 Codex 的 JSON，游戏目录留空，仅勾选演唱 MP3 + PNG。下载计划显示 316 + 333 = 649 项，1,076.76 MB，跳过 0。点击开始后，截图显示已处理 49/649，校验进度 103.55/1,076.76 MB，正在处理 `sud_music_general_all-004-kllj_game.mp3`。完成截图显示：

```text
下载成功 649，失败 0，未尝试 0，原有文件跳过 0
```

这是定向下载模块最关键的实机证据：用户报告实际可以下载全部所选资源，软件可以脱离原游戏目录建立独立音乐库。不能由此推断未来所有版本、所有网络或其他四个类别一定成功。

### 6.5 下载后的 Bug

用户提供录屏并报告少量歌曲没有封面、单曲循环失效。历史录屏审查记录约19～25秒拖进度至末尾仍停在02:37/02:37，勾选循环却未从头播放；状态栏仍显示播放中。四个缺封面的演唱版本为 `all-016-amao_game`、`all-016-fktn_game`、`all-016-hume_game`、`all-016-ssmk_game`。原规则只查专属名，而索引中没有这四张对应专属 PNG。

原录屏还指出顶部工具栏滚动条、结束后自动切歌状态等问题；之前已成熟的歌曲网格和滚动没有明显回退。独立目录重启后不显示并不是 Bug，用户随后特别纠正，因此不在主界面新增目录栏。

### 6.6 历史验证

历史 V0.1.2 源码记录下载 6、Gakumas 6、历史 SCSP 3 项 Python 测试及滚动 3 项；开发时没有 Windows/.NET 实机环境，真正的下载成功由用户截图补充验证。V0.1.2 保留为定向下载稳定回退基线；其循环和缺封面已知问题不能被忽略。

## 7. 第四版：V0.1.3-dev

### 7.1 播放结束与单曲循环

旧 `TryRepeat()` 路径需要 reader 的字节位置达到文件末尾；MP3 解码器的逻辑时长和底层字节位置可能不同。拖动进度条到末尾的主动停止也不完全等同于自然 EOF。这是源代码中可识别的风险，与用户现象吻合，但不能仅凭代码断言真实设备事件的唯一原因。

新设计把结束判定抽出为 `PlaybackEndPolicy.Decide()`：只有播放意图已武装（armed）、输出停止、自然完成信号或主动跳末尾成立时才处理；解码错误返回 Failed，不重播。每个 `WaveOutEvent` 使用独立 Completion，避免旧输出的迟到事件污染新输出。UI timer 消费结束信号，重复时重新打开已经准备好的音频文件，并不重复下载资源。暂停时拖动保持暂停；未勾循环时停止且显示播放结束，不自动下一首。

| 状态 | 预期行为 |
|---|---|
| 自然结束 + 循环 | 重新从头播放 |
| 播放中拖至100% + 循环 | 触发逻辑结束并从头重播 |
| 自然结束 + 不循环 | 停止，显示播放结束 |
| 暂停后拖动 | 保持暂停 |
| 解码/设备错误 | 显示失败，不无限循环 |
| 播放中或结束后点击封面 | 依据当前状态启动新歌曲或重播当前歌曲 |

源码改动和纯逻辑测试不等同于设备播放测试。用户后续主要验收三类下载及播放，本项目尚未获得明确的自然结束/拖动末尾循环专项通过记录，仍须继续验收。

### 7.2 修复四项演唱封面

新增 `cover_candidates()`，顺序：专属封面 → 同曲公共 before 封面 → 同曲伴奏封面。对 `all-016` 的四项缺失记录，实际索引存在 `img_general_music_jacket_all-cmmn-016-before.png` 及 `img_general_music_jacket_all-016-inst.png`。不借用其他偶像的专属封面；候选存在不代表实际视觉与游戏界面一致。报告记录 `association=exact/common_before/shared_instrumental`。真实索引候选覆盖演唱 312/316 → 316/316，其中4项走公共回退。

### 7.3 设置记忆及工具栏

新增 `PlayerSettings.cs`，正常退出原子写入 `%LOCALAPPDATA%\GakumasMusicPlayer\settings.json`：IndexPath、ExtraRoot、Decoder、Volume、Repeat。读取失败回退默认值。游戏资源目录仍留空；重启后仍需导入索引，不会自动建立完整音乐列表。主界面顶部工具栏使用 AutoSize 并取消独立 AutoScroll；独立目录按钮的布局保持原设计。

### 7.4 用户三次定向下载实机测试

| 测试 | 用户实际选择 | 用户反馈 |
|---|---|---|
| 1 | 演唱 MP3 + PNG，独立目录 | 测试没有问题 |
| 2 | 伴奏 MP3 + PNG，独立目录 | 封面没有问题，播放音乐没有问题 |
| 3 | BGM MP3 + PNG，独立目录 | 播放音乐没有问题，但没有封面，猜测本来就没有 |

按资源类别累计确认 4/6（演唱、伴奏、BGM、PNG 下载），不代表每个文件均已独立逐项试听。ACB + AWB、AssetBundle 尚无独立类别实机验收记录。演唱原先四项封面是否逐项正确、循环、设置恢复仍需专项验证。

### 7.5 BGM 封面根因

旧 `cover_name()` 只认识 `all`、角色个人、`unit` 等音乐命名形式；`cover_candidates()` 中明确写有 `BGM has no guessed cover`。因此即使下载了全部333张 PNG，也不为 BGM 建立封面路径。真实索引只有一个 BGM 专用命名的 PNG 和一个同名 AssetBundle，意味着很可能是公共封面，而不是71张独立封面。下一版修复这一点，不把缺封面归咎于下载失败。

## 8. 第五版：V0.1.4-dev

### 8.1 本版目标与范围

以 V0.1.3-dev 原 ZIP 直接派生。修复 BGM 公共封面，新增主界面分类下拉框，继续使用现有搜索。保持定向下载、播放器、循环修复、设置记忆、网格与滚动不变。暂不实现日文曲名及角色名称表、在线索引更新、AssetBundle 封面提取等缺少实证的功能。

### 8.2 公共封面精确记录

| 资源 | name | ID | 字节数 | MD5 |
|---|---|---:|---:|---|
| PNG | `img_general_music_jacket_bgm-01.png` | 6198 | 651,032 | `cf8d48ac43fbd3642c70b95111670cba` |
| AssetBundle | `img_general_music_jacket_bgm-01` | 10598 | 1,004,173 | `fc5ae4e560ac690dc8858f158b3a972f` |

本版只关联 PNG，未解析 AssetBundle。`cover_name()` 对 `bgm_` 返回明确公共 PNG 名称，`cover_candidates()` 将模式记录为 `bgm_common`。仍然要求候选名称在 PNG 索引中唯一，真实本地大小、MD5 与 PNG 签名均符合；不满足时保持灰色占位。关闭提取封面时不返回封面路径。

同时加入单次构建的 `copied_covers` 字典，键为 `(size, md5)`。同一公共图片只进行一次校验复制，其余音乐共享缓存路径，减少71次重复写入；下一次重新扫描仍重新校验，不把上一次缓存当成源资源存在的证明。报告 `cover_extracted` 和 `cover_bgm_common` 计数按关联成功的音乐项计数，不是独立图片文件数。

### 8.3 主界面分类与搜索

新增分类下拉框：全部音乐 / All、偶像演唱 / Music、伴奏 / Instrumental、背景音乐 / BGM。`Library.MusicCategory()` 检查 `Native.name` 为真实音乐命名前缀、后缀为 mp3/acb/awb、去掉前缀后与 Song.Id 一致；先识别 `bgm_`，再识别 `-inst`，其余为演唱。没有有效 Native 元数据的演示或旧清单保留在 All，避免按标题猜测分类。`Library.Matches()` 让分类与原有标题/ID/音频路径搜索取交集。

分类改变时重新渲染当前筛选列表，仍使用原 `SongGrid.SetSongs()`；同一音乐库引用不会重新启动全部缩略图预加载。筛选会回到网格顶部、清除网格高亮，这是原网格筛选行为；不主动关闭当前音频或改变当前歌曲。底部仍显示当前播放项。选择不同分类时批量导出使用当前筛选列表；保存歌曲清单仍保存整个已导入库。操作忙碌时禁用搜索和分类，任务完成后恢复。

选择分类不下载新资源，也不改变下载窗口默认勾选状态。混合库只有在对应音频都存在并校验通过时才会显示完整 316 / 92 / 71 数量。

### 8.4 本次真实索引离线验证

| 类别 | V0.1.3 名称关联候选 | V0.1.4 名称关联候选 |
|---|---:|---:|
| 演唱 | 312 专属 + 4 公共 | 312 专属 + 4 公共 |
| 伴奏 | 92 | 92 |
| BGM | 0 | 71 公共 |
| 合计 | 408 / 479 | **479 / 479** |

这里的 479/479 是“能找到唯一封面名称候选”的结果，不是479张不同图片，也不是实际已显示479项。对真实索引执行空目录 CLI 导入成功，得到479组、0个本地候选，符合预期；六类离线下载计划仍是2103项、3,411,997,175字节，与 V0.1.2 保持一致。

### 8.5 本次自动化测试

- Gakumas 索引 unittest 10/10（原8 + 新增2）。新增测试覆盖4种 BGM 示例共用图片、只复制一次、关闭封面、缺失或 MD5 错误时不误匹配；历史测试继续覆盖 MP3 优先、CRI 回退、专属/公共回退。
- 定向下载 unittest 6/6：计划分类、跳过已有文件、MD5 校验、HTTP 拒绝、模拟下载与合并扫描、路径检查。
- 历史 SCSP 索引 unittest 3/3（保留回归，不是当前 Gakumas 运行路径）。
- 滚动数学模型 unittest 3/3，包括随机输入、滚动范围和滚轮模式。
- 合计 **22 项 Python 测试通过**。
- 新增 C# 分类纯逻辑测试：三类分类、搜索交集、演示清单 All、Native ID 不一致；本次未安装 .NET SDK，C# 测试未运行，Windows EXE 未编译，WinForms 布局未实测。
- 真实 BGM PNG 文件未随索引提供，模拟测试只使用测试文件头，不能证明官方视觉内容或真实渲染成功。

### 8.6 文件修改及保留

| 文件 | 本版变化 |
|---|---|
| `engine/gakumas_index.py` | BGM 规则与公共封面缓存复用 |
| `engine/test_gakumas_index.py` | 新增 BGM 测试 |
| `src/Library.cs` | 资源分类与筛选谓词 |
| `src/MainForm.cs` | 分类 UI、搜索结合、报告名、版本 |
| `src/SCSPMusicPlayer.csproj` | 版本号 0.1.4 |
| `tests/Program.cs` | C# 非 UI 分类测试 |
| README、SOURCE_NOTES、VALIDATION | 更新当前说明及验证边界 |
| 本文件 | 完整历史与维护文档 |

`gakumas_download.py`、`DownloadForm.cs`、`IndexEngine.cs`、`Audio.cs`、`PlaybackEndPolicy.cs`、`PlayerSettings.cs`、`SongGrid.cs`、`SongGridLayout.cs`、`SmoothScroll.cs` 保持 V0.1.3 原始字节内容，不引入新依赖。新版继续兼容原下载目录。

## 9. 当前工程结构与内部工作机制

以下目录树为 V0.1.4-dev 历史快照；V0.1.4.1-dev 的差异见第16节，原 Demo 已迁入测试目录。

### 9.1 技术栈

- C# / .NET 9 / Windows Forms，目标 `net9.0-windows`，Win-x64 非自包含发布；程序名 `GakumasMusicPlayer.exe`。
- NAudio 2.2.1：音频读取、WaveOutEvent 输出、音量、播放和 WAV PCM 16-bit 导出。
- Python 3.11+：使用标准库 JSON、pathlib、hashlib、urllib 等实现 Gakumas 索引与下载，无新增第三方 Python 依赖。
- 保留历史 NuGet 引用 AssetsTools.NET 3.0.5、AssetsTools.NET.Texture 3.0.2；并不表示本版已实现 Gakumas AssetBundle 封面解析。
- vgmstream CLI：用户自行安装的外部工具，供 CRI 等格式使用；MP3 不需要。

### 9.2 源码目录导览

```text
Gakumas_Music_Player_V0.1.4-dev/
├── Build_and_Start.bat          # restore / publish / 启动
├── Start.bat                    # 启动已经构建的 EXE
├── Run_Index_Tests.bat          # Python 索引/下载自测
├── Run_SelfTest.bat             # .NET 非 UI 自测
├── NuGet.Config
├── LICENSE
├── README_简体中文.md
├── DEVELOPMENT_HISTORY_zh-CN.md
├── SOURCE_NOTES.md
├── VALIDATION.md
├── Demo/                        # 人工演示资源（非游戏音乐）
├── data/README.txt
├── engine/
│   ├── gakumas_index.py         # 专用索引、定位、封面、播放准备
│   ├── gakumas_download.py      # 计划、下载、校验、报告
│   ├── test_gakumas_index.py
│   ├── test_gakumas_download.py
│   ├── music_index.py           # 历史 SCSP 适配器
│   ├── scsp_download.py         # 历史上游源码
│   ├── resource_taxonomy.py
│   ├── audio_companions.py
│   └── test_music_index.py
├── src/
│   ├── Program.cs              # 入口
│   ├── MainForm.cs             # 主 UI、状态、搜索、分类
│   ├── DownloadForm.cs         # 定向下载对话框
│   ├── IndexEngine.cs          # Python 子进程桥接
│   ├── Library.cs              # Song 数据、清单、分类
│   ├── Audio.cs                # 播放、准备、导出
│   ├── PlaybackEndPolicy.cs    # 结束决策
│   ├── PlayerSettings.cs       # 设置记忆
│   ├── SongGrid.cs             # 封面网格、预加载、滚动
│   ├── SongGridLayout.cs       # 布局及命中计算
│   ├── SmoothScroll.cs         # 平滑滚轮数学模型
│   ├── ResourceScan.cs         # 文件扫描辅助
│   ├── NativeCovers.cs         # 历史封面实现
│   └── SCSPMusicPlayer.csproj
├── tests/                      # C# 与滚动模型测试
└── tools/inspect_sqlite.py      # 历史辅助工具
```

### 9.3 索引导入数据流

```mermaid
flowchart TD
    A[用户选择资源索引 JSON] --> B[MainForm.LoadIndex]
    C[可选游戏目录] --> B
    D[独立资源目录] --> B
    B --> E[IndexEngine 启动 Python]
    E --> F[gakumas_index.parse]
    F --> G[按大小过滤并计算 MD5]
    G --> H[MP3 / ACB / AWB 选择]
    G --> I[PNG 名称与完整性检查]
    H --> J[Song 清单 JSON]
    I --> J
    G --> K[索引报告 JSON]
    J --> L[Library.LoadManifest]
    L --> M[分类 / 搜索 / SongGrid]
    M --> N[Audio.Prepare / 播放 / 导出]
```

`IndexEngine.Run()` 用 ArgumentList 传递参数，重定向 stdout/stderr，UTF-8 传输 JSON 与进度；非零退出码转为中文错误。取消任务会请求停止 Python 子进程。扫描报告包括文件统计和逐音乐组匹配详情；默认保存名 `Gakumas_index_report_v014.json`。

### 9.4 Song 清单与播放流程

`Song` 记录包含 Id、Title、Audio、Cover、Kind、Evidence、Subsong，以及 Native、Companion、CompanionAudio。Native 保存索引中的资源记录；播放准备根据该记录重新检查资源。对 ACB，需要准确同名 AWB 配对；MP3 恢复真实扩展名后直接传给 NAudio。音频准备的临时目录由程序管理，正常退出尽力清除；封面缓存位于程序 `app/cache/jackets`。

播放器不直接重命名游戏文件或写入游戏缓存。音频导出生成新的 WAV PCM 16-bit 文件，不覆盖输入；批量导出按当前搜索/分类结果处理，重复文件名增加后缀，失败产生错误日志。

### 9.5 网格性能为何没有重写

原 `SongGrid` 按可见行绘制，避免每首歌各建一个 WinForms 控件。预加载小尺寸缩略图，避免滚动时逐张 Image.FromFile。平滑滚动用于滚轮，原生滚动条拖动直接定位，不使用追赶动画。`SongGridLayout` 负责列数、可见范围、位置和点击命中。分类仅改变数据集合，不更换绘制控件和原有滚动模型。

## 10. 资源下载与完整性校验

### 10.1 两阶段设计

计划阶段：验证索引 → 筛选六类 → 只读扫描游戏目录与独立目录 → 以 `(size, md5)` 去重匹配 → 统计 total/skip/pending/pending_bytes。不会发起 HTTP 请求。

执行阶段：重新计划并由用户确认 → 顺序处理缺失资源 → HTTPS 请求 → 写入同目录 `.part` 临时文件 → 同步计算 MD5、检查大小 → 仅校验通过才发布为正式文件 → 输出进度与任务报告。程序不修改游戏目录，独立目录不能与已指定游戏目录重叠或处于 Octo 树内。下载文件实际目录为 `类别/MD5/逻辑资源名`，AssetBundle 增加 `.bundle` 后缀。

### 10.2 下载窗口的状态含义

| 状态 | 含义 |
|---|---|
| 待下载 | 当前扫描未匹配到期望大小与 MD5 |
| 跳过 | 已存在完全匹配资源，无需再下载 |
| 已处理 N/M | 已完成尝试的项数，不必然等于成功数 |
| 校验容量进度 | 下载窗口按计划容量与进度事件展示的累计处理量 |
| 下载成功 | 正式文件通过大小及 MD5 检查并成功保存 |
| 失败 | 网络、校验或写入错误等 |
| 未尝试 | 停止后没有进行请求的项目 |

当前模块支持顺序下载、短暂网络异常/部分 5xx 最多额外一次重试；遇到 401/403/429 或重定向停止，连续失败达到阈值停止。已存在错误目标不自动覆盖，用户需自行处理。暂不支持多线程、断点续传或自动获取新索引。资源索引的 URL 模板受限制，不支持任意下载地址或绕过服务器拒绝。

### 10.3 MD5 为什么不能删

同一歌曲的不同偶像演唱版本可能时长、编码及大小几乎完全相同。V0.1.1 的报告给出许多同大小不同 MD5 的候选。例如 `all-001-fktn_game` 需要的 MP3 与已存在的其他角色演唱 MP3 大小相同，但哈希不同；如果只按大小匹配会错歌。MD5 在这里是官方索引提供的内容一致性校验，不是身份认证、签名验证或对服务器可信度的证明。

### 10.4 独立资源库建议

```text
G:\Gakumas Music Player\Resources\
├── Music\<md5>\*.mp3
├── CRI\<md5>\*.acb 或 *.awb
├── CoverPNG\<md5>\*.png
└── CoverBundle\<md5>\*.bundle
```

建议把资源目录放在版本目录之外，升级时不用复制或重下音乐；用户此前的 `V0.1.2-dev\D` 或其他独立目录同样可继续使用。若三次分类测试分别存放在三个独立目录，主程序当前只有一个附加目录入口，合并浏览需选择共同父目录（确保仅含期望资源）或整理到一个独立资源库。不同版本的资源以 MD5 子目录区分。不要选择整个磁盘导致不必要的大范围扫描。

## 11. 封面及音乐分类规则

| 代码类型 | 示例 | 优先封面名称（省略共同前缀） |
|---|---|---|
| all 演唱 | `all-005-hski_game` | `all-hski-005.png` |
| all 伴奏 | `all-014-all_game-inst` | `all-014-inst.png` |
| char 个人 | `hski-002-hski_game` | `char-hski-002.png` |
| unit 组合 | `unit-003-kcnashro_game` | `unit-kcnashro-003.png` |
| all 公共回退 | `all-016-amao_game` | `all-cmmn-016-before.png`，其次 `all-016-inst.png` |
| BGM | `bgm_adv_daily-001` | `bgm-01.png`（V0.1.4 新增） |

共同 PNG 前缀为 `img_general_music_jacket_`。应以唯一索引名称和真实校验为准，不能把歌手代码误当官方曲名。当前资源命名分类与下载筛选范围一致。对未知命名及缺失封面保留占位，不随意关联近似字符串。

## 12. 安装、升级和使用手册

### 12.1 环境准备

Windows 10/11 x64；安装 .NET 9 x64 SDK（不是仅 Runtime），Python 3.11+ 并确保 `python --version` 可在 CMD 执行。首次编译需要可访问 NuGet 依赖源。若已有环境，不必重装。CRI 音频需要额外的 vgmstream CLI，完整解压官方工具包并在播放器中选择 `vgmstream-cli.exe`。

### 12.2 升级到 V0.1.4-dev

1. 将新 ZIP 解压至新目录，旧版完整保留。
2. 双击 `Build_and_Start.bat`，编译并启动。编译失败时保留控制台完整日志，不将旧 EXE 当新版。
3. 如果设置记忆已恢复，确认独立资源目录指向你真实下载的目录；否则点击【独立资源目录…】手动选择。
4. 游戏目录可空；如需合并游戏缓存，填写实际安装目录下 `octo\v1\400`。
5. 勾选【提取封面】，点击【导入资源索引】，选择原 `gakumas-dmm-index-705100-rev0093.json`。
6. 在分类下拉框选择 BGM；检查公共封面。无需重新下载此前已下载且校验通过的 MP3 或 PNG。
7. 选择 All、Music、Instrumental，结合搜索测试其他类别。正常关闭后检查设置记忆。

### 12.3 新增或补齐资源

点击【定向下载…】，选择索引、可选游戏目录、独立下载目录；勾选需要的类别，先检查计划。首次对新索引/网络使用建议只测试1项，校验成功后再批量。完成后关闭对话框，接受刷新提示或手动导入索引。计划为 0 项时说明扫描范围内已存在相同内容；不必为“重新下载”删除校验正确文件。

### 12.4 命令行测试（开发者）

在源码根目录的 CMD 运行：

```bat
python -m unittest discover -s engine -p "test_*.py" -v
python -m unittest discover -s tests -p "test_smooth_scroll_model.py" -v
```

Windows/.NET 自测使用 `Run_SelfTest.bat`。构建使用 `Build_and_Start.bat`。注意历史 SCSP 引擎测试只为回归目的，不应作为 Gakumas 网络下载成功的证据。

## 13. 实机验收与问题排查

### 13.1 本版必测矩阵（未勾选代表没有明确新版实机记录）

- [ ] 编译成功，窗口标题 V0.1.4-dev。
- [ ] 不设置游戏目录，仅选择已下载的独立目录，正常导入原始索引。
- [ ] BGM 分类显示已有 BGM；完整下载且校验通过时应为71项。
- [ ] 71 项 BGM 共用公共 PNG；检查图片是否和游戏内 BGM 公共封面一致。
- [ ] 任意 BGM 播放正常，暂停/继续/拖动进度正常。
- [ ] All 与 Music、Instrumental、BGM 相互切换；分类和搜索组合正确。
- [ ] 分类切换不停止正在播放歌曲；切到另一首仍遵循原交互。
- [ ] 演唱全量库为316项、伴奏92项（前提是完整匹配）；四个 `all-016` 公共封面显示合理。
- [ ] 自然播放结束时，勾循环连续重播两次；播放中拖至末尾同样循环。
- [ ] 未勾循环时停止并显示播放结束；点击封面能重新开始。
- [ ] 暂停后拖动进度保持暂停；最大化、还原、滚轮、滑块无明显异常。
- [ ] 重复下载计划正确跳过已校验文件；不写游戏缓存。
- [ ] 单首/当前分类批量 WAV 导出正常。
- [ ] 关闭重开软件恢复索引选择、独立目录、解码器、音量、循环设置。
- [ ] CRI 下载、ACB/AWB 配对、vgmstream 音轨与真实歌曲内容另行验收。
- [ ] AssetBundle 下载类别独立验收（本版不要求显示其内部图片）。

### 13.2 常见故障

| 现象 | 优先检查 | 操作 |
|---|---|---|
| 不支持的资源索引格式 | 是否误用兼容测试版或 SCSP JSON | 确认版本、DMM schemaVersion 1、applicationId 400 |
| 导入成功但0项音乐 | 资源目录是否正确，是否仅下载封面 | 选择实际 MP3/CRI 目录，保存索引报告 |
| BGM 无封面 | 版本、提取封面勾选、公共 PNG 是否真实匹配 | 重新导入，查看 `cover_bgm_common` 和 `cover_attempts` |
| 其他歌曲无封面 | PNG 缺失/MD5 不同/未支持名称 | 检查报告，补齐 PNG，不按相似名称胡乱匹配 |
| 音频需要 vgmstream | 选中的是 ACB/AWB | 选择解码器，或优先补齐同组 MP3 |
| MP3 已下载但不能播放 | 文件头、解码错误、设备 | 查看报错，保留文件和报告，不强行重试循环 |
| 下载返回拒绝或限流 | 服务权限或速率限制 | 停止任务、遵守服务器要求，不绕过限制 |
| 下载成功但列表不刷新 | 未确认刷新、独立目录未选择 | 重新导入相同索引 |
| 分类看不到演示 | 演示无原生索引分类 | 切换 All |
| 重启没自动加载音乐 | 目前只记住路径，不自动索引 | 手动导入；不新增主界面目录显示 |
| 编译失败 | SDK、NuGet、PATH、错误日志 | 发送完整控制台输出，避免只截最后一行 |

### 13.3 报告如何阅读

索引报告 `details[]` 每组包含 `code`、`category`、`audio`、`status`；每个格式包含期望大小/哈希、实际匹配路径或同大小示例；本地候选增加 `selected`、`cover_resource`、`cover_attempts`、`cover`。若 BGM 公共封面正确校验并提取，模式应为 `bgm_common`，`cover_bgm_common` 等于成功关联的 BGM 项数（如果71项全部匹配，则为71）。`no_md5_match` 并不必然证明官方资源不存在；可能本地缺少、版本差异或扫描根设置不全。

下载报告存放 `app/data/downloads/Gakumas_download_*.json`，记录资源结果、计数及相关错误；不同任务应保留自己的报告。分享报告前注意其中包含个人电脑的目录路径。不要把完整本地路径、游戏文件或第三方工具二进制无意上传到公开仓库。

## 14. 后续开发路线

| 阶段 | 目标 | 前置条件 |
|---|---|---|
| 当前 V0.1.4-dev | BGM 公共封面及分类实机验收 | 实际 PNG 与资源目录、Windows 测试 |
| 后续曲名版 | 日文官方曲名、演唱角色名、曲名/角色搜索 | 获得并解析可信音乐元数据 |
| 封面增强 | Texture2D/Sprite 的 AssetBundle 提取 | 实际游戏包、Unity 格式与提取测试 |
| CRI 增强 | 子音轨识别、完整歌曲判定、配对和解码验证 | 真实 ACB/AWB 与 vgmstream 结果 |
| 索引管理 | 显示版本、历史索引保存、合法更新流程 | 原始 Octocache/官方清单格式与权限验证 |
| 体验完善 | 分类选择记忆、资源管理及下载任务体验 | 不破坏当前稳定功能，逐项验收 |
| 正式版 | V1.0.0 | 实机回归、许可证、源码与发行包验证 |

以上是路线建议，后续版本号及范围由用户确认，不等于已经完成。尤其不要为了显示曲名编造角色代码对应关系。

### 14.1 曲名元数据待研究（V0.1.4-dev 时的历史计划，后续实际研究见第17节）

实际 JSON 索引中存在 `musics.txt`（Resource，ID 3429，25,584 bytes，MD5 `e1b80a64ca43ac244bf60218e4b4106b`）。目前只有索引条目，没有该文件的实际内容，不能断言它的格式、字段或是否包含所有官方日文曲名。下一阶段应首先取得合法可访问的实际文件、检查编码/序列化格式和版本、确认曲目 ID/歌手 ID 映射关系，再进行可重复的名称关联测试。匹配失败时继续显示内部代码，不将同名歌曲的不同演唱版本合并为一个文件。

## 15. 证据、许可证与发布注意事项

### 15.1 本文依据与证据等级

本文件依据当前可访问的历史 ZIP 原始源码、内附 `SOURCE_NOTES.md` / `VALIDATION.md` / README、真实用户 JSON 索引与 V0.1.1 报告，以及项目对话内的用户反馈和历史录屏审查记录。区分四种结论：源码证实、自动化模拟、真实索引离线统计、用户 Windows 实机验证。未执行的 C# 测试和未取得实际游戏音频/封面不会被标为通过。引用历史录屏检查结果时，按历史记录描述，非本次重新逐帧测量。

| 原始材料 | 核验用途 |
|---|---|
| `SCSP_Music_Player_V0.3.7-dev(1).zip` | 原始播放器基线、36 文件差异 |
| `Gakumas_Music_Player_V0.3.7-dev_Compatibility_Test.zip` | 最小改动及旧 schema 检查 |
| `Gakumas_Music_Player_V0.1.1-dev.zip` | Gakumas 专用索引、音乐准备 |
| `Gakumas_Music_Player_V0.1.2-dev.zip` | 下载/独立目录、原有播放逻辑 |
| `Gakumas_Music_Player_V0.1.3-dev.zip` | 循环、设置、公共封面及新版基线 |
| `gakumas-dmm-index-705100-rev0093.json` | 本次直接解析的真实索引，离线统计 |
| `Gakumas_index_report_v011.json` | 90 项及未匹配原因，本次重新统计 |
| 历史下载完成截图 | 649 成功、0 失败 |
| 2026-11-29 播放录屏与用户测试反馈 | 历史封面/循环异常及三类 MP3 实机反馈 |

### 15.2 历史源码包 SHA-256（本次实算）

| 文件 | SHA-256 |
|---|---|
| SCSP V0.3.7-dev 原 ZIP | `3c974a10da3bdcaef72f5ef0b4cd16f2080196179d0261c1bf8b7b5440bac85d` |
| Gakumas 兼容性测试 ZIP | `ec5eaf6895d1ad2b59116b7497ae6d1b7ccae16ee4473b6a52aba8b40c0a1d3f` |
| Gakumas V0.1.1-dev ZIP | `3c5c5941082218f578646e31bc4fd9cde4c297d95b515c516e16739cb4a07215` |
| Gakumas V0.1.2-dev ZIP | `22bf4a876864d299cb47d6a198f9109534defb2f2c6fd27d8308cc97a02d217e` |
| Gakumas V0.1.3-dev ZIP | `a335227fe1a4d7f355e3ffa40f351dbbc4c8a4509f1eb3ad3deb442a52867b5c` |

ZIP 重新压缩后 SHA-256 可能变化，应以实际历史原包为准。新版包的哈希不在包内自我引用，避免循环计算。

### 15.3 源码署名及发布

继承原工程 GPL-3.0 `LICENSE`，保留历史上游声明。SCSP 原仓库参考：https://github.com/branch2026/SCSP_Music_Player 。历史内含来自 patchouliwxy 的 SCSP-Resource-Downloader v0.1.6（commit `0b14563ddc8d0ba65c0d9b6ee3a97307c83ba3d3`）的上游文件，原说明与许可证应继续保留。MirishitaMusicPlayer v1.8.1 是原工程的 UI/实现思路参考，历史声明没有复制其源码。NAudio 和其他依赖遵守各自许可证。vgmstream 由用户自行获取，未内置二进制。

建议 GitHub 将源码与发行版区分，提交项目源文件、README、开发历史、LICENSE、依赖说明及测试；排除 `.nuget`、`bin`、`obj`、实际下载 `Resources/D`、游戏索引、游戏原始文件、缓存、导出音乐和含个人路径的运行报告。不要把游戏资源的版权误解为 GPL 许可证的覆盖范围；程序许可证不授权分发游戏音乐、封面或其他版权内容。项目与官方游戏无从属关系，不声称得到官方授权或背书。

### 15.4 V0.1.4-dev 发布时的历史结论

经过兼容性失败、专用引擎实现、定向下载成功、播放器 Bug 修复和 BGM 公共封面定位，项目已建立可持续开发的独立音乐库架构。V0.1.4-dev 已完成源码改动与离线自动化回归，但还没有在 Windows 实机验证本次新增分类和 BGM 图片显示。保留 V0.1.2 和 V0.1.3 原包，避免把未验收版本当作正式稳定版。下一步先验收新版本，再研究官方曲名数据。

---

## 16. 第六版：V0.1.4.1-dev

### 16.1 实机反馈与开发范围

V0.1.4-dev 发布后，用户通过独立资源目录测试了演唱 MP3、伴奏 MP3、BGM MP3 和 PNG 封面的定向下载与播放。用户截图显示 71 项 BGM 共用 `img_general_music_jacket_bgm-01.png`，分类下拉框正常显示背景音乐列表；这验证了播放器的公共封面显示，但不能证明游戏内所有背景音乐均使用同一张封面。用户随后仅下载 ACB+AWB 和 AssetBundle 封面进行专项测试：封面不显示，未配置解码器时提示需要 vgmstream，配置后播放仍异常。已明确暂停这两种兼容功能的完善，不删除下载入口，也不修改其行为。

最后一轮 MP3 + PNG 测试提出两个问题：演示按钮触发的列表异常；仍缺官方曲名与偶像名称。用户明确要求删除演示按钮，并要求名称关联基于原始游戏数据、可更新、可维护、可验证，不接受固定人工名称表或第三方整理的数据（包括 `vertesan/gakumasu-diff`）。由于三个阶段的研究未取得可读主数据，决定先发布独立的清理版 V0.1.4.1-dev，不假装解决曲名问题。V0.1.4-dev 保留为回退基线。

### 16.2 Bug 原因及影响范围

原 `MainForm.cs` 顶部工具栏创建 `Button("演示",Demo)`，独立 `Demo()` 使用 `Library.LoadManifest` 读取应用目录下的 `Demo/scsp_music_manifest.json`，直接覆盖 `songs`，再调用 `ResetSelection()` 和 `Filter()`。人工测试音乐没有 Gakumas 原始 Native 资源名，分类逻辑将其归入未知类别（仅 All 显示）。因此在已载入真实音乐后点击演示会清空当前选曲、替换整张列表；继续切换 Music、Instrumental、BGM 可能得到空列表。此为原先测试入口与正式音乐库相互干扰，不是下载或索引损坏。

删除该入口不需要更改 `Library.LoadManifest`、`ResetSelection`、`Filter` 等正式功能共用方法，也不需要更改分类逻辑。保留导入/保存歌曲清单，用户自己的旧格式清单仍可使用。

### 16.3 源码改动及理由

| 文件 | 修改 | 影响 |
|---|---|---|
| `src/MainForm.cs` | 移除演示按钮、`Demo()` 方法及启动提示中的演示选项；窗口标题和报告文件名更新 | 正式音乐库不再被内置演示入口覆盖 |
| `src/SCSPMusicPlayer.csproj` | 删除 `..\\Demo\\**\\*` 的输出及发布复制规则；版本 0.1.4.1 | 正式 app 不再复制演示文件；目标框架与依赖不变 |
| `tests/Program.cs` | 将自测参数语义改为 fixture，原断言保留 | 不依赖正式 Demo 目录 |
| `Run_SelfTest.bat` | 传入 `tests\\fixtures\\library` | 原非 UI 测试继续可运行 |
| `Demo/` | 七个文件逐字节迁至 `tests/fixtures/library/` | 仅开发测试使用，不在正式应用发布 |
| 文档 | README、SOURCE_NOTES、VALIDATION、本开发历史更新 | 保留历史及验收边界 |

三个 WAV、三个 PNG 及一份人工测试歌曲清单是历史测试夹具，不是游戏音乐。本版不直接删除这些测试依赖，而是从运行时目录迁出；普通用户无需使用。测试目录仍随源码 ZIP 分发，但项目文件不再复制它们。仅本版正式发布的 app 无内置演示；如覆盖旧版 app，旧文件可能残留，故要求解压到新目录构建。

### 16.4 不变的正式功能及回归证据

与 V0.1.4-dev ZIP 逐字节比较，下载引擎、下载窗口、Gakumas 资源索引、SCSP 历史适配器、Library、Audio、NativeCovers、IndexEngine、ResourceScan、PlaybackEndPolicy、PlayerSettings、SongGrid、SongGridLayout、SmoothScroll 等文件均保持一致。原 `Build_and_Start.bat` 和 `Start.bat` 也保持一致。主窗体的正式播放、搜索、分类、导入/导出、下载事件及设置保存流程没有改动。删除按钮后自动换行工具栏可能重新排布，实际布局仍需 Windows 验收。

基线 ZIP SHA-256：`abf854e827b82226215050f18fa4183be4c92568ba816eee1e6b1ec23d0a2741`。该基线原包保留不覆盖。此次实际执行 Python 资源/下载测试 19 项（Gakumas 索引10、下载6、历史 SCSP3），滚动数学模型3项，共22项通过。对照源码及夹具检查通过。当前环境没有 .NET SDK，未运行 C# 自测、未编译 Windows EXE、未实机测试；不应将静态核验视为 Windows 已通过。

## 17. 原始音乐元数据三阶段研究记录

### 17.1 研究约束与 SCSP 成功方案

用户已与 Codex 开发独立的 Gakumas Resource Indexer（https://github.com/branch2026/Gakumas_Resource_Indexer），可获取本地 Octocache 索引 `gakumas-resource-index.json`。本阶段不集成该工具，继续使用用户导入的 JSON。已知索引版本 Application ID 400 / Era 705100 / Revision 93，包含 27,889 个 AssetBundle 与 23,757 个 Resource。以后游戏更新时不得写死旧索引版本、对象名或 MD5。

此前检查 SCSP Music Player V0.3.7-dev：导入 `official-current-index.json` 时在同目录寻找 `song-names.json`，校验 `game_version` 和 `resource_version`，以内部代码及数字 ID 精确匹配曲名，失败时保留内部代码。上游 SCSP Resource Downloader V0.1.7 的发行版及源码显示，`build_song_names.py` 将 `masterdata.bytes` 的 MstSong 身份与 `localizetext.bytes` 的 mlMusic_Name、mlMusic_Artist、mlMusic_ReadName 关联；`build_character_data.py` 使用 mlCharacterText_Name，另解析默认编队数据（不等同于实际演唱者）。`scsp_update.py` 在暂存区生成、核验并发布元数据，提供失败保护。该方案的可维护架构可参考，但 Gakumas 的文件格式与读取算法必须独立验证，不能套用 SCSP 解包规则。

### 17.2 第一阶段：定位原始数据和字段

输入证据：`研究报告.md`、`audit-705100-r93.json`、`audit_gakumas.py`、原始 musics 样本。Codex 在用户电脑本地确认 DMM 客户端 3.6.1、Unity 6000.0.77f1、IL2CPP 元数据版本31。游戏资源位于安装目录 `octo/v1/400`；用户数据位于 `%LOCALAPPDATA%` 的同级 LocalLow 下 `BANDAI NAMCO Entertainment Inc_/gakumas`。发现309个符合双32位十六进制命名的 Master 缓存文件，合计61,968,384字节，均为4096字节整数倍。以下九类文件通过类型短名 ASCII MD5 大写前缀定位，每类命中一个；后半段含义未验证。

| 类型 | 大小（字节） | 已定位字段或用途 |
|---|---:|---|
| Music | 159744 | Id, Title, DisplayTitle, GameVersionAssetId, JacketAssetId, Type |
| MusicSinger | 69632 | MusicId, Number, CharacterId, IdolCardId, IdolCardSkinId |
| Character | 65536 | Id, LastName, FirstName, AlphabetLastName, AlphabetFirstName |
| Bgm | 12288 | Page, Name, BgmAssetId, Order |
| ProduceCharacterUnit | 12288 | Id, Name, ProduceGroupId, TargetCharacterId, UnitCharacterId |
| ProduceCharacter | 24576 | 养成角色信息候选 |
| ProduceGroupCharacter | 12288 | ProduceGroupId, CharacterId, IsExcluded |
| IdolCardSkinUnit | 12288 | IdolCardSkinIds, UnitCharacters, LiveOrderCharacterIds |
| Localization | 40960 | 本地化相关候选 |

九份缓存均无标准 SQLite 文件头，标准 SQLite 只读查询报 `file is not a database`；客户端自带 sqlcipher.dll。现象与 SQLCipher 加密数据库一致，但没有证实具体配置或取得可读记录。以上字段是客户端消息类型声明，而非已经读取到的实际数据库列或行。Octo 数字资源 ID 与 Master 业务 ID 不能混用。

另取得 `musics.txt` 原始文件：资源 ID 3429，25,584 字节，objectName VpqoqZ，MD5 `e1b80a64ca43ac244bf60218e4b4106b`，SHA-256 `cf6f3cfc86a5134d7b0801d814a319a09eea8399b5183fb6cf5e08d3672d7678`。大小、MD5 与索引一致，严格 UTF-8 无法解码，熵约7.991002 bit/byte，常见压缩探测未成功；不能单凭这些特征认定加密算法或内容。第一阶段另实测252个 MP3 与索引唯一匹配，全部有 ID3v2.4 标签，但 TIT2、TPE1 均无有效名称；其余228项未核验。因此暂停重复扫描 MP3 标签。

### 17.3 第二阶段：内置播放器及主数据版本机制

输入证据：`第二阶段技术研究报告.md`、`research_phase2.py`、该阶段 `metadata-version.json` 与 `metadata-report.json`。原始 manifest、九份缓存、musics 样本、客户端元数据文件指纹与第一阶段一致。

静态签名表明 `MusicPlayerListItemModel(Music)`，`MusicPlayerScreenPresenter.CreateTracks` 的回调从列表项转换为 Master Music，再从 Music 转换为 `NativeMusicPlayerTrack`。该对象五个字符串字段为 Id、Title、Artist、ThumbnailPath、SoundPath；`SetTracks` 的参数与 CreateTracks 返回类型匹配。具体方法体、各字段取值及调用顺序仍未验证。Music 有 `GetOfficialTitle`、`GetDisplayTitle`、`GetSingers` 和 `GetSingersName`；MusicSinger 的键为 `(MusicId, Number)`，存在 GetCharacter、GetName 等方法。Bgm 的字符串主键实际对应字段尚未确认。

`MusicSummaryInfo.LoadAsync` 的状态机带解密流相关字段，`ParseDurationMs` 与 `GetDurationMs(musicId)` 返回时长，内存 Info 模型仅有 DurationMs 实例字段。它是 musics.txt 读取候选，但缺直接引用证据；不能证明文件仅含时长，也不能证明含曲名。由于曲目模型有明确 Master Music 转换证据，决定降低 musics.txt 优先级。

MasterManager 有 Master 清单及下载生命周期相关接口；`MasterGetResponse.MasterTag.Version`、`ProtoHash` 与 Octo Era/Revision 分属不同版本字段。实际 Master 版本与 ProtoHash 尚未取得，不可用 Octo 版本冒充 Master 发布号。日志、公开接口及媒体会话探测未取得真实记录（当时游戏未运行，媒体查询返回访问错误）。脚本只核验类型、指纹与日志，未实现元数据生成；此阶段 Master 记录0条，真实总量未知。

### 17.4 第三阶段：正常运行验证与覆盖率

输入证据：`第三阶段详细技术研究报告.md`、`probe_phase3.py`、第三阶段 `metadata-version.json` 与 `metadata-report.json`（此次上传文件名带 `(1)`）。Codex 正常启动 DMM 客户端至主页，标题页与日志确认3.6.1。当前两个日志共2043行，两个可读 Web 缓存是公告 HTML；检查 Master 版本、ProtoHash、资源键和业务键未命中。九个 Master 缓存指纹仍与第二阶段一致。按用户选择跳过游戏内播放及 Windows 媒体会话实测。公开资料未发现受支持的 Master 记录导出接口，不能据此证明任何可能的数据出口均不存在。

| 资源类别 | 目标 | 与 Master 真实记录比较 | 已核验名称 | 待验证 |
|---|---:|---:|---:|---:|
| 演唱 | 316 | 0 | 0 | 316 |
| 伴奏 | 92 | 0 | 0 | 92 |
| BGM | 71 | 0 | 0 | 71 |
| 合计 | 479 | 0 | 0 | 479 |

完整索引有480个 MP3；范围外项 `sud_bgm_adv_inst-all-017.mp3`（Octo ID 20691），本版不改变原分类范围。479 项的 Octo ID、完整逻辑资源名、(MD5,size) 无重复。第三阶段报告保留71项 BGM 资源标识，Master 真实行总数、匹配后未匹配数及冲突数仍为 null。0/479 是已经验证的名称数量，不是关联算法失败率。未生成 song-names.json、character-data.json、bgm-names.json。

`probe_phase3.py` 为版本与来源核验脚本，名称数量直接初始化为0，不具备读取 Master 行的功能。重复运行不能突破当前障碍。此次仅将研究成果记录入开发历史，不将研究脚本或含用户路径的 JSON、游戏样本打包进正式播放器。上述研究是依据 Codex 提供的原始报告和脚本记录，不声称本次在本环境重现了客户端实验。

### 17.5 后续名称关联系统验收门槛

首要目标是获得有可验证来源、版本和稳定业务 ID 的可读原始记录，而不是继续重复已有类型扫描。优先 Music、MusicSinger、Character，随后 Bgm、组合与成员。待获得真实样本，先校验完整 GameVersionAssetId、BgmAssetId 与 Octo 名称的唯一连接，再以实际样本确定扩展名转换规则；歌曲演唱版本须分开，MusicSinger 复合键与角色关联须核验。BGM 若无官方可验证名称，继续显示内部代码。不得以编号、封面或播放顺序猜测；不采用第三方名称库或固定人工曲名表。

未来生成器应分开记录客户端版本、Octo Era/Revision、MasterTag.Version、ProtoHash、输入文件 SHA-256、解析器版本；验证结构、主外键、重复/冲突及覆盖率，在暂存目录生成后再切换有效版本，失败保留上次有效元数据。自动化输出名称文件只是原始数据的派生缓存。现有研究报告 JSON 不是可供播放器使用的正式曲名数据库。

## 18. 当前开发决定与验收

### 18.1 项目范围

- Gakumas Music Player：优先完成 MP3 + PNG 核心体验，本次仅清理演示。
- Gakumas Resource Indexer：独立维护，暂不集成。
- Gakumas Resource Downloader：未来独立项目，尚未启动；可复用下载与元数据技术。
- Gakumas Viewer：暂缓。
- ACB/AWB 与 AssetBundle：实验性能力保留，暂停完善。
- V0.1.5-dev 保留给官方日文曲名及偶像名称关联，待可读原始数据突破。V0.1.4.1-dev 不引入伪名称或空壳更新器。

### 18.2 V0.1.4.1-dev 升级及实机验收

解压源码至新目录，双击 Build_and_Start.bat。需要 .NET 9 x64 SDK 和 Python 3.11+。已有音乐与封面不需要重下，选择原独立资源目录并重新导入原索引；不要删除旧版 D 或覆盖旧 app。正常退出仍沿用 `%LOCALAPPDATA%/GakumasMusicPlayer/settings.json`。

- [ ] 编译成功，标题显示 V0.1.4.1-dev。
- [ ] 主界面没有演示按钮，启动提示不再提及演示，初始列表不加载人工测试音频。
- [ ] 新 app 不包含 Demo 或 tests/fixtures；源码测试夹具仍存在。
- [ ] 导入资源索引、提取封面、独立目录与保存/导入正式清单正常。
- [ ] 完整库显示 All 479、Music 316、Instrumental 92、BGM 71（前提是相应真实资源全部已下载且校验通过）。
- [ ] BGM 公共封面、日常封面关联、搜索与分类交集正常。
- [ ] 单击切歌、单曲循环、暂停继续、拖动进度、音量、滚动和最大化正常。
- [ ] 单首及批量 WAV 导出正常；定向下载检查计划能识别既有文件。
- [ ] Run_SelfTest.bat 能读取迁移后的测试夹具；Python 回归测试可重复运行。

以上为待实机验收，不视为已经通过。用户确认通过后再确定新的稳定回退版本。本轮保留 V0.1.4-dev 原包和此前所有正式历史，不覆盖旧版本。


## 19. 第七版：V0.1.4.2-dev

### 19.1 用户反馈、目标与基线

2026-11-30，用户在 V0.1.4.1-dev 的【定向资源下载】窗口指出【资源索引 JSON】及【独立下载目录】没有留空。随后确认将三个路径输入框统一改为每次打开窗口时留空。此修订针对下载窗口，不取消主界面设置记忆，不要求用户删除历史 settings.json，不改变资源下载引擎或音乐库目录。以 V0.1.4.1-dev 为直接基线，保留全部历史版本与原有研究记录。

基线 ZIP SHA-256：`2ece3e438b642af1c7ab6a42567d29de3a6dcd9d1cbdd6957a8d0b145a39e4ef`。

### 19.2 根因和修改方案

旧版 `MainForm.OpenDownload()` 创建 `new DownloadForm(root.Text.Trim(),lastIndex,extraRoot)`；构造函数执行：

```csharp
index.Text=indexPath;
local.Text=root;
dest.Text=extra.Length>0?extra:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Gakumas Music Player","Resources");
```

因此索引路径来自主窗口的 lastIndex（可由历史设置恢复），游戏目录继承 root，独立目录继承 extraRoot；若无独立目录历史，仍有文档目录的默认值。这是此前的预填设计，而非演示功能删除引入的错误。新版改用无参构造 `new DownloadForm()` 并明确初始化：

```csharp
public DownloadForm(){
    // 保留其他原有窗体初始化
    index.Text=local.Text=dest.Text=string.Empty;
    // 保留其他原有控件及事件
}
```

上述代码片段仅展示本轮变动。三个路径输入框每次创建新窗口时均为空；同一窗口内用户选定路径后，检查计划与下载仍使用已选值。浏览对话框自身可能受 Windows 最近目录机制影响，但不会因此预填三个文本框。

| 项目 | V0.1.4.1-dev | V0.1.4.2-dev |
|---|---|---|
| 资源索引 JSON | 继承 lastIndex | 每次留空，必填 |
| 游戏目录 | 继承 root | 每次留空，选填 |
| 独立下载目录 | 继承 extraRoot 或自动默认 | 每次留空，必填 |
| 主界面路径记忆 | 保留 | 保留 |
| 下载后同步 | 已有逻辑 | 原样保留 |
| 下载类别默认勾选 | 演唱、伴奏、PNG | 不变 |

### 19.3 数据流与边界

- `Args()` 保留索引有效文件检查、独立下载目录非空检查、可选游戏目录存在性检查、至少一个类别检查；空游戏目录时不传 `--local`。独立目录的重叠及安全约束仍由原下载引擎校验。
- 仅检查计划、关闭窗口或取消下载确认，不会通过下载窗口回写主界面路径。原 `RememberPaths()` 触发条件与 `DownloadAttempted`、`UsedIndex`、`UsedLocal`、`UsedDestination` 均保持；包括计划发现无需下载以及已开始的下载任务。主窗口仍在已有路径有效时同步并提示刷新。此次没有改变失败/取消后的既有同步语义。
- 游戏目录留空只表示本次下载不扫描游戏目录，不会主动清除主窗口此前选择的游戏目录。此处保留基线行为，避免影响已有音乐库。
- `PlayerSettings.cs` 不变；索引、独立资源目录、解码器、音量、单曲循环仍由主界面正常退出时保存。已有下载文件无需删除或重下。
- 保持演示入口删除，保留测试夹具。官方日文曲名及偶像名称继续等待真实可读 Master Data；不引入第三方名称表、不集成 Resource Indexer、不启动 Downloader/Viewer。

### 19.4 文件变更及验证

| 文件 | 修改内容 |
|---|---|
| `src/DownloadForm.cs` | 无参构造与三路径空白初始化 |
| `src/MainForm.cs` | 调用无参构造、窗口标题与报告默认文件名版本更新 |
| `src/SCSPMusicPlayer.csproj` | Version 改为 0.1.4.2，依赖不变 |
| `tests/test_download_path_initialization.py` | 新增3项静态源码回归检查 |
| `README_简体中文.md`、`SOURCE_NOTES.md`、`VALIDATION.md`、本档案 | 说明新行为、测试和历史记录 |

运行 `python -m unittest discover -s engine -p "test_*.py" -v`：19/19 通过；`python -m unittest discover -s tests -p "test_*.py" -v`：6/6 通过（3项原滚动数学模型 + 3项新增静态检查）。合计25项，其中新增检查不执行 WinForms，不应视为实机 UI 测试。

使用 `gakumas-resource-index.json`（705100 / Revision 93），空目标目录且不传 `--local`，离线计划验证演唱316、伴奏92、BGM71、PNG333，共812条，待下载1,366,806,925字节，读取错误0；未联网下载。源码逐文件对比确认下载引擎、索引、音频、滚动、网格、分类、设置及其余未列出的核心文件保持不变。本环境无 .NET SDK，未编译 EXE 或运行 C# 测试，待用户 Windows 验收。

### 19.5 实机升级及验收

解压至新目录，双击 `Build_and_Start.bat`。不覆盖旧 app，不清除历史设置或旧 D 目录。建议执行以下检查：

- [ ] 标题显示 V0.1.4.2-dev，主界面仍无演示按钮。
- [ ] 主界面已有索引/游戏目录/独立目录记忆时，打开定向下载窗口仍三个文本框为空。
- [ ] 手动选路径、关闭窗口、重新打开：三个框重新为空；软件重启后同样为空。
- [ ] 缺少索引或独立目录时提示选择；游戏目录可空，计划正常计算。
- [ ] 选择已有下载目录，检查计划识别完整文件并跳过，不重复下载。
- [ ] 实际下载或无缺失项目后仍按既有逻辑同步路径、提示刷新；仅预览不回写。
- [ ] 主界面设置记忆、MP3/PNG、BGM 公共封面、分类、切歌、循环、滚动、WAV 导出回归正常。

本版待 Windows 实机确认；V0.1.4.1-dev 为直接回退包，V0.1.4-dev 仍保留为此前经过核心功能实测的回退基线。V0.1.5-dev 继续保留给原始数据驱动的官方日文名称关联功能。

## 20. 第八版：V0.1.4.3-dev

### 20.1 用户需求与开发基线

2026-12-01，用户明确强调软件便携性与系统环境清洁程度，要求将原本保存在 `%LOCALAPPDATA%\GakumasMusicPlayer\settings.json` 的播放器设置移入软件自身目录，例如 `config/settings.json`。在进一步检查音频临时缓存和构建脚本后，用户同意以 V0.1.4.3-dev 一并落实便携化优化。V0.1.4.2-dev 为直接开发基线，原包 SHA-256：`e570920a078e78283238e58e4f04c8f2b96493887012acc59af0cdbc3f236888`。不覆盖任何历史版本；此前经核心功能实测的 V0.1.4-dev 仍为稳定回退依据。本版未改变原始数据驱动的官方日文曲名/偶像名称开发目标，V0.1.5-dev 继续保留给该功能。

### 20.2 修改前的写入审计

- `PlayerSettings.PathName` 使用 `Environment.SpecialFolder.LocalApplicationData`，读取及正常退出时写入共享用户配置。不同软件目录共用配置，删除程序后仍可能残留 JSON。
- `MainForm.cache` 使用 `Path.GetTempPath()/GakumasMusicPlayer/<GUID>`。原音频准备流程将已核验的本地 MP3、解码输入、请求 JSON 和 WAV 等阶段性文件写入此处；正常关闭尝试删除，异常退出可能残留。
- 主界面索引报告与清单生成在 `app/data/<GUID>/`，下载报告在 `app/data/downloads/`，封面缓存 `app/cache/jackets/`。这些已经位于软件内，无需迁移，避免破坏既有引用。
- 构建 BAT 原先在第一次 `dotnet --list-sdks` 之后才设置三项 NuGet 缓存路径，且没有显式指定 CLI Home 或临时目录；测试 BAT 未统一这些变量。
- 活动的 Gakumas Python 引擎通过传入路径写报告、封面、临时解码资源；下载 `.part` 位于用户选择的目标文件父目录，保留校验与原子替换语义。旧 SCSP 兼容模块不在本轮改动范围。

### 20.3 新的目录归属及解析规则

```text
Gakumas_Music_Player_V0.1.4.3-dev/
├── config/settings.json           # 正常退出后生成
├── cache/temp/<GUID>/             # 单进程播放/解码/子进程临时目录
├── cache/build-temp/              # 编译和测试临时目录
├── .dotnet/                       # CLI Home
├── .nuget/                        # packages/http-cache/plugins-cache/scratch
├── app/                           # 构建生成
│   ├── GakumasMusicPlayer.exe
│   ├── cache/jackets/             # 原有封面缓存位置
│   └── data/                      # 原有索引和下载报告位置
├── src/
├── engine/
├── tests/
├── tools/PortableBuildEnv.bat
├── Build_and_Start.bat
└── Start.bat
```

`PortablePaths.ResolveRoot` 以 `AppContext.BaseDirectory` 为依据，不依赖 CMD 当前工作目录。若执行文件所在目录名为 `app` 且父目录同时存在 `Start.bat` 与 `Build_and_Start.bat`，使用父目录作为源码发行包根目录；否则以执行文件所在目录为根。这样单独复制完整 publish 目录时也能在自身目录保存配置。发布目录必须完整保留运行依赖和 engine 子目录，不能只复制 EXE。

### 20.4 配置文件实现

`PlayerSettings.PathName => PortablePaths.SettingsFile`；配置路径为 `Path.Combine(root,"config","settings.json")`。五项字段及默认值保持：IndexPath、ExtraRoot、Decoder 为空字符串，Volume=70，Repeat=false。游戏目录继续不记忆；主界面索引、独立资源目录、解码器、音量、循环状态继续在正常退出时保存。下载对话框三个输入框仍每次打开为空。

`Save()` 创建 config 目录，在同一目录写入随机名称 `.tmp` 文件后用 `File.Move(temp,path,true)` 替换，finally 清除临时文件，保留旧版保存策略；`Load()` 读取失败或 JSON 无法反序列化时使用默认设置。新增内部显式路径重载以便 C# 自测使用隔离测试目录，不接触真实配置。

新版不自动读取、迁移、修改或删除旧 AppData。用户可以在关闭两个版本后手动复制旧 JSON 到新根目录的 `config/settings.json`，或者从默认设置开始。旧版本仍可使用旧路径。删除新配置文件可重置记忆。配置中记录的外部资源和解码器路径仍可能为绝对路径：移动软件到不同盘符时需重新选择失效路径，不宣称跨盘符自动重定位。多个独立根目录的配置隔离；同一根目录同时运行多实例仍共享该配置，最后一次成功保存为准。

### 20.5 运行时临时目录、写权限和清理

`PortablePaths.SessionTemp` 使用根目录 `cache/temp/` 加每进程独立 GUID。`Program.Main()` 在启动主窗口前建立 config 和会话目录，使用随机探测文件及 `FileOptions.DeleteOnClose` 检查可写性。失败则弹出明确提示、退出，不回退 AppData 或系统 Temp。已存在的设置文件单独不可写时，正常保存仍由原错误提示处理。

`MainForm` 把同一会话目录传给原 `Audio.Prepare`；Python 与外部解码器从播放器进程继承 TEMP、TMP、TMPDIR，另设置 PYTHONDONTWRITEBYTECODE=1（仅进程环境，不设置用户/系统变量）。不改音频验证、解码、播放算法。关闭主窗口时原先的取消任务、释放音频设备与保存设置顺序不变；将缓存清理集中到 `Program.Main` 的 finally，仅尝试删除自己的 GUID 目录。强制结束、掉电、文件被占用等情况可能残留，程序关闭后可手动删除 `cache/temp/` 中残留会话，不自动清扫其他实例的数据。封面与报告继续保留，不把所有 cache 当作临时目录强制清除。

### 20.6 构建与测试便携化

新增 `tools/PortableBuildEnv.bat`，由 Build_and_Start、Run_Index_Tests、Run_SelfTest 在各自 `setlocal` 之后调用，并在任何 dotnet 命令之前配置。根目录通过脚本自身位置计算绝对路径；设置 DOTNET_CLI_HOME、NUGET_PACKAGES、NUGET_HTTP_CACHE_PATH、NUGET_PLUGINS_CACHE_PATH、NUGET_SCRATCH、TEMP/TMP/TMPDIR 与 Python 禁止写 pyc 标志；保留 CLI telemetry opt-out。无法建立本地构建临时目录时 BAT 报错，不继续构建。`Run_Index_Tests.bat` 同时执行 engine 与 tests 的 Python suite，`Run_SelfTest.bat` 统一同样的本地构建环境。新增 .gitignore 忽略 config、cache、.dotnet、.nuget、app、bin/obj、pycache 等运行生成数据，避免上传本地路径、缓存或游戏资源。

便携化仅控制软件自身显式文件写入和脚本可配置的外部工具缓存路径。SDK 安装、Windows Prefetch、日志、文件对话框最近使用记录、证书/网络缓存、系统级音频服务及 .NET/Python/第三方程序其他行为不受完全控制。不保证绝对零系统写入；直接执行外部工具（不经提供的 BAT）不继承这些构建环境设置。用户指定下载、导出及手动保存报告的路径保持由用户决定。不修改注册表、不写永久环境变量、不修改游戏原始文件。

### 20.7 修改文件与测试

| 文件 | 内容 |
|---|---|
| `src/PortablePaths.cs` | 新增根路径解析、配置路径、独立临时会话、启动检查及清理 |
| `src/PlayerSettings.cs` | 便携式路径，保留字段及原子保存；新增内部测试重载 |
| `src/Program.cs` | 启动检查、局部环境设置入口、退出时清理 |
| `src/MainForm.cs` | 使用会话路径、版本标题及报告名，清理移至 Program |
| `src/SCSPMusicPlayer.csproj` | 版本 0.1.4.3，不增加依赖 |
| `tools/PortableBuildEnv.bat` | 本地 CLI/NuGet/构建临时环境 |
| `Build_and_Start.bat`、`Run_Index_Tests.bat`、`Run_SelfTest.bat` | 调用共享环境；测试脚本覆盖两套 Python suite |
| `tests/Program.cs`、`tests/LibraryTest.csproj` | 新增实际配置文件读写、隔离、根目录、损坏 JSON 等 C# 测试；待运行 |
| `tests/test_portable_storage.py` | 新增六项源码静态回归检查 |
| `.gitignore` | 忽略运行生成数据 |
| `README.md`、`README_简体中文.md`、`SOURCE_NOTES.md`、`VALIDATION.md`、本档案 | 更新用户说明、GitHub 简介与版本验证范围 |

实际 Python 测试：engine 19/19，tests 12/12（原6项及新增6项静态检查），合计31/31。真实索引 705100-r93 四类离线下载计划：316 演唱、92 伴奏、71 BGM、333 PNG，共812项、1,366,806,925字节，读取错误0；未联网下载。所有未列入修改范围的源码和依赖保持基线一致；不更改分类、封面、滚动、下载引擎、音频处理、旧 SCSP 兼容源码、测试资源或许可证。

环境未安装 .NET SDK，未运行 Windows BAT、C# 自测、EXE 编译及 GUI/NAudio 实机测试；未使用 Procmon 核验运行时实际系统写入。因此本版为待实机验收的源码交付，不声称已经实现零系统写入。

### 20.8 升级及实机验收

- [ ] 解压至新目录，`Build_and_Start.bat` 编译启动，标题 V0.1.4.3-dev。
- [ ] 初次正常退出后根目录生成 config/settings.json，默认音量70%；改变音量和循环、重新启动后恢复。
- [ ] 选择索引、独立目录和解码器后正常退出，确认五项设置保留；另一独立软件目录首次运行仍为默认设置。
- [ ] 定向下载窗口三项路径每次为空，原计划检查、实际下载、校验与下载后同步不变。
- [ ] 播放原有 MP3 时检查 cache/temp/<GUID> 出现音频准备数据；正常退出后该会话目录消失。另一个进程的会话目录不被删除。
- [ ] 由不同 CMD 工作目录启动完整 app，仍写根目录；将完整 app 发布目录独立复制时，配置位于独立发布目录。
- [ ] 在不可写目录测试启动提示，不应降级为 AppData；旧 AppData 设置文件如存在，修改时间不应因新版操作而变化。
- [ ] 检查 .dotnet、.nuget、cache/build-temp，执行 Run_Index_Tests.bat 和 Run_SelfTest.bat，记录结果；如需严格审计，使用 Process Monitor 区分播放器自身、子进程和操作系统的写入。
- [ ] 回归封面、分类、搜索、滚动、切歌、循环、WAV 导出；继续保留 V0.1.4.2-dev 直接回退包。

系统清洁性作为以后版本的重要维护原则：软件自有设置和缓存优先放在软件目录，避免无必要的 AppData/注册表写入；每个新写入点应纳入审计与开发档案。旧版本残留仅在用户确认不再需要后手动处理，不由本程序清理。


---

## 21. V0.1.4.4-dev 首次实现归档（已被重制版取代）

> 以下为首次交付时的完整历史记录，保留用于追溯，**不代表当前实现、测试或操作建议**。首次版的手动连接复用开关、1–4选项、代理隧道实现及测速已被第22章重制方案替代。旧包不作为当前基线。


## 21.1 开发目标及证据边界

用户正式确定 V0.1.4.4-dev 为定向下载性能优化版，以 V0.1.4.3-dev 为直接回退基线，参考 SCSP Music Player V0.4.2.5.1-dev 的成熟下载设计。基线 ZIP SHA-256：`5aeabcc57e3f032abf7d90769a4c35dc531511d35e7b73dcca60c8efc5990585`。本轮从该包实际解压开发，原包未修改。SCSP V0.4.2.5.1-dev 完整源码仍未取得，不能声称逐函数比较或直接移植其最新版 `download_transport.py`、`target_download.py`。依据用户提供的协同开发截图及既有研究方向，本次独立实现 Python 标准库通用传输、调度及统计；不增加外部依赖。

重新对比 SCSP V0.3.7-dev 历史包与 Gakumas V0.1.4.3-dev：29 个同路径文件，13 个字节一致，16 个不同。一致文件为 `LICENSE`、`NuGet.Config`、`engine/audio_companions.py`、`engine/resource_taxonomy.py`、`engine/scsp_download.py`、`engine/test_music_index.py`、`src/NativeCovers.cs`、`src/ResourceScan.cs`、`src/SmoothScroll.cs`、`src/SongGrid.cs`、`src/SongGridLayout.cs`、`tests/test_smooth_scroll_model.py`、`tools/inspect_sqlite.py`。仅证明历史继承关系，不证明与 SCSP 最新版相同。最新双项目完整差异审计仍待对应源码。

## 21.2 姊妹项目协同开发范围

| 模块 | Gakumas V0.1.4.3-dev 实际状态及本轮决定 |
|---|---|
| 下载调度及传输 | 原顺序下载，每文件 opener，128 KiB 流式读取已存在；本版独立增加并发、连接复用、统计 |
| 播放、网格、滚动、导出、分类、设置 | 已有成熟功能，不替换；未来只同步经证实有收益的通用改进 |
| Octo 资源索引、URL、MD5、资源命名 | Gakumas 专用；保持原规则，不使用 SCSP 的 SHA-256 或解包规则替代 |
| NativeCovers.cs | 历史源码存在，SCSP 专用命名与索引字段，未接入 Gakumas 正式流程；AssetBundle 继续暂缓 |
| vgmstream 与 ACB/AWB | 已有外部解码接口，历史实机存在 00:00/播放异常；内置 r2168 与子音轨研究暂缓 |
| Master Data / 名称 JSON | 三阶段研究仍无真实可读记录，验证关联 0/479；待独立提取器取得数据后推进 V0.1.5-dev，不引入第三方固定表 |
| BGM 公共封面、原生 MP3/PNG、便携路径 | Gakumas 现有成熟机制，可提供 SCSP 架构参考；不跨游戏复制资源 |

维持独立仓库，双向参考成熟通用技术，游戏专用数据层独立维护。无需强制对齐版本号或重做播放器。

## 21.3 2026-12-03 代理网络兼容性异常与直连测试（用户实测）

| 时间及环境 | SCSP Music Player | Gakumas Resource Indexer |
|---|---|---|
| 12月2日，机场 A 台湾/日本，系统代理 | 正常 | 正常 |
| 12月3日，机场 A 台湾/日本，系统代理 | 失败 | 失败 |
| 12月3日，机场 A 台湾/日本，系统代理 + TUN | 失败 | 失败 |
| 12月3日，机场 A 台湾/日本，仅 TUN | 正常 | 失败 |
| 12月3日，机场 B 美国，系统代理 | 正常 | 正常 |
| 12月3日，完全关闭代理工具直连（用户 04:02 补充） | 正常 | 正常 |

用户最初反馈 SCSP Music Player 和 Gakumas Music Player 定向下载同时异常，详细对照表的 Gakumas 对象为用户明确列出的 Resource Indexer，不把其测试偷换成播放器专项测试。最终用户报告关闭代理后下载均恢复。证据支持代理网络路径/转发兼容性异常，并非已证明 CDN 整体故障或播放器程序缺陷；不能确定具体出口 IP、DNS 或路由原因。此前未因本事件修改下载引擎。本版性能优化是独立开发目标，不是为修复该网络事件。日后突发失败优先关闭代理直连对照，记录错误类型、节点、模式；可再尝试单任务/关闭连接复用，严禁为绕过服务器访问限制切换路径或取消验证。

## 21.4 下载引擎实现

- `engine/download_transport.py`：每个工作线程独立持有 `http.client.HTTPSConnection`，完全读完响应且允许 keep-alive 时复用；关闭响应、异常及任务结束时释放连接。固定原有 HTTPS 域名、默认 TLS 证书验证、无重定向。普通 HTTP 代理通过 CONNECT 使用同一线程的隧道，遵循 Python `getproxies()`、`proxy_bypass()`；非普通 HTTP 代理形式或带凭据的配置保留原 urllib 路径（不保证其本身支持所有代理），不自动改成直连。界面可主动关闭连接复用，恢复 urllib 传输方式。未进行真实 Windows 系统代理、TLS/CDN 联网测试。
- `engine/gakumas_download.py`：默认 4 工作线程，可选 1–4。仅提交有限在途任务，不一次性排队全部文件。相同目标相对路径加锁。原 `select`、`plan`、`roots`、`safe_target` 不变，严格文件大小和 MD5、128 KiB 最大分块、同目录 `.part`、同卷无覆盖发布，保留六类选择、已校验文件跳过与游戏缓存写入保护。短暂网络错误/5xx 最多额外重试一次，1秒可取消等待，移除固定文件间 0.15 秒延迟。HTTP 401/403/407/429/3xx 停止新任务，活动任务协作取消；连续三项失败按协调器处理的完成顺序停止。已有请求可能已发出，已验证发布的文件保留。
- 统计：`completed_bytes` 仅计完整校验后成功或运行中跳过的目标，`network_bytes` 计实际读入的响应正文（包含重试，不含协议头）；`inflight` 为当前各任务尝试已读字节，重试可回退；实时速度以约2秒采样窗计算，平均速度为本轮传输正文/任务耗时（不含先前扫描）。单位 MiB/s（1048576 字节）；计划中的 MB 为十进制。取消、失败及仅测一项不伪造100%完成率。`task_total/task_bytes` 是本次尝试范围；`pending/unattempted` 保留完整缺失计划口径。报告附 `workers`、`transport_modes`、`network_bytes`、`elapsed_seconds`、`average_mib_s`、`cancelled` 等。由协调器单线程写报告，开始、约每秒、结束原子发布，避免每文件重复全量写入。进度约每250ms输出并在结束更新。
- `src/DownloadForm.cs`：增加并发数和连接复用选项、两行进度与速度、汇总统计和实际传输模式；默认4任务并启用复用，测试1项由 Python 强制单任务。三个路径仍为空、默认分类不变、原下载确认和目录同步保留。`src/IndexEngine.cs`：只对正式下载启用取消标记，标记位于 `PortablePaths.SessionTemp`；下载线程检查标记并退出，由 finally 清除本次临时文件。C# 最多等待30秒，仍阻塞则强制结束，可能残留 `.part` 或报告最后一次快照之后的记录；不会自动扫描删除其他实例文件，也没有断点续传。旧配置和外部目录不被自动删除。
- `MainForm.cs` 和 csproj 只更新版本标题、默认报告名及版本号。播放器播放、音频、封面、索引、设置、网格、滚动、构建路径及许可证不变。README 使用用户已修订 V0.1.4.3-dev 文档为基线，保留图片、简介、关联项目、致谢和原便携性章节，只更新本次版本和功能相关段落。

## 21.5 验证与性能对比

基线实际执行 31/31 通过；新版 engine 31/31（原19项+新增12项），tests 15/15（原12项+新增3项静态检查），合计46/46。新增测试覆盖四并发、单连接复用、关闭复用、仅一项、访问限制停止、连续失败、协作取消及保留其他 .part、保留已完成文件、重试字节计数、MD5 错误拒绝发布、代理模式/域名约束、并发上限。WinForms 选项、进度协议和取消标记为源码静态检查，不代表已运行 C#。本地 HTTP 测试通过注入测试 socket 将固定生产请求送至 127.0.0.1 的模拟服务器，不修改生产域名/TLS 逻辑。

同一模拟负载（12个文件，3,145,764 字节，每65536字节延迟40ms）对比实际旧版与新版引擎。旧版和新版使用相同本地 HTTP 模拟服务，旧版传输通过测试适配器强制每文件关闭连接。单次测量，仅供调度/连接复用机制验证，非真实 CDN 性能预测：

| 模式 | 耗时秒 | 峰值并发 | TCP 连接 | 校验成功 | 失败 | 有效吞吐 MiB/s |
|---|---:|---:|---:|---:|---:|---:|
| V0.1.4.3-dev 原顺序逻辑 | 4.372 | 1 | 12 | 12 | 0 | 0.686 |
| V0.1.4.4-dev 单任务复用 | 2.490 | 1 | 1 | 12 | 0 | 1.205 |
| V0.1.4.4-dev 四任务复用 | 0.638 | 4 | 4 | 12 | 0 | 4.705 |

真实资源索引 705100-r93 空目录离线计划：四类 812 项（316 演唱、92 伴奏、71 BGM、333 PNG），1,366,806,925 字节；六类 2,103 项，3,411,997,175 字节，读取错误均为0。未联网下载游戏资源。当前环境无 .NET SDK/Windows，未编译、未执行 C# 自测、未做 GUI、NAudio、Windows 系统代理和系统写入实测。实际速度受 CDN、代理、网络及磁盘影响，不保证固定倍数提升。

## 21.6 实机验收与回退

- 解压至独立目录，运行 `Build_and_Start.bat`，确认标题 V0.1.4.4-dev，三个路径留空、六类资源默认选项不变。
- 先仅测试1项，校验成功后使用同一索引、相同网络、独立空目录，对照旧版及新版单任务/四任务；记录下载报告、实际速度、失败数量及网络模式。无需重新下载已有完整音乐/封面。
- 下载中取消，确认已验证文件保留、正常取消清理本次 .part、再次下载跳过；如强制终止残留，关闭所有相关任务后手动处理。拒绝访问或限流时停止，不绕过。
- 复测索引、封面、播放/切歌、循环、搜索、滚动、WAV 导出、设置及本地缓存；执行 Run_Index_Tests.bat、Run_SelfTest.bat；需要时用 Procmon 检查系统写入。
- 如新版出现网络兼容问题，先用单任务及关闭复用作为兼容设置；若仍不适用，直接使用独立保留的 V0.1.4.3-dev，继续指向原独立资源目录。旧版不会自动覆盖已有文件。官方日文曲名及偶像名称仍保留为 V0.1.5-dev，CRI 与 AssetBundle 研究继续暂缓。


---

## 22. V0.1.4.4-dev 重制版

### 22.1 重制原因及基线

用户要求严格以 V0.1.4.3-dev 为基线重做同版本，真正复用已经成熟的 SCSP 通用源码，不在首次独立实现上打补丁。两份 ZIP 已实际解压；首次 V0.1.4.4-dev 的源码没有用于重制。2026-12-03 用户实测的下载异常是代理节点或线路问题，完全关闭代理工具后恢复；此事是独立网络排查记录（第21.3保留完整交叉测试），不是本次性能优化原因，也不是增加手动开关的依据。具体内部网络原因未证实。

### 22.2 双项目模块复用与差异

- `engine/download_transport.py`：完整逐字节复用 SCSP 同名文件，SHA-256 `ecd272b8c2bf402d24b099e28b0df4790ac0fd4d5f688fb5c6c819a5728e364f`；固定 HTTPS origin，每线程独立连接，检测到 http/https/all 代理则使用原 SCSP ProxyTransport（urllib）。无手动开关，不因代理请求失败而自行绕过代理。
- `engine/download_tasks.py`：从 SCSP `engine/target_download.py` 原样提取 Cancelled、FileCancellation、check_cancel、TaskControl、DownloadStats；仅添加独立模块 imports/来源说明。沿用 DOWNLOAD / FILE JSON 协议、约3秒滑动速度窗、平均速度、ETA、线程控制和取消标记。
- `engine/gakumas_download.py`：在 V0.1.4.3-dev 基础上适配 SCSP streaming/worker queue/ThreadPoolExecutor/heartbeat 模式；不移植 SCSP 索引、SHA-256、资源目录、文件头判断或游戏业务字段。原 select/roots/plan/safe_target 函数逐字符一致。每次请求保留 Gakumas URL、MD5 与大小校验、无覆盖发布、128 KiB 上限；仅允许 1/2/4 worker，CLI 默认4，仅测试1项强制1。取消原0.15秒固定等待。暂时网络错误与 408/500/502/503/504 最多额外重试2次；保留 Gakumas 401/403/429/3xx 立即停止，不套用 SCSP 的429重试。最终单项失败后按 SCSP 策略停止后续任务，不再等待连续三次失败；已经在途的任务可能完成读取后才停止。报告开始、约1秒、结束原子写入；正常协作取消清理本任务 .part，强制退出可能残留。不是断点续传。
- `src/DownloadForm.cs`：复用 SCSP ComboBox、1/2/4 默认4、并发提示、Rate/Clock、DOWNLOAD 进度解析（实时、平均、已用、剩余时间）；保留原 Gakumas 无参构造、六类默认选择、仅测试1项、目录同步及报告。无 HTTP 连接复用复选框。
- `src/IndexEngine.cs`：参考 SCSP 取消标记和25秒等待后强制结束；标记位置改为 Gakumas `PortablePaths.SessionTemp`，不使用系统临时路径。仅用于正式下载；其余索引调用仍按基线。
- `src/MainForm.cs`：仅更新标题、默认报告名。`src/SCSPMusicPlayer.csproj`：仅版本号。新增 `engine/test_download_shared.py`（14项）和 `tests/test_scsp_download_wiring.py`（3项）。无新增外部依赖。
- 其他播放器源码及构建脚本、上游许可证保留。GPL-3.0 来源归属不变；SCSP Resource Downloader 既有致谢及许可保留。

SCSP 参考包 SHA-256：`4f1e78d8ce96bff7ae7e5dc7b9d2a8a5cdc66b735e3dbe1f90bf6d12712ceb1d`。
Gakumas 基线 SHA-256：`5aeabcc57e3f032abf7d90769a4c35dc531511d35e7b73dcca60c8efc5990585`。


### 22.3 关键技术对比

| 功能 | SCSP V0.4.2.5.1-dev | Gakumas V0.1.4.3-dev | Gakumas 重制版 |
|---|---|---|---|
| 并发 | 1、2、4，界面默认4 | 顺序1 | 1、2、4，默认4 |
| HTTP 传输 | 自动检测代理；直连复用 | 每文件 opener | 原样复用 SCSP |
| 进度 | DOWNLOAD JSON、实时/平均、ETA | PROGRESS 文本 | 复用 SCSP DOWNLOAD JSON |
| 读取 | read1 优先、128 KiB | read 128 KiB | read1 优先、128 KiB |
| 资源校验 | SCSP 文件头、SHA-256（有时缺失） | MD5 与大小 | MD5 与大小，原规则不变 |
| 取消 | 标记、25秒后强制终止 | 终止 Python | 标记放本地会话目录，25秒后强制终止 |
| 游戏专用选项 | 四类、SCSP 路径和资源组 | 六类、Octo、单文件测试 | 保留 Gakumas |
| 访问限制 | SCSP 429有限重试策略 | 401/403/429/3xx立即停止 | 保留 Gakumas 保守策略 |

不移植 SCSP 资源解析、BGM 封面、解码、元数据。已有的 Gakumas 便携性、音频、分类、搜索、封面、WAV 导出不重做。独立 Indexer 不集成。V0.1.5-dev 仍保留官方日文曲名及偶像名称关联。

### 22.4 实际测试、性能与限制

- Python engine unittest 33/33（原19＋新增14），tests unittest 15/15（原12＋新增3项静态接线检查），合计 48/48。
- 14项新增测试：自动代理/直连选择、固定源限制、1/2/4并发及连接复用、拒绝3并发、测试1项、503重试、401/403/429/302停止、MD5不符拒绝发布、协作取消、已有资源跳过、冲突不覆盖、取消标记。代理选择通过模拟 getproxies 检查，不是真实 Windows 代理联网验证。模拟服务器使用 loopback HTTP，测试注入连接工厂，不改变生产 HTTPS 路由、认证或校验规则。
- 离线真实索引 705100-r93（SHA-256 `e0b92f1445b9c12630dc9c9d5b40720d66a9db8e3b55548483d72886fad7bdba`）：四类 812项、1,366,806,925 字节；六类 2103项、3,411,997,175 字节；读取错误0，目标相对路径无重复。未实际联网下载。
- transport 完全一致；TaskControl、DownloadStats 等共享类文本一致；原 Gakumas select/roots/plan/safe_target 保持一致。核对其余源码差异见 SOURCE_NOTES。

## 本地模拟性能（本轮新测，不沿用首次版数据）

12个文件、3,145,838 字节；服务端每个请求延迟40ms，单次测量；旧版原引擎通过测试 opener 路由到 loopback，新版通过测试连接工厂路由到同类 loopback 服务。无实际 TLS 或 CDN 延迟，不代表真实网速。

| 模式 | 耗时（秒） | 吞吐（MiB/s） | TCP连接 | 峰值并发 | 成功 | 失败 |
|---|---:|---:|---:|---:|---:|---:|
| V0.1.4.3-dev 顺序下载 | 2.438 | 1.230 | 12 | 1 | 12 | 0 |
| 重制版 1任务 | 0.516 | 5.814 | 1 | 1 | 12 | 0 |
| 重制版 2任务 | 0.282 | 10.634 | 2 | 2 | 12 | 0 |
| 重制版 4任务 | 0.145 | 20.702 | 4 | 4 | 12 | 0 |

所有模式12/12成功。对照实验仅说明去除固定等待、连接复用与并发在此负载下生效，不能承诺游戏 CDN 的提升倍数。

## 尚未验证

本环境无 .NET SDK/Windows；未编译 EXE，未运行 C# 自测、WinForms GUI、NAudio、实际 CDN、Windows 代理及系统写入审计。强制终止仍可能遗留 .part；已验证文件仍可供后续跳过。旧版 V0.1.4.3-dev 为直接回退基线。


### 22.5 用户实机验收及回退

- 全新目录解压，运行 Build_and_Start.bat；版本号仍为 V0.1.4.4-dev，不使用首次版 app 残留。
- 确认三个路径均空，六类选择及默认勾选不变；并发下拉仅1、2、4，默认4，无手动复用开关。
- 仅测试1项，正常后在相同网络及资源索引下比较单任务和四任务，记录实际下载速度与报告。
- 测试取消、重新规划、MD5 不符、跳过已有资源；关闭代理工具可用来排除2026-12-03类似节点问题。程序不改变系统代理设置，不绕过访问限制。
- 核对播放、封面、分类、循环、WAV 导出、便携配置及原系统清洁原则。未完成 Windows 验收前仍保留 V0.1.4.3-dev 直接回退包。
- README 仅修改版本与下载相关内容，保留用户原项目介绍、截图、便携性章节、关联项目和致谢。
