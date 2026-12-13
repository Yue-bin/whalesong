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
- **单元测试**：74 个测试，覆盖计费规则、缓存键规范化、LRU 淘汰、缓存降级、播报编排、排序规则、
  状态持久化、合成器按 Key 即时切换，以及 Release note 提取
- **工程化**：解决方案文件、中央包管理、CI（编译 + 测试）与发版工作流（两种包 + 从 CHANGELOG 截取 Release note）
- 一次性原型（`prototype/`）与两份实测结论文档（`docs/oopz-integration.md`、`docs/tts-api-notes.md`）

### Changed

- 界面标识用鲸鱼 emoji 替代模板自带的 Avalonia 图标；正式 logo 待定

### Fixed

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
