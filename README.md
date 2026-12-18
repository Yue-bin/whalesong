<p align="center">
  <img src="docs/logo.svg" alt="WhaleSong 鲸歌 logo" width="260">
</p>

<h1 align="center">WhaleSong 鲸歌</h1>

用打字代替开麦。输入一句话，让它替你说出来——频道里的人听到的是你的声音，而你的麦克风始终是关着的。

技术上它只是**一个把文字变成声音、播到系统默认输出设备的小工具**。之所以在语音聊天里能用，是因为 OOPZ 这类软件自带「按进程采集音频」的能力：你只需要在它的音源列表里选中 WhaleSong。

> 本项目与 OOPZ 无任何关联，不使用它的任何私有接口，也不修改它的任何数据。
> 它只是恰好是一个「会出声的普通程序」。

---

## 它怎么工作

```
文字 → DeepSeek TTS（返回 24kHz / 16-bit / 单声道 PCM）
     → WhaleSong 播到系统默认输出设备
     → 在 OOPZ 的「伴奏来源 → 更多音源」里选中 WhaleSong
     → OOPZ 采集本进程音频并混进你的语音上行
     → 频道里其他人听到
```

**不需要虚拟声卡，不需要装驱动，也不需要额外的监听方案。** 声音播到你的默认设备上，
所以你自己也听得到（等于自带监听），同时 OOPZ 抓到的是同一路音频。

自动化实测细节、五条验证结论与被排除的方案，见 [`docs/oopz-integration.md`](docs/oopz-integration.md)。
接口事实与实测延迟、单价见 [`docs/tts-api-notes.md`](docs/tts-api-notes.md)。

---

## 功能

- **置顶小条**：无边框、可拖动；置顶按钮控制是否始终在最上层（不影响拖动），可一键取消置顶让它沉到其它窗口下面；右边缘可拖宽，宽度跨重启保留
- **首启引导条**：第一次启动且没配 Key 时，主窗口里直接出现一条蓝色引导条，粘贴 DeepSeek API Key 保存即可开始
  （也可以点「跳过」先用本地占位音，之后在设置里补；填过或跳过之后不再出现）
- **缓存**：同一句话同一音色第二次说**不花钱**；命中时右下角本次计费显示 ¥0.0000
- **计费**：面板右下角只有一个字段 —— 发之前按当前输入显示预估（`本次 ≈¥x.xxxx`），
  发完显示本次实际（`本次 ¥x.xxxx`，缓存命中为 0）；按官方规则（汉字算 2 个字符）估算，
  默认折扣价、可在设置里切刊例价
- **重新生成**：顶栏的圆形箭头按钮忽略缓存重新合成当前文本（会覆盖同键缓存）
- **历史与置顶**：说过的话可翻、可置顶、可删除（二次确认）；点一行正文把它**填回输入框**
  （并切回当时的音色），行内播放按钮可直接重放；同一句同一音色只留一条，
  不记流水账（不显示时间/字数/费用）；置顶的重放命中缓存则免费，缓存失效先弹确认
- **两个音色**：海星（女声）/ 暗潮（男声），每条消息可独立选择
- **API Key 加密**：用 Windows DPAPI 存在本机，明文不落盘

---

## 环境要求

- **Windows 10 19044（21H2）及以上，或 Windows 11**
  （低于 19044 时 OOPZ 不支持捕获程序音频，这条路走不通）
- 运行 .NET 10 运行时（Microsoft.NETCore.App 10，x64）：
  用 NSIS 安装器安装时会自动检测，缺了可以打开官方安装向导（需要一次管理员权限），或选择跳过；
  也可以下载 self-contained 单文件包，无需装运行时

## 使用

1. 启动 WhaleSong：首次运行会在主窗口里出现一条引导条，粘贴 DeepSeek API Key 点「保存」
   （没有 Key 时可点「跳过」，先用本地占位音）
2. 也可以点齿轮打开设置窗口，改 Key、计价口径、默认音色，或点「试听一句」确认能出声
   （走真实链路：会命中缓存或产生一次很小的费用）
3. 进 OOPZ 语音频道 → 右上角「播放伴奏」→「伴奏来源」→「更多音源」→ 选中 **WhaleSong**
4. 回到 WhaleSong，输入一句话，按 Enter

### 用安装器安装（可选）

