# 《深空当铺：可能是偷的》游戏侧事实侦察报告（Recon A）

> 对象：`D:\SteamLibrary\steamapps\common\Probably Stolen`
> 方法：用游戏自带的 Mono.Cecil 重打包版 `DseCecil.dll` 直接读 `Assembly-CSharp.dll` 的**元数据 + IL 指令**，
> 以及分析创意工坊里已在运行的 mod DLL。**本报告不含任何原版 C# 源码**；所有伪码都是"由 IL 转写"。
> 生成脚本：`scripts/dump_game_symbols.ps1`（可复现）；原始导出：`docs/recon/raw/`（索引见第 16 节）。
>
> 证据标注约定：**[IL]** = IL 指令直读；**[元数据]** = Cecil 读到的类型/字段/方法签名；**推断** = 由 IL 语义推出但未直接验证；**未确认** = 没查到。

---

## 0. TL;DR（给实现计划的 10 条硬事实）

1. **本作没有「机器类」**。机器 = `GameItem` 实例 + 一组 `TagSystem` 字符串标签。没有 `Machine`/`MachineBase`/`MonoBehaviour` 承载机器。
   所以「机器状态机」= `GameItem.state` 字典里的几个标签值。**[IL+元数据]**
2. **机器上没有 `Update`/`FixedUpdate`/协程**。机器不是 MonoBehaviour，全部逻辑由外部驱动器调用。**[元数据]**
3. 原版**确实已有「按秒持续工作」路径**：`GameItemFunc.onOneSecondItemFunc`（`Action<GameItem,GameInventory,SlotMarker>`），
   由 `EmporiumEntry.Update()` 里一个真实的 `Time.deltaTime` 累加器每秒派发一次。目前使用者：
   `MachineHeatingPlate`、`MachineFridge`、`MachineChemFinisher`、`MachineAutoButcher`、`AmenitiesItemDirectory.GeneScanner`、
   `ChemicalHelper.InitContainerTempFunction`。**[IL]**
4. 你说的"少数机器用持续工作模式"精确成立；但**日结机器占绝大多数**，它们走 `onCycleEndSlotItemFunc`（店内）或 `onTurnEndSlotItemFunc`（飞船）。**[IL/调用图]**
5. **进度体系有两套，标签键名完全不同**，不能混用：
   - `MachineProgressHelper`（店内机器：`MachinePrinter`/`MachineDesequencer`/`MachineDnaManipulator`/`MachineHydroponic`）用 `MACHINE_PROGRESS_CURRENT_TAG`/`MACHINE_PROGRESS_TARGET_TAG`/`MACHINE_STATE_TAG`。
   - `MachineryHelper`（飞船系统：`InitProgressTypeMachinery`）用 `PROCESSING_CURRENT_PROGRESS_INT`/`PROCESSING_MAX_PROGRESS_INT`/`PROCESSING_PROGRESS_SPEED_INT`。
6. `MachineProgressHelper.ContinueProgressTypeMachine(machine)` 就是 `progress += CURRENT_PROCESSING_SPEED_TAG`，**不做 clamp**；
   `IsProgressTypeMachineFinished(machine)` = `progress >= target`；完成判定后由调用方 `FinishProgressTypeMachine` + 产出。
   这套 API 天然就是"每调用一次推进一格"，把它改成"每秒调用一次"就是 Minecraft 熔炉。**[IL]**
7. **进度条 UI 已经现成**：`MachineryProgressBar(float value, int width)` 是**纯程序化**的 `PixelElement`/`MachineryWidget`
   （frame+fill 两个 `TreeNodeRender`），而且**原版代码里目前没有任何地方实例化它**（只有自引用）——等于免费可用的控件。**[IL]**
   另外 tooltip 里的进度条走 `RichTextBuilder.AddProgressBar(ratio, length, ...)`，`MachineryHelper.CreateMachineryTooltip` 与 `MachineProgressHelper.CreateMachineTooltip` 已在用。**[IL]**
8. **电力判定在夜间结算时一次性做**，不是每 tick 做：`PowerHelper.HandlePower(isFromShip)` 在 `PlayerStore.EndNight()` / `TurnManager.NextTurnShip|Raid()` 里执行，
   把结果写成标签 `is_machinery_powered` / `machinery_received_power`。**每帧路径里没有"扣电"逻辑**。**[IL]**
9. **存档自动兼容**：`SaveItemNode.itemState` 直接序列化整个 `TagSystem`（`_keys`/`_values` 平行数组）。只要自定义进度存在标签里就自动进存档；
   注意"空标签"（未启用且全值为 0/空串）会被序列化时丢弃。**[IL]**
10. **游戏自带完整原生 Mod 平台**：`0Harmony 2.4.2.0` 与 `DseCecil 0.11.6.0` 都是 `Assembly-CSharp` 的**直接引用**；
   有 `ModLoader`/`IMod`/`ModManifest`/`ModHook`（50+ 个有序事件钩子，含 6 个夜间结算钩子）/`ModReflect`（反射封装）。**[元数据]**

---

## 1. 环境与版本事实

| 项 | 值 | 证据 |
|---|---|---|
| 游戏名 | Probably Stolen /《深空当铺：可能是偷的》 | `appmanifest_4348910.acf` |
| Steam appid | **4348910** | `appmanifest_4348910.acf` |
| Steam buildid | **26525552** | `appmanifest_4348910.acf` `"buildid" "26525552"` |
| 游戏版本 | **0.46D** | `Player.log`: `[ModLoader] audit: game 0.46D, ...` |
| Unity | **2021.3.45f2 (88f88f591b2e)** | `Probably Stolen.exe` ProductVersion；`Player.log`: `Initialize engine version: 2021.3.45f2 (88f88f591b2e)` |
| 脚本后端 | **Mono**（非 IL2CPP） | `Player.log`: `Mono path[0] = '.../Probably Stolen_Data/Managed'`；`MonoBleedingEdge/etc` |
| 脚本程序集 | `Probably Stolen_Data\Managed\Assembly-CSharp.dll`（4,820,224 B，2788 个类型含嵌套） | 直接读取 |
| 序列化 | Newtonsoft.Json 13.0.0.0；存档为 `.es3`（Easy Save 3） | 程序集引用；存档目录 |
| 存档目录 | `C:\Users\<u>\AppData\LocalLow\Questing Goose Studio\Probably Stolen\` | 实测 |
| 本地 mod 目录 | `<游戏根>\Mods`（当前 0 个）；创意工坊 16 个 | `Player.log` |
| 自带 Harmony | **0Harmony 2.4.2.0**（`Managed\0Harmony.dll`，2477320 B） | `Assembly-CSharp` 引用表 + 版本读取出 |
| 自带 Cecil | **DseCecil 0.11.6.0**（namespace `DseCecil`，`Mono.Cecil` 重打包） | `Assembly-CSharp` 引用表 |

**注意**：本安装是 **Mono 构建，不是 IL2CPP**，因此可以 Harmony patch、可以直接反射、可以直接引用 `Assembly-CSharp` 编译。
`0Harmony` 与 `DseCecil` 是游戏自己用的（`ModLoader` 加载 mod 时打补丁、`ModScanner` 静态扫描 mod 程序集安全属性），
不是玩家额外装的 —— 这意味着 mod 里写 `[HarmonyPatch]` 是**官方支持的路径**（实测 mod `VanillaMachineAnimations` 就是这么做的）。

---

## 2. 核心认知重构：本作没有「Machine 类」

这是最重要的一条，会直接改变实现方案。

### 2.1 机器就是 `GameItem`

`MachineFurnace::Furnace()`、`MachineHeatingPlate::HeatingPlate()` 等都是 **`public static GameItem` 工厂方法**，
返回一个普通 `GameItem`。`MachineFurnace` / `MachineHeatingPlate` / `MachinePrinter` 这些类型本身都是
`base = System.Object` 的**静态工具类**，**不是** MonoBehaviour，**没有实例状态**。**[元数据]**

```
TYPE MachineHeatingPlate [class]              base=System.Object   FIELDS: const strings only
TYPE MachineFurnace     [class]              base=System.Object   FIELDS: (none)
TYPE MachineFridge      [class]              base=System.Object
```
（`raw/100-focus-type-members.txt`、`raw/105-il-realtime-machines.txt`）

### 2.2 机器状态 = `GameItem.state`（`TagSystem`）

```
GameItem
  TagSystem <state>k__BackingField        // get_state() / set_state()
  TagSystem <modifiedState>k__BackingField
