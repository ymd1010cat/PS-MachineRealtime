param(
    [string]$GameDir = "D:\SteamLibrary\steamapps\common\Probably Stolen",
    [string]$OutTsv = "docs\recon\raw\machine-identifier-candidates.tsv"
)
$ErrorActionPreference = "Stop"
$managed = Join-Path $GameDir "Probably Stolen_Data\Managed"
Add-Type -Path (Join-Path $managed "DseCecil.dll")
$asm = [DseCecil.AssemblyDefinition]::ReadAssembly((Join-Path $managed "Assembly-CSharp.dll"))

# Only machine-ish types: their literal strings are machine ids / tags / slot names.
$typePattern = '^(Machine|Vending|ShipHelper|Machinery)'
$rows = New-Object System.Collections.Generic.List[string]

foreach ($type in $asm.MainModule.Types) {
    if ($type.FullName -notmatch $typePattern) { continue }
    if ($type.Name.StartsWith("<>")) { continue }
    $methods = @($type.Methods)
    foreach ($nested in $type.NestedTypes) { $methods += @($nested.Methods) }
    foreach ($m in $methods) {
        if (-not $m.HasBody) { continue }
        $literals = New-Object System.Collections.Generic.List[string]
        foreach ($ins in $m.Body.Instructions) {
            if ($ins.OpCode.Name -eq "ldstr" -and $ins.Operand -is [string]) {
                $s = [string]$ins.Operand
                if ($s -cmatch '^[a-z][a-z0-9_\-]{2,40}$') { $literals.Add($s) }
            }
        }
        if ($literals.Count -gt 0) {
            $uniq = ($literals | Select-Object -Unique) -join ","
            $rows.Add($type.FullName + "`t" + $m.Name + "`t" + $uniq)
        }
    }
}

$dir = Split-Path -Parent $OutTsv
if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
$dest = (Resolve-Path .).Path + "\" + $OutTsv
[System.IO.File]::WriteAllLines($dest, $rows)
Write-Host ("wrote " + $rows.Count + " rows -> " + $OutTsv)
