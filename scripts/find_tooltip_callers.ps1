param(
    [string]$GameDir = $env:PS_GAME_DIR,
    [string]$Target = "FireOnCreateTooltipLate"
)
$ErrorActionPreference = "Stop"
$managed = Join-Path $GameDir "Probably Stolen_Data\Managed"
Add-Type -Path (Join-Path $managed "DseCecil.dll")
$asm = [DseCecil.AssemblyDefinition]::ReadAssembly((Join-Path $managed "Assembly-CSharp.dll"))

function Walk($type) {
    foreach ($t in @($type) + @($type.NestedTypes)) {
        foreach ($m in $t.Methods) {
            if (-not $m.HasBody) { continue }
            foreach ($ins in $m.Body.Instructions) {
                if ($ins.Operand -and $ins.Operand.ToString() -match $Target) {
                    Write-Host ("CALLER: " + $t.FullName + "::" + $m.Name + "  [" + $ins.OpCode.Name + " " + $ins.Operand + "]")
                }
            }
        }
    }
}
foreach ($t in $asm.MainModule.Types) { Walk $t }