```
`TagSystem` 只有一个字段：`Dictionary<String, TagState> dict`。
`TagState` 的字段：`identifier`, `identifierName`, `valueEnabled`, `valueString`, `valueInt`, `valueFloat`, `valueLong`, `valueDouble`, `valueBool`。**[元数据]**

`GameItem` 上的标签操作 API（全部 public）：
```
Boolean  IsTag(string tagName)
TagState GetTagReadonly(string tagName)          // 只读视图（返回的 TagState 不是副本，但改它不触发校验）
GameItem ModifyTag(string tagName, Action<TagState> action, Boolean skipValidate)
Boolean  EnableTag(string tagName, Boolean skipValidate)
Boolean  DisableTag(string tagName, Boolean skipValidate)
Boolean  SetEnableDisableTag(string tagName, Boolean isEnabled)
```
`TagState` 上的链式 API（都 `return this`）：
```
bool IsEnabled()  TagState SetEnabled(bool)  Enable()  Disable()  ToggleEnabled()
string GetString()  int GetInt()  float GetFloat()  long GetLong()  double GetDouble()  bool GetBool()
TagState SetString(string)  SetInt(int)  SetFloat(float)  SetLong(long)  SetDouble(double)  SetBool(bool)
TagState Set(TagState)  Reset()  Clone()  Destroy()
```
**结论**：`MachineProgressBar`、进度条 UI、状态机全部只能读这些标签。**没有可供继承/重写的机器类。**

### 2.3 「机器」的识别标志

| 判定 | 表达式 | 证据 |
|---|---|---|
| 是不是机器 | `item.IsTag("machinery")` | `MachineryHelper.MACHINERY_TAG = "machinery"`；`MachineryHelper.CanMachineOutput` IL |
| 有没有通电 | `item.GetTagReadonly("is_machinery_powered").GetBool()` | `MachineryHelper.IsMachineryToggleOn` IL |
| 本回合有没有分到电 | `item.GetTagReadonly("machinery_received_power").GetBool()` | `MachineryHelper.CanMachineOutput` IL |
| 是「进度型」机器（**新版/飞船用**） | `item.IsTag("IS_PROCESSING_TYPE_MACHINE")` | `MachineryHelper.IsProcessingActive` IL |
| 是「抽电型」机器 | `item.IsTag("IS_DRAW_TYPE_MACHINE")` | `MachineryHelper.IsDrawSystemCharged` IL |
| 是「进度型」机器（**店内用**） | `item.IsTag("PROGRESS_TYPE_MACHINE_TAG")` | `MachineProgressHelper.InitProgressTypeMachine` IL |
| 工作状态（店内） | `item.GetTagReadonly("MACHINE_STATE_TAG").GetString()` ∈ {`"STATE_READY"`,`"STATE_WORKING"`} | `MachineProgressHelper.GetMachineState` IL |
| 工作状态（飞船） | `item.GetTagReadonly("IS_ACTIVE_PROCESSING_BOOL").GetBool()` | `MachineryHelper.IsProcessingActive` IL |

---

## 3. 机器的构造入口（三条路 + 一条老路）

所有机器工厂最后都会落到下面三种初始化之一（调用图见 `raw/104-callgraph-settlement.txt`）：

### 3.1 `MachineryHelper.InitMachinery(GameItem item, int drawnPower, bool isTogglable)` — public static
基础机器（无进度）。**[IL]** 做的事：
- `item.SetGameItemType("MACHINE")` → `item.EnableTag("machinery", false)` → `item.SetType("machinery")`
- `ModifyTag("machinery_drawn_power", …= drawnPower)`、`ModifyTag("MACHINERY_DRAWN_POWER_BASE", …= drawnPower)`
- `ModifyTag("is_machinery_powered", … = true)`（lambda `b__23_2`：`Enable().SetBool(true)`）
- `ModifyTag("machinery_received_power", … = false)`（lambda `b__23_3`：`Enable().SetBool(false)`）
- `item.EnableTag("IMPORTANT_TAG", false)`
- `AudioHelper.InitMetalMachine(item)`
- 若 `isTogglable`：注册 `mayToggleSlotItemFunc`/`canToggleSlotItemFunc`
- 总是注册 `onToggleSlotItemFunc = (item, inv, slot) => 切换 is_machinery_powered`

### 3.2 `MachineryHelper.InitProgressTypeMachinery(GameItem item, int drawnPower, int progressSpeed, bool isBatteryPowered)` — public static
**「进度型」机器 → 逐回合（不是逐秒）推进**。先调 `InitMachinery(item, drawnPower, false)`，然后：**[IL]**
```
if (isBatteryPowered) item.EnableTag("IS_BATTERY_POWERED_TAG", false)
item.EnableTag("IS_PROCESSING_TYPE_MACHINE", false)              // 打开
item.ModifyTag("IS_ACTIVE_PROCESSING_BOOL",      s => s.Enable().SetBool(false))
item.ModifyTag("PROCESSING_CURRENT_PROGRESS_INT",s => s.Enable().SetInt(0))
item.ModifyTag("PROCESSING_MAX_PROGRESS_INT",    s => s.Enable().SetInt(0))
item.ModifyTag("PROCESSING_PROGRESS_SPEED_INT",      s => s.Enable().SetInt(progressSpeed))
item.ModifyTag("PROCESSING_PROGRESS_SPEED_BASE_INT", s => s.Enable().SetInt(progressSpeed))
item.EnableTag("IS_PROCESSING_TYPE_MACHINE", false)              // 再打开一次（原版重复调用）
item.ModifyTag("LOW_POWER_MODE_BOOL", s => s.Enable().SetBool(true))   // 初始 true
item.onTurnEndSlotItemFunc += (i, inv, slot) => MachineryHelper.UpdateProcessingTypeMachine(i)
```
调用者只有两个：`ShipHelper::InitHydroponicSystem`、`ShipHelper::InitBioPrinterSystem`。**[调用图]**

### 3.3 `MachineProgressHelper.InitProgressTypeMachine(GameItem machine, int baseProcessingSpeed, bool useDefaultTooltip)` — public static
**「进度型」机器 → 逐"夜晚周期"推进（店内）**。**[IL]**
```
machine.EnableTag("PROGRESS_TYPE_MACHINE_TAG", false)                                   // 打开
ModifyTag("MACHINE_STATE_TAG",             s => s.Enable().SetString("STATE_READY"))
ModifyTag("MACHINE_PROGRESS_CURRENT_TAG",  s => s.Enable().SetInt(0))
if (useDefaultTooltip) EnableTag("PROGRESS_TYPE_DEFAULT_TOOLTIP", false) else DisableTag(...)
ModifyTag("BASE_PROCESSING_SPEED_TAG",     s => s.Enable().SetInt(baseProcessingSpeed))
ModifyTag("CURRENT_PROCESSING_SPEED_TAG",  s => s.Enable().SetInt(baseProcessingSpeed))
```
调用者：`MachinePrinter::Printer`、`MachineDesequencer::Desequencer`、`MachineDnaManipulator::DnaManipulator`、`MachineHydroponic::Hydroponic`。**[调用图]**

### 3.4 `MachineryHelper.InitDrawTypeMachinery(GameItem item, int drawnPower, int targetPower, bool slotedCheck)` — public static
「抽电/充能型」机器（导航系统）。初始化 `IS_DRAW_TYPE_MACHINE`、`DRAW_CURRENT_INT=0`、`DRAW_TARGET_INT`、
`DRAW_CONSUMPTION_BACKUP_INT`，并注册 `onTurnEndSlotItemFunc`（`b__3`）。调用者：`ShipHelper::InitNavigationSystem`。**[IL/调用图]**

> 注意：`InitDrawTypeMachinery` 的 lambda `<>c__DisplayClass26_0::<InitDrawTypeMachinery>b__3(GameItem,GameInventory,SlotMarker)`
> 才是逐回合逻辑（内部调 `IsDrawSystemCharged` / `ConsumePoweredTag`），本报告未逐条转写（**未确认**细节）。

### 3.5 商店/飞船的分界
- 店内机器（furniture）：`EmporiumEntry` 的若干 `GameInventory` 元素里，**没有** `machinery` 之外的特殊容器。
- 飞船机器：挂在 `GameMaster.current.shipManager.ship` 的图里。`MachineryHelper.GetAllPoweredOnMachinery(isFromShip)` 的
  `isFromShip=true` 分支走 `shipManager.ship` 的 `GraphUtils.FindAllChildrenType(...)`；`false` 分支走 `raidManager.GetAllGameItemExcludeOnShip()`。**[IL]**

---

## 4. 两套并行的进度体系（**关键**）

> 两套系统的**存储键完全不同**，混用等于什么都不会发生。这是最容易踩的坑。

### 4.1 对照表（标签键 → 常量字段 → 实际字符串值）

| 用途 | `MachineProgressHelper`（店内） | `MachineryHelper`（飞船） |
|---|---|---|
| 类型标志 | `PROGRESS_TYPE_MACHINE_TAG` = `"PROGRESS_TYPE_MACHINE_TAG"` | `IS_PROCESSING_TYPE_MACHINE` = `"IS_PROCESSING_TYPE_MACHINE"` |
| 状态机 | `MACHINE_STATE_TAG` = `"MACHINE_STATE_TAG"`（string） | `IS_ACTIVE_PROCESSING_BOOL` = `"IS_ACTIVE_PROCESSING_BOOL"`（bool） |
| 状态值 | `STATE_WORKING`=`"STATE_WORKING"`、`STATE_READY`=`"STATE_READY"` | （无） |
| 当前进度 | `MACHINE_PROGRESS_CURRENT_TAG` | `PROCESSING_CURRENT_PROGRESS_INT` |
| 目标进度 | `MACHINE_PROGRESS_TARGET_TAG` | `PROCESSING_MAX_PROGRESS_INT` |
| 速度 | `CURRENT_PROCESSING_SPEED_TAG` / `BASE_PROCESSING_SPEED_TAG` | `PROCESSING_PROGRESS_SPEED_INT` / `PROCESSING_PROGRESS_SPEED_BASE_INT` |
| 默认 tooltip | `PROGRESS_TYPE_DEFAULT_TOOLTIP` | （无） |
| 低电模式 | （无） | `LOW_POWER_MODE_BOOL` |
| 电池供电 | （无） | `IS_BATTERY_POWERED_TAG` |

来源：`raw/80-static-constants.txt`（Cecil 读 `Field.HasConstant`，是编译期真常量，不是猜的）。

### 4.2 店内进度 API 的精确语义（由 IL 转写）

**`StartProgressTypeMachine(GameItem machine, GameItem sourceItem)`** **[IL]**
```
machine.ModifyTag("MACHINE_STATE_TAG", s => s.Enable().SetString("STATE_WORKING"), false)
if (!sourceItem.IsTag("PROGRESS_ITEM_TAG")) { Debug.Log("The source item is not a progress item"); return; }
machine.ModifyTag("MACHINE_PROGRESS_CURRENT_TAG", p => p.Enable().SetInt(0), false)
target = sourceItem.GetTagReadonly("PROGRESS_ITEM_TARGET_TAG").GetInt()
machine.ModifyTag("MACHINE_PROGRESS_TARGET_TAG", p => p.Enable().SetInt(target), false)
```
**`StartProgressTypeMachine(GameItem machine, int targetAmount)`**：同上，只是跳过 sourceItem 检查，直接用 `targetAmount`。

**`ContinueProgressTypeMachine(GameItem machine)`** **[IL]**
```
speed = machine.GetTagReadonly("CURRENT_PROCESSING_SPEED_TAG").GetInt()
machine.ModifyTag("MACHINE_PROGRESS_CURRENT_TAG",
    p => { p.Enable(); p.SetInt(p.GetInt() + speed); }, false)
```
→ **一次调用推进一格，无 clamp，不检查是否已到目标。**

**`FinishProgressTypeMachine(GameItem machine)`** **[IL]**
```
machine.ModifyTag("MACHINE_STATE_TAG",            s => s.Enable().SetString("STATE_READY"), false)
machine.ModifyTag("MACHINE_PROGRESS_CURRENT_TAG", p => p.Enable().SetInt(0), false)
```
→ 只复位状态，**不产出任何东西**。产出由调用方自己接着做（例如 `MachinePrinter.FinishPrinting`）。

**`IsProgressTypeMachineFinished(GameItem machine)`** **[IL]**
```
return machine.GetTagReadonly("MACHINE_PROGRESS_CURRENT_TAG").GetInt()
    >= machine.GetTagReadonly("MACHINE_PROGRESS_TARGET_TAG").GetInt();
