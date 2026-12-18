<#
.SYNOPSIS
    构建 NSIS 安装包（每用户安装的 framework-dependent 小构建）。

.DESCRIPTION
    调用 makensis 把 installer/whalesong.nsi 编译成 WhaleSong 安装器：
      · 输入是 framework-dependent 的发布目录（应已去掉 *.pdb）
      · 输出形如 WhaleSong-v0.1.0-win-x64-setup.exe
    需要 NSIS（实测 3.13，Chocolatey 的 nsis 包也是 3.13.0）。
    makensis 查找顺序：-Makensis 参数 → 环境变量 MAKENSIS → PATH →
    %ProgramFiles(x86)%\NSIS\makensis.exe → %ProgramFiles%\NSIS\makensis.exe。

.PARAMETER Version
    发版号，v0.1.0 与 0.1.0 等价。

.PARAMETER PublishDir
    framework-dependent 发布目录，默认 publish/frameworkdependent（相对当前目录）。

.PARAMETER OutputPath
    输出安装包路径。

.PARAMETER Makensis
    显式指定 makensis.exe 路径（可选）。

.EXAMPLE
    pwsh tools/build-installer.ps1 -Version 0.1.0 -OutputPath WhaleSong-v0.1.0-win-x64-setup.exe
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $Version,

    [string] $PublishDir = 'publish/frameworkdependent',

    [Parameter(Mandatory = $true)]
    [string] $OutputPath,

    [string] $Makensis
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$nsiPath = Join-Path $repoRoot 'installer/whalesong.nsi'

if (-not (Test-Path -LiteralPath $nsiPath)) {
    throw "找不到安装脚本：$nsiPath"
}

# 版本号：v0.1.0 / 0.1.0 都接受；VIProductVersion 需要四段纯数字
$semver = $Version.Trim() -replace '^[vV]', ''
$numericPart = ($semver -split '-')[0]
$parts = $numericPart -split '\.'
$numbers = @(0, 0, 0, 0)
for ($i = 0; $i -lt [Math]::Min(4, $parts.Count); $i++) {
    $n = 0
    if ([int]::TryParse($parts[$i], [ref]$n) -and $n -ge 0) {
        $numbers[$i] = $n
    }
}
$viVersion = $numbers -join '.'

if (-not (Test-Path -LiteralPath $PublishDir)) {
    throw "发布目录不存在：$PublishDir（先 dotnet publish -c Release -r win-x64 --self-contained false）"
}
$publishFull = (Resolve-Path -LiteralPath $PublishDir).Path
if (-not (Test-Path -LiteralPath (Join-Path $publishFull 'WhaleSong.exe'))) {
    throw "发布目录里没有 WhaleSong.exe：$publishFull"
}

$iconPath = Join-Path $repoRoot 'src/WhaleSong/Assets/logo.ico'
if (-not (Test-Path -LiteralPath $iconPath)) {
    throw "找不到图标：$iconPath"
}

$outFull = [System.IO.Path]::GetFullPath($OutputPath, (Get-Location).Path)
$outDir = Split-Path -Parent $outFull
if ($outDir -and -not (Test-Path -LiteralPath $outDir)) {
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
}

if (-not $Makensis) {
    $candidates = @(
        $env:MAKENSIS,
        (Get-Command makensis -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Source -ErrorAction SilentlyContinue),
        (Join-Path ${env:ProgramFiles(x86)} 'NSIS/makensis.exe'),
        (Join-Path $env:ProgramFiles 'NSIS/makensis.exe')
    )
    $Makensis = $candidates | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
}
if (-not $Makensis) {
    throw '找不到 makensis.exe。请安装 NSIS（CI 里是 choco install nsis -y），或用 -Makensis / 环境变量 MAKENSIS 指定。'
}

Write-Host "makensis: $Makensis"
Write-Host "版本: $semver（版本资源 $viVersion）"
Write-Host "发布目录: $publishFull"

& $Makensis /V2 "/DVERSION=$semver" "/DVI_VERSION=$viVersion" "/DPUBLISH_DIR=$publishFull" "/DICON=$iconPath" "/DOUTFILE=$outFull" $nsiPath
if ($LASTEXITCODE -ne 0) {
    throw "makensis 失败（exit $LASTEXITCODE）"
}
if (-not (Test-Path -LiteralPath $outFull)) {
    throw "makensis 说成功了，但没有生成安装包：$outFull"
}

Write-Host ("已生成 {0}（{1:N1} MB）" -f $outFull, ((Get-Item -LiteralPath $outFull).Length / 1MB))
