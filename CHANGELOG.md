# Changelog

本项目的所有重要变更都记录在此文件。

- 格式遵循 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)
- 版本号遵循 [语义化版本](https://semver.org/lang/zh-CN/)
- 提交信息遵循 [约定式提交](https://www.conventionalcommits.org/zh-hans/v1.0.0/)

## 发版约定

**每个版本的 Release note 直接取自本文件对应的小节。**

发布 `vX.Y.Z` 时，`## [X.Y.Z]` 到下一个二级标题之间的全部内容即为该版本的 Release note，
由 CI 自动截取，不再手写第二份。因此：

- 新增版本时**先**在本文件顶部插入 `## [X.Y.Z] - YYYY-MM-DD` 小节
- 小节内的条目不写「见 #123」这类需要上下文才能懂的话，要让看 Release 页的人直接看明白
- `## [Unreleased]` 存放尚未发版的变更，发版时整块移动并补上日期

---

## [Unreleased]

### Added

- 正式工程骨架（`src/WhaleSong`）：由官方 `dotnet new avalonia.mvvm` 模板生成后升级到
  Avalonia 12.2.1 + `Fluent2Theme`，并用 `Directory.Packages.props` 做中央包管理
- 基于 NAudio 3.3.0 WASAPI 共享模式的播放层：24kHz / 16-bit / 单声道，
  用 `BufferedWaveProvider.ReadFully` 维持常驻渲染会话
- DeepSeek TTS 计费字符与费用估算，按官方规则「汉字算 2 个字符」计算
- 置顶无边框小条 + 可展开历史侧栏的界面骨架，图标使用 FluentIcons
- 一次性原型（`prototype/`）与实测结论文档（`docs/oopz-integration.md`）：
  验证了「不需要虚拟声卡即可让 OOPZ 采集本程序音频」这一架构前提
- 手工冒烟测试（`tools/TtsSmokeTest`）：校验计费字符规则、真实合成并写出可试听的 WAV、
  校验错误码映射。它会真实花费，因此不进 CI
- 接口实测数据文档（`docs/tts-api-notes.md`）：首音延迟 2,260 ms（75 计费字符 / 8.24 秒音频）、
  单汉字成本 ¥0.0003（折扣价）、401 的实际响应结构

### Known limitations

- 没有缓存、没有 API Key 的录入界面（当前需环境变量或手工放置加密文件）、没有首启引导
- 首音延迟未做多文本长度的统计，只有一个样本（n=1）
- 应用图标仍是模板自带的 Avalonia logo
- 历史记录与置顶功能尚未实现（设计已确定，见提交记录）

### Notes

- Windows 专用：WASAPI 与 `MMDevice` 均为 `SupportedOSPlatform("windows")`，
  由 `AssemblyInfo.cs` 在程序集级别声明
- 原型不接 DeepSeek API、不产生费用，播放的是合成提示音