```
（IL 是 `clt` + `ceq`，等价于 `>=`）

**`GetProgress(GameItem machine)`** → `ValueTuple<int,int>`：`Item1 = current`，`Item2 = target`。**[IL]**
**`GetMachineState(GameItem machine)`** → `machine.GetTagReadonly("MACHINE_STATE_TAG").GetString()`。**[IL]**

### 4.3 飞船进度 API 的精确语义（`MachineryHelper`）

**`UpdateProcessingTypeMachine(GameItem item)`** — public static，**这就是"推进一格"**。**[IL]**
```
if (!item.IsTag("IS_PROCESSING_TYPE_MACHINE")) return;
if (!CanMachineOutput(item)) { ConsumePoweredTag(item); return; }   // 没电/没分到电 → 直接不推进
ConsumePoweredTag(item);                                            // 消耗"本回合已供电"标记
current = item.GetTagReadonly("PROCESSING_CURRENT_PROGRESS_INT").GetInt();
max     = item.GetTagReadonly("PROCESSING_MAX_PROGRESS_INT").GetInt();
speed   = item.GetTagReadonly("PROCESSING_PROGRESS_SPEED_INT").GetInt();
newProgress = current + speed;
if (newProgress > max) newProgress = max;
if (current >= max) return;                                        // 已完成就不再写
item.ModifyTag("PROCESSING_CURRENT_PROGRESS_INT", t => t.SetInt(newProgress), false);
```
**`CanMachineOutput(GameItem)`** = `IsTag("machinery") && is_machinery_powered && machinery_received_power`。**[IL]**
**`IsProcessingActive(GameItem)`** = `IsTag("IS_PROCESSING_TYPE_MACHINE") && IS_ACTIVE_PROCESSING_BOOL`。**[IL]**
**`ConsumePoweredTag(GameItem)`** = `ModifyTag("machinery_received_power", t => t.Enable().SetBool(false))`。**[IL]**

> **对比结论**：飞船那套 `UpdateProcessingTypeMachine` **已经内置"没电就暂停"**（`CanMachineOutput` 短路）。
> 店内那套没有 —— 电是夜间一次性判定，白天不存在"没电"概念。**做"没电暂停"必须自己实现判定。**

### 4.4 逐回合怎么被驱动？—— 两类 delegate 的分工

`GameItemFunc`（`GameItem` 的基类）上有一整排回调字段，全部是 `Action<GameItem, GameInventory, SlotMarker>`：**[元数据]**

| 字段 | 何时被调用 | 驱动力来源 |
|---|---|---|
| `onOneSecondItemFunc` | **每秒一次（真实时间）** | `EmporiumEntry.Update()` 的 `Time.deltaTime` 累加器 |
| `onTurnEndSlotItemFunc` | 每次「回合结束」 | `TurnManager.NextTurnShip()` / `NextTurnRaid()` |
| `onCycleEndEarlySlotItemFunc` | 夜晚结算 · 早期 | `PlayerStore.EndNight()` |
| `onCycleEndSlotItemFunc` | 夜晚结算 · 主段 | `PlayerStore.EndNight()` |
| `onCycleEndLateSlotItemFunc` | 夜晚结算 · 晚期 | `PlayerStore.EndNight()` |
| `onActivateSlotItemFunc` | 玩家手动激活 | UI 交互 |
| `onToggleSlotItemFunc` | 玩家开关机 | UI 交互 |
| `onSlotAddItemEndFunc` / `onSlotRemoveItemEndFunc` | 槽位增删（后置） | 物品搬运 |
| `onLoaded` | 存档加载后 | `MachineHelper.OnLoad` 等 |
| `onThisTargetItemFunc` / `onItemTargetItemFunc` | 物品相互使用 | 玩家交互 |

**调用时传入的第三个参数（`SlotMarker`）**：
- 夜晚/回合派发时 = `item.GetIncompleteSlotInInventory()`（`GameItem` 的 public 方法）**[IL]**
- **每秒派发时 = `null`**（`EmporiumEntry.Update` IL：`Invoke(item, item.get_parentInventory(), null)`）**[IL]**
  → **`onOneSecondItemFunc` 的处理器必须能接受 `slot == null`。**

---

## 5. 四种工作模式的真实表示

**不存在一个 `WorkMode` 枚举**（我把 2788 个类型里 98 个 enum 全过了一遍，`raw/00-all-types.tsv` 里没有任何机器工作模式枚举）。
"模式"是**用哪个 delegate 槽位实现**来区分的。这就是四种模式的真实表示：

### 模式 A：夜间/回合结算（占绝大多数）
- 表现：注册 `onCycleEndSlotItemFunc`（店内）或 `onTurnEndSlotItemFunc`（飞船）；白天什么都不做，结算时一次算完。
- 判定"什么时候工作"：不判定，直接被结算流程统一调用。
- 典型：`MachineFurnace`、`MachineEvaporator`、`MachinePurifier`、`MachinePrinter`、`MachineProjector`、`MachineMoistureFarm`、`MachineWineRack`、`MachineRecharger`、`MachineMeatCulture`、`ShipHelper::Init*System` 全家。

### 模式 B：主动/手动（玩家点按钮）
- 表现：`onActivateSlotItemFunc`（`MachineDealMaker`、`MachineStorageCoordinator`）或 `onToggleSlotItemFunc`（开关机）。
- 典型：`MachineDealMaker::CanActivate`/`TryActivate`（`public static`）。

### 模式 C：持续实时（每秒）—— **这正是用户想扩展的模式**
- 表现：注册 `onOneSecondItemFunc`，每秒被 `EmporiumEntry.Update()` 调一次。
- 完整名单（**全程序集仅 6 处注册**，`raw/104-callgraph-settlement.txt` 的 `get_onOneSecondItemFunc` 段）：
  1. `MachineHeatingPlate::HeatingPlate()` → `b__4`
  2. `MachineFridge::Fridge()` → `b__5`
  3. `MachineChemFinisher::ChemFinisher()`
  4. `MachineAutoButcher::CreateAutoButcher()`
  5. `AmenitiesItemDirectory::GeneScanner()`
  6. `ChemicalHelper::InitContainerTempFunction()`（物品容器温度，不是机器）

### 模式 D：容器/被动
- 表现：不注册 tick，只挂 `mayInventoryAddItemFunc` / 物品 feature（保鲜、冷冻、陈化）。
- 但注意：`MachineFridge` **同时**是 C 和 D —— 它用 `onCycleEndSlotItemFunc` 做"夜间保鲜标记"、用 `onOneSecondItemFunc` 做"实时降温"。

### 5.1 全机器 tick 注册矩阵（证据文件 `raw/109-machine-tick-matrix.tsv`）

> 由 IL 扫描得出。`onCycleEnd*` = 夜间；`onTurnEnd` = 飞船回合；`onOneSecond` = 实时；`onActivate/onToggle` = 手动。
> `@Helper.Method` 表示该工厂调用了哪个初始化 helper。

| 类型 | 注册的 delegate / 调用的 helper |
|---|---|
| `MachineFurnace` | `@InitMachinery`, **`onCycleEnd`**, `onSlotAddItemEnd`, `onSlotRemoveItemEnd` |
| `MachineEvaporator` | `@InitMachinery`, **`onCycleEnd`**, 槽位增删 |
| `MachinePurifier` | `@InitMachinery`, **`onCycleEnd`**, 槽位增删 |
| `MachineMoistureFarm` | `@InitMachinery`, **`onCycleEnd`**, 槽位增删 |
| `MachineProjector` | `@InitMachinery`, **`onCycleEnd`**, 槽位增删 |
| `MachineWineRack` | `@InitMachinery`, **`onCycleEnd`**, `onSlotAddItemLate`, `onSlotRemoveItemLate` |
| `MachineRecharger` | **`onCycleEnd`**, 槽位增删 |
| `MachineMeatCulture` | **`onCycleEnd`** |
| `MachinePrinter` | `@InitMachinery`, `@MachineProgressHelper.InitProgressTypeMachine`, `@FinishProgressTypeMachine`, **`onCycleEnd`**, 槽位增删 |
| `MachineDesequencer` | `@InitMachinery`, `@MachineProgressHelper.InitProgressTypeMachine`, **`onCycleEnd`**, 槽位增删 |
| `MachineDnaManipulator` | `@InitMachinery`, `@MachineProgressHelper.InitProgressTypeMachine`, `@Start/Continue/Finish`, **`onCycleEnd`**, `onToggle`, `onThisTarget`, `onLoaded` |
| `MachineHydroponic` | `@InitMachinery`, `@MachineProgressHelper.InitProgressTypeMachine`, `@ContinueProgressTypeMachine`, **`onCycleEnd`** |
| `MachineAlarm` | `@InitMachinery`, **`onCycleEndEarly`**, **`onCycleEnd`**, 槽位增删 |
| `MachineRAS` | `@InitMachinery`, **`onCycleEndEarly`**, **`onCycleEnd`**, `onLoaded`, 槽位增删 |
| `MachineDealMaker` | `@InitMachinery`, **`onActivate`**, 槽位增删 |
| `MachineStorageCoordinator` | **`onActivate`** |
| `MachineBottlePrinter` | `onItemTargetThis`, `onLoaded` |
| `MachineFeedDispenser` | `onLoaded`, `onToggle`, 槽位增删 |
| `MachineBlender` | 槽位增删 |
| `MachineCassettePlayer` | `onLoaded`, 槽位增删（Late 版） |
| **`MachineHeatingPlate`** | **`onOneSecond`**, 槽位增删 |
| **`MachineFridge`** | `@InitMachinery`, **`onOneSecond`**, **`onCycleEnd`**, `onLoaded` |
| **`MachineChemFinisher`** | **`onOneSecond`**, 槽位增删 |
| **`MachineAutoButcher`** | **`onOneSecond`**, **`onCycleEndLate`**, `onLoaded`, 槽位增删, `onThisTarget` |
| `VendingMachineHelper` | `@InitMachinery`, **`onCycleEnd`**, `onLoaded`, 槽位增删 |
| `VendingFountainHelper` | `@InitMachinery`, **`onCycleEndLate`**, `onLoaded`, 槽位增删 |
| `ShipHelper` | `@InitMachinery`, `@InitDrawTypeMachinery`, `@InitProgressTypeMachinery`, **`onTurnEnd`**, 槽位增删 |
| `EquipmentHelper` | **`onTurnEnd`**, `onToggle`, 槽位增删 |
| `NavDiskHelper` / `OrganHelper` / `TechnicianBackpackHelper` | **`onTurnEnd`** … |
| `MachineBrokenHelper` | **`onCycleEndEarly`**, **`onCycleEnd`**, 槽位增删 |

---

## 6. Tick 驱动点全景（有没有 Update？）

### 6.1 全局只有一个真实的「每秒」派发器：`EmporiumEntry.Update()`

**`EmporiumEntry`** 是 MonoBehaviour（`base = UnityEngine.MonoBehaviour`），字段里有一个 `System.Single oneSecondTimer`。**[元数据]**

`EmporiumEntry::Update()` 的关键 IL（`raw/91-il-emporiumentry-ononesecond.txt`，行 1939–2004）：**[IL]**
```
IL_0036: ldarg.0
IL_0037: ldarg.0
IL_0038: ldfld  EmporiumEntry::oneSecondTimer
IL_003D: call   UnityEngine.Time::get_deltaTime()
IL_0042: add
IL_0043: stfld  EmporiumEntry::oneSecondTimer
IL_0048: ldarg.0
IL_0049: ldfld  EmporiumEntry::oneSecondTimer
IL_004E: ldc.r4 1
IL_0053: blt.un.s  IL_00ba (ret)          // timer < 1 → 直接 return
IL_0055: … oneSecondTimer -= 1
IL_0067: call EmporiumEntry::OneSecPrefixFunction()      // PlayerStore.isGeneScannerScanning = false
IL_006D: call EmporiumEntry::GetAllItems()
IL_0073: callvirt List<GameItem>::GetEnumerator()
   loop:
IL_0087: callvirt GameItemFunc::get_onOneSecondItemFunc()
IL_008C: brfalse  (跳过该物品)
IL_008F: callvirt GameItemFunc::get_onOneSecondItemFunc()
IL_0094: ldloc.1                        // arg0 = item
IL_0095: ldloc.1
IL_0096: callvirt GameItem::get_parentInventory()   // arg1 = item.parentInventory
IL_009B: ldnull                         // arg2 = null (SlotMarker)
IL_009C: callvirt Action`3::Invoke(item, parentInventory, null)
```
**由 IL 转写：**
```csharp
// EmporiumEntry.Update()  —— 每帧
oneSecondTimer += Time.deltaTime;
if (oneSecondTimer < 1f) return;
oneSecondTimer -= 1f;
OneSecPrefixFunction();
foreach (var item in GetAllItems())
    if (item.onOneSecondItemFunc != null)
        item.onOneSecondItemFunc(item, item.parentInventory, null);
```

**注意 3 个副作用（做 Mod 必读）**：
1. **每帧最多触发 1 次**（`if` 不是 `while`）。掉帧时不会补次数 → 严格说不是"按秒累计"，而是"每跨过 1 秒桶触发一次"。
2. 第三个参数固定 `null`。
3. `GetAllItems()` 的覆盖范围 = **只覆盖 `EmporiumEntry` 自己管的那几个容器**：`invElement`、`backInvinvElement`、
   `frontInvinvElement`、`docInvElement`、`showcaseElement`、`trashInvElement`、`hiddenElement`、`afterhourWindow`、
   `vendingFountainElement`、`vendingMachineElement`（10 处 `GraphUtils.FindAllChildrenType` 的并集）。**[IL]**
   → **飞船上的机器不在这个 tick 里**（它们在 `shipManager.ship` 的图里）。**推断**（依据：两边取物品的根节点不同，`GetAllMachineryInBase` 用的是 `ship`）。

### 6.2 回合驱动：`TurnManager`
`TurnManager` 是普通类（非 MonoBehaviour），`NextTurn()` 内 IL：`IL_006C → NextTurnRaid()`、`IL_0074 → NextTurnShip()`。**[IL]**
两个分支各自调 `PowerHelper.HandlePower(bool)`，然后对物品集合 `ForEach` 派发 `onTurnEndSlotItemFunc`（lambda `b__27_0`/`b__28_0`）。**[调用图]**
`NextTurn()` 的调用者（13 处）包括 `RaidManager::EnterRoom`、`RaidManager::UseActionPoints`、`CombatManager::ManageTurn`、`GameMaster::NewGame`、`TurnManager::NextNTurns` 等。**[调用图]**

### 6.3 夜间结算驱动：`PlayerStore.EndNight()`
见第 10 节。**`onCycleEnd*` 全部从这里来。**

