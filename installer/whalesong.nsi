# -*- coding: utf-8 -*-
;
; WhaleSong NSIS 安装器
;
; 设计要点：
;   - 每用户安装、无需管理员：装到 %LOCALAPPDATA%\Programs\WhaleSong，卸载项写 HKCU，卸载也不需要管理员
;   - 开始菜单快捷方式必有；桌面快捷方式作为可选组件（Components 页勾选）
;   - 安装包是基于 framework-dependent 的小构建（压缩后约十几 MB），但会检测
;     .NET 10 运行时（Microsoft.NETCore.App x64，注意不是 WindowsDesktop 运行时）：
;       · 已有 → 直接装
;       · 缺了 → 弹一页让用户选：打开微软官方安装向导安装（在向导里点安装时由它自己请求管理员权限），
;                或者跳过（会明确提示「不装的话 WhaleSong 无法启动」）
;   - 检测以官方安装器维护的注册表登记为准，再以默认安装路径兜底：
;       32 位安装器默认视图下，HKLM\SOFTWARE\dotnet\Setup\InstalledVersions\x64\
;       sharedfx\Microsoft.NETCore.App 下每个已装版本是一个值名（如 10.0.0 = 1）
;   - 许可页展示 MIT 许可；发布目录里的 LICENSE.txt 也会随文件一起装进安装目录
;   - 完成页带「立即运行 WhaleSong」勾选
;   - 卸载保留 %LOCALAPPDATA%\WhaleSong 里的用户数据（API Key、历史、缓存）
;   - 构建：tools/build-installer.ps1（release.yml 里调用），不要直接改这里传的宏
;
; 可用宏（由构建脚本传入）：
;   VERSION      发版号，如 0.1.0
;   VI_VERSION   Windows 版本资源用的四段数字，如 0.1.0.0
;   PUBLISH_DIR  framework-dependent 发布目录（已去掉 *.pdb，含 LICENSE.txt）
;   LICENSE_FILE 许可页用的 LICENSE 文本（CRLF）
;   ICON         图标 .ico 路径
;   OUTFILE      输出安装包路径
;
; 仅测试构建：定义 WHALESONG_TEST_FORCE_RUNTIME_MISSING 后，检测一律按「缺少运行时」处理，
; 且静默安装也会自动走下载并打开官方安装器的分支（用于本地验证缺运行时路径，发版绝不定义）

Unicode True
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "nsDialogs.nsh"
!include "x64.nsh"

!ifndef VERSION
  !define VERSION "0.0.0"
!endif
!ifndef VI_VERSION
  !define VI_VERSION "0.0.0.0"
!endif
!ifndef PUBLISH_DIR
  !define PUBLISH_DIR "..\publish\frameworkdependent"
!endif
!ifndef LICENSE_FILE
  !define LICENSE_FILE "..\LICENSE"
!endif
!ifndef ICON
  !define ICON "..\src\WhaleSong\Assets\logo.ico"
!endif
!ifndef OUTFILE
  !define OUTFILE "WhaleSong-setup.exe"
!endif

!define APP_NAME "WhaleSong"
!define APP_EXE "WhaleSong.exe"
!define PUBLISHER "Yue-bin"
!define REPO_URL "https://github.com/Yue-bin/whalesong"
!define DOTNET_DOWNLOAD_URL "https://dotnet.microsoft.com/download/dotnet/10.0"
!define DOTNET_RUNTIME_URL "https://aka.ms/dotnet/10.0/dotnet-runtime-win-x64.exe"
!define UNINSTALL_SUBKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_NAME}"
!define APP_REGKEY "Software\${APP_NAME}"

Name "${APP_NAME}"
OutFile "${OUTFILE}"
BrandingText "${APP_NAME} ${VERSION}"
Icon "${ICON}"
UninstallIcon "${ICON}"

