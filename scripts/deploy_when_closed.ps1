param(
    [string]$GameDir = $env:PS_GAME_DIR,
    [int]$TimeoutSeconds = 7200
)
if ([string]::IsNullOrWhiteSpace($GameDir)) {
    throw "请用 -GameDir `"<游戏目录>`" 或环境变量 PS_GAME_DIR 指定游戏安装目录"
}
# 等待游戏退出（释放 DLL 占用）后部署最新构建。支持"退出后马上又启动"的情况：
# 外层循环会一直等下一个可写窗口，直到成功或超时。
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$install = Join-Path $GameDir "Mods\machine_realtime"
$bin = Join-Path $root "mods\machine-realtime\bin\Release\MachineRealtime.dll"
$dstDll = Join-Path $install "MachineRealtime.dll"

if (-not (Test-Path $bin)) { throw "build output missing: $bin" }
New-Item -ItemType Directory -Force -Path $install | Out-Null

function Copy-WithRetry($src, $dst, $retries) {
    for ($i = 0; $i -lt $retries; $i++) {
        try {
            Copy-Item $src $dst -Force -ErrorAction Stop
            return $true
        } catch {
            Start-Sleep -Milliseconds 800
        }
    }
    return $false
}

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$deployed = $false
while ((Get-Date) -lt $deadline) {
    $proc = Get-Process -Name "Probably Stolen" -ErrorAction SilentlyContinue
    if ($proc) {
        Write-Host ("waiting for game process(es) to exit: " + (($proc | ForEach-Object { $_.Id }) -join ","))
        Start-Sleep -Seconds 2
        continue
    }
    Start-Sleep -Milliseconds 1500   # 给游戏落盘/释放句柄留一点时间
    if (Copy-WithRetry $bin $dstDll 8) {
        $deployed = $true
        break
    }
    Write-Host "DLL still locked (game restarted?); keep waiting..."
    Start-Sleep -Seconds 2
}
if (-not $deployed) { throw "could not overwrite MachineRealtime.dll within timeout" }

Copy-Item (Join-Path $root "mods\machine-realtime\manifest.xml") $install -Force
Copy-Item (Join-Path $root "mods\machine-realtime\README.md") $install -Force
foreach ($dir in @("Content", "Localization")) {
    $src = Join-Path $root "mods\machine-realtime\$dir"
    $dst = Join-Path $install $dir
    if (Test-Path $src) {
        if (Test-Path $dst) { Remove-Item $dst -Recurse -Force }
        Copy-Item $src $dst -Recurse -Force
    }
}
$stale = Join-Path $install "MachineRealtime.dll.new"
if (Test-Path $stale) { Remove-Item $stale -Force -ErrorAction SilentlyContinue }

$dll = Get-Item $dstDll
Write-Host ("DEPLOYED: " + $dll.FullName + "  " + $dll.Length + " bytes  " + $dll.LastWriteTime)
Get-ChildItem $install -Recurse -File | Select-Object FullName, Length | Format-Table -AutoSize | Out-String -Width 200