Release 页还会提供一个 `WhaleSong-vX.Y.Z-win-x64-setup.exe`（NSIS）：

- 每用户安装到 `%LOCALAPPDATA%\Programs\WhaleSong`，不需要管理员权限
- 创建开始菜单快捷方式；「桌面快捷方式」在组件页里可选；完成页可勾选「立即运行 WhaleSong」
- 在「设置 → 应用 → 已安装的应用」里登记卸载项，卸载同样不需要管理员权限
- 安装向导包含 MIT 许可页；`LICENSE.txt` 随两个 zip 与安装目录一起分发
- 安装包是 framework-dependent 小构建（压缩后约 11 MB），安装时会以官方安装器维护的注册表登记为准、
  再以默认安装路径兜底检测 .NET 10 运行时（Microsoft.NETCore.App 10，x64）：
  缺了可以在向导里选择打开微软官方安装向导安装（在微软向导里点安装时需管理员权限），
  也可以跳过——跳过会明确提示 WhaleSong 在自行装好运行时之前无法启动
- **未签名**：安装包与程序都没有代码签名，首次运行时 SmartScreen 会提示「未知发布者」，这是预期行为；
  以后项目有知名度了再考虑申请 SignPath Foundation 的免费开源签名
- 卸载保留 `%LOCALAPPDATA%\WhaleSong` 里的 API Key、历史与缓存，需要彻底清除请手动删目录

### ⚠️ 每次启动都要重选一次音源

实测结论：**OOPZ 不记住「更多音源」的选择**，WhaleSong 每次重启后都要重新选一次。
不选的表现就是「没声音」。（这条以前写在主界面状态条上，现已移到这里：面板空间留给了更常用的东西。）

### 没声音时的排查顺序

1. 看 WhaleSong 状态条：音频会话是不是活的、合成器显示的是哪一个
2. 确认 OOPZ 里选的是 WhaleSong，而不是「全部音源」
   （「全部音源」会把系统里所有声音一起播给频道，别选它）
3. 调大 WhaleSong 的输出音量
4. **以管理员模式启动 OOPZ**（官方建议）
5. 确认 Windows 版本 ≥ 19044

### 图标与 logo

- `docs/logo-source.svg`：矢量源文件（786×786，单 path + 线性渐变，透明底）
- `docs/logo.svg`：README 顶部展示的版本（与源文件相同，只把 viewBox 裁到鲸鱼本体，任何尺寸都清晰）
- `src/WhaleSong/Assets/logo.png`：界面内小条左边的小鲸鱼（130×64，由 SVG 渲染后裁切+alpha 增益）
- `src/WhaleSong/Assets/logo.ico`：16–256 多尺寸图标，用于窗口图标、exe 图标与安装器图标
  （同一张源图生成：裁切透明边距后按尺寸做 alpha 增益，小尺寸下线稿不至于细到看不见）

---

## 费用

官方定价：**每 10,000 计费字符 3 元**，限时折扣 1.5 元。
计费字符的算法很关键：**一个汉字算 2 个字符**，英文字母、数字、空格算 1 个。

| 场景 | 计费字符 | 折扣价 | 刊例价 |
|---|---|---|---|
| 一个汉字 | 2 | ¥0.0003 | ¥0.0006 |
| 20 个汉字的短句 | 40 | ¥0.006 | ¥0.012 |
| 100 个汉字的一段话 | 200 | ¥0.03 | ¥0.06 |

- 界面上的估算**按原文**计算。服务端有一个 `filter_markdown` 参数（默认开启）会在朗读前去掉 Markdown，
  但官方没有说明计费发生在过滤前还是过滤后，所以估算结果**系统性偏高**，不会低估。
- 单次请求上限 **10,000 计费字符**（约 5,000 汉字），超出会被本地直接拒绝，不做自动分段。
- 缓存命中不产生任何费用。

---

## 已知限制

- **仅支持 Windows**：音频栈依赖 WASAPI
- **首音延迟约 2.3 秒**：用的是整段同步合成（实测 75 计费字符的句子返回 8.24 秒音频、耗时 2,260 ms）。
  要更快就得上 WebSocket 流式接口，那是另一轮工作