; 每用户安装：不请求管理员；只有「安装 .NET 运行时」那一步在真正安装时由官方安装器自己请求提权
RequestExecutionLevel User
; 留空，让 /D= 和 InstallDirRegKey 生效；默认值在 .onInit 里给
InstallDir ""
InstallDirRegKey HKCU "${APP_REGKEY}" "InstallDir"

SetCompressor /SOLID lzma

VIProductVersion "${VI_VERSION}"
VIAddVersionKey "ProductName" "${APP_NAME}"
VIAddVersionKey "FileDescription" "WhaleSong 安装程序"
VIAddVersionKey "CompanyName" "${PUBLISHER}"
VIAddVersionKey "LegalCopyright" "MIT License © 2026 ${PUBLISHER}"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "OriginalFilename" "WhaleSong-${VERSION}-win-x64-setup.exe"

; ---------------- MUI 页面 ----------------
!define MUI_ABORTWARNING
!define MUI_ICON "${ICON}"
!define MUI_UNICON "${ICON}"
!define MUI_COMPONENTSPAGE_NODESC
!define MUI_WELCOMEPAGE_TITLE "安装 ${APP_NAME} ${VERSION}"
!define MUI_WELCOMEPAGE_TEXT "WhaleSong 鲸歌：用打字代替开麦。$\r$\n$\r$\n它会把你输入的文字用 DeepSeek TTS 说出来，从系统默认输出设备播放；在 OOPZ 里把 WhaleSong 选为音源即可。$\r$\n$\r$\n安装到当前用户目录（不需要管理员权限），可随时从「应用与功能」或开始菜单卸载。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "立即运行 ${APP_NAME}"
!define MUI_FINISHPAGE_LINK "${APP_NAME} 项目主页（GitHub）"
!define MUI_FINISHPAGE_LINK_LOCATION "${REPO_URL}"
!define MUI_UNCONFIRMPAGE_TEXT_TOP "将从当前用户卸载 ${APP_NAME}。$\r$\n$\r$\n用户数据（%LOCALAPPDATA%\WhaleSong 里的 API Key、历史与缓存）会保留；如果要彻底清除，请手动删除该目录。"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "${LICENSE_FILE}"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
Page custom RuntimePageShow RuntimePageLeave
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "SimpChinese"

; ---------------- 变量 ----------------
Var RuntimeFound
Var RuntimeCheckbox
Var RuntimeDialog
Var RuntimeInstallWanted

; ---------------- 运行时检测 ----------------
; WhaleSong 是 x64，只依赖 Microsoft.NETCore.App 10（不是 WindowsDesktop 运行时）。
;
; 判定顺序（社区做法：以官方安装器维护的注册表登记为准，而不是只看文件）：
;   1) 32 位安装器默认读取 32 位注册表视图，官方安装器把已装运行时登记在
;      HKLM\SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.NETCore.App
;      下，每个版本是一个值名（DWORD 1）。只要出现 10.* 就认为已装（10.0.x 之间可滚动升级）。
;   2) 兜底：查 %ProgramFiles64%\dotnet\shared\Microsoft.NETCore.App\10.* 目录，
;      应对没走官方安装器、只落了文件的环境。
Function CheckDotNet10
  StrCpy $RuntimeFound 0

!ifdef WHALESONG_TEST_FORCE_RUNTIME_MISSING
  DetailPrint "TEST: 强制按缺少 .NET 10 运行时处理"
  Return
!endif

  ; 1) 官方安装器登记的版本（枚举注册表值名）
  StrCpy $0 0
  dotnet_reg_loop:
    EnumRegValue $1 HKLM "SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.NETCore.App" $0
    StrCmp $1 "" dotnet_reg_done
    StrCpy $2 $1 3
    StrCmp $2 "10." dotnet_found
    IntOp $0 $0 + 1
    Goto dotnet_reg_loop
  dotnet_reg_done:

  ; 2) 默认安装路径兜底
  FindFirst $0 $1 "$PROGRAMFILES64\dotnet\shared\Microsoft.NETCore.App\10.*"
  FindClose $0
  StrCmp $1 "" dotnet_not_found
  dotnet_found:
    StrCpy $RuntimeFound 1
  dotnet_not_found:
