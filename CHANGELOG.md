# Changelog

本项目的所有重要变更都记录在此文件。

- 格式遵循 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)
- 版本号遵循 [语义化版本](https://semver.org/lang/zh-CN/)
- 提交信息遵循 [约定式提交](https://www.conventionalcommits.org/zh-hans/v1.0.0/)

## 发版约定

**每个版本的 Release note 直接取自本文件对应的小节。**

发布 `vX.Y.Z` 时，`## [X.Y.Z]` 到下一个二级标题之间的全部内容即为该版本的 Release note，
由 CI 在打 tag 时自动截取（`tools/extract-release-notes.ps1`），不再手写第二份。因此：

- 新增版本时**先**在本文件顶部插入 `## [X.Y.Z] - YYYY-MM-DD` 小节
- 小节内的条目不写「见 #123」这类需要上下文才能懂的话，要让看 Release 页的人直接看明白
- `## [Unreleased]` 存放尚未发版的变更，发版时整块移动并补上日期

---

## [Unreleased]

### Added

- **播放层**：基于 NAudio 3.3.0 的 WASAPI 共享模式，24 kHz / 16-bit / 单声道播放到系统默认输出设备；
  用 `BufferedWaveProvider.ReadFully` 维持常驻渲染会话，使 OOPZ 的进程级采集不会只拿到静音
- **DeepSeek TTS 客户端**：以 `format=pcm` 直出播放层所需格式，省掉解码与重采样；
  无 API Key 时自动回退到本地占位音且不产生费用（`FallbackTtsClient` 按需即时切换，改 Key 不必重启）
- **磁盘 LRU 缓存**：一条一个 `.pcm` 加一个 `index.json`，上限 200 MB；
  缓存键包含（规范化文本, 音色, format, filterMarkdown）四项；同一句话同一音色第二次说**不产生费用**
- **历史与置顶**：历史跨重启保留；置顶排最前、按最近置顶时间倒序、粒度是「文本 + 当时音色」、
  **完全不参与缓存淘汰**；置顶重放命中缓存则免费，缓存失效时先弹预估费用确认
- **费用估算**：按官方规则（汉字算 2 个字符，其余算 1）估算单次、会话累计与缓存省下三项，
  默认折扣价、可在设置里切刊例价
- **设置窗口**：API Key 用 Windows DPAPI 加密存本地、计价口径、默认音色，另有「试听一句」走完整真实链路
- **首启引导**：首次运行自动弹一次设置窗；状态条常驻提示「每次启动都要在 OOPZ 里重选音源」
- **单元测试**：97 个测试，覆盖计费规则、缓存键规范化、LRU 淘汰、缓存降级、播报编排、排序规则、
  状态持久化、API Key 的三级降级写入、设置窗口行为、合成器按 Key 即时切换、界面布局回归，
  以及 Release note 提取
- **工程化**：解决方案文件、中央包管理、CI（编译 + 测试）与发版工作流（两种包 + 从 CHANGELOG 截取 Release note）
- **界面回归测试**：用 Avalonia.Headless + Skia 真实渲染窗口并截图（`artifacts/ui/`），
  同时断言「子元素不得溢出父容器」「窗口高度足够容纳内容」——布局溢出是静默故障，
  人眼很容易漏看，只有断言才抓得住
- **窗口固定/取消固定**：一键让小条沉到其它窗口下面
- **点击穿透**：`WS_EX_TRANSPARENT` 让鼠标直接操作小条后面的窗口；开启后只能从托盘菜单切回
- **托盘图标与菜单**：显示/隐藏窗口、切换点击穿透、退出
- 一次性原型（`prototype/`）与两份实测结论文档（`docs/oopz-integration.md`、`docs/tts-api-notes.md`）

### Changed

- 界面标识用鲸鱼 emoji 替代模板自带的 Avalonia 图标；正式 logo 待定
- 测试工程从 `xunit.v3 4.0.0` 降到 `3.2.2`，与 `Avalonia.Headless.XUnit` 依赖的
  `extensibility.core 3.2.2` 对齐，避免适配器跨大版本

### Fixed

- **小条右侧按钮被挤出窗口**：原用 `DockPanel`，其填充子项先占空间，空间不足时右对齐的一组
  会溢出到窗口外，表现为「只看得见一个播放按钮」。改成 `Grid(Auto,*,Auto)` 显式分列
- **状态行文字互相压盖**：把「会话状态 + 提示 + 会话汇总」拆成两行两列，
  长文本在星号列内截断
- **停止图标不显示**：`Icon="Stop"` 配 `IconSize="Size12"` 渲染不出字形（枚举名存在，
  是该尺寸字体缺字形）。停止按钮本来就该是方块，改为绘制，不再依赖图标字体
- **窗口无法拖动**：拖动手势只挂在几乎被输入框占满的小条上，实际只剩 26px 的 logo 可拖。
  状态区改为可命中并挂上同一手势，多出一整片拖动面
- **本地数据写不进去**（保存 API Key 报 `Access to the path ...apikey.bin.tmp is denied`）：
  改为按顺序探测候选目录并取第一个真正可写者；API Key 写入再加「随机临时文件名 / 直接写目标 /
  换兜底路径」三级降级；全部失败时错误里列出每条路径的具体原因
- **目录探测误判**：原先连「删除探针文件」失败也算目录不可用，而 Windows 上刚写完的文件
  偶尔删不掉（杀毒扫描、索引器持有句柄），会把好目录判死。现在清理失败只记日志
- **关闭程序时误记花费**：`Dispose()` 取消在飞请求会被取消分支当成「被新请求顶掉」，
  从而多记一条历史和一个费用。现在已释放状态下直接返回
- `.gitignore` 里未锚定的 `cache/` 会把源码目录 `src/WhaleSong/Cache` 一起忽略，
  导致缓存实现没进提交（Windows 上 Git 默认大小写不敏感）。改为锚定的 `/cache/`，
  并对全部源码文件跑了一遍 `git check-ignore` 确认没有其它误伤

### Known limitations

- **仅支持 Windows**：音频栈依赖 WASAPI
- **首音延迟约 2.3 秒**：整段同步合成，实测 75 计费字符返回 8.24 秒音频、耗时 2,260 ms（样本量 n=1）
- 不支持调节语速，也不支持中断后续传；「停止」只丢弃本地缓冲，服务端已计费的部分不退
- 接收方看不出你在播报（OOPZ 没有伴奏标识）
- 界面只有深色主题

### Notes

- Windows 专用：WASAPI 与 `MMDevice` 均为 `SupportedOSPlatform("windows")`，
  由 `AssemblyInfo.cs` 在程序集级别声明
- 原型不接 DeepSeek API、不产生费用，播放的是合成提示音
