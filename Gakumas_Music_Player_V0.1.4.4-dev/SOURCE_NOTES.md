# V0.1.4.4-dev 定向下载性能优化版（重制） 源码变更

直接基线：Gakumas Music Player V0.1.4.3-dev（原 ZIP 未修改）。本次不使用首次 V0.1.4.4-dev 的独立实现。参考包为用户上传的 `SCSP_Music_Player_V0.4.2.5.1-dev(2).zip`，已实际解压。

- `engine/download_transport.py`：完整逐字节复用 SCSP 同名文件，SHA-256 `ecd272b8c2bf402d24b099e28b0df4790ac0fd4d5f688fb5c6c819a5728e364f`；固定 HTTPS origin，每线程独立连接，检测到 http/https/all 代理则使用原 SCSP ProxyTransport（urllib）。无手动开关，不因代理请求失败而自行绕过代理。
- `engine/download_tasks.py`：从 SCSP `engine/target_download.py` 原样提取 Cancelled、FileCancellation、check_cancel、TaskControl、DownloadStats；仅添加独立模块 imports/来源说明。沿用 DOWNLOAD / FILE JSON 协议、约3秒滑动速度窗、平均速度、ETA、线程控制和取消标记。
- `engine/gakumas_download.py`：在 V0.1.4.3-dev 基础上适配 SCSP streaming/worker queue/ThreadPoolExecutor/heartbeat 模式；不移植 SCSP 索引、SHA-256、资源目录、文件头判断或游戏业务字段。原 select/roots/plan/safe_target 函数逐字符一致。每次请求保留 Gakumas URL、MD5 与大小校验、无覆盖发布、128 KiB 上限；仅允许 1/2/4 worker，CLI 默认4，仅测试1项强制1。取消原0.15秒固定等待。暂时网络错误与 408/500/502/503/504 最多额外重试2次；保留 Gakumas 401/403/429/3xx 立即停止，不套用 SCSP 的429重试。最终单项失败后按 SCSP 策略停止后续任务，不再等待连续三次失败；已经在途的任务可能完成读取后才停止。报告开始、约1秒、结束原子写入；正常协作取消清理本任务 .part，强制退出可能残留。不是断点续传。
- `src/DownloadForm.cs`：复用 SCSP ComboBox、1/2/4 默认4、并发提示、Rate/Clock、DOWNLOAD 进度解析（实时、平均、已用、剩余时间）；保留原 Gakumas 无参构造、六类默认选择、仅测试1项、目录同步及报告。无 HTTP 连接复用复选框。
- `src/IndexEngine.cs`：参考 SCSP 取消标记和25秒等待后强制结束；标记位置改为 Gakumas `PortablePaths.SessionTemp`，不使用系统临时路径。仅用于正式下载；其余索引调用仍按基线。
- `src/MainForm.cs`：仅更新标题、默认报告名。`src/SCSPMusicPlayer.csproj`：仅版本号。新增 `engine/test_download_shared.py`（14项）和 `tests/test_scsp_download_wiring.py`（3项）。无新增外部依赖。
- 其他播放器源码及构建脚本、上游许可证保留。GPL-3.0 来源归属不变；SCSP Resource Downloader 既有致谢及许可保留。

SCSP 参考包 SHA-256：`4f1e78d8ce96bff7ae7e5dc7b9d2a8a5cdc66b735e3dbe1f90bf6d12712ceb1d`。
Gakumas 基线 SHA-256：`5aeabcc57e3f032abf7d90769a4c35dc531511d35e7b73dcca60c8efc5990585`。

---

# V0.1.4.3-dev 源码变更

基线 V0.1.4.2-dev。
- PortablePaths.cs：执行文件相对根路径，配置和每进程 GUID 临时目录；启动写权限检查、进程级 TEMP/TMP/TMPDIR 与 Python pyc 控制、会话清理。
- PlayerSettings.cs：不再使用 LocalApplicationData；保持原有配置字段、默认值和同目录临时文件替换方式；内部重载便于隔离测试。
- Program.cs、MainForm.cs：启动/关闭管理；保留音频、下载、分类、滚动算法；版本及报告名更新。旧 AppData 不访问、不自动迁移或删除。
- tools/PortableBuildEnv.bat、Build_and_Start.bat、Run_Index_Tests.bat、Run_SelfTest.bat：构建测试环境本地化；不永久设置环境变量。Start.bat 仍保持原样。
- csproj 版本 0.1.4.3，C# 自测项目链接 PortablePaths，新增配置磁盘测试；新增 Python 静态测试6项及 .gitignore。无新增依赖；原上游模块和许可证不变。
- 封面缓存 app/cache/jackets 和报告 app/data 保留；下载与导出仍由用户决定。异常退出可能留下本地会话；外部系统痕迹不可完全控制。