FunctionEnd

Function .onInit
  SetShellVarContext current
  StrCpy $RuntimeInstallWanted 0
!ifdef WHALESONG_TEST_FORCE_RUNTIME_MISSING
  ; 测试构建：静默安装没有自定义页，手动让安装段走「安装运行时」分支
  StrCpy $RuntimeInstallWanted 1
!endif

  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "${APP_NAME} 目前只提供 64 位 Windows 版本，无法在这台 32 位系统上安装。" /SD IDOK
    Abort
  ${EndIf}

  ${If} $INSTDIR == ""
    StrCpy $INSTDIR "$LOCALAPPDATA\Programs\${APP_NAME}"
  ${EndIf}
FunctionEnd

; ---------------- 运行环境页 ----------------
; 已经装好 .NET 10 运行时就直接跳过这一页（Abort 在页面显示函数里等于跳过该页）。
Function RuntimePageShow
  Call CheckDotNet10
  ${If} $RuntimeFound == 1
    Abort
  ${EndIf}

  nsDialogs::Create 1018
  Pop $RuntimeDialog
  ${If} $RuntimeDialog == error
    Abort
  ${EndIf}

  ${NSD_CreateLabel} 0 0 100% 20u "未检测到 .NET 10 运行时。"
  Pop $0
  ${NSD_CreateLabel} 0 12u 100% 30u "这个安装包是「小构建」：程序本身不含 .NET 运行时（这样安装包小很多），需要 Microsoft .NET Runtime 10（x64，约 30 MB）才能运行。"
  Pop $0
  ${NSD_CreateCheckbox} 0 46u 100% 12u "现在打开微软官方安装向导安装 .NET 10 运行时（安装时需管理员权限）"
  Pop $RuntimeCheckbox
  ${NSD_Check} $RuntimeCheckbox
  ${NSD_CreateLabel} 14u 62u 100% 40u "取消勾选 = 跳过：WhaleSong 仍然会安装，但在你自行安装 .NET 10 运行时之前无法启动。$\r$\n下载地址：${DOTNET_DOWNLOAD_URL}"
  Pop $0
  nsDialogs::Show
FunctionEnd

Function RuntimePageLeave
  ${NSD_GetState} $RuntimeCheckbox $0
  ${If} $0 != 0
    StrCpy $RuntimeInstallWanted 1
  ${Else}
    StrCpy $RuntimeInstallWanted 0
  ${EndIf}
FunctionEnd

; ---------------- 下载并打开 .NET 运行时安装向导 ----------------
Function InstallDotNetRuntime
  StrCpy $2 "$PLUGINSDIR\dotnet-runtime-10-win-x64.exe"

  DetailPrint "正在下载 .NET 10 运行时安装器（约 30 MB）…"
  ; Windows 10 1803+ 自带 curl.exe；比 PowerShell 的 Invoke-WebRequest 快得多。
  nsExec::ExecToStack '"$SYSDIR\curl.exe" -L --fail --silent --show-error --retry 3 --connect-timeout 20 -o "$2" "${DOTNET_RUNTIME_URL}"'
  Pop $0
  Pop $1
  ${If} $0 != 0
    DetailPrint "curl 下载失败（$0），改用 PowerShell 再试…"
    nsExec::ExecToStack `powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "try { Invoke-WebRequest -UseBasicParsing -Uri '${DOTNET_RUNTIME_URL}' -OutFile '$2' } catch { exit 1 }"`
    Pop $0
    Pop $1
  ${EndIf}
  ${If} $0 != 0
    MessageBox MB_OK|MB_ICONEXCLAMATION "下载 .NET 10 运行时失败（错误码 $0）。$\r$\nWhaleSong 仍会安装，但需要你手动装好运行时后再启动：$\r$\n${DOTNET_DOWNLOAD_URL}" /SD IDOK
    Return
  ${EndIf}

  DetailPrint "打开 .NET 10 运行时安装向导（在向导里点安装时会请求管理员权限）…"
  ; 用 ShellExecute 起官方安装器（打开向导本身不需要提权，点安装时它自己会请求 UAC），等向导结束再继续。
  ExecShellWait "open" "$2" "" SW_SHOWNORMAL
  IfErrors launch_failed

  Call CheckDotNet10
  ${If} $RuntimeFound == 1
    DetailPrint ".NET 10 运行时安装完成"
  ${Else}
    MessageBox MB_OK|MB_ICONEXCLAMATION "仍未检测到 .NET 10 运行时 —— 向导可能被取消或者没装完。$\r$\nWhaleSong 会照常安装，但装好运行时之前无法启动：$\r$\n${DOTNET_DOWNLOAD_URL}" /SD IDOK
  ${EndIf}
  Return

