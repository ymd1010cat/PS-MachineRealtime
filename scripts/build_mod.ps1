param(
    [string]$GameDir = $env:PS_GAME_DIR,
    [string]$Configuration = "Release"
)
if ([string]::IsNullOrWhiteSpace($GameDir)) {
    throw "请用 -GameDir `"<游戏目录>`" 或环境变量 PS_GAME_DIR 指定游戏安装目录"
}
# Build the machine-realtime mod with the vendored .NET SDK and deploy it into
# <GameDir>\Mods\machine_realtime using PowerShell copies (MSBuild's Copy task can
# be blocked by the DSH sandbox for out-of-workspace targets).
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$project = Join-Path $root "mods\machine-realtime\MachineRealtime.csproj"
$install = Join-Path $GameDir "Mods\machine_realtime"

$env:APPDATA = Join-Path $root ".appdata"
$env:LOCALAPPDATA = Join-Path $root ".appdata-local"
$env:DOTNET_CLI_HOME = Join-Path $root ".dotnet-home"
$env:NUGET_PACKAGES = Join-Path $root ".nuget-packages"
$env:TMP = Join-Path $root ".tmp"
$env:TEMP = $env:TMP
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_NOLOGO = "1"
$env:MSBUILDDISABLENODEREUSE = "1"

$nugetCfgDir = Join-Path $env:APPDATA "NuGet"
New-Item -ItemType Directory -Force -Path $nugetCfgDir, $env:TMP, $env:DOTNET_CLI_HOME, $env:NUGET_PACKAGES | Out-Null
if (-not (Test-Path (Join-Path $nugetCfgDir "NuGet.Config"))) {
    @'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
  </packageSources>
</configuration>
'@ | Out-File -FilePath (Join-Path $nugetCfgDir "NuGet.Config") -Encoding utf8
}

$dotnet = Join-Path $root "scripts\tools\dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) {
    throw "Vendored .NET SDK not found at $dotnet. Run scripts\tools\fetch_dotnet_sdk.py first."
}

Write-Host "== build ==" -ForegroundColor Cyan
& $dotnet build $project -c $Configuration -p:GameDir="$GameDir" -p:SkipInstall=true -v m
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }

Write-Host "== deploy to $install ==" -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path $install | Out-Null
$bin = Join-Path $root "mods\machine-realtime\bin\$Configuration\MachineRealtime.dll"
try {
    Copy-Item $bin $install -Force -ErrorAction Stop
} catch {
    $pending = Join-Path $install "MachineRealtime.dll.new"
    Copy-Item $bin $pending -Force
    Write-Host ("DLL is locked (game is probably running). New build saved as " + $pending + " - exit the game, then rerun this script.") -ForegroundColor Yellow
    throw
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
Get-ChildItem $install -Recurse -File | Select-Object FullName, Length | Format-Table -AutoSize | Out-String -Width 200
Write-Host "OK: deployed" -ForegroundColor Green