- **不支持调节语速**，也**不支持中断后续传**——「停止」只是丢弃本地缓冲，服务端已计费的部分不退
- **音质天花板是「语音」**：OOPZ 频道默认 64 kbps，别期待 Hi-Fi
- **接收方看不出你在播报**：OOPZ 没有「正在说话」绿点，也没有伴奏标识
- 界面目前只有深色主题

---

## 数据存在哪

默认在 `%LOCALAPPDATA%\WhaleSong\`。若该位置**不可写**（受限账户、组策略重定向、
只读配置目录等），会按顺序自动退到下一个：

```
%LOCALAPPDATA%\WhaleSong  ->  %APPDATA%\WhaleSong  ->  exe 同目录\data  ->  %TEMP%\WhaleSong
```

启动日志（`startup.log`）里会写明最终用了哪个目录。

| 文件 | 内容 | 说明 |
|---|---|---|
| `apikey.bin` | API Key | DPAPI 加密，只有本机本账户能解开；换机器要重填 |
| `cache\*.pcm` + `index.json` | 音频缓存 | 上限 200 MB，按 LRU 淘汰；删掉只是下次要重新花钱 |
| `state.json` | 历史、置顶、设置 | 可手工删；首次运行引导标记也存在这里 |

缓存与状态文件的读写都是**故障软降级**的：目录不可写时只影响加速，不打断播报。
API Key 的写入额外有多级降级（临时文件失败就直接写目标文件，首选路径失败就换兜底路径），
全部失败时才会报错，且错误里会列出每条路径的具体原因。

---

## 从源码构建

```powershell
git clone https://github.com/Yue-bin/whalesong.git
cd whalesong
dotnet build WhaleSong.sln -c Release
```

跑起来：

```powershell
dotnet run --project src/WhaleSong/WhaleSong.csproj
```

跑测试：

```powershell
dotnet run --project tests/WhaleSong.Tests/WhaleSong.Tests.csproj
```

测试工程是 xunit v3 的可执行程序（Microsoft.Testing.Platform 进程内运行），
不用 `dotnet test`——它不经过 VSTest 的 testhost。

### 目录结构

| 路径 | 内容 |
|---|---|
| `src/WhaleSong/` | 主程序 |
| `src/WhaleSong/Audio/` | WASAPI 播放层 |
| `src/WhaleSong/Tts/` | TTS 客户端与计费估算 |
| `src/WhaleSong/Cache/` | 磁盘 LRU 缓存 |
| `src/WhaleSong/Views/` | 窗口（MainWindow / SettingsWindow / ConfirmSpeakWindow） |
| `src/WhaleSong/Themes/` | 共享深色调色板（DarkPalette.axaml） |
| `src/WhaleSong/Speech/` | 播报编排（查缓存 → 合成 → 写缓存 → 播放） |
| `src/WhaleSong/Persistence/` | 历史与置顶的持久化 |
| `src/WhaleSong/Security/` | API Key 的 DPAPI 存储 |
| `tests/WhaleSong.Tests/` | 单元测试 |
| `installer/whalesong.nsi` | NSIS 安装脚本 |
| `tools/TtsSmokeTest/` | 手工冒烟测试（会真实花费，不进 CI） |
| `tools/extract-release-notes.ps1` | 从 CHANGELOG 截取 Release note |
| `tools/build-installer.ps1` | 用 makensis 构建 NSIS 安装包（发布工作流调用） |

### 发版

版本号遵循[语义化版本](https://semver.org/lang/zh-CN/)，提交信息遵循
[约定式提交](https://www.conventionalcommits.org/zh-hans/v1.0.0/)。

发版流程：先在 `CHANGELOG.md` 顶部写好 `## [x.y.z]` 小节，再打 `vx.y.z` 的 tag。
CI 会自动跑测试、编译两种 zip 包与 NSIS 安装器、并**从 CHANGELOG 截取该版本的 Release note**——
不再手写第二份。

GitHub Actions 工作流：

- `ci.yml`：每次 push / PR 在 `windows-latest` 上还原、Release 编译、跑全部测试
- `release.yml`：推 `v*` tag（或手动触发）后跑测试、发布两种 zip 与 NSIS 安装器、创建 GitHub Release
  （安装 NSIS 用 `choco install nsis -y`；windows-2025 镜像不保证预装 NSIS）

---

## 许可

[MIT](LICENSE) © 2026 Yue-bin
