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
- **窗口宽度可拉伸**：右边缘一条 6px 的透明握把，拖动改宽度，范围 640~1600，
  松手时落盘、跨重启保留（无边框窗口没有系统缩放手柄，只能自己画）。高度仍由内容决定
- **关闭按钮**：无边框窗口没有系统标题栏的关闭键，在最右侧画了一个（关闭主窗即退出应用）
- **单元测试**：102 个测试，覆盖计费规则、缓存键规范化、LRU 淘汰、缓存降级、播报编排、排序规则、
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

- **置顶按钮的文案明确化**：原先提示写「固定窗口在最前 / 取消固定」，容易被理解成
  「固定后不能拖动」。该按钮实际控制的是 `Topmost`（是否始终在最上层），与拖动无关。
  提示改为「置顶 / 取消置顶（是否始终在最上层；不影响拖动）」，README 同步修改；
  并补了回归测试确认 `IsWindowPinned` ↔ `Window.Topmost` 绑定正确
- **历史列表改成「说过的话」清单**（用户要求）：不再显示时间戳、字数与单次费用
  （那属于调用流水账，不放在这里）；同一句 + 同一音色**只保留最新一条**，
  存储读取、保存与展示三处都去重；每行都可以点正文**填回输入框并切回当时音色**，
  播放按钮对每行都可用（之前只给置顶行）；置顶行为不变
- 界面标识用鲸鱼 emoji 替代模板自带的 Avalonia 图标；正式 logo 待定
- 测试工程从 `xunit.v3 4.0.0` 降到 `3.2.2`，与 `Avalonia.Headless.XUnit` 依赖的
  `extensibility.core 3.2.2` 对齐，避免适配器跨大版本

### Fixed

- **历史行的重放图标不显示**：`Icon="Play"` + `IconSize="Size10"` 渲染不出字形
  （与顶栏 `Stop` 在 `Size12` 是同一类问题）。改成 `Size16`，截图确认已显示
- **音色下拉框点不开（用户实测）**：窗口拖动处理器按 `e.Source` 的**类型名**做白名单
  （`ComboBox` 等），但点下拉框时 `Source` 其实是它内部的 `TextBlock`，匹配不到 → 走了
  `BeginMoveDrag` → 点击被吞。改为沿视觉树向上找，只要祖先里有交互控件（TextBox / ComboBox /
  ToggleButton / Button / Slider / ScrollBar）就放行
- **Release 构建启动即挂起、约 25 秒后栈溢出（0xC00000FD）**：
  `Program.Main` 注册的 `FirstChanceException` 钩子会调 `StartupLog.Write`，而
  `StartupLog` 的静态初始化（`LogPath = ResolvePath()`）会去探测 `%LOCALAPPDATA%` 并抛出
  `UnauthorizedAccessException`。该异常虽被 catch，但 `FirstChanceException` 在 catch **之前**触发，
  此时 `LogPath` 尚未赋值（null），`File.AppendAllText(null, …)` 又抛异常 → 再次触发钩子 →
  无限递归直至栈溢出。Debug 的旧路径不探测目录、不抛异常，所以从未暴露。
  修法：给 `StartupLog.Write` 加同线程重入保护，并让 `ResolvePath` 在不可写时回退到
  exe 目录 / `%TEMP%` 而不是静默失败（顺带解决 Release 出事时一个日志字节都没有的问题）
- **配好 API Key 后仍然播占位音（用户实测报障）**：缓存键里缺「合成器身份」这一维。
  没配 Key 时用占位音说过一句，占位音就进了缓存；配好 Key 之后同一句命中缓存，放出来还是占位音。
  实测时间线：06:42:15 写入 `"111"` 的 40320 字节 PCM（正是占位音对 3 个字的时长 0.84 秒），
  06:42:45 才保存 Key，之后两次 `"111"` 都命中了那条。修法：`ITtsClient` 新增 `CacheIdentity`
  并计入缓存键，`FallbackTtsClient` 跟随当前实现，配好 Key 的瞬间就换键
- **占位音被按真实价格记账**：占位音根本不调接口，却记了 `cost=0.00045`。
  新增 `ITtsClient.IncursCost`，只对真实接口计价；置顶重放的确认文案也区分有无费用
- **小条上只有鲸鱼图标能拖**：`BarGrid` 没设背景，空白处不可命中；状态行虽可拖但没有光标提示。
  给小条加 `Background="Transparent"`、给两处拖动面加 `SizeAll` 光标与提示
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