### 6.4 机器自己没有任何 Update
扫描全程序集 MonoBehaviour 的 `Update/FixedUpdate/LateUpdate`，与机器相关的只有 `EmporiumEntry.Update`（每秒派发）
和 `StoreUIManager.Update`（调 `MachineStorageCoordinator.HandleInput` / `ConsumedEscapeThisFrame`，纯输入）。
证据：`raw/90-mono-update-machinery-callees.txt`（22 行，非常干净）。**[IL]**

> **因此"给机器加 Update"不是可选项 —— 原版机器天生没有 per-machine tick。**
> 可用的每帧/每秒入口只有三条：
> (a) 复用 `onOneSecondItemFunc`（**推荐，走原版派发器**）；
> (b) Harmony patch 一个 `Update`（实测 `VanillaMachineAnimations` 就是 patch `InputActionManager.Update` + `CustomUIManager.Update` 来跑自己的每帧逻辑）；
> (c) 自己起 MonoBehaviour/协程（mod 加载器不给 MonoBehaviour 宿主，需自行 `new GameObject().AddComponent`）。

---

## 7. 已有「持续实时工作」的完整实现（**可直接抄的模式**）

### 7.1 `MachineFridge` —— 最贴近目标（按秒推进 + 没电就暂停）

`MachineFridge::Fridge()` 注册两个 delegate（`raw/105-il-realtime-machines.txt` 行 5898–5904）：**[IL]**
```
IL_01C7: ldftn  <>c__DisplayClass26_0::<Fridge>b__4
IL_01D3: callvirt GameItemFunc::set_onCycleEndSlotItemFunc(...)     // 夜间：ColdMarker
IL_01DE: ldftn  <>c__DisplayClass26_0::<Fridge>b__5
IL_01EA: callvirt GameItemFunc::set_onOneSecondItemFunc(...)        // 每秒：降温
```
`<Fridge>b__5(GameItem item, GameInventory inventory, SlotMarker slot)` 全文 IL（6 条有效指令）：**[IL]**
```
IL_0000: ldarg.0 / ldfld batterySlot / callvirt GameSlotInventory::get_childItem()
IL_000C: call PowerHelper::CanDrawPowerSource(GameItem, int)     // ← 电量判定
IL_0011: brtrue / IL_0013: ret                                   // ← 没电直接 return（不推进！）
IL_0014: ldfld chillZone
IL_001A: ldc.r8 3 / IL_0023: ldc.r8 0.5
IL_002C: call MachineFridge::CoolZoneContainers(GridInventory, double targetTemp, double degPerSecond)
IL_0031: ldfld freezeZone
IL_0037: ldc.r8 -18 / IL_0040: ldc.r8 1
IL_0049: call MachineFridge::CoolZoneContainers(...)
```
**由 IL 转写：**
```csharp
// 每秒调用一次
if (!PowerHelper.CanDrawPowerSource(batterySlot.childItem, 1)) return;   // 没电 → 暂停
MachineFridge.CoolZoneContainers(chillZone,  3.0, 0.5);   // 冷藏区：目标 3°C，每秒 0.5°C
MachineFridge.CoolZoneContainers(freezeZone, -18.0, 1.0); // 冷冻区：目标 -18°C，每秒 1°C
```
> **这就是"按秒推进 + 有料才推进 + 没电暂停"的完整原版范式。**
> 注意：`CanDrawPowerSource` 只是"电量够不够"的**查询**，**不扣电**；真正扣电在夜间 `PowerHelper.HandlePower` 一次性做。

### 7.2 `MachineHeatingPlate` —— 按秒物理 + 每秒刷 UI

`<HeatingPlate>b__4(GameItem item, GameInventory inventory, SlotMarker slot)`（`raw/105-...` 行 7649）：**[IL]**
```csharp
// 由 IL 转写
int state = machine.GetTagReadonly("HEATING_PLATE_STATE").GetInt();
// 同步 UI（单选组 modes、升级按钮显隐、目标温度文本）
if (fixedTarget >= 0 && machine.GetTagReadonly("CURRENT_TARGET_TEMP").GetInt() != fixedTarget)
    machine.ModifyTag("CURRENT_TARGET_TEMP", t => t.SetInt(fixedTarget), true);
tempControl.SetText(MetaHelper.FormatTemperature(machine.GetTagReadonly("CURRENT_TARGET_TEMP").GetInt()));
if (containerSlot.childItem != null && itemWindow.IsVisible())
    tempLabel.SetText(MetaHelper.FormatTemperature(
        (int)containerSlot.childItem.GetTagReadonly("CONTAINER_TEMP_TAG").GetDouble()));
else
    tempLabel.SetText(LocHelper.GetLocalizedMechanic("mech_heating_plate_temp_na"));

if (state == 0) return;                                  // 关机 → 不加热
if (containerSlot.childItem == null) return;             // 没料 → 不加热
if (WaterHelper.IsEmpty(containerSlot.childItem)) return;// 空容器 → 不加热
MachineHeatingPlate.HandleHeating(containerSlot, state, machine);
```
`MachineHeatingPlate::HandleHeating(GameSlotInventory, int heatingState, GameItem machine)`（public static）核心：**[IL]**
```csharp
double heatingFactor = 10.0;                       // 档位 1
if (heatingState == 2) heatingFactor = 30.0;       // 档位 2
double curTemp  = container.childItem.GetTagReadonly("CONTAINER_TEMP_TAG").GetDouble();
int    volumeUL = WaterHelper.GetTotalVolume(container.childItem);
int    target   = machine.GetTagReadonly("CURRENT_TARGET_TEMP").GetInt();
if (MachineBlender.GetUpgradeCount(machine) == 3) heatingFactor *= 4;
else if (MachineBlender.GetUpgradeCount(machine) == 4) heatingFactor *= 16;
double newTemp = HeatLiquidOnStove(curTemp, target, volumeUL, heatingFactor);
container.childItem.ModifyTag("CONTAINER_TEMP_TAG", t => t.SetDouble(newTemp), true);
machine.EnableTag("HEATING_TAG", true);
```
`HeatLiquidOnStove(double currentTemp, double stoveTemp, int volumeUL, double heatingFactor)`（**private** static）：**[IL]**
```csharp
if (volumeUL <= 0) return currentTemp;
if (currentTemp >= stoveTemp) return currentTemp;
double k = (stoveTemp - currentTemp) * heatingFactor / 350.0 + 1.0;
return Math.Min(currentTemp + k, stoveTemp);
```
> 这就是"每秒一次、每次算一小步"的物理写法模板。**注意这里没有电力判定** —— 加热板不需要电（`MachineHeatingPlate` 没调 `InitMachinery`）。

### 7.3 `MachineChemFinisher` / `MachineAutoButcher`
同样注册 `onOneSecondItemFunc`（`raw/105-...` 行 5183 / 386），但它们的每秒 lambda **本报告未逐条转写**（**未确认**细节）。
`MachineAutoButcher` 额外注册 `onCycleEndLateSlotItemFunc`，属于"每秒热备 + 夜间结算"混合。

> **重要共性**：`MachineHeatingPlate` / `MachineChemFinisher` / `MachineAutoButcher` 这三台**都不调用任何 `MachineryHelper.Init*`**
> （`raw/109-machine-tick-matrix.tsv` 里它们的行没有 `@MachineryHelper.InitMachinery`）→ 它们**没有 `machinery` 标签、不在电力体系里、不耗电**。
> 只有 `MachineFridge` 同时是"实时机器"和"吃电机器"（`InitMachinery` + `onOneSecond`）。
> 所以「实时 + 耗电」这个组合，`MachineFridge` 是唯一的原版先例。

---

## 8. 电力体系

### 8.1 关键标签（全部是 `TagSystem` 字符串键，值见 §4.1）

`MachineryHelper` 常量（`raw/80-static-constants.txt`）：**[元数据]**
```
MACHINERY_TAG                = "machinery"
MACHINERY_DRAWN_POWER        = "machinery_drawn_power"      // int，本机耗电
MACHINERY_DRAWN_POWER_BASE   = "MACHINERY_DRAWN_POWER_BASE"
IS_MACHINERY_POWERED         = "is_machinery_powered"       // bool，总电源是否开
IS_MACHINERY_RECEIVED_POWER  = "machinery_received_power"   // bool，本次结算是否分到电
WILL_MACHINERY_RECEIVED_POWER= "WILL_MACHINERY_RECEIVED_POWER"  // 模拟用
IS_DRAW_TYPE_MACHINE         = "IS_DRAW_TYPE_MACHINE"
DRAW_CURRENT_INT / DRAW_TARGET_INT / DRAW_CONSUMPTION_BACKUP_INT
IS_PROCESSING_TYPE_MACHINE / IS_ACTIVE_PROCESSING_BOOL
PROCESSING_CURRENT_PROGRESS_INT / PROCESSING_MAX_PROGRESS_INT
PROCESSING_PROGRESS_SPEED_INT / PROCESSING_PROGRESS_SPEED_BASE_INT
IS_BATTERY_POWERED_TAG / LOW_POWER_MODE_BOOL
```
`PowerHelper` 常量：`POWER_SOURCE_FURNITURE_TAG`、`POWER_SOURCE_ITEM_TAG`、`POWER_SOURCE_ITEM_BANDWIDTH`、
`POWER_SOURCE_ITEM_ENERGY`、`POWER_SOURCE_ITEM_MAX_ENERGY`、`POWER_ANALYSER_TAG`、`POWER_UNIT`、`ENERGY_UNIT`、
`BREEDER_RECHARGE_RATE`、`BREEDER_POWER_SOURCE_ITEM_TAG`、`POWER_SOURCE_ITEM_RECHARGE`、
`POWER_SOURCE_ITEM_DISPOSABLE_TAG`、`POWER_SOURCE_ITEM_VALUE_PERCENT_INT`。**[元数据]**

> 你问的 `machinery_drawn_power` 字符串 —— **确实真实存在**，就是 `MachineryHelper.MACHINERY_DRAWN_POWER` 的编译期常量值。

### 8.2 判定 API

| 方法 | 签名 | 语义 |
|---|---|---|
| `MachineryHelper.GetMachinePowerUsage` | `int (GameItem)` | `GetTagReadonly("machinery_drawn_power").GetInt()` **[IL]** |
| `MachineryHelper.GetAllPoweredOnMachinery` | `List<GameItem> (bool isFromShip)` | 返回 `IsTag("machinery") && is_machinery_powered` 的所有物品 **[IL]** |
| `MachineryHelper.CanMachineOutput` | `bool (GameItem)` | `machinery && powered && received_power` **[IL]** |
| `MachineryHelper.IsMachineryToggleOn` | `bool (GameItem)` | 同 `CanMachineOutput` 的简化版（`machinery && is_machinery_powered`）**[IL]** |
| `MachineryHelper.IsLowPowerMode` | `bool (GameItem)` | `GetTagReadonly("LOW_POWER_MODE_BOOL").GetBool()` **[IL]** |
| `MachineryHelper.IsStartingProcess` | `bool (GameItem, string[] tags)` | 任一 tag 命中即 true **[IL]** |
| `PowerHelper.CanDrawPowerSource` | `bool (GameItem powerSourceItem, int amount)` | 查询该电源件电量是否够 **[元数据]**（`MachineFridge` 的每秒 lambda 用它做"没电暂停"） |
| `PowerHelper.CheckAvailablePower` | `int (bool isFromShip)` / `int (GameItem)` | 可用电量 |
| `PowerHelper.CheckCurrentPowerUsage` | `int (bool isFromShip)` | 当前总耗电 |
| `MachineHelper.CanPower` | `bool (GameItem machine)` / `(GameItem, GameSlotInventory)` | 电池能否供电 |
| `MachineHelper.GetBatterySlot` | `GameSlotInventory (GameItem)` | 机器电池槽 |
| `MachineHelper.HasBattery` / `IsMachineRechargable` / `RechargeMachineBattery` / `TryDrawCyclePower` | public static | 见 §14 |
| `PlayerStore.isPowerOn` | `public bool` 字段 | 店铺总电源状态；`UpdatePowerState()` 写它 **[IL]** |

