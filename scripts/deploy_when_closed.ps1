param(
    [string]$GameDir = $env:PS_GAME_DIR,
    [int]$TimeoutSeconds = 1800
)
if ([string]::IsNullOrWhiteSpace($GameDir)) {
    throw "请用 -GameDir `"<游戏目录>`" 或环境变量 PS_GAME_DIR 指定游戏安装目录"
}
# Wait until the game process exits (so its loaded DLL handle is released), then deploy
# the freshly built mod files. Run this while the game is still running.
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$install = Join-Path $GameDir "Mods\machine_realtime"
$bin = Join-Path $root "mods\machine-realtime\bin\Release\MachineRealtime.dll"

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$proc = Get-Process -Name "Probably Stolen" -ErrorAction SilentlyContinue
if ($proc) {
    Write-Host ("waiting for game process(es) to exit: " + (($proc | ForEach-Object { $_.Id }) -join ","))
    while ((Get-Date) -lt $deadline) {
        $proc = Get-Process -Name "Probably Stolen" -ErrorAction SilentlyContinue
        if (-not $proc) { break }
        Start-Sleep -Seconds 2
    }
}
Start-Sleep -Seconds 3   # let the game flush save files

if (-not (Test-Path $bin)) { throw "build output missing: $bin" }
New-Item -ItemType Directory -Force -Path $install | Out-Null

function Copy-WithRetry($src, $dst, $retries = 30) {
    for ($i = 0; $i -lt $retries; $i++) {
        try {
            Copy-Item $src $dst -Force -ErrorAction Stop
            return $true
        } catch {
            Start-Sleep -Seconds 1
        }
    }
    return $false
}

if (-not (Copy-WithRetry $bin (Join-Path $install "MachineRealtime.dll"))) {
    throw "could not overwrite MachineRealtime.dll (still locked?)"
}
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

$dll = Get-Item (Join-Path $install "MachineRealtime.dll")
Write-Host ("DEPLOYED: " + $dll.FullName + "  " + $dll.Length + " bytes  " + $dll.LastWriteTime)
Get-ChildItem $install -Recurse -File | Select-Object FullName, Length | Format-Table -AutoSize | Out-String -Width 200