launch_failed:
  MessageBox MB_OK|MB_ICONEXCLAMATION "无法启动 .NET 10 运行时安装器。$\r$\n请手动下载安装后再启动 WhaleSong：$\r$\n${DOTNET_DOWNLOAD_URL}" /SD IDOK
FunctionEnd

; ---------------- 安装 ----------------
Section "WhaleSong 主程序（必需）" SEC_APP
  SectionIn RO

  SetOutPath "$INSTDIR"
  File /r /x *.pdb "${PUBLISH_DIR}\*.*"

  CreateShortcut "$SMPROGRAMS\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0 SW_SHOWNORMAL "" "用打字代替开麦：DeepSeek TTS 播报"

  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "${APP_REGKEY}" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "${APP_REGKEY}" "Version" "${VERSION}"
  WriteRegStr HKCU "${UNINSTALL_SUBKEY}" "DisplayName" "${APP_NAME}"
  WriteRegStr HKCU "${UNINSTALL_SUBKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTALL_SUBKEY}" "Publisher" "${PUBLISHER}"
  WriteRegStr HKCU "${UNINSTALL_SUBKEY}" "DisplayIcon" "$INSTDIR\${APP_EXE},0"
  WriteRegStr HKCU "${UNINSTALL_SUBKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_SUBKEY}" "URLInfoAbout" "${REPO_URL}"
  WriteRegStr HKCU "${UNINSTALL_SUBKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UNINSTALL_SUBKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNINSTALL_SUBKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_SUBKEY}" "NoRepair" 1

  ; 运行时：已装 → 跳过；缺了且用户选了安装 → 下载并打开官方向导；否则（跳过/静默安装）只提示
  Call CheckDotNet10
  ${If} $RuntimeFound == 1
    DetailPrint "已检测到 .NET 10 运行时"
  ${ElseIf} $RuntimeInstallWanted == 1
    Call InstallDotNetRuntime
  ${Else}
    DetailPrint "未检测到 .NET 10 运行时（按用户选择跳过安装）"
  ${EndIf}
SectionEnd

Section "桌面快捷方式" SEC_DESKTOP
  CreateShortcut "$DESKTOP\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0 SW_SHOWNORMAL "" "用打字代替开麦：DeepSeek TTS 播报"
SectionEnd

; ---------------- 卸载 ----------------
Function un.onInit
  SetShellVarContext current
  ; 正在运行的 WhaleSong 会锁住 exe，卸载前先结束它（没有在运行就静默忽略错误）
  nsExec::ExecToStack 'taskkill /IM ${APP_EXE} /F'
  Pop $0
  Pop $1
FunctionEnd

Section "Uninstall"
  Delete "$SMPROGRAMS\${APP_NAME}.lnk"
  Delete "$DESKTOP\${APP_NAME}.lnk"

  DeleteRegKey HKCU "${UNINSTALL_SUBKEY}"
  DeleteRegKey HKCU "${APP_REGKEY}"

  Delete "$INSTDIR\Uninstall.exe"
  RMDir /r "$INSTDIR"

  DetailPrint "已卸载。用户数据保留在 %LOCALAPPDATA%\WhaleSong。"
SectionEnd
