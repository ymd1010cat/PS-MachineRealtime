param(
    [string]$GameDir = "D:\SteamLibrary\steamapps\common\Probably Stolen",
    [string]$TypeName = "MachinePrinter",
    [string]$OutFile = "docs\recon\raw\il-machineprinter.txt"
)
$ErrorActionPreference = "Stop"
$managed = Join-Path $GameDir "Probably Stolen_Data\Managed"
Add-Type -Path (Join-Path $managed "DseCecil.dll")
$asm = [DseCecil.AssemblyDefinition]::ReadAssembly((Join-Path $managed "Assembly-CSharp.dll"))

$lines = New-Object System.Collections.Generic.List[string]
$types = @($asm.MainModule.Types | Where-Object { $_.Name -eq $TypeName })
foreach ($t in $types) {
    $all = @($t) + @($t.NestedTypes)
    foreach ($x in $all) {
        $lines.Add("########## TYPE " + $x.FullName)
        foreach ($m in $x.Methods) {
            if (-not $m.HasBody) { continue }
            $lines.Add("----- " + $m.ReturnType.Name + " " + $m.Name + "(" + (($m.Parameters | ForEach-Object { $_.ParameterType.Name + " " + $_.Name }) -join ", ") + ")")
            foreach ($ins in $m.Body.Instructions) {
                $lines.Add("  " + $ins)
            }
            $lines.Add("")
        }
    }
}
$dir = Split-Path -Parent $OutFile
if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
$dest = (Resolve-Path .).Path + "\" + $OutFile
[System.IO.File]::WriteAllLines($dest, $lines)
Write-Host ("wrote " + $lines.Count + " lines -> " + $OutFile)
