param(
    [string]$GameDir = "D:\SteamLibrary\steamapps\common\Probably Stolen",
    [string]$OutFile = "docs\recon\raw\m1-api-signatures.txt"
)
$ErrorActionPreference = "Stop"
$managed = Join-Path $GameDir "Probably Stolen_Data\Managed"
Add-Type -Path (Join-Path $managed "DseCecil.dll")
$asm = [DseCecil.AssemblyDefinition]::ReadAssembly((Join-Path $managed "Assembly-CSharp.dll"))

function Format-Type($t) {
    if ($null -eq $t) { return "?" }
    $s = $t.FullName
    if ($null -eq $s) { $s = $t.Name }
    return $s
}

$wanted = @(
    "IMod","ModManifest","ModLog","ModHelper","ModHook","LoadedMod",
    "PlayerStore","GameItem","GameItemFunc","TagSystem","TagState",
    "MachineProgressHelper","MachineryHelper","MachineHelper","PowerHelper",
    "CurrentConverterHelper","StoreStation","GameInventory","GameSlotInventory",
    "ModReflect","ModConfig","ConfigEntry`1"
)

$lines = New-Object System.Collections.Generic.List[string]
foreach ($name in $wanted) {
    $types = $asm.MainModule.Types | Where-Object { $_.Name -eq $name -or $_.Name -eq ($name -replace '`.*$','') }
    if (-not $types) { $lines.Add("### TYPE $name  NOT FOUND"); continue }
    foreach ($t in $types) {
        $lines.Add("### TYPE " + $t.FullName + "  base=" + (Format-Type $t.BaseType) + "  attrs=" + ($t.Attributes))
        foreach ($f in $t.Fields) {
            $lines.Add(("  FIELD  " + (Format-Type $f.FieldType) + "  " + $f.Name + "  [" + $f.Attributes + "]"))
        }
        foreach ($p in $t.Properties) {
            $getter = if ($p.GetMethod) { "get" } else { "" }
            $setter = if ($p.SetMethod) { "set" } else { "" }
            $lines.Add(("  PROP   " + (Format-Type $p.PropertyType) + "  " + $p.Name + "  {" + $getter + "/" + $setter + "}"))
        }
        foreach ($m in $t.Methods) {
            if ($m.IsGetter -or $m.IsSetter -or $m.IsAddOn -or $m.IsRemoveOn -or $m.IsFire) { continue }
            $params = ($m.Parameters | ForEach-Object { (Format-Type $_.ParameterType) + " " + $_.Name }) -join ", "
            $lines.Add(("  METHOD " + (Format-Type $m.ReturnType) + "  " + $m.Name + "(" + $params + ")  [" + $m.Attributes + "]"))
        }
        # events (delegate-typed fields surfaced as events need special handling)
        foreach ($e in $t.Events) {
            $lines.Add(("  EVENT  " + (Format-Type $e.EventType) + "  " + $e.Name))
        }
        $lines.Add("")
    }
}
$dir = Split-Path -Parent $OutFile
if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
[System.IO.File]::WriteAllLines((Resolve-Path .).Path + "\" + $OutFile, $lines)
Write-Host ("wrote " + $lines.Count + " lines -> " + $OutFile)
