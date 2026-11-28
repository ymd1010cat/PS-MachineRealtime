<#
.SYNOPSIS
    Probably Stolen - Mono assembly symbol dumper (Assembly-CSharp.dll).

.DESCRIPTION
    Uses the game-bundled Mono.Cecil repack (DseCecil.dll, namespace = DseCecil) to read
    metadata and IL from Assembly-CSharp.dll and export type/field/method signatures,
    constants, and call graphs into docs/recon/raw/*.txt.
    Read-only on the game install directory. Verified on Windows PowerShell 5.1.

    NOTE: this file is intentionally ASCII-only. Windows PowerShell 5.1 reads BOM-less
    files as ANSI, so non-ASCII text in a .ps1 breaks parsing. Keep it ASCII.

.PARAMETER ManagedDir
    Game Managed directory.

.PARAMETER OutDir
    Output directory, default <repo>\docs\recon\raw

.PARAMETER Mode
    all | types | machines | il | callgraph | constants | mono

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\dump_game_symbols.ps1 -Mode all
#>
[CmdletBinding()]
param(
    [string]$ManagedDir = 'D:\SteamLibrary\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed',
    [string]$OutDir = '',
    [ValidateSet('all', 'types', 'machines', 'il', 'callgraph', 'constants', 'mono', 'focus')]
    [string]$Mode = 'all'
)

$ErrorActionPreference = 'Stop'

# ---------------------------------------------------------------- infrastructure
if (-not $OutDir) {
    $repo = Split-Path -Parent $PSScriptRoot
    $OutDir = Join-Path $repo 'docs\recon\raw'
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$cecilPath = Join-Path $ManagedDir 'DseCecil.dll'
$asmPath = Join-Path $ManagedDir 'Assembly-CSharp.dll'
if (-not (Test-Path $cecilPath)) { throw "DseCecil.dll not found: $cecilPath" }
if (-not (Test-Path $asmPath)) { throw "Assembly-CSharp.dll not found: $asmPath" }

Add-Type -Path $cecilPath
$resolver = New-Object DseCecil.DefaultAssemblyResolver
$resolver.AddSearchDirectory($ManagedDir)
$rp = New-Object DseCecil.ReaderParameters
$rp.AssemblyResolver = $resolver
$script:asm = [DseCecil.AssemblyDefinition]::ReadAssembly($asmPath, $rp)
$script:module = $script:asm.MainModule

$script:allTypes = New-Object System.Collections.ArrayList
function Add-TypeRecursive {
    param($types)
    foreach ($t in $types) {
        [void]$script:allTypes.Add($t)
        if ($t.HasNestedTypes) { Add-TypeRecursive $t.NestedTypes }
    }
}
Add-TypeRecursive $script:module.Types

function Write-Utf8 {
    param([string]$Name, [object]$Content)
    $p = Join-Path $OutDir $Name
    $Content | Set-Content -Encoding UTF8 -Path $p
    Write-Host ("  -> {0} ({1} lines)" -f $Name, @($Content).Count)
}

function Get-TypeByName {
    param([string]$FullName)
    return $script:allTypes | Where-Object { $_.FullName -eq $FullName } | Select-Object -First 1
}

function Format-Attributes {
    param($attrs)
    if (-not $attrs -or $attrs.Count -eq 0) { return '' }
    return '[' + (($attrs | ForEach-Object { $_.AttributeType.Name }) -join ',') + ']'
}

function Format-MethodSig {
    param($m, [switch]$WithFull)
    $ps = @()
    foreach ($p in $m.Parameters) {
        $attr = ''
        if ($p.IsOut) { $attr = 'out ' } elseif ($p.ParameterType.IsByReference) { $attr = 'ref ' }
        $ps += ('{0}{1} {2}' -f $attr, $p.ParameterType.FullName, $p.Name)
    }
    $mods = @()
    if ($m.IsPublic) { $mods += 'public' } elseif ($m.IsPrivate) { $mods += 'private' } elseif ($m.IsFamily) { $mods += 'protected' } else { $mods += 'internal' }
    if ($m.IsStatic) { $mods += 'static' }
    if ($m.IsVirtual -and -not $m.IsNewSlot) { $mods += 'override' } elseif ($m.IsVirtual) { $mods += 'virtual' }
    if ($m.IsAbstract) { $mods += 'abstract' }
    if ($m.IsConstructor) { $mods += 'ctor' }
    $decl = ''
    if ($WithFull) { $decl = $m.DeclaringType.FullName + '::' }
    return ('{0} {1}{2}({3}) [{4}]' -f $m.ReturnType.FullName, $decl, $m.Name, ($ps -join ', '), ($mods -join ' '))
}

function Dump-TypeFull {
    param($t)
    $sb = New-Object System.Collections.ArrayList
    [void]$sb.Add('=' * 100)
    $kind = @()
    if ($t.IsEnum) { $kind += 'enum' }
    elseif ($t.IsInterface) { $kind += 'interface' }
    elseif ($t.IsValueType) { $kind += 'struct' }
    else { $kind += 'class' }
    if ($t.IsAbstract -and -not $t.IsInterface) { $kind += 'abstract' }
    if ($t.IsSealed) { $kind += 'sealed' }
    if ($t.IsNested) { $kind += 'nested' }
    $base = ''
    if ($t.BaseType) { $base = $t.BaseType.FullName }
    [void]$sb.Add(('TYPE {0}    [{1}]' -f $t.FullName, ($kind -join ' ')))
    [void]$sb.Add(('  base      : {0}' -f $base))
    if ($t.Interfaces.Count -gt 0) {
        [void]$sb.Add(('  interfaces: {0}' -f (($t.Interfaces | ForEach-Object { $_.InterfaceType.FullName }) -join ', ')))
    }
    [void]$sb.Add(('  attributes: {0}' -f (Format-Attributes $t.CustomAttributes)))

    if ($t.IsEnum) {
        [void]$sb.Add('  --- ENUM MEMBERS (name = value) ---')
        foreach ($f in $t.Fields) {
            if ($f.HasConstant) { [void]$sb.Add(('    {0} = {1}' -f $f.Name, $f.Constant)) }
        }
    }

    [void]$sb.Add('  --- FIELDS ---')
    foreach ($f in $t.Fields) {
        $extra = @()
        if ($f.HasConstant) { $extra += ('const=' + $f.Constant) }
        if ($f.IsInitOnly) { $extra += 'readonly' }
        $vis = 'internal'
        if ($f.IsPublic) { $vis = 'public' } elseif ($f.IsPrivate) { $vis = 'private' } elseif ($f.IsFamily) { $vis = 'protected' }
        if ($f.IsStatic) { $vis = $vis + ' static' }
        [void]$sb.Add(('    {0} {1} {{ {2} }} {3} {4}' -f $f.FieldType.FullName, $f.Name, $vis, (Format-Attributes $f.CustomAttributes), ($extra -join ' ')))
    }

    [void]$sb.Add('  --- PROPERTIES ---')
    foreach ($p in $t.Properties) {
        [void]$sb.Add(('    {0} {1} {{ {2} }}' -f $p.PropertyType.FullName, $p.Name, (Format-Attributes $p.CustomAttributes)))
    }

    [void]$sb.Add('  --- METHODS ---')
    foreach ($m in $t.Methods) {
        [void]$sb.Add(('    {0} {1}' -f (Format-MethodSig $m), (Format-Attributes $m.CustomAttributes)))
    }
    return $sb
}

# ---------------------------------------------------------------- IL disassembly
function Format-Operand {
    param($ins)
    $op = $ins.Operand
    if ($null -eq $op) { return '' }
    if ($op -is [string]) { return ('"' + $op + '"') }
    if ($op -is [DseCecil.MethodReference]) {
        $n = '{0}::{1}({2})' -f $op.DeclaringType.FullName, $op.Name, (($op.Parameters | ForEach-Object { $_.ParameterType.FullName }) -join ', ')
        return ('[method] ' + $n + ' -> returns ' + $op.ReturnType.FullName)
    }
    if ($op -is [DseCecil.FieldReference]) {
        return ('[field] {0}::{1} : {2}' -f $op.DeclaringType.FullName, $op.Name, $op.FieldType.FullName)
    }
    if ($op -is [DseCecil.TypeReference]) { return ('[type] ' + $op.FullName) }
    if ($op -is [DseCecil.CallSite]) { return ('[callsite] ' + $op.FullName) }
    return [string]$op
}

function Dump-MethodIL {
    param($m)
    $sb = New-Object System.Collections.ArrayList
    [void]$sb.Add(('----- ' + (Format-MethodSig $m -WithFull)))
    if (-not $m.HasBody) {
        [void]$sb.Add('      <no body: abstract / extern / runtime>')
        return $sb
    }
    $body = $m.Body
    $vars = @()
    foreach ($v in $body.Variables) { $vars += ($v.VariableType.FullName + ' V' + $v.Index) }
    [void]$sb.Add(('      locals: {0}' -f ($vars -join ', ')))
    foreach ($h in $body.ExceptionHandlers) {
        $ct = ''
        if ($h.CatchType) { $ct = $h.CatchType.FullName }
        [void]$sb.Add(('      .try {0:X4}-{1:X4} {2} handler {3:X4}-{4:X4} catch {5}' -f $h.TryStart.Offset, $h.TryEnd.Offset, $h.HandlerType, $h.HandlerStart.Offset, $h.HandlerEnd.Offset, $ct))
    }
    foreach ($ins in $body.Instructions) {
        [void]$sb.Add(('      IL_{0:X4}: {1,-12} {2}' -f $ins.Offset, $ins.OpCode.ToString(), (Format-Operand $ins)))
    }
    return $sb
}

function Find-Callers {
    param([string[]]$TargetMethodNames, [string[]]$TargetTypeNames)
    $rows = New-Object System.Collections.ArrayList
    $targetSet = @{}
    if ($TargetMethodNames) { foreach ($n in $TargetMethodNames) { $targetSet[$n] = $true } }
    $typeSet = @{}
    if ($TargetTypeNames) { foreach ($n in $TargetTypeNames) { $typeSet[$n] = $true } }
    foreach ($t in $script:allTypes) {
        foreach ($m in $t.Methods) {
            if (-not $m.HasBody) { continue }
            foreach ($ins in $m.Body.Instructions) {
                $code = $ins.OpCode.Code
                $isCall = ($code -eq [DseCecil.Cil.Code]::Call) -or ($code -eq [DseCecil.Cil.Code]::Callvirt) -or ($code -eq [DseCecil.Cil.Code]::Newobj) -or ($code -eq [DseCecil.Cil.Code]::Ldftn) -or ($code -eq [DseCecil.Cil.Code]::Ldvirtftn)
                if (-not $isCall) { continue }
                $op = $ins.Operand
                if (-not ($op -is [DseCecil.MethodReference])) { continue }
                $hit = $false
                if ($targetSet.Count -gt 0 -and $targetSet.ContainsKey($op.Name)) { $hit = $true }
                if ($typeSet.Count -gt 0 -and $typeSet.ContainsKey($op.DeclaringType.FullName)) { $hit = $true }
                if (-not $hit) { continue }
                [void]$rows.Add(("{0}`tIL_{1:X4}`t{2}" -f (Format-MethodSig $m -WithFull), $ins.Offset, (Format-Operand $ins)))
            }
        }
    }
    return $rows
}

# ---------------------------------------------------------------- MAIN
Write-Host ("Assembly : {0}  ({1} types incl. nested)" -f $asmPath, $script:allTypes.Count)
Write-Host ("OutDir   : {0}" -f $OutDir)
Write-Host ("Mode     : {0}" -f $Mode)

$wantTypes = ($Mode -eq 'all' -or $Mode -eq 'types')
$wantMachines = ($Mode -eq 'all' -or $Mode -eq 'machines')
$wantIL = ($Mode -eq 'all' -or $Mode -eq 'il')
$wantCG = ($Mode -eq 'all' -or $Mode -eq 'callgraph')
$wantConst = ($Mode -eq 'all' -or $Mode -eq 'constants')
$wantMono = ($Mode -eq 'all' -or $Mode -eq 'mono')

if ($wantTypes) {
    Write-Host '[00] all types index'
    $lines = New-Object System.Collections.ArrayList
    foreach ($t in $script:allTypes) {
        $base = ''
        if ($t.BaseType) { $base = $t.BaseType.FullName }
        $monoFlag = ''
        if ($base -eq 'UnityEngine.MonoBehaviour') { $monoFlag = 'MB' }
        [void]$lines.Add(("{0}`t{1}`t{2}`t{3}`t{4}`t{5}" -f $t.FullName, $t.Name, $base, $t.IsEnum, $monoFlag, (Format-Attributes $t.CustomAttributes)))
    }
    Write-Utf8 '00-all-types.tsv' $lines

    Write-Host '[01] mono lifecycles'
    $ml = New-Object System.Collections.ArrayList
    foreach ($t in $script:allTypes) {
        $life = @()
        foreach ($mn in @('Update', 'FixedUpdate', 'LateUpdate', 'Start', 'Awake', 'OnEnable', 'OnDisable', 'OnDestroy')) {
            $hit = $t.Methods | Where-Object { $_.Name -eq $mn -and $_.Parameters.Count -eq 0 }
            if ($hit) { $life += $mn }
        }
        $cors = @()
        foreach ($m in $t.Methods) {
            foreach ($a in $m.CustomAttributes) {
                $an = $a.AttributeType.Name
                if ($an -eq 'IteratorStateMachineAttribute' -or $an -eq 'AsyncStateMachineAttribute' -or $an -eq 'RuntimeInitializeOnLoadMethodAttribute') {
                    $cors += ($an + ':' + $m.Name)
                }
            }
        }
        $base = ''
        if ($t.BaseType) { $base = $t.BaseType.FullName }
        if ($life.Count -gt 0 -or $cors.Count -gt 0 -or $base -eq 'UnityEngine.MonoBehaviour') {
            [void]$ml.Add(("{0}`tbase={1}`tlife={2}`tcoroutines={3}" -f $t.FullName, $base, ($life -join ','), ($cors -join ',')))
        }
    }
    Write-Utf8 '01-mono-and-lifecycle.tsv' $ml
}

if ($wantMachines) {
    $groups = [ordered]@{
        '10-machinery-types.txt' = 'Machin|Machinery'
        '20-progress-types.txt' = 'Progress'
        '30-night-types.txt' = 'Night|Sleep|Overnight|DayCycle|EndDay|AdvanceDay|Settle|DayStart|DayEnd|Daily'
        '40-power-types.txt' = 'Batter|Power|Energy'
        '50-ui-machinery.txt' = 'CustomUIProgressBar|CustomUIMachinery|MachineryProgressBar|MachineryPanel|MachineryWidget|ProgressBar'
    }
    foreach ($k in $groups.Keys) {
        Write-Host ("[{0}]" -f $k)
        $rx = $groups[$k]
        $buf = New-Object System.Collections.ArrayList
        foreach ($t in $script:allTypes) {
            if ($t.Name -match $rx -or $t.FullName -match $rx) {
                foreach ($line in (Dump-TypeFull $t)) { [void]$buf.Add($line) }
            }
        }
        Write-Utf8 $k $buf
    }
}

if ($wantIL) {
    $ilTargets = [ordered]@{
        '60-il-machineryhelper.txt' = @('MachineryHelper')
        '61-il-machineprogresshelper.txt' = @('MachineProgressHelper')
        '62-il-machinehelper.txt' = @('MachineHelper')
        '63-il-powerhelper.txt' = @('PowerHelper')
    }
    foreach ($k in $ilTargets.Keys) {
        Write-Host ("[{0}]" -f $k)
        $buf = New-Object System.Collections.ArrayList
        foreach ($tn in $ilTargets[$k]) {
            $t = Get-TypeByName $tn
            if (-not $t) { [void]$buf.Add("TYPE NOT FOUND: $tn"); continue }
            [void]$buf.Add(('#### ' + $t.FullName))
            foreach ($m in $t.Methods) {
                foreach ($line in (Dump-MethodIL $m)) { [void]$buf.Add($line) }
            }
        }
        Write-Utf8 $k $buf
    }
}

if ($wantCG) {
    Write-Host '[70] callgraph'
    $buf = New-Object System.Collections.ArrayList
    $groups2 = [ordered]@{
        'UpdateProcessingTypeMachine' = @('UpdateProcessingTypeMachine')
        'IsProcessingActive' = @('IsProcessingActive')
        'ContinueProgressTypeMachine' = @('ContinueProgressTypeMachine')
        'FinishProgressTypeMachine' = @('FinishProgressTypeMachine')
        'StartProgressTypeMachine' = @('StartProgressTypeMachine')
        'IsProgressTypeMachineFinished' = @('IsProgressTypeMachineFinished')
        'GetProgress' = @('GetProgress')
        'InitProgressTypeMachinery' = @('InitProgressTypeMachinery')
        'ConsumePoweredTag' = @('ConsumePoweredTag')
        'ResetProgress' = @('ResetProgress')
        'get_onOneSecondItemFunc' = @('get_onOneSecondItemFunc', 'set_onOneSecondItemFunc')
        'get_onCycleEndSlotItemFunc' = @('get_onCycleEndSlotItemFunc', 'get_onCycleEndEarlySlotItemFunc', 'get_onCycleEndLateSlotItemFunc')
        'get_onTurnEndSlotItemFunc' = @('get_onTurnEndSlotItemFunc')
        'GetAllPoweredOnMachinery' = @('GetAllPoweredOnMachinery')
        'GetMachinePowerUsage' = @('GetMachinePowerUsage')
        'SimulatePower' = @('SimulatePower')
        'HandlePower' = @('HandlePower')
        'SetupBatterySlot' = @('SetupBatterySlot')
    }
    foreach ($k in $groups2.Keys) {
        [void]$buf.Add('')
        [void]$buf.Add('#' * 100)
        [void]$buf.Add("# CALLERS OF: $k")
        [void]$buf.Add('#' * 100)
        $rows = @(Find-Callers -TargetMethodNames $groups2[$k])
        if ($rows.Count -eq 0) { [void]$buf.Add('  <none>') }
        foreach ($r in $rows) { [void]$buf.Add([string]$r) }
    }
    Write-Utf8 '70-callgraph.txt' $buf
}

if ($wantConst) {
    Write-Host '[80] static const strings'
    $buf = New-Object System.Collections.ArrayList
    foreach ($t in $script:allTypes) {
        $consts = @($t.Fields | Where-Object { $_.HasConstant -and $_.Constant -is [string] })
        if ($consts.Count -eq 0) { continue }
        [void]$buf.Add('#' * 90)
        [void]$buf.Add('# ' + $t.FullName)
        foreach ($f in $consts) { [void]$buf.Add(('  {0} = "{1}"' -f $f.Name, $f.Constant)) }
    }
    Write-Utf8 '80-static-constants.txt' $buf

    Write-Host '[81] string literals matching keywords'
    $kw = @('onOneSecond', 'OneSecond', 'RealTime', 'real_time', 'per second', 'continuous', 'Continuous',
        'nightly', 'Nightly', 'night_', 'work_mode', 'workMode', 'WorkMode', '_night',
        'machinery_drawn_power', 'state_working', 'STATE_WORKING', 'powered', 'tick', 'Tick')
    $buf2 = New-Object System.Collections.ArrayList
    foreach ($t in $script:allTypes) {
        foreach ($m in $t.Methods) {
            if (-not $m.HasBody) { continue }
            foreach ($ins in $m.Body.Instructions) {
                if ($ins.OpCode.Code -ne [DseCecil.Cil.Code]::Ldstr) { continue }
                $s = $ins.Operand
                if (-not ($s -is [string])) { continue }
                foreach ($k in $kw) {
                    if ($s.ToLower().Contains($k.ToLower())) {
                        [void]$buf2.Add(("{0}`tIL_{1:X4}`t{2}`t""{3}""" -f (Format-MethodSig $m -WithFull), $ins.Offset, $k, $s))
                        break
                    }
                }
            }
        }
    }
    Write-Utf8 '81-string-literals-keywords.tsv' $buf2
}

if ($wantMono) {
    Write-Host '[90] lifecycle bodies touching machinery'
    $buf = New-Object System.Collections.ArrayList
    $lifeNames = @('Update', 'FixedUpdate', 'LateUpdate', 'OnSecond', 'OnTick', 'Tick')
    foreach ($t in $script:allTypes) {
        foreach ($m in $t.Methods) {
            if ($lifeNames -notcontains $m.Name) { continue }
            if (-not $m.HasBody) { continue }
            $callees = New-Object System.Collections.ArrayList
            foreach ($ins in $m.Body.Instructions) {
                $op = $ins.Operand
                if (-not ($op -is [DseCecil.MethodReference])) { continue }
                [void]$callees.Add(('{0}::{1}' -f $op.DeclaringType.Name, $op.Name))
            }
            $uniq = @($callees | Select-Object -Unique)
            $machineish = @($uniq | Where-Object { $_ -match 'Machin|Progress|Power|Night|Second|Tick' })
            if ($machineish.Count -gt 0) {
                [void]$buf.Add('#' * 90)
                [void]$buf.Add('# ' + (Format-MethodSig $m -WithFull))
                foreach ($c in $machineish) { [void]$buf.Add('    -> ' + $c) }
            }
        }
    }
    Write-Utf8 '90-mono-update-machinery-callees.txt' $buf
}

# ---- 100 focus: key types full members + selected method IL + extra callgraph
#  Emitted by -Mode focus and included in -Mode all.
if ($Mode -eq 'all' -or $Mode -eq 'focus') {
    Write-Host '[100] focus dump'

    # A. full member listings (fields / properties / method signatures), no IL
    $fullTypes = @(
        'ModHook', 'ModHelper', 'ModLoader', 'ModManifest', 'ModConfig', 'ModUIManager',
        'IMod', 'ModSource', 'ModCapability', 'ModSteamUse', 'ModTrustState', 'ModListVerdict',
        'TurnManager', 'ChemicalHelper', 'NightLog', 'MachineStorageCoordinator',
        'MachineHeatingPlate', 'MachineFridge', 'MachineChemFinisher', 'MachineAutoButcher',
        'MachineFurnace', 'MachineHydroponic', 'MachinePrinter', 'MachineDesequencer',
        'MachineDnaManipulator', 'MachineWineRack', 'MachinePurifier', 'MachineEvaporator',
        'MachineMoistureFarm', 'MachineProjector', 'MachineAlarm', 'MachineRAS', 'MachineRecharger',
        'MachineDealMaker', 'MachineBottlePrinter', 'MachineBoxDispenser', 'MachineFeedDispenser',
        'MachineMeatCulture', 'MachineBlender', 'MachineRAS',
        'HydroponicHelper', 'ShipHelper', 'EmporiumEntry', 'AquacultureHelper',
        'EquipmentHelper', 'ModuleHelper', 'MachineTurboBoosterAdv'
    )
    $buf = New-Object System.Collections.ArrayList
    foreach ($tn in $fullTypes) {
        $t = Get-TypeByName $tn
        if (-not $t) { [void]$buf.Add("TYPE NOT FOUND: $tn"); continue }
        foreach ($line in (Dump-TypeFull $t)) { [void]$buf.Add($line) }
    }
    Write-Utf8 '100-focus-type-members.txt' $buf

    # B. IL of every method in the listed types
    $ilAll = @('ModHook', 'TurnManager', 'MachineHeatingPlate', 'MachineFridge',
        'MachineChemFinisher', 'MachineAutoButcher', 'NightLog', 'MachineStorageCoordinator')
    $buf = New-Object System.Collections.ArrayList
    foreach ($tn in $ilAll) {
        $t = Get-TypeByName $tn
        if (-not $t) { [void]$buf.Add("TYPE NOT FOUND: $tn"); continue }
        [void]$buf.Add('#### ' + $t.FullName)
        foreach ($m in $t.Methods) {
            foreach ($line in (Dump-MethodIL $m)) { [void]$buf.Add($line) }
        }
    }
    Write-Utf8 '101-il-focus-types.txt' $buf

    # C. IL of selected methods only (PlayerStore is huge: night settlement only)
    $ilPick = [ordered]@{
        'PlayerStore' = @('EndNight', 'EndDay', 'CanEndDay', 'HandlePower', 'AddNightLog')
        'ChemicalHelper' = @('RunNightlyChemicalSimulation', 'InitContainerTempFunction')
        'MapUIManager' = @('Sleep')
        'EmporiumEntry' = @('Update', 'OneSecPrefixFunction', 'GetAllItems')
    }
    $buf = New-Object System.Collections.ArrayList
    foreach ($tn in $ilPick.Keys) {
        $t = Get-TypeByName $tn
        if (-not $t) { [void]$buf.Add("TYPE NOT FOUND: $tn"); continue }
        foreach ($mn in $ilPick[$tn]) {
            $found = $false
            foreach ($m in $t.Methods) {
                if ($m.Name -eq $mn) {
                    foreach ($line in (Dump-MethodIL $m)) { [void]$buf.Add($line) }
                    $found = $true
                }
            }
            if (-not $found) { [void]$buf.Add("METHOD NOT FOUND: $tn::$mn") }
        }
    }
    Write-Utf8 '102-il-night-settlement.txt' $buf

    # D. bodies of compiler-generated lambdas (real onOneSecond / onTurnEnd / onCycleEnd impls)
    $buf = New-Object System.Collections.ArrayList
    $lambdaRx = 'b__\d+_\d+$'
    $ownerRx = 'MachineAutoButcher|MachineChemFinisher|MachineFridge|MachineHeatingPlate|MachineryHelper|ShipHelper|PlayerStore|TurnManager|ChemicalHelper|AmenitiesItemDirectory|EquipmentHelper|HydroponicHelper'
    foreach ($t in $script:allTypes) {
        if ($t.FullName -notmatch $ownerRx) { continue }
        if ($t.Name -notmatch '^<>c($|__)') { continue }
        $interesting = $false
        foreach ($m in $t.Methods) {
            if ($m.Name -notmatch $lambdaRx) { continue }
            if (-not $m.HasBody) { continue }
            foreach ($ins in $m.Body.Instructions) {
                $op = $ins.Operand
                if ($op -is [DseCecil.MethodReference] -and $op.DeclaringType.FullName -match 'MachineryHelper|MachineProgressHelper|MachineHelper|PowerHelper') { $interesting = $true }
            }
            if ($interesting) { break }
        }
        if (-not $interesting) { continue }
        [void]$buf.Add('#### ' + $t.FullName)
        foreach ($m in $t.Methods) {
            if ($m.Name -notmatch $lambdaRx) { continue }
            foreach ($line in (Dump-MethodIL $m)) { [void]$buf.Add($line) }
        }
    }
    Write-Utf8 '103-il-lambda-bodies.txt' $buf

    # E. callers of night / turn settlement entry points
    $buf = New-Object System.Collections.ArrayList
    $ent = [ordered]@{
        'PlayerStore.EndNight' = @('EndNight')
        'PlayerStore.EndDay' = @('EndDay')
        'MapUIManager.Sleep' = @('Sleep')
        'TurnManager.NextTurn' = @('NextTurn')
        'TurnManager.NextTurnShip' = @('NextTurnShip')
        'TurnManager.NextTurnRaid' = @('NextTurnRaid')
        'ChemicalHelper.RunNightlyChemicalSimulation' = @('RunNightlyChemicalSimulation')
        'ModHook.FireOnHandlingNightlyServicesEarly' = @('FireOnHandlingNightlyServicesEarly')
        'ModHook.FireOnHandlingNightlyServicesLate' = @('FireOnHandlingNightlyServicesLate')
        'ModHook.FireOnGoingSleepEarly' = @('FireOnGoingSleepEarly')
        'MachineryHelper.InitDrawTypeMachinery' = @('InitDrawTypeMachinery')
        'MachineryHelper.InitMachinery' = @('InitMachinery')
        'MachineProgressHelper.InitProgressTypeMachine' = @('InitProgressTypeMachine')
        'MachineProgressHelper.AddRequiredMachineTag' = @('AddRequiredMachineTag')
        'ChemicalHelper.InitContainerTempFunction' = @('InitContainerTempFunction')
        'MachineHeatingPlate.HandleHeating' = @('HandleHeating')
        'EmporiumEntry.Update' = @('Update')
    }
    foreach ($k in $ent.Keys) {
        [void]$buf.Add('')
        [void]$buf.Add('#' * 100)
        [void]$buf.Add("# CALLERS OF: $k")
        [void]$buf.Add('#' * 100)
        $rows = @(Find-Callers -TargetMethodNames $ent[$k])
        if ($rows.Count -eq 0) { [void]$buf.Add('  <none>') }
        foreach ($r in $rows) { [void]$buf.Add([string]$r) }
    }
    Write-Utf8 '104-callgraph-settlement.txt' $buf
}

Write-Host 'DONE.'
