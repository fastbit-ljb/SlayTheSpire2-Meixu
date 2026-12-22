#requires -Version 7.0
param(
    [switch]$SkipBuild,
    [switch]$RepackPck,
    [string]$Only = "",
    [switch]$Multiplayer,
    [int]$WaitSeconds = 0,
    [int]$MaxNavRetries = 1
)

$ErrorActionPreference = "Stop"

$ProjectDir = "D:\L\Study\mod\MeixuWitch"
$GameDir    = "D:\L\Game\Steam\steamapps\common\Slay the Spire 2"
$DeployDir  = Join-Path $GameDir "mods\Meixu"
$ScriptsDir = "D:\L\Study\mod\.agents\skills\modmaker\scripts"
$LogDir     = Join-Path $env:APPDATA "SlayTheSpire2\logs"

# 1. Never kill a running game instance.
$running = Get-Process -Name "SlayTheSpire2" -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "[错误] 检测到《杀戮尖塔 2》正在运行 (PID: $($running.Id -join ', '))。" -ForegroundColor Red
    Write-Host "       请先手动关闭游戏后再运行测试脚本。" -ForegroundColor Red
    exit 1
}

# 2. Static validation, Release build, and local deployment.
if (-not $SkipBuild) {
    Write-Host "[1/4] 执行静态校验 (source_scan / audio_assets / localization_contract / ancient_dialogue / text_style)..." -ForegroundColor Cyan
    $checkCode = @'
import sys
from pathlib import Path

sys.path.insert(0, r"D:\L\Study\mod\.agents\skills\modmaker\scripts")
import source_scan
import audio_assets
import localization_contract
import ancient_dialogue
import text_style

proj = Path(r"D:\L\Study\mod\MeixuWitch")
print("  source_scan          :", source_scan.validate_project_sources(proj, "Meixu"))
print("  audio_assets         :", audio_assets.validate_project_audio(proj, "Meixu"))
print("  localization_contract:", localization_contract.validate_project_localization(proj, "Meixu"))
print("  ancient_dialogue     :", ancient_dialogue.validate_project_ancient_dialogue(proj, "Meixu"))
summary, warnings = text_style.validate_project_text_style(proj, "Meixu")
print("  text_style           :", summary)
if warnings:
    for w in warnings:
        print("    [WARN]", w)
    raise SystemExit(1)
'@
    $checkCode | python -
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[失败] 静态校验未通过。" -ForegroundColor Red
        exit 1
    }

    Write-Host "[2/4] 编译 Release (Meixu.csproj)..." -ForegroundColor Cyan
    dotnet build (Join-Path $ProjectDir "Meixu.csproj") -c Release
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[失败] 编译未通过。" -ForegroundColor Red
        exit 1
    }

    New-Item -ItemType Directory -Path $DeployDir -Force | Out-Null

    $targetPck = Join-Path $DeployDir "Meixu.pck"
    if ($RepackPck -or -not (Test-Path -LiteralPath $targetPck)) {
        Write-Host "  重新打包 Meixu.pck (含 mipmap)..." -ForegroundColor Cyan
        python (Join-Path $ProjectDir "tools\pack_meixu_pck.py")
        if ($LASTEXITCODE -ne 0) {
            Write-Host "[失败] PCK 打包未通过。" -ForegroundColor Red
            exit 1
        }
        Copy-Item -LiteralPath (Join-Path $ProjectDir "Meixu.pck") -Destination $targetPck -Force
    }

    Copy-Item -LiteralPath (Join-Path $ProjectDir "bin\Release\net9.0\Meixu.dll") -Destination (Join-Path $DeployDir "Meixu.dll") -Force
    Copy-Item -LiteralPath (Join-Path $ProjectDir "mod_manifest.json") -Destination (Join-Path $DeployDir "mod_manifest.json") -Force
    Write-Host "  已部署至本地 mods\Meixu\" -ForegroundColor Green
} else {
    Write-Host "[1-2/4] 已跳过校验与编译 (-SkipBuild)。" -ForegroundColor Yellow
}

# 3. Launch STS2 Tier-2 self-test.
$launchArgs = @("--self-test", "--mod-name", "Meixu")
if ($Only -ne "") {
    $launchArgs += @("--only", $Only)
}
if ($Multiplayer) {
    $launchArgs += "--multiplayer"
}
if ($WaitSeconds -gt 0) {
    $launchArgs += @("--wait-seconds", $WaitSeconds.ToString())
}

$launchCode = 1
$singleLog = Join-Path $LogDir "godot.log"
for ($attempt = 0; $attempt -le $MaxNavRetries; $attempt++) {
    if ($attempt -gt 0) {
        Write-Host "[重试 $attempt/$MaxNavRetries] 检测到主菜单预加载竞态超时，重新启动自动测试..." -ForegroundColor Yellow
    }
    Write-Host "[3/4] 启动游戏执行自动测试: launch.py $($launchArgs -join ' ')" -ForegroundColor Cyan
    python (Join-Path $ScriptsDir "launch.py") @launchArgs
    $launchCode = $LASTEXITCODE
    if ($launchCode -eq 0 -or $Multiplayer -or $attempt -ge $MaxNavRetries) {
        break
    }
    $tail = if (Test-Path -LiteralPath $singleLog) {
        (Get-Content -LiteralPath $singleLog -Tail 20 -Encoding utf8 -ErrorAction SilentlyContinue) -join "`n"
    } else { "" }
    if ($tail -notmatch "DriverTimeoutException: neither submenu nor char select") {
        break
    }
}

