$ErrorActionPreference = 'Stop'

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "找不到 csc.exe，需要 .NET Framework 4.x" }

New-Item -ItemType Directory -Force (Join-Path $PSScriptRoot 'dist') | Out-Null

& $csc /nologo /target:winexe /codepage:65001 /optimize+ `
    /out:"$PSScriptRoot\dist\StickyBoard.exe" `
    /win32icon:"$PSScriptRoot\app.ico" `
    "$PSScriptRoot\StickyBoard.cs"

if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码 $LASTEXITCODE" }

Get-Item "$PSScriptRoot\dist\StickyBoard.exe" | Select-Object FullName, Length, LastWriteTime