### 8.3 夜间电力结算的精确流程（`PowerHelper.HandlePower(bool isFromShip)`）**[IL]**
```csharp
// 由 IL 转写
var sources  = PowerHelper.GetAllPowerSourceItem(PowerHelper.GetAllPowerSourceFourniture(isFromShip));
var machines = MachineryHelper.GetAllPoweredOnMachinery(isFromShip);
int available = PowerHelper.CheckAvailablePower(isFromShip);
int usage     = PowerHelper.CheckCurrentPowerUsage(isFromShip);
PowerHelper.ChargeAllRechargable(sources);
if (available >= usage) {
    foreach (var m in machines)
        m.ModifyTag("machinery_received_power", t => t.Enable().SetBool(true), false);
    foreach (var s in sources) {
        int left = PowerHelper.TryRemoveEnergy(s, usage, true);
        usage -= left;              // 扣电
    }
} else {
    foreach (var s in sources) PowerHelper.RemoveMaxEnergy(s);       // 电不够 → 电池全放空
    foreach (var m in machines) available = PowerHelper.TryToPowerMachinery(m, available);
}
```
`PowerHelper.TryToPowerMachinery(GameItem machinery, int availableEnergy)` **[IL]**：若 `machinery_drawn_power <= availableEnergy`
则设 `machinery_received_power = true` 并返回 `available - drawn`，否则原样返回（即"按顺序喂电，喂不到的就 shutdown"）。
`TryToPowerMachinerySimulation` 同一逻辑但写 `WILL_MACHINERY_RECEIVED_POWER`（供 UI 预览）。

**调用点**：`PlayerStore::HandlePower()` → `PowerHelper::HandlePower(false)`；`TurnManager::NextTurnShip/Raid()` → `PowerHelper::HandlePower(...)`。**[调用图]**
`PlayerStore.HandlePower()` 自己只做 `UpdatePowerState()` + `NightLog.PowerOn/Off()` + `darknessPanel.SetActive`（视觉），**不扣电**。**[IL]**

### 8.4 `PowerHelper.SimulatePower(bool)` —— **全程序集零调用者**
`Find-Callers` 对 `SimulatePower` 返回 `<none>`（`raw/70-callgraph.txt` 行 173-175）。**未确认**它是否通过反射/调试调用。

---

## 9. UI

### 9.1 `MachineryProgressBar` —— **现成、程序化、当前无人使用** ★推荐

```
TYPE MachineryProgressBar [class]  interfaces: PixelElement, MachineryWidget
  fields: TreeNodeRender frame (readonly private), TreeNodeRender fill (readonly private),
          Single <value>, Boolean <fillWidth>, int forceWidth, int requestedWidth
  ctor  : MachineryProgressBar(Single value, Int32 width)
  props : Boolean canResize; int widthPixels; int heightPixels; TreeNodeRender handler; RectTransform rectTransform; Boolean fillWidth; Single value
  methods: SetValue / SetWidth / SetFillWidth / Validate / ResizePixels / WidthPixelsClamp / HeightPixelsClamp
```
**证据**：`raw/50-ui-machinery.txt` 行 243+；`raw/100-focus-type-members.txt`。
**关键**：对 `MachineryProgressBar` 的方法调用全部来自它自己（`raw/50-ui-machinery.txt` 的构造/使用扫描结果只有自引用）→
**在本程序集内没有任何地方实例化它**（**推断**：预留控件 / 早期版本遗留；未检查 `Assembly-CSharp-firstpass.dll`）。
可以放心直接 `new MachineryProgressBar(ratio, width)` 塞进 `MachineryPanel` / `MachineryStack` 等 `PixelElement` 容器里。

### 9.2 `CustomUIProgressBar` —— prefab/MonoBehaviour 版
```
TYPE CustomUIProgressBar [class] base UnityEngine.MonoBehaviour
  fields: UnityEngine.UI.Image fillImage (public); TMPro.TextMeshProUGUI label (public)
  methods: void SetProgress(float normalized); void SetLabel(string text)
```
唯一外部使用者：`CustomUIElement::SetProgress(float)`（即 `CustomUIElement` 通过它显示进度条）。
**程序化创建路径**：`CustomUIManager` 里由 `CustomUIManager.Style`/`ElementKind` 决定；样式资源入口
`CustomUIMachineryStyle.CreateProgressBar(Transform) → GameObject`（abstract sealed 静态类）、`MachineryStyle.get_ProgressFrame() → Sprite`。**[元数据]**

### 9.3 tooltip 内嵌进度条（机器已经用了）
```
RichTextBuilder.AddProgressBar(Single ratio, Int32 length, ColorPalette color, ColorPalette backgroundColor,
                               Char[] style, String end, Boolean addFullLength, Boolean bold)
RichTextBuilder.AddProgressBarOld(同签名)
```
使用者（26 处，`raw/70-callgraph.txt` 的 `AddProgressBar` 扫描）：包括
**`MachineryHelper::CreateMachineryTooltip`** 与 **`MachineProgressHelper::CreateMachineTooltip`** ——
**即：机器的 hover tooltip 现在就带进度条**。**[IL/调用图]**

### 9.4 机器窗口 / 面板构造 API（全部 `MachineHelper`，public static）
```
PixelWindow        CreateMachineryWindow(bool canMove, MachineryPanel[] panels)
PixelWindow        CreateMachineryWindow(bool canMove, int[] displayOrder, MachineryPanel[] panels)
MachineryPanel     Panel(string label, PixelElement content, string role, bool styleInventories)
MachineryPanel     IconPanel(Sprite icon, PixelElement content, string role)
MachineryPanel     PowerPanel(GameSlotInventory batterySlot)
MachineryPanel     NotePanel(GameSlotInventory noteSlot)
PixelElement       WrapInIntake(PixelElement content, bool styleInventories)
```
`MachineryPanel` 实现 `PixelElement` + `MachineryContainer`；`MachineryStack.Horizontal(PixelElement[])` 可横向排布。
`MachineHelper.Panel(...)` 是 `MachineHeatingPlate` 等构造 UI 的通用写法（`raw/105-...` 行 7049+ 可见完整用法）。**[IL]**

**结论**：做"进度条 UI"无需自绘 —— `MachineryProgressBar` + `MachineHelper.Panel/CreateMachineryWindow` 就够了。

---

## 10. 夜间结算调用链

### 10.1 入口与上游
```
EndOfDayUIManager/<>c__DisplayClass27_0::<OnEndDayButtonClick>b__0()   ← 玩家点"结束一天"
    → PlayerStore::EndNight()                     [public]
```
（唯一的 `EndNight` 调用者，`raw/104-callgraph-settlement.txt` 行 5）
另有 `DebugPanel::SkipNightMachine()` / `SkipNightNormal()`（调试用，见 §10.4）。
`MapUIManager::Sleep` **不是**结算入口（`Find-Callers` 命中的是 `System.Threading.Thread::Sleep` 同名噪声）。

### 10.2 `PlayerStore.EndNight()` 完整顺序（`raw/102-il-night-settlement.txt`，236 条 IL）**[IL]**

按 IL 顺序：
```
1.  currentClientInstance != null → StoreUIManager.HideClient(); DismissCurrentClient(false,true,true)
2.  StoreUIManager.ClearArrestState()
3.  RunStats.OnDayEnded(StoreStation.dayCounter, GetTotalEstimatedValue(), playerCash)
4.  ModHook.FireOnGoingSleepEarly()                                    ★钩子
5.  PlayerStore.projectorAttractivenessBonus = 0
6.  ReactorHelper.OnNight()
7.  PlayerStore.UpdatePowerState()                                     ← 写 isPowerOn
8.  CurrentConverterHelper.isNightCycle = true
9.  FindAllItem(true).ForEach(<>c.<EndNight>b__289_0)                  → onCycleEndEarlySlotItemFunc
10. 对 storeService 列表做扣费/冷却（跳过 INSURANCE_SERVICE 等 5 个 id）
11. ModHook.FireOnHandlingNightlyServicesEarly()                       ★钩子
12. PlayerStore.HandleOtherServices() / HandleJanitorial()
13. PlayerStore.HandlePower()                                          ← 只做视觉/NightLog
14. HandleInsurance / HandleBuyerReferal / HandleSellerReferal / HandleCriminelNetwork
15. HandleVandalism / HandleButcherHunting
16. LouBombHelper.OnNight(); LouOperativeHelper.OnNight(); UseCountHelper.OnNight()
17. HandleInspectionEarlyWarning / HandleWantedPersonVistedCheck / HandleUpgradeTip
18. HandleSecurityWarning / HandleAugWarning / HandleOperation / HandleAfterhourDebuff
19. StartingPerkContent.HandleAgoraphobiaReady()
20. ModHook.FireOnHandlingNightlyServicesLate()                        ★钩子
21. expeditionData.OnDayEnd()
22. (dayCounter % 7 == 0) → exchangeManager.ResetPromotional()
23. healthData.OnSleep()
24. StorePhoneClient.OnEndDay()
25. EmporiumEntry.Instance.ClearFrontInv()
26. DebrisHelper.OnNight()
27. **ChemicalHelper.RunNightlyChemicalSimulation()**                  ← 化学模拟
28. MachineFridge.ClearColdMarkers()
29. HopperHelper.RunWindow(1)
30. FindAllItem(true).ForEach(<>c.<EndNight>b__289_1)                  → onCycleEndSlotItemFunc
31. HopperHelper.RunWindow(2)
32. FindAllItem(true).ForEach(<>c.<EndNight>b__289_2)                  → onCycleEndLateSlotItemFunc
33. HopperHelper.RunWindow(3)
34. CurrentConverterHelper.isNightCycle = false
35. MachineFridge.HandleColdFeatureExpiry()
36. PlayerStore.storeState = StoreState(2)
37. lockShutterButtonFlag = 0
38. 隐藏 vendingFountainElement / vendingMachineElement 的 contentWindow
39. ModHook.FireOnGoingSleepLate()                                     ★钩子
```
**这就是"机器只在这时生产一次"的全部原因**：`onCycleEnd*` 三个 delegate 只在步骤 9 / 30 / 32 被 `ForEach` 一次。

### 10.3 `EndNight` 派发用的 lambda（**这是手动触发单台机器一夜的标准写法**）**[IL]**
```csharp
// PlayerStore/<>c::<EndNight>b__289_0(GameItem item)   —— 三兄弟结构相同
var d = item.onCycleEndEarlySlotItemFunc;   // / onCycleEndSlotItemFunc / onCycleEndLateSlotItemFunc
if (d == null) return;
d(item, item.parentInventory, item.GetIncompleteSlotInInventory());
// b__289_1 额外先调 StolenHelper.UpdateStolenItem(item)
```

### 10.4 `DebugPanel::SkipNightMachine()` —— 原版调试用"跳过一夜机器结算"
`DebugPanel.SkipNightMachine()` 就是**步骤 9/30/32 的手动重放**（不含电力结算、不含服务）：**[IL]**
```
FindAllItem(true).ForEach(i => i.onCycleEndEarlySlotItemFunc?.Invoke(i, i.parentInventory, i.GetIncompleteSlotInInventory()))
MachineFridge.ClearColdMarkers()
FindAllItem(true).ForEach(i => i.onCycleEndSlotItemFunc?.Invoke(...))
FindAllItem(true).ForEach(i => i.onCycleEndLateSlotItemFunc?.Invoke(...))
MachineFridge.HandleColdFeatureExpiry()
```
→ 做"时间加速 / 手动触发一次机器周期"时，这就是**官方参考实现**；`CheatMenu.dll` 也是直接调它（`raw/97-mod-dll-api.txt`）。

### 10.5 `ChemicalHelper.RunNightlyChemicalSimulation()`
由 `PlayerStore.EndNight()` 单点调用（`raw/104-...` 行 49）。它内部会读/建 `onOneSecondItemFunc`
（`raw/70-callgraph.txt` 行 94-97 有 4 处 `get_onOneSecondItemFunc`）：**推断**它为了夜间一次性模拟容器温度，
把"每秒函数"在夜间手动跑若干次（**未确认**具体次数/循环方式，未逐条转写）。
`ChemicalHelper.InitContainerTempFunction(GameItem container)` 由 `WaterHelper.InitLiquidContainerItem` 调用，注册每秒温度。