---

# V0.1.4.2-dev 源码变更

基线 V0.1.4.1-dev。
- DownloadForm.cs：无参构造；index/local/dest 初始为空，不再传入历史或主界面路径，不生成默认目录。
- MainForm.cs：创建无参 DownloadForm；更新标题和报告默认文件名；下载后同步、主界面设置记忆原样保留。
- SCSPMusicPlayer.csproj：版本 0.1.4.2，依赖及发布配置不变。
- tests/test_download_path_initialization.py：3项静态回归检查。
- 下载、索引、音频、网格、滚动、分类、设置及原测试不变。MD 文档更新；未新增外部依赖。

---

# V0.1.4.1-dev 源码变更

基线：V0.1.4-dev（用户确认四类 MP3 + PNG 定向资源测试可用）。
- `src/MainForm.cs`：仅删除【演示】按钮、独立 `Demo()` 方法及启动提示的演示入口；更新窗口标题及索引/扫描报告默认文件名。保留正式清单导入、保存及索引流程。
- `src/SCSPMusicPlayer.csproj`：版本号 `0.1.4.1`，移除 Demo 内容的 build/publish 拷贝声明；依赖及目标框架不变。
- `Demo/` 的七个原始人工测试文件逐字节迁入 `tests/fixtures/library/`，不进入正式发布。`tests/Program.cs` 及 `Run_SelfTest.bat` 同步改变测试目录；保留全部既有断言。
- 下载、索引、音频、网格、滚动、分类、设置及播放结束策略源码逐字节不变。
- 不新增曲名或偶像映射：三阶段 Master Data 研究未获得可读真实记录。Indexer 保持独立；CRI/AssetBundle 优化暂缓。
- 更新 README、VALIDATION 和完整开发历史。没有新增外部依赖。

---

# V0.1.4-dev 源码变更
基线：V0.1.3-dev。用户反馈三类 MP3 下载/播放正常，BGM 缺封面。
- `engine/gakumas_index.py`：`bgm_` 统一使用真实索引中的 `img_general_music_jacket_bgm-01.png`，报告 `association=bgm_common`；单次扫描相同大小/MD5 封面仅校验复制一次，其余条目共享缓存路径。保持严格 PNG 文件头、大小、MD5 与唯一名称条件。
- `engine/test_gakumas_index.py`：新增 BGM 公共封面、同一缓存只复制一次、关闭封面、缺失或哈希不符拒绝测试。
- `src/Library.cs`：以 Native.name 与 Id 一致性分类；保持原搜索语义；未知/旧演示清单仅在 All 中显示。
- `src/MainForm.cs`：新增分类下拉框，和搜索交集，保留当前播放；忙碌时禁用筛选输入；版本及报告默认名称更新。
- `tests/Program.cs`：分类、搜索交集、未知清单、错误 ID 的非 UI C# 测试（本环境未运行）。
- `src/SCSPMusicPlayer.csproj`：版本 0.1.4。无新依赖。
- 下载、音频、播放结束策略、设置、网格布局及滚动实现不变。未加入未经验证的日文曲名/角色映射，也未增加 AssetBundle 解码。

---

# V0.1.3-dev 源码变更
基线：V0.1.2-dev，用户实机报告 649 项成功、0 项失败。保留原 LICENSE。
- Audio.cs：每个 WaveOutEvent 独立完成信号；自然结束依据 PlaybackStopped，取消旧的精确字节末尾条件；主动跳至末尾以逻辑结束事件处理。重复播放使用新 reader/output，避免已停止设备的迟到回调干扰。暂停拖动保持暂停；解码错误不循环。
- PlaybackEndPolicy.cs：抽出纯结束判定并添加 C# 测试。
- MainForm.cs：结束/暂停/循环/错误状态、结束后点击封面播放、自动高度顶部工具栏（无独立滚动条）；保存/恢复设置。不新增独立资源目录主界面输入框。关闭循环时不自动播放下一首。
- PlayerSettings.cs：正常退出时原子写入 LocalAppData 下的设置；损坏文件回退默认设置；游戏资源目录仍默认空白。
- gakumas_index.py：同曲专属→公共 before→伴奏 PNG；MD5、文件头均校验；报告记录候选和 association。未添加 AssetBundle 解码或曲名表。
- 测试新增共享封面回退、专属优先及不借用其他角色封面；C# 新增结束决策及设置 JSON round trip（本环境未运行）。
- DownloadForm.cs、gakumas_download.py、IndexEngine.cs、SongGrid.cs、SongGridLayout.cs、SmoothScroll.cs 与基线逐字节一致；Audio.Prepare/Export 原样保留。
