# WhaleSong 原型（一次性 / THROWAWAY）

这个目录**不是**正式实现。它只回答两个问题：

1. 「置顶小条 + 可展开历史侧栏」这个形态，实际摆屏幕上顺不顺手？
2. OOPZ 的「更多音源」**到底能不能把本进程的声音传给频道里其他人**？

第 2 条是整个项目的地基。它不成立，后面的 TTS、缓存、计费全都白做。

---

## 它现在会做什么

- 启动时**立刻**建立一个活动的 WASAPI 渲染会话（播静音），因为 OOPZ 的「更多音源」是从**活动音频会话**里枚举进程的，从没出过声的进程根本不会出现在列表里
- 输入框按 Enter（或点 ▶）→ 播放一段**提示音**，不是真 TTS
- 提示音时长与「计费字符数」正相关，便于判断链路是否真的在播
- 实时显示：计费字符数、单次预估、本次会话累计
- ⏹ 立即打断（只清本地缓冲；远端若已计费不退）
- ▾ 展开历史（时间 / 内容 / 音色 / 字符数 / 费用）

**没有**接 DeepSeek API，所以**不花钱**；没有缓存；没有持久化。

---

## 怎么跑

```powershell
dotnet run --project prototype/WhaleSongPrototype/WhaleSongPrototype.csproj
```

进程名是 `WhaleSongPrototype` —— 这就是 OOPZ「更多音源」列表里显示的名字，故意起得一眼能认出来。

启动日志写在 `bin/Debug/net10.0-windows/startup.log`，出问题先看它。

### 已实测通过（本机 2026-12-14）

```
WasapiPlayer.Play() 返回，PlaybackState=Playing，源格式=16 bit PCM: 24000Hz 1 channels
MainWindow.Opened —— 窗口已显示
音频就绪，设备=[扬声器 (EDIFIER W820NB 双金标版)]
```

结论：**在 DSH 沙箱内即可正常运行，无需提权**。窗口、WASAPI、24kHz 单声道渲染全部正常。

---

## 验证 OOPZ 采集（关键）

前置条件（官方帮助中心，<https://help.oopz.cn/42f9/54e2>）：

- Windows **10 19044+**（Win11 无碍）—— 低于此版本 OOPZ 不支持捕获程序声音
- 若没声音，官方三步：调大程序音量 → **以管理员模式启动 OOPZ** → 确认系统版本

步骤：

1. 先跑起来，让窗口出现
2. 进 OOPZ 语音频道
3. 右上角 **「播放伴奏」** → 「伴奏来源」→ **「更多音源」**
4. 看列表里有没有 **WhaleSongPrototype**
5. 选中它，然后在 WhaleSong 里按 Enter 播一段
6. **问频道里的人听不听得到**

### 需要回报的 5 件事

| # | 问题 | 为什么重要 |
|---|---|---|
| A | 列表里出不出现 `WhaleSongPrototype`？ | 决定「常驻静音流」这一招是否必需且有效 |
| B | 完全停掉 App 再重开，OOPZ 里还要不要重新选一次？ | 决定冷启动流程是「一键」还是「每次引导」 |
| C | 别人听得到吗？**你自己**同时也听得到吗？ | 决定监听是否真的免费（这条路线的最大好处） |
| D | 把「伴奏音量」滑块拉到 0，**别人**那边还听得到吗？ | 判断该滑块是本地监听音量还是远端音量 |
| E | OOPZ 里你有「正在说话」的绿点高亮吗？ | 决定要不要自己做「我在播报」的状态提示 |

---

## 已知的坑

### 1. 蓝牙耳机会切到免提模式

本机默认输出是 EDIFIER W820NB（蓝牙）。OOPZ 一旦占用麦克风，耳机会从 A2DP 切到
**HFP（免提通话）**，Windows 默认设备随之换成另一个端点，采样率掉到 8/16kHz。

我们用 `WithDefaultDeviceStreamRouting()` 会跟着这个切换走，所以可能出现音质突变或短暂中断。
测试时建议**换有线耳机/音箱**，把这个问题单独隔离出来看。

### 2. 别选「全部音源」

那会把系统里所有声音（微信提示音、游戏声）一起播给整个频道。已有用户踩过这个坑。

### 3. 音质天花板是「语音」

频道语音码率默认 **64 kbps**，可选 16/64/128/192。TTS 够用，但别期待 Hi-Fi。

### 4. NAudio 3.x 的 `Build()` vs `BuildAsync()`

`WasapiPlayerBuilder.WithDefaultDeviceStreamRouting()`（跟随系统默认设备）是**异步激活**的。
用同步的 `Build()` 会直接抛：

```
System.InvalidOperationException: Automatic stream routing is activated asynchronously
  — call BuildAsync() instead of Build().
```

必须 `await builder.BuildAsync()`。另外 `BufferedWaveProvider.BufferDuration` 在 3.x 已改为
构造函数参数、只读；`WasapiOut` 已标记过时（推荐 `WasapiPlayerBuilder`）；
`NAudio.Wave` 程序集在 3.x 已不存在（类型拆到 `NAudio.Wasapi` / `NAudio.Core`）。

---

## 与正式实现的差距

- 没有真实 TTS，提示音 ≠ 人声，对「远端听感」的评估有限
- 「还在说话」靠轮询 `BufferedDuration` 判断，正式版应该用播放器回调
- 没有缓存、没有 API Key、没有真实的请求取消逻辑
- 历史只在内存里，关掉就没了
- 音色只影响记录，不影响声音（因为没接真 TTS）

验证完这两个问题后，这个目录就该删掉，结论写进正式实现的 issue。