---

## 11. 存档兼容

### 11.1 序列化载体
```
TYPE SaveItemNode [class]
  string identifier; int unitCount; long uuid;
  TagSystem itemState;                       ← ★ 整个 TagSystem 被序列化
  GridShapeBuilder itemShape; GridShapeBuilder itemModifiedShape;
  string itemType; string name; shortDescription; flavorText;
  int uniqueId; long unitBaseValue/unitValue/lateUnitValue/backupUnitValue;
  string spriteAtlasPath; spritePath; List<string> itemTypes;
  List<...> childItems; List<...> childItemInventoryNode;
  List<string> _keys; List<TagState> _values;   ← 平行数组
  GameItem tempLink
  void OnBeforeSerialize(); void OnAfterDeserialize();
```
**`raw/107-il-saveitemnode.txt` 全文**。**[IL]**

`OnBeforeSerialize()`：遍历 `itemState.dict`，**跳过"空标签"**（`!valueEnabled && valueInt==0 && valueLong==0 && valueFloat==0f && valueDouble==0.0 && !valueBool && IsNullOrEmpty(GetString())`），其余写进 `_keys`/`_values`。
`OnAfterDeserialize()`：`itemState = new TagSystem()`，然后 `dict[_keys[i]] = _values[i]`（长度取两者 `Math.Min`）。

### 11.2 结论与注意点
- ✅ **新增自定义进度状态 = 直接往机器 `GameItem` 上写 `TagSystem` 标签，自动进存档，无需任何存档代码。**
- ⚠️ **空值标签不会被保存**：如果自定义进度标签初值是 `0` 且未 `Enable()`，存档后该键消失。
  读的时候必须走 `GetTagReadonly(...)`（`TagSystem.GetTag` 对不存在的 key 会新建 `TagState`，见 `TagSystem.InitTagString`），
  即**读不存在的标签返回默认值而不是抛异常**（**推断**，依据：`GetTag`/`InitTagString` 结构；`GetTagReadonly` 内部逻辑未逐条转写 → 这点若要用，建议先在游戏里验证一次）。
- ⚠️ 存档是 **`.es3`（Easy Save 3）+ Newtonsoft**，不是纯文本；不要试图手改存档做迁移。
- ⚠️ **不修改原版标签的语义**才能保证老存档继续跑；新增标签是安全的，改语义不是。
- 存档文件实例：`save_0.es3` ~ `save_2.es3` + `save_N_dayN_<时间戳>.es3` 备份；`SaveFile.es3` 存全局。

---

## 12. 原生 Mod 平台（本作自带，直接可用）

### 12.1 组成（`raw/100-focus-type-members.txt`）**[元数据]**
```
IMod            { void Init(ModManifest manifest); void OnEnable(); void OnDisable(); }
ModManifest     (字段: ID, Name, Description, Version, ...)
ModLoader       (MonoBehaviour；发现/加载/信任检查/打 Harmony patch；Update 驱动 ModSteamAuth)
ModHelper       (public static 工具集, 见 raw/100)
ModHook         (MonoBehaviour；50+ 个 public static 事件)
ModReflect      (public static 反射封装, 见下)
ModConfig / ModConfigWindow / ModUIManager / ModElement / ModEnablePromptUI / ModRefusalUI / ModWarningUI
ModScanner / ModTrust / ModTrustList / ModFingerprint / ModSteamAuth / ModSteamGuard / ModSecurityDebug
ModCapability / ModSource / ModSteamUse / ModTrustState / ModListVerdict / LoadedMod
```
`ModReflect` 公开 API（`public static`）：`FindType`、`Types`、`Has`、`Get<T>`、`GetStatic<T>`、`Set`、`Call`、`CallStatic`、
`New`、`Method<TDelegate>`、`StaticMethod<TDelegate>`、`Target`、`Describe`。

### 12.2 `ModHook` 钩子清单（全部 `public static event`；`Fire*` 是 internal static）

**与我们的需求直接相关的一段（按 `EndNight` 顺序）**：

| 事件 | 触发点（IL 证据） |
|---|---|
| `OnGoingSleepEarly` | `PlayerStore.EndNight` IL_0040 |
| `OnHandlingNightlyServicesEarly` | `EndNight` IL_0166 |
| `OnHandlingNightlyServicesLate` | `EndNight` IL_01DF |
| `OnGoingSleepLate` | `EndNight` IL_030B |
| `OnWakingUpEarly/Late` | 醒來流程 |
| `OnShutterOpenedEarly/Late`、`OnShutterClosedEarly/Late` | 卷帘门 |
| `OnLeavingStoreEarly/Late`、`OnReturningStoreEarly/Late` | 离开/回到店铺 |
| `OnCreateTooltipEarly/Late(Action<RichTextBuilder,GameItem>)` | tooltip 构建（**加进度条可用**） |
| `OnGameLoadedInit/Early/Normal/Late` | 读档 |
| `OnModItemDirectoryInit`、`OnGenerateCustomer*`、`OnPlaceInventorInventoryItem*`、`OnLootTablesLoaded`、`OnLootRolled`、`OnPaperOpened`、`OnNetworkUpgradeUnlocked`、`OnNewGameStarted`、`OnDifficultyApplied`、`OnAfterhour*`、`OnModAssetsLoaded`、`OnModConfigApplied` | 其余 |

**没有 `OnSecond` / `OnTick` / `OnUpdate` 钩子**（清单里不存在）。→ 每帧/每秒入口必须走别处（`onOneSecondItemFunc` 或 Harmony）。

### 12.3 三个已运行 mod 的接口证据

**`VanillaMachineAnimations.dll`**（作者 Snowforge/雪碧, v1.0.8, 65 类型）—— **14 个 HarmonyPatch，全部实测生效**（`Player.log: Harmony: 14 method(s) patched`）：
`raw/97-mod-dll-api.txt` + `raw/96-mod-vma-patch-il.txt`

| Patch 目标 | 方法 | Patch 方法签名（含 `__` 注入名，可直接照抄） |
|---|---|---|
| `MachineHelper` | `OnMachineActioned` | `void Postfix(GameItem __0)` |
| `MachineHelper` | `TryDrawCyclePower` | `void Postfix(GameItem __0, bool __result)` |
| **`MachineHeatingPlate`** | **`HandleHeating`** | `void Postfix(GameSlotInventory __0, int __1, GameItem __2)` |
| `GameItemElement` | `ValidateSelectLocked` | `void Postfix(GameItemElement __instance)` |
| `GameItemElement` | `HandleInnateModSprite` | `void Postfix(GameItemElement __instance, List<TreeNodeRender> ___innateSpriteMods, List<TreeNodeRender> ___innateFakeSpriteMods)` |
| `InputActionManager` | `Update` | `void Postfix()` ← **mod 自用的每帧驱动** |
| `CustomUIManager` | `Update` | `void Postfix()` ← 同上 |
| `KeyBindHelper` | `get_SuppressHotkeys` | `void Postfix(bool& __result)` |
| `ModConfigWindow` | `BuildEntry` / `ReadWidget` / `WriteWidget` / `Open` | `bool Prefix(CustomUIBuilder __0, ConfigEntry __2)` 等 |
| `ModUIManager` | `ShowMod` | `void Postfix(LoadedMod mod, CustomUIWindow ___handle)` |
| `ModElement` | `Init` | `void Prefix(string __0, string& __1)` + `Postfix(...)` |

它引用的 `Assembly-CSharp` 成员（= 该 mod 证明可用的 API 面）：
`GameItem.get_state / IsTag / GetTagReadonly / get_parentInventory / get_contentWindow / get_modifiedShape / get_identifier / get_spritePath / get_spriteAtlasPath / get_unitCount / get_useSpriteFromMod / get_name`、
`MachineProgressHelper.GetMachineState`、`MachineryHelper.GetMachinePowerUsage`、
`MachineHelper.CanPower / GetBatterySlot / GetBodyStorage`、`PowerHelper.CanDrawPowerSource / IsPowerSourceFull`、
`MachineHydroponic.GetInputSlot / GetWaterSlot`、`MachineRAS.GetTankGrid / GetWaterSlot / HasWater`、
`HydroponicHelper.GetWaterUsePerCycle`、`ReactorHelper.ProvidesPower`、
`PlayerStore.isPowerOn`、`MachineryPanel.role / CollectStorage / get_isHidden`、`MachineryPanelRow.get_Panels`。
它用 `ldstr "furnace" / "evaporator" / "moisture_farm" / "water_purifier" / "fridge"` 按 **`GameItem.identifier`** 区分机器型号。**[IL]**

**`CheatMenu.dll` v1.4.0**：**0 个 Harmony patch**（`Player.log: Harmony: 0 method(s)`），纯反射实现。
它用 `DebugPanel.SkipNightMachine`（"跳过一夜机器"）、`GameItem.SetAmount / Destroy / GetDisplayName / get_unitValue / itemFeatures`。**[IL]**
→ 说明 `DebugPanel.SkipNightMachine()` 可以在运行时被外部直接调用来测试"推进一夜"。

**`StorageAppearance.dll` v1.0.0**：只碰**贴图**（`GameItemElement.ResolveItemSprite / ValidateSelect / ValidatePartialSprite`），
引用面只有 `GameItem.get_identifier / get_state / get_spritePath / get_spriteAtlasPath`，**不涉及机器逻辑**。**[IL]**

---

## 13. 对原始设计目标的可落地性判定（**这段是给 Lead 做决策用的**）

| 设计需求 | 原版是否已有落点 | 结论 |
|---|---|---|
| 机器"持续实时推进" | `onOneSecondItemFunc` + `EmporiumEntry.Update()` 每秒派发（6 处已有使用者） | ✅ **有，直接复用**。不需要新造 tick |
| 按秒推进进度 | `ContinueProgressTypeMachine` 是"调一次进一格"，语义完全匹配 | ✅ **天然匹配**。每秒调一次即可（注意无 clamp，需先 `IsProgressTypeMachineFinished`） |
| 没电暂停 | 店内：只有夜间一次性判定；飞船：`UpdateProcessingTypeMachine` 内置 `CanMachineOutput` 短路。`MachineFridge` 的每秒 lambda 用 `PowerHelper.CanDrawPowerSource` 做暂停判定 | ⚠️ **需自己实现**，但已有两个现成判定 API 可抄 |
| 有料才推进 | 各机器自己判断槽位内容（如加热板 `container.childItem != null && !WaterHelper.IsEmpty(...)`） | ⚠️ **需自己实现**，形态已有先例 |
| 产出走原版逻辑 | 各机器的 `Finish*`/`Produce` 是 public static（`MachineFurnace.Produce`、`MachinePrinter.FinishPrinting` 等），部分 private（见 §14） | ✅ **大部分可直调**；私有需 Harmony 或反射 |
| 进度条 UI | `MachineryProgressBar(float value,int width)` 现成且无人使用；`RichTextBuilder.AddProgressBar` 已在机器 tooltip 里 | ✅ **零成本** |
| 存档兼容 | `SaveItemNode.itemState` 直接序列化整个 `TagSystem` | ✅ **自动兼容**（新标签即可；注意空标签不进存档） |
| 不改存档也能回滚 | 新标签对原版是"未知标签"，原版逻辑只读它认识的键 | ✅ **推断安全**（新增标签不影响原版行为） |

**最大的结构性障碍（必须告知设计方）**：
1. **机器没有 `Update`**，也没有 `OnSecond` 之类的官方钩子。每秒入口只有 `onOneSecondItemFunc` 这一个原版通道，
   而且它**只覆盖店内 `EmporiumEntry` 的容器**，**不覆盖飞船**。若要覆盖飞船，得自己 hook（Harmony patch `InputActionManager.Update` / `EmporiumEntry.Update`，或人为把自己也注册到某个物品的 `onOneSecondItemFunc`）。
