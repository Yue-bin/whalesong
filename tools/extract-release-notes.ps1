<#
.SYNOPSIS
    从 CHANGELOG.md 里提取指定版本的 release note。

.DESCRIPTION
    发版约定的实现：每个版本的 Release note **直接取自 CHANGELOG 对应小节**，
    由 CI 在打 tag 时截取，不再手写第二份。

    规则：找到 `## [x.y.z]`（方括号可省、前缀 v 可省）这一行，
    收下它之后、下一个二级标题之前的全部内容。

.PARAMETER Version
    要提取的版本。`v0.1.0` 与 `0.1.0` 等价。

.PARAMETER ChangelogPath
    CHANGELOG 路径，默认仓库根的 CHANGELOG.md。

.PARAMETER OutputPath
    写到哪里。省略则输出到 stdout，便于本地直接看。

.EXAMPLE
    ./tools/extract-release-notes.ps1 -Version v0.1.0

.EXAMPLE
    ./tools/extract-release-notes.ps1 -Version 0.1.0 -OutputPath release-notes.md
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $Version,

    [string] $ChangelogPath = 'CHANGELOG.md',

    [string] $OutputPath
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $ChangelogPath)) {
    throw "找不到 CHANGELOG：$ChangelogPath"
}

$wanted = $Version.Trim() -replace '^[vV]', ''
$lines = Get-Content -LiteralPath $ChangelogPath -Encoding UTF8

# 二级标题即版本分节；方括号与 v 前缀都是可选的
$headingPattern = '^##\s+\[?(?<version>[^\]\s]+)\]?'

$collecting = $false
$buffer = [System.Collections.Generic.List[string]]::new()
$available = [System.Collections.Generic.List[string]]::new()

foreach ($line in $lines) {
    if ($line -match $headingPattern) {
        if ($collecting) { break }   # 已收完当前版本，遇到下一个二级标题就停
        $found = $Matches['version'] -replace '^[vV]', ''
        $available.Add($found)
        if ($found -eq $wanted) { $collecting = $true }
        continue
    }

    if ($collecting) { $buffer.Add($line) }
}

if (-not $collecting) {
    throw "CHANGELOG 里找不到版本 '$wanted'。现有小节：$($available -join ', ')"
}

$note = ($buffer -join "`n").Trim()

if ([string]::IsNullOrWhiteSpace($note)) {
    throw "版本 '$wanted' 的小节是空的 —— 发版前请先在 CHANGELOG 里写好这个版本的内容"
}

if ($OutputPath) {
    Set-Content -LiteralPath $OutputPath -Value $note -Encoding utf8NoBOM
    Write-Host "已写出 $OutputPath（$($note.Length) 字符，版本 $wanted）"
}
else {
    Write-Output $note
}