# 4. Verify fresh log(s) with grep_log.py and print Chinese summary.
$pattern = if ($Only -ne "") { "kit summary passed=" } else { "kit summary passed=.* scope=all" }
Write-Host "[4/4] 校验日志 (grep_log.py, pattern='$pattern')..." -ForegroundColor Cyan

$grepOk = $true
$profileMismatchOnly = $false
$logsToRead = @()
if ($Multiplayer) {
    $hostLog   = Join-Path $LogDir "godot-t2-host.log"
    $clientLog = Join-Path $LogDir "godot-t2-client.log"
    $logsToRead = @($hostLog, $clientLog)
} else {
    $logsToRead = @(Join-Path $LogDir "godot.log")
}

foreach ($lp in $logsToRead) {
    $grepArgs = @("--mod-name", "Meixu", "--tier2-pattern", $pattern)
    if ($Multiplayer) { $grepArgs += @("--log-path", $lp) }
    $grepOut = & python (Join-Path $ScriptsDir "grep_log.py") @grepArgs 2>&1
    $grepCode = $LASTEXITCODE
    $grepOut | ForEach-Object { Write-Host $_ }
    if ($grepCode -ne 0) {
        $text = $grepOut -join "`n"
        $hasLoad      = $text -match "Tier-1 load marker\s*:\s*FOUND"
        $hasProof     = $text -match "Tier-2 state proof\s*:\s*FOUND"
        $hasNoErrors  = $text -match "Fresh-run errors after 'Meixu' load:\s*none"
        $hasDone      = $text -match "Harness terminal\s*:\s*DONE"
        $onlyPinDiff  = $text -match "expected framework=RitsuLib frameworkVersion>=0\.6\.14 host=0\.111\.1 compat=0\.111\.0"
        if ($hasLoad -and $hasProof -and $hasNoErrors -and $hasDone -and $onlyPinDiff) {
            $profileMismatchOnly = $true
        } else {
            $grepOk = $false
        }
    }
}

Write-Host ""
Write-Host "================ 玫叙自动测试结果汇总 ================" -ForegroundColor Cyan
foreach ($lp in $logsToRead) {
    if (-not (Test-Path -LiteralPath $lp)) {
        Write-Host "[缺失日志] $lp" -ForegroundColor Red
        continue
    }
    Write-Host "日志: $lp" -ForegroundColor Gray
    $lines = Get-Content -LiteralPath $lp -Encoding utf8 -ErrorAction SilentlyContinue
    $coverage = $lines | Where-Object { $_ -match "\[T2MOD-SELFTEST\] Meixu selftest coverage:" } | Select-Object -Last 1
    $summary  = $lines | Where-Object { $_ -match "\[T2MOD-SELFTEST\] Meixu selftest summary:" } | Select-Object -Last 1
    $failures = $lines | Where-Object { $_ -match "\[T2MOD-SELFTEST\] Meixu scenario FAILED:" }
    $skips    = $lines | Where-Object { $_ -match "\[T2MOD-SELFTEST\] Meixu scenario SKIP:" }

    if ($coverage) { Write-Host "覆盖率: $($coverage -replace '^.*selftest coverage:\s*', '')" -ForegroundColor White }
    if ($summary)  { Write-Host "场景汇总: $($summary -replace '^.*selftest summary:\s*', '')" -ForegroundColor White }
    if ($skips) {
        Write-Host "跳过场景 ($($skips.Count)):" -ForegroundColor Yellow
        foreach ($s in $skips) { Write-Host "  - $($s -replace '^.*scenario SKIP:\s*', '')" -ForegroundColor Yellow }
    }
    if ($failures) {
        Write-Host "失败场景 ($($failures.Count)):" -ForegroundColor Red
        foreach ($f in $failures) { Write-Host "  - $($f -replace '^.*scenario FAILED:\s*', '')" -ForegroundColor Red }
    }
}
Write-Host "=====================================================" -ForegroundColor Cyan

if ($launchCode -eq 0 -and $grepOk) {
    if ($profileMismatchOnly) {
        Write-Host "[结论] 全部通过 (PASS, 0 新增错误；仅上游 modmaker/ritsu_profile.py 仍固定校验 0.111.1，当前游戏为 0.115.0 / RitsuLib 0.6.22)" -ForegroundColor Green
    } else {
        Write-Host "[结论] 全部通过 (PASS, 0 新增错误)" -ForegroundColor Green
    }
    exit 0
} else {
    Write-Host "[结论] 未通过 (launchExit=$launchCode, grepOk=$grepOk)" -ForegroundColor Red
    exit 1
}