2. **原版电力是"夜间一次性预算"模型**，不是"实时功率流"。把机器改成每秒推进后，
   `PowerHelper.HandlePower` 仍然会在一夜之间按"整夜耗电"扣一次电 —— 会造成**双重计费/数值失衡**。
   → 必须同时决定：要么把夜间那笔扣电减掉（patch / 改 `machinery_drawn_power` 前先归零），
     要么把实时推进的"电"只做门控不做扣费（像 `MachineFridge` 那样只查 `CanDrawPowerSource`）。
3. **白天机器处于"已结束"状态**：商店白天 `storeState` != 夜间，`isNightCycle=false`，
   进度机器的 `MACHINE_STATE_TAG` 是 `"STATE_READY"`。要让它们"白天也在跑"，需要额外区分"玩家在店里"与"夜间"，
   并决定 `onCycleEnd` 派发时是否跳过已实时推进完的机器（否则**一次生产两次产出**）。

---

## 14. 给 Mod 作者的接口清单

> 约定：`A::B(...)` 里 `A` 是类型全名（都在全局命名空间），`B` 是成员。`[public static]` 可直接调用；
> 标 **PRIVATE** 的需要 Harmony patch 或 `ModReflect.CallStatic` 反射。

### 14.1 机器识别 / 标签读写（`GameItem`，全部 public 实例方法）

```csharp
bool      GameItem.IsTag(string tagName)
TagState  GameItem.GetTagReadonly(string tagName)
GameItem  GameItem.ModifyTag(string tagName, Action<TagState> action, bool skipValidate)
bool      GameItem.EnableTag(string tagName, bool skipValidate)
bool      GameItem.DisableTag(string tagName, bool skipValidate)
bool      GameItem.SetEnableDisableTag(string tagName, bool isEnabled)
TagSystem GameItem.get_state()  / set_state(TagSystem)
TagSystem GameItem.get_modifiedState() / set_modifiedState(TagSystem)
void      GameItem.SetType(string type)
void      GameItem.SetGameItemType(string gameItemType)
bool      GameItem.IsGameItemType(string gameItemType)
GameInventory GameItem.get_parentInventory()
SlotMarker    GameItem.GetIncompleteSlotInInventory()
// TagState 链式（全部返回 TagState）：
//   IsEnabled/SetEnabled/Enable/Disable/ToggleEnabled
//   GetString/GetInt/GetFloat/GetLong/GetDouble/GetBool
//   SetString/SetInt/SetFloat/SetLong/SetDouble/SetBool
//   Set(TagState)/Reset()/Clone()
```

### 14.2 机器初始化 / 通用机器（`MachineryHelper`，全部 `public static`）

```csharp
void    MachineryHelper.InitMachinery(GameItem item, int drawnPower, bool isTogglable)
void    MachineryHelper.InitDrawTypeMachinery(GameItem item, int drawnPower, int targetPower, bool slotedCheck)
void    MachineryHelper.InitProgressTypeMachinery(GameItem item, int drawnPower, int progressSpeed, bool isBatteryPowered)
void    MachineryHelper.UpdateProcessingTypeMachine(GameItem item)     // ★"推进一格"，内置没电短路
bool    MachineryHelper.IsProcessingActive(GameItem item)
bool    MachineryHelper.CanMachineOutput(GameItem item)
bool    MachineryHelper.IsMachineryToggleOn(GameItem item)
void    MachineryHelper.ConsumePoweredTag(GameItem item)
void    MachineryHelper.ResetProgress(GameItem item)                   // 注意：只对 IS_DRAW_TYPE_MACHINE 生效
int     MachineryHelper.GetMachinePowerUsage(GameItem gameItem)
List<GameItem> MachineryHelper.GetAllPoweredOnMachinery(bool isFromShip)
void    MachineryHelper.UpdatePowerUsageProcessTypeMachine(GameItem item)
void    MachineryHelper.CheckLowPowerMode(GameItem item)
bool    MachineryHelper.IsLowPowerMode(GameItem item)
bool    MachineryHelper.IsStartingProcess(GameItem item, string[] tags)
bool    MachineryHelper.IsDrawSystemCharged(GameItem item)
void    MachineryHelper.CreateMachineryTooltip(RichTextBuilder builder, GameItem item)
int     MachineryHelper.GetCurrentQualityBonus(GameItem) / GetCurrentPerformanceBonus(GameItem)
// 常量（编译期 string，可直接用）见 §8.1
```
**PRIVATE**（需 patch / 反射）：
```csharp
List<GameItem> MachineryHelper.GetAllMachineryInBase()                        // private static ★ 想枚举全基地机器必须先 patch 或改用 GetAllPoweredOnMachinery
void           MachineryHelper.CreatePowerInsufficientTooltip(RichTextBuilder, GameItem, int)  // private static
```

### 14.3 店内进度机器（`MachineProgressHelper`，全部 `public static`）

```csharp
void   MachineProgressHelper.InitProgressTypeMachine(GameItem machine, int baseProcessingSpeed, bool useDefaultTooltip)
void   MachineProgressHelper.StartProgressTypeMachine(GameItem machine, GameItem sourceItem)
void   MachineProgressHelper.StartProgressTypeMachine(GameItem machine, int targetAmount)
void   MachineProgressHelper.ContinueProgressTypeMachine(GameItem machine)   // ★ progress += speed，无 clamp
void   MachineProgressHelper.FinishProgressTypeMachine(GameItem machine)     // ★ 复位，不产出
bool   MachineProgressHelper.IsProgressTypeMachineFinished(GameItem machine) // ★ progress >= target
ValueTuple<int,int> MachineProgressHelper.GetProgress(GameItem machine)      // (current, target)
string MachineProgressHelper.GetMachineState(GameItem machine)               // "STATE_READY"/"STATE_WORKING"
bool   MachineProgressHelper.CanStart(GameItem sourceItem, GameItem machine)
List<GameItem> MachineProgressHelper.GetFinishedItem(GameItem blueprintItem)
List<GameItem> MachineProgressHelper.GetItemsToConsume(GameItem sourceItem, List<GameItem> inventory)
void   MachineProgressHelper.ConsumeRequiredAdditionalItems(GameItem sourceItem, List<GameItem> inventory)
List<string>   MachineProgressHelper.GetRequiredMachineTags(GameItem sourceItem)
void   MachineProgressHelper.AddRequiredMachineTag(GameItem sourceItem, string machineTag)
void   MachineProgressHelper.InitProgressSourceItem(GameItem sourceItem, int targetAmount, bool useDefaultTooltip)
void   MachineProgressHelper.InitProgressSourceItem(GameItem sourceItem, int targetAmount, string targetItemID,
                                                    bool useDefaultTooltip, int targetItemCount, string requiredMachineTag)
void   MachineProgressHelper.CreateMachineTooltip(RichTextBuilder builder, GameItem item)
void   MachineProgressHelper.CreateSourceItemDefaultTooltip(RichTextBuilder builder, GameItem item)
// 常量全部是编译期 string，见 §4.1
```
**PRIVATE**：无（`MachineProgressHelper` 全部 public static）。

### 14.4 电力（`PowerHelper` / `MachineHelper`，全部 `public static`，除注明）

```csharp
// PowerHelper
void   PowerHelper.HandlePower(bool isFromShip)                 // 夜间一次性扣电
void   PowerHelper.SimulatePower(bool isFromShip)               // 只模拟不扣（零调用者）
int    PowerHelper.TryToPowerMachinery(GameItem machinery, int availableEnergy)
int    PowerHelper.TryToPowerMachinerySimulation(GameItem machinery, int availableEnergy)
int    PowerHelper.CheckAvailablePower(bool isFromShip) / CheckAvailablePower(GameItem)
int    PowerHelper.CheckAvailablePowerStored(bool isFromShip) / CheckAvailableMaxPower(bool)
int    PowerHelper.CheckCurrentPowerUsage(bool isFromShip)
bool   PowerHelper.CanDrawPowerSource(GameItem powerSourceItem, int amount)   // ★ 每秒门控用它
bool   PowerHelper.DrawPowerSource(GameItem powerSourceItem, int amount)
bool   PowerHelper.IsAvailableEnergyFromItem(GameItem) / IsPowerSourceFull(GameItem)
int    PowerHelper.GetAvailableEnergyFromItem(GameItem, bool useBandwidth)
int    PowerHelper.TryRemoveEnergy(GameItem powerSourceItem, int desiredEnergy, bool useBandwidth)
void   PowerHelper.RemoveMaxEnergy(GameItem powerSourceItem)
void   PowerHelper.ChargeBattery(GameItem) / ChargeBattery(GameItem,int,bool) / ChargeAllRechargable(List<GameItem>)
void   PowerHelper.InitPowerSourceItem(GameItem item, int energy, int bandiwith)
void   PowerHelper.UpdateEnergyCreditSprite(GameItem item)

// MachineHelper （电池槽 / 模块仓 / 机器行为）
void           MachineHelper.SetupBatterySlot(GameSlotInventory itemInventoryBattery, GameItem machine)
GameSlotInventory MachineHelper.GetBatterySlot(GameItem machine)
bool           MachineHelper.HasBattery(GameItem machine)
bool           MachineHelper.CanPower(GameItem machine) / CanPower(GameItem, GameSlotInventory)
bool           MachineHelper.TryDrawCyclePower(GameItem machine, GameSlotInventory batterySlot)   // ★ VMA patch 点
void           MachineHelper.OnMachineActioned(GameItem machine, GameInventory moduleGrid)        // ★ VMA patch 点
bool           MachineHelper.IsMachineRechargable(GameItem item)
void           MachineHelper.RechargeMachineBattery(GameItem, int amount, bool ignoreBlackout)
GameInventory  MachineHelper.GetSlot(GameItem machine, int index)
GraphNodeStorage MachineHelper.GetBodyStorage(GameItem machine, int index)
List<...>      MachineHelper.GetModules(GameItem machine)
GameGridInventory MachineHelper.GetModuleInv(GameItem machine) / GetModuleGrid(GameItem)   // GetModuleGrid 是 PRIVATE
void           MachineHelper.SetupModuleBay(GameInventory moduleGrid, GameItem machine, Action onChanged, string[] allowedModuleTypes)
void           MachineHelper.OnLoad(GameItem machine)
void           MachineHelper.LockModuleInv(GameItem) / UnlockModuleInv(GameItem)
bool           MachineHelper.IsModuleBay(GameInventory inventory)
```

### 14.5 Tick 注册（`GameItemFunc`，public 属性；**实例**上赋值）

```csharp
Action<GameItem,GameInventory,SlotMarker>  GameItemFunc.onOneSecondItemFunc        // ★ 每秒（第三个参数是 null）
Action<GameItem,GameInventory,SlotMarker>  GameItemFunc.onTurnEndSlotItemFunc      // 回合结束（飞船）
Action<GameItem,GameInventory,SlotMarker>  GameItemFunc.onCycleEndEarlySlotItemFunc
Action<GameItem,GameInventory,SlotMarker>  GameItemFunc.onCycleEndSlotItemFunc     // ★ 夜间主段
Action<GameItem,GameInventory,SlotMarker>  GameItemFunc.onCycleEndLateSlotItemFunc
Action<GameItem,GameInventory,SlotMarker>  GameItemFunc.onActivateSlotItemFunc / onToggleSlotItemFunc
Action<GameItem,GameInventory,SlotMarker>  GameItemFunc.onSlotAddItemEndFunc / onSlotRemoveItemEndFunc / onSlotAddItemFunc / onSlotRemoveItemFunc
Action<GameItem>                           GameItemFunc.onLoaded
Func<GameItem,GameItem,bool>               GameItemFunc.onItemTargetItemFunc / onThisTargetItemFunc / mayItemTargetItemFunc / ...
Func<GameItem,GameInventory,bool>          GameItemFunc.mayInventoryAddItemFunc / mayInventoryRemoveItemFunc
// 全部是 public 属性（有 get_/set_），原版用 `+=` 叠加（InitProgressTypeMachinery IL 里是 Delegate.Combine）
```

### 14.6 UI

```csharp
// 进度条（★已存在且无人使用）
MachineryProgressBar  new MachineryProgressBar(float value, int width)     // : PixelElement, MachineryWidget
void  MachineryProgressBar.SetValue(...) / SetWidth(...) / SetFillWidth(bool)   // 具体单参签名见 raw/50-ui-machinery.txt
float MachineryProgressBar.value { get; }

// 面板/窗口
PixelWindow    MachineHelper.CreateMachineryWindow(bool canMove, MachineryPanel[] panels)
PixelWindow    MachineHelper.CreateMachineryWindow(bool canMove, int[] displayOrder, MachineryPanel[] panels)
MachineryPanel MachineHelper.Panel(string label, PixelElement content, string role, bool styleInventories)
MachineryPanel MachineHelper.IconPanel(Sprite icon, PixelElement content, string role)
MachineryPanel MachineHelper.PowerPanel(GameSlotInventory batterySlot)
MachineryPanel MachineHelper.NotePanel(GameSlotInventory noteSlot)
PixelElement   MachineHelper.WrapInIntake(PixelElement content, bool styleInventories)
PixelElement[] MachineryStack.Horizontal(PixelElement[])             // 静态
// tooltip 内嵌进度条
RichTextBuilder RichTextBuilder.AddProgressBar(float ratio, int length, ColorPalette color,
                                               ColorPalette backgroundColor, char[] style, string end,
                                               bool addFullLength, bool bold)
// MonoBehaviour 版（prefab）
void CustomUIProgressBar.SetProgress(float normalized) / SetLabel(string text)
GameObject CustomUIMachineryStyle.CreateProgressBar(Transform parent)
Sprite     MachineryStyle.get_ProgressFrame()
```

### 14.7 时间 / 结算入口

```csharp
void PlayerStore.EndNight()                                   // public 实例；整套夜间结算
void PlayerStore.EndDay()                                     // public 实例；关店（不是结算）
bool PlayerStore.CanEndDay()
void PlayerStore.UpdatePowerState()                           // public 实例
void PlayerStore.HandlePower()                                // public 实例（空壳，只做视觉）
List<GameItem> PlayerStore.FindAllItem(bool isOwn)            // public 实例 ★ 拿全店物品
void PlayerStore.AddNightLog(string) / AddNightLog(string,string)
void TurnManager.NextTurn() / NextTurnShip() / NextTurnRaid()  // NextTurn public，另两个 PRIVATE
void TurnManager.NextNTurns(int n)                             // public
void DebugPanel.SkipNightMachine()                             // public static ★ 强制跑一遍机器的夜间结算
void DebugPanel.SkipNightNormal() / EventManagerStartDay() / EventManagerEndDay()
void ChemicalHelper.RunNightlyChemicalSimulation()             // public static
```

### 14.8 **需要 Harmony Patch 的私有方法（完整清单）**

> 这些是"想改行为但拿不到手"的点。全部用 `[HarmonyPatch(typeof(X), "Y")]` 即可（本作 Harmony 2.4.2，mod 已实测可行）。

| 目标 | 方法签名 | 为什么需要 patch |
|---|---|---|
| `PlayerStore` | `void EndNight()` **public 但**是唯一结算总入口 | 推荐用 `ModHook.OnGoingSleepEarly/Late` / `OnHandlingNightlyServices*` 事件而非 patch；若要**改结算内容**则必须 patch（`Prefix`/`Transpiler`） |
| `TurnManager` | `private void NextTurnShip()` / `private void NextTurnRaid()` | 改飞船回合结算 |
| `MachineryHelper` | `private static List<GameItem> GetAllMachineryInBase()` | 枚举全基地机器（`GetAllPoweredOnMachinery` 只返回已通电的） |
| `MachineryHelper` | `private static void CreatePowerInsufficientTooltip(RichTextBuilder, GameItem, int)` | 改 tooltip 文案/加进度条 |
| `MachineryHelper/<>c` | `internal void <InitProgressTypeMachinery>b__24_6(GameItem,GameInventory,SlotMarker)` → 仅 `UpdateProcessingTypeMachine(g)` | **不需要 patch**：这是注册进 `onTurnEndSlotItemFunc` 的 lambda，改行为请直接改 delegate |
| `MachineHelper` | `private static GameGridInventory GetModuleGrid(GameItem)` | 拿模块网格 |
| `MachineDnaManipulator` | `private static void WorkOneCycle(GameItem, GameGridInventory)` / `StartOperation(GameItem, OperationPlan)` / `FinishOperation(GameItem)` | DNA 机器的周期逻辑 |
| `MachineHydroponic` | `private static void GrowOneCycle(GameItem, GameItem, GameGridInventory)` | 水培周期逻辑 |
| `MachineHydroponic/<>c__DisplayClass10_0` | `internal void <Hydroponic>b__2(GameItem,GameInventory,SlotMarker)` | 注册的 `onCycleEnd` lambda |
| `MachineFridge` | `private static void CoolZoneContainers(GameGridInventory, double targetTemp, double degPerSecond)` | **★ 实时降温核心**，想让冰箱"实时"走别的曲线要 patch 它（或在 `onOneSecondItemFunc` 里替换自己的实现） |
| `MachineHeatingPlate` | `private static double HeatLiquidOnStove(double, double, int, double)` | 加热曲线（`HandleHeating` 是 public，可以整段替换） |
| `MachinePrinter` | `internal void <Printer>b__4(GameItem,GameInventory,SlotMarker)`（编译期闭包，`<>c__DisplayClass23_0`） | 打印机的周期 lambda |
| `MachineDesequencer` | `internal void <Desequencer>b__5(...)`（`<>c__DisplayClass5_0`） | 同上 |
| `MachineAutoButcher` | `<>c__DisplayClass*` 里的每秒 lambda | 屠宰机的每秒逻辑 |
| `EmporiumEntry` | `private void Update()` / `private void OneSecPrefixFunction()` / `private List<GameItem> GetAllItems()` | **★ 想给"飞船机器"也加每秒 tick，或想扩大/缩小每秒派发范围，就得 patch `Update`（或自己再调一遍 `onOneSecondItemFunc`）** |
| `ChemicalHelper` | 内部夜间模拟循环（`RunNightlyChemicalSimulation` 内部 lambda） | 化学模拟时序 |
| `GameItemElement` | `Sprite ResolveItemSprite()`、`void ValidateSelect(bool)`、`void ValidateSelectLocked(bool)`、`void ValidatePartialSprite()`、`void HandleInnateModSprite()` | 贴图/选中表现（VMA 与 StorageAppearance 都 patch 了这些） |
| `PlayerStore` | `private void HandleOtherServices()` 等 15+ 个 `Handle*` | 夜间服务细节 |
| `PowerHelper` | `private static bool MayBatterySwap(GameItem,GameItem)` / `private static void SwapBatteries(GameItem,GameItem)` | 电池换装 |

---

## 15. 未确认 / 需要进游戏验证的点

1. **`GetTagReadonly` 对不存在 key 的行为**：结构上 `TagSystem.GetTag` 会 `InitTagString` 新建，故预期返回默认值而非 null；**未逐条转写验证**。
   → 建议进游戏用 `CustomUIDebugPanel` / 控制台试一次。
2. **`ChemFinisher` / `AutoButcher` 的每秒 lambda 细节**：只确认了"注册了 `onOneSecondItemFunc`"，没有逐一转写 IL。
3. **`InitDrawTypeMachinery` 的逐回合 lambda（`b__3`）**：只确认存在并调 `ConsumePoweredTag`，未完整转写。
4. **`SimulatePower` 零调用者**：是否被反射/调试调用未知。
5. **飞船机器是否完全没有每秒 tick**：由 `GetAllItems` 的 10 个根节点推出（都是 `EmporiumEntry` 的 UI 容器），
   但没有找到反证，也没找到"飞船机器注册 onOneSecond"的实例。
6. **`LOW_POWER_MODE_BOOL` 的真实语义**：只知道初始化时置 `true`、`IsLowPowerMode` 读它、`CheckLowPowerMode` 为 true 时改
   `machinery_drawn_power`（经 `<>c__DisplayClass37_0`），否则调 `ModuleHelper.ApplyModifiedPower`。完整语义链未确认。
7. **是否存在其他 mod 已经实现过"实时机器"**：本次只分析了 3 个 DLL；`DeepSeekMemoryMerchant`（1007 文件）、
   `HologramTrade`、`MentorReturns` 等未查。
8. **`Zzz_UnusedDirectory` / `UnusedDirectory`** 里有 `AutomaticMeatCultureLab`、`CreateArmorConditioner` 等**未启用**的机器实现
   （调 `InitMachinery` + `ConsumePoweredTag`），可作为"原版未上线功能"参考，但不能当作线上 API 依赖。

---

## 16. 证据文件索引（`docs/recon/raw/`）

| 文件 | 内容 |
|---|---|
| `00-all-types.tsv` | 2788 个类型（含嵌套）：全名 / 短名 / 基类 / 是否 enum / 是否 MonoBehaviour / 特性 |
| `01-mono-and-lifecycle.tsv` | 282 个 MonoBehaviour 及其 `Update/FixedUpdate/...` 与协程特性 |
| `10-machinery-types.txt` | 全部 `Machin*` 类型全量成员（4976 行） |
| `20-progress-types.txt` / `30-night-types.txt` / `40-power-types.txt` / `50-ui-machinery.txt` | 分类全量成员 |
| `60-il-machineryhelper.txt` | `MachineryHelper` 全部方法 IL（1673 行） |
| `61-il-machineprogresshelper.txt` | `MachineProgressHelper` 全部方法 IL（1373 行） |
| `62-il-machinehelper.txt` / `63-il-powerhelper.txt` | `MachineHelper` / `PowerHelper` IL |
| `70-callgraph.txt` | 17 组"谁调用了 X"调用图 |
| `80-static-constants.txt` | 全程序集 `const string` 词表（2448 行，标签词表来源） |
| `81-string-literals-keywords.tsv` | 关键字字符串字面量搜索 |
| `90-mono-update-machinery-callees.txt` | 生命周期方法里与机器相关的被调（仅 22 行 → 原版几乎无机器 tick） |
| `91-il-emporiumentry-ononesecond.txt` | `EmporiumEntry` 全量 IL（**每秒派发器**，6472 行） |
| `96-mod-vma-patch-il.txt` | VanillaMachineAnimations 14 个 patch 类的完整 IL |
| `97-mod-dll-api.txt` | 3 个 mod DLL 的 patch 声明 + 引用的 Assembly-CSharp 成员 |
| `100-focus-type-members.txt` | 47 个关键类型全量成员（含 `ModHook` 全表） |
| `101-il-focus-types.txt` | 8 个关键类型全量 IL |
| `102-il-night-settlement.txt` | `PlayerStore.EndNight/EndDay/CanEndDay` + `PlayerStore.HandlePower` + `UpdatePowerState` + `PowerHelper.HandlePower` + `EmporiumEntry.Update` |
| `103-il-lambda-bodies.txt` | `MachineryHelper` / `ShipHelper` 的编译器生成 lambda 体 |
| `104-callgraph-settlement.txt` | 夜结算/回合/tick 入口的调用者 |
| `105-il-realtime-machines.txt` | `MachineHeatingPlate`/`MachineFridge`/`MachineChemFinisher`/`MachineAutoButcher`/`MachineWineRack` 及其全部嵌套 lambda 的 IL |
| `106-il-machineprogresshelper-lambdas.txt` | `MachineProgressHelper` 的 TagState lambda 体 |
| `107-il-saveitemnode.txt` | 存档节点序列化 IL（`_keys`/`_values`） |
| `108-il-power-handling.txt` | `PlayerStore.UpdatePowerState/HandlePower` + `PowerHelper.HandlePower` IL |
| `109-machine-tick-matrix.tsv` | **机器 × tick 注册矩阵**（37 行，第 5 节表格的来源） |
