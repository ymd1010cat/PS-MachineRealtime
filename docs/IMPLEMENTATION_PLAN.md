# 实现计划：机器"熔炉式"持续实时工作 + 实时进度条
### Mod 代号：`machine-realtime`（《深空当铺：可能是偷的》0.46D / Mono / 原生 ModLoader）

> 状态：**计划阶段（未写实现代码）**。所有结论都建立在 `docs/recon/` 下的三份实测侦察报告之上：
> `game-symbols.md`（游戏侧 API/IL）、`mod-api.md`（原生 Mod 平台）、`ezapi.md`（EZapi 裁决），
> 证据文件在 `docs/recon/raw/`。凡"需验证/未确认"的地方本文会显式标注，不当作既有事实。

---

## 0. 一句话结论

本作**不需要 MelonLoader，也不需要 EZapi**：0.46D 自带完整原生 Mod 平台（`IMod` + 自动 Harmony `PatchAll` + `ModHook` 50+ 事件 + 官方 UI/配置/持久化 API）。
机器在本作里**没有类、没有 Update**，是 `GameItem` + `TagSystem` 标签；原版"持续工作"通道（`onOneSecondItemFunc`）和"夜间结算"通道（`onCycleEnd*SlotItemFunc`）都是**可被 Mod 直接接管的公开 delegate**。
因此实现路线不是"重写机器生产逻辑"，而是：

> **用一个每帧累加器把"一夜一次"的原版生产回调，按配置的实时节奏重放；过夜时屏蔽原版那次派发，避免一次生产两次产出。**

这样产出、配方、原料消耗、产物落槽全部走原版代码（需求 5 零成本满足），进度条用原版现成但无人使用的 `MachineryProgressBar` / tooltip 内嵌 `RichTextBuilder.AddProgressBar`（需求 2 零美术成本），电力只做门控（需求 4），存档只加新标签（需求"不改存档结构"）。

---

## 1. 开工前必须修正的三个前提（勘误表）

你给的需求描述里有三处与**本机这份 0.46D 安装**不符，它们会直接改变实现路线：

| # | 你的前提 | 实测事实 | 影响 |
|---|---|---|---|
| 1 | 游戏是 **IL2CPP** 版本 | **Mono**：存在 `Probably Stolen_Data\Managed\Assembly-CSharp.dll`，`MonoBleedingEdge\`，日志 `Mono path[0]`；Unity 2021.3.45f2 | 可直接引用 `Assembly-CSharp.dll` 编译、直接 Harmony patch、直接反射，无需 IL2CPP 桥接 |
| 2 | 加载器用 **MelonLoader**，框架用 **EZapi** | 0.46D **自带原生 ModLoader**：`Assembly-CSharp` 内有 `IMod/ModLoader/ModManifest/ModHelper/ModHook/ModConfig/ModUIManager/ModScanner`；`0Harmony 2.4.2` 与 `DseCecil` 是游戏直接引用；16 个创意工坊 mod 正在运行（`Player.log`：`[ModLoader] 16 mod(s) enabled / Harmony: N method(s) patched`），全部只引用 `Assembly-CSharp + 0Harmony`，**零 MelonLoader** | 项目按 `IMod` + `manifest.xml` 写；**不要装 MelonLoader**（会与原生加载器/信任门冲突） |
| 3 | EZapi 是推荐框架，提供机器/配方/进度接口 | EZapi 二进制入口是 `EZapi.EZapiBootstrap : MelonLoader.MelonMod`，引用 `MelonLoader 0.7.3 + Il2Cppmscorlib + Il2CppInterop 1.5.1`，README 自述验证基线 **Demo050REV5-L / IL2CPP / .NET6**，最后更新 2026-10-23（正式版 10-28 发售） | 在 Mono 0.46D 上**无法加载**。其 GitHub（MIT）与文档仍可作为**设计参考**（机器注册/夜间只读/供电/内容包），见 §13 |

另外两个"你给的原版机制"其实**部分说对了**，但准确版本更有利：

- ✅ **四种工作模式存在，但不是枚举**。它是"注册到哪个 delegate 槽位"：夜间结算 = `onCycleEnd*SlotItemFunc`；主动 = `onActivate/onToggle`；持续实时 = `onOneSecondItemFunc`；容器 = 只挂 inventory/feature 回调（见 `game-symbols.md` §5）。
- ✅ **`machinery_drawn_power` 是真实标签**（`MachineryHelper.MACHINERY_DRAWN_POWER` 编译期常量），机器耗电、电池槽、`is_machinery_powered` / `machinery_received_power` 都真实存在；但**扣电只在过夜时一次性发生**（`PowerHelper.HandlePower`），白天没有功率流——这是本 Mod 最大的平衡性决策点（§6）。
- ✅ "持续工作"原版确实只有少数机器：全程序集仅 **6 处**注册 `onOneSecondItemFunc`：`MachineHeatingPlate / MachineFridge / MachineChemFinisher / MachineAutoButcher / GeneScanner / 容器温度`。其中同时"吃电"的只有 **`MachineFridge`（冰箱）** —— 它是"实时推进 + 没电暂停"的**唯一原版先例**，我们直接抄它的电力判定写法（`PowerHelper.CanDrawPowerSource`）。

---

## 2. 需求 → 原版落点映射（可行性判定）

| 你的需求 | 原版落点 | 结论 |
|---|---|---|
| 1. 夜间机器改持续实时推进 | 夜间机器只在 `PlayerStore.EndNight()` 的 step 9/30/32 被 `ForEach` 派发一次 `onCycleEnd{Early,,Late}SlotItemFunc`；这些 delegate 是 `GameItemFunc` 的 **public 属性** | ✅ 可接管：按时自己 `Invoke` 同一个 delegate |
| 2. 实时进度条 UI | `MachineryProgressBar(float value,int width)` 是纯程序化 `PixelElement`，**原版零实例化**（等于预留控件）；tooltip 进度条 `RichTextBuilder.AddProgressBar(...)` 原版已在用 | ✅ 零成本，风格天然一致 |
| 3. 按时间推进、可配置（如 60s=一夜） | 无现成"时间→进度"，但原版有 `EmporiumEntry.Update()` 每秒派发器；Mod 侧有 `ModHelper.StartCoroutine` | ✅ 自己写累加器（十几行） |
| 4. 没电暂停而非失败 | `PlayerStore.isPowerOn`（总闸）、`MachineHelper.GetBatterySlot/CanPower`、`PowerHelper.CanDrawPowerSource`（冰箱每秒判定用的就是它） | ✅ 有现成判定，组合即可 |
| 5. 有料才推进、产出走原版 | 各机器的槽位/状态判定都在其 `onCycleEnd` 回调内部；`MACHINE_STATE_TAG=="STATE_WORKING"` 表示"有料在加工" | ✅ 调用原版 delegate 时它自己会判料、耗料、产出 |
| 约束：不改存档结构 | `SaveItemNode.itemState` 直接序列化整个 `TagSystem`（`_keys/_values`）；新增标签自动进档 | ✅ 只加自定义标签 + 用 `ModHelper.SetModData*` |
| 约束：复用原版"持续工作"逻辑 | 原版 `MachineFridge` 的每秒 lambda = 标准范式：`CanDrawPowerSource` 门控 → 每秒小步推进 | ✅ 直接复刻其结构 |

---

## 3. 总体架构

```
┌───────────────────────── Mod: machine-realtime (IMod) ─────────────────────────┐
│                                                                                │
│  ModEntry (Init/OnEnable/OnDisable)                                            │
│      │                                                                         │
│      ├── MachineRegistry   ← 每 1s 扫描 PlayerStore.FindAllItem(true)            │
│      │                        过滤 IsTag("machinery") + 配置白名单              │
│      │                        缓存 {GameItem, 原版delegate, 累加器, 状态}       │
│      │                                                                         │
│      ├── RealtimeEngine (协程, 每帧)                                            │
│      │     for machine in registry:                                            │
│      │        if !PowerGate.Allows(machine) → 标记"缺电暂停", continue          │
│      │        acc += Time.deltaTime * speed                                    │
│      │        while acc >= secondsPerCycle:                                    │
│      │            InvokeVanillaCycle(machine)   ← 原版生产逻辑在这里执行         │
│      │            acc -= secondsPerCycle                                       │
│      │        RepaintIfWindowOpen(machine)                                     │
│      │                                                                         │
│      ├── NightCycleGuard   ← ModHook.OnGoingSleepEarly/Late                    │
│      │     过夜开始: 把已接管机器的 onCycleEnd* 临时置 null（保存原件）          │
│      │     过夜结束: 还原                                                    │
│      │     ⇒ 杜绝"白天已产出 + 夜里再产出一次"                                  │
│      │                                                                         │
│      ├── UI/ProgressTooltipHook ← ModHook.OnCreateTooltipLate                   │
│      │                             + RichTextBuilder.AddProgressBar            │
│      ├── UI/MachineryWindowInjector ← Harmony postfix on                       │
│      │        MachineHelper.CreateMachineryWindow / OnMachineActioned          │
│      └── Config (ModConfig) + Content/machines.json (规则表)                    │
└────────────────────────────────────────────────────────────────────────────────┘

原版侧（不改一行逻辑，只改"什么时候调"）：
  onCycleEnd{Early,,Late}SlotItemFunc  ← 我们按时 Invoke（白天）
                                      ← 夜间派发被屏蔽（NightCycleGuard）
```

**方案取舍记录（为什么不是别的做法）**

| 备选 | 为什么不用 |
|---|---|
| A. 每帧直接调 `MachineProgressHelper.ContinueProgressTypeMachine` | 只对 4 台"进度型"机器有效（打印机/解序器/DNA/水培），且**只推进不产出**，产出还得自己写；对占多数的"夜间产出型"机器完全无效 |
| B. 直接调各机器的 `Produce`/`FinishPrinting`/`WorkOneCycle` | 大量是 `private static`（如 `MachineDnaManipulator.WorkOneCycle`、`MachineHydroponic.GrowOneCycle`），每台机器签名不同，等于为每台写适配器 + 长期跟随版本漂移 |
| **C. 按时重放原版 `onCycleEnd` delegate + 夜间屏蔽（选它）** | 零生产逻辑重写、原料/产物/配方/升级/品质加成全部继承原版；只需要控制"调用时机"和"不重复调用" |
| D. 永久包装 `onCycleEnd` delegate 成"计时器感知"版本 | 等价于 C，但把包装逻辑留在热路径上、且原版夜间派发时仍会被调用（还得再判），可读性差；C 的屏蔽/还原更干净、可回滚 |

---

## 4. 需要 Hook / Patch 的关键点（清单）

> 全部为实测签名（`docs/recon/game-symbols.md` §14、`mod-api.md` 附录）。标 **[Harmony]** 的才需要 patch；其余是公开 API 直接调用或 `ModHook` 事件订阅。

### 4.1 入口与生命周期（零 patch）

| 点 | 签名/用法 | 用途 |
|---|---|---|
| `IMod` | `void Init(ModManifest manifest)` / `void OnEnable()` / `void OnDisable()` | 加载器发现 `IMod` 实现后 `Activator.CreateInstance` → `new Harmony("mod."+ID).PatchAll(asm)` → `Init` → `OnEnable` |
| Harmony | 类上加 `[HarmonyPatch]`，**无需手动 Patch**（Loader 代管）；也可 `new Harmony(...)` 手动 | 本项目所有 patch |
| 协程宿主 | `ModHelper.StartCoroutine(string modId, IEnumerator)` / `StopAllCoroutines(modId)` | 每帧驱动（跑在 ModLoader 上，mod 停用自动停） |
| 事件订阅 | `ModHook.Instance.OnGoingSleepEarly/Late`、`OnCreateTooltipLate`、`OnGameLoadedNormal` 等（`public static event`） | 夜间屏蔽、tooltip 注入、读档重建缓存 |

### 4.2 机器枚举与读状态（零 patch）

| 目标 | 签名 | 说明 |
|---|---|---|
| 全店物品 | `List<GameItem> PlayerStore.FindAllItem(bool isOwn)` | **推荐**：一次拿全，再 `item.IsTag("machinery")` 过滤；比 `GetAllPoweredOnMachinery` 全（后者会漏掉没通电/关机的机器） |
| 机器判定 | `item.IsTag("machinery")`；耗电 `MachineryHelper.GetMachinePowerUsage(item)` | 标签常量见 §5.1 |
| 进度型标志 | `item.IsTag("PROGRESS_TYPE_MACHINE_TAG")` | 店内进度体系 |
| 进度读取 | `(int current,int target) = MachineProgressHelper.GetProgress(item)`；`string state = MachineProgressHelper.GetMachineState(item)`（`"STATE_READY"`/`"STATE_WORKING"`）；`bool done = MachineProgressHelper.IsProgressTypeMachineFinished(item)` | 全部 `public static`，可直接调 |
| 目标 delegate | `item.onCycleEndSlotItemFunc` / `onCycleEndEarlySlotItemFunc` / `onCycleEndLateSlotItemFunc`（`Action<GameItem,GameInventory,SlotMarker>`，public 属性） | 读、存、置 null、还原都用它 |
| 派发参数 | `item.parentInventory`、`item.GetIncompleteSlotInInventory()` | 与原版 `EndNight` lambda 完全一致（见 §4.4） |

### 4.3 电力判定（零 patch）

| 目标 | 签名 | 用途 |
|---|---|---|
| 总闸 | `PlayerStore.Instance.isPowerOn`（public bool 字段） | 断电则全部暂停 |
| 电池槽 | `MachineHelper.GetBatterySlot(GameItem)` / `MachineHelper.HasBattery` / `MachineHelper.CanPower(GameItem)` | 电池供电型机器 |
| 电量够不够 | `PowerHelper.CanDrawPowerSource(GameItem powerSourceItem, int amount)` | **冰箱每秒判定就用它** → 我们的门控 |
| 耗电值 | `MachineryHelper.GetMachinePowerUsage(item)`（= `machinery_drawn_power`） | 实时扣电模式用 |

### 4.4 夜间屏蔽 / 还原（**关键，二选一**）

**首选：`ModHook` 事件（无 patch，可回滚）**
- `ModHook.OnGoingSleepEarly`（`event Action`，无参）在 `PlayerStore.EndNight()` IL_0040，**早于** cycle Early（step 9）
- `ModHook.OnGoingSleepLate` 在 IL_030B，**晚于** cycle Normal/Late（step 30/32）
- 处理：Early 时把"已接管机器"的 3 个 `onCycleEnd*` 存进字典并置 `null`；Late 时还原。
- ⚠️ **不要用 `OnHandlingNightlyServicesEarly/Late` 来做遮罩**：按实测时序，`OnHandlingNightlyServicesLate` 之后还有 `ChemicalHelper.RunNightlyChemicalSimulation`、`HopperHelper.RunWindow(1)`、**cycle Normal（step 30）**、`RunWindow(2)`、cycle Late（step 32）——在那里还原会导致 `step 30/32` 二次产出。且这两个事件无参无返回，本来也**不能中断/替换**原版结算。
- 保险：`RealtimeEngine` 每帧检查 `CurrentConverterHelper.isNightCycle == false` 而字典非空 → 强制还原（防半夜异常导致 delegate 永久丢失）。

**备选（若事件顺序在实机不符）：`[HarmonyPatch]` `PlayerStore.EndNight`**
```csharp
[HarmonyPatch(typeof(PlayerStore), "EndNight")]
internal static class NightGuardPatch {
    [HarmonyPrefix] static void Prefix() => NightCycleGuard.MaskAll();
    [HarmonyPostfix] static void Postfix() => NightCycleGuard.RestoreAll();
}
```
（`EndNight` 是 public，patch 它本身不违反"不改存档/不改逻辑"的约束，因为它内部调用的原版代码一行没动。）

### 4.5 调用原版生产回调（零 patch，核心）

```csharp
// 与 PlayerStore/<>c::<EndNight>b__289_1 的 IL 完全等价：
//   var d = item.onCycleEndSlotItemFunc; if (d == null) return;
//   d(item, item.parentInventory, item.GetIncompleteSlotInInventory());
static void InvokeVanillaCycle(GameItem item) {
    var d = item.onCycleEndSlotItemFunc;
    if (d != null) d(item, item.parentInventory, item.GetIncompleteSlotInInventory());
}
```
三点注意（都有原版证据）：
1. 第三个参数必须给 `item.GetIncompleteSlotInInventory()`（夜间派发就是这么传的）；**不要**用 `null`（那是 `onOneSecondItemFunc` 的传法）。
2. `EndNight` step 30 的 lambda 还会先调 `StolenHelper.UpdateStolenItem(item)`（IL 实测）。若要 100% 等价，需一并调用；MVP 先不加，作为已知偏差记录（赃物估值刷新会推迟到夜间）。
3. 某些机器逻辑可能读 `CurrentConverterHelper.isNightCycle`（`EndNight` step 8 置 true、step 34 置 false）。**建议**在调用前保存该值→置 true→调用→还原，模拟"结算上下文"。该字段可访问性/是否 static 需实机确认（`需验证`）。

### 4.6 进度条 UI（tooltip 零 patch；机器窗口需 patch）

| 方案 | 落点 | 成本/风险 |
|---|---|---|
| **MVP：tooltip 内嵌进度条** | `ModHook.OnCreateTooltipLate`（`Action<RichTextBuilder, GameItem>`）→ 对机器追加 `RichTextBuilder.AddProgressBar(ratio, length, color, bg, style, end, addFullLength, bold)` + 一行"正在处理 58%（约 22s）" | 极低；原版 `MachineProgressHelper.CreateMachineTooltip` 已在用同一 API → 视觉一致 |
| **v1：机器窗口内进度条** | `[HarmonyPatch]` `MachineHelper.CreateMachineryWindow(bool canMove, MachineryPanel[] panels)` postfix，把 `new MachineryProgressBar(0f, width)` 包进 `MachineHelper.Panel(...)` / `MachineryPanelRow` 插入窗口 | 中；需映射"窗口 ↔ 哪台机器"（借 `MachineHelper.OnMachineActioned(GameItem machine, GameInventory moduleGrid)` postfix 记录当前交互机器，VMA 实测可 patch） |
| **v1.5：独立进度面板（可开关）** | `CustomUIManager.Window(...)` + `CustomUIBuilder.AddProgressBar` + `CustomUIElement.SetProgress(normalized,label)`，列出所有运行中机器 | 低；`CustomUIManager.Style.Machinery` 可贴近原版终端风 |
| 不采用 | 第三方 UI 库 / 自绘 IMGUI / 世界空间 Sprite 条 | 与"贴近原版赛博终端风"要求冲突；世界空间条需要额外美术与渲染层级，收益低 |

---

## 5. 运行时模型（核心算法）

### 5.1 标签与常量（照抄原版编译期常量值）

```csharp
// 机器识别（MachineryHelper）
const string MACHINERY_TAG           = "machinery";
const string MACHINERY_DRAWN_POWER   = "machinery_drawn_power";
const string IS_MACHINERY_POWERED    = "is_machinery_powered";       // 总闸/开关
const string MACHINERY_RECEIVED_POWER= "machinery_received_power";   // 本次是否分到电
const string IS_BATTERY_POWERED_TAG  = "IS_BATTERY_POWERED_TAG";
// 店内进度（MachineProgressHelper）
const string PROGRESS_TYPE_MACHINE_TAG   = "PROGRESS_TYPE_MACHINE_TAG";
const string MACHINE_STATE_TAG           = "MACHINE_STATE_TAG";     // "STATE_READY"/"STATE_WORKING"
const string MACHINE_PROGRESS_CURRENT_TAG= "MACHINE_PROGRESS_CURRENT_TAG";
const string MACHINE_PROGRESS_TARGET_TAG = "MACHINE_PROGRESS_TARGET_TAG";
// 本 Mod 自定义（新标签，不影响原版）
const string MR_ACC_TAG   = "MR_ACC";        // float 秒：当前周期已累积
const string MR_CYCLE_TAG = "MR_CYCLE";      // int   已连续工作周期数（统计/调试）
const string MR_PAUSED_TAG= "MR_PAUSED";     // bool  因缺电/缺料暂停
const string MR_LAST_CYCLE_DAY = "MR_LAST_CYCLE_DAY"; // int 最近一次成功周期的游戏日（去重/防重复结算）
```
> 自定义标签会自动进存档（`SaveItemNode.itemState` 序列化整个 `TagSystem`）。注意：**空标签（未 Enable 且值全 0/空）会在序列化时被丢弃** → 读取一律走 `GetTagReadonly`（对缺失 key 预期返回默认值——**这一点需实机验证一次**，见 §12）。

### 5.2 每台机器的运行时状态

```csharp
sealed class MachineRuntime {
    public GameItem Item;
    public string Identifier;                    // "furnace" / "printer" / ...
    public CycleDelegates Original;              // 三个原版 delegate 的原件
    public float Acc;                            // 本周期已累积秒（= MR_ACC 标签）
    public bool Paused;                          // 本帧门控结果
    public float SecondsPerCycle;                // 来自配置
}
```

### 5.3 每帧 Tick（伪代码，可直接翻译成 C#）

```csharp
IEnumerator Tick() {
    while (true) {
        if (!TryGetRun(out var store)) { yield return null; continue; }   // 未载入存档/主菜单
        if (isNightCycle) { yield return null; continue; }                // 夜里交给原版（已屏蔽我们的）
        foreach (var rt in registry.Runtimes) {
            var item = rt.Item;
            if (item == null || item.IsDestroyed()) { continue; }

            if (!PowerGate.Allows(item)) { SetPaused(rt, true); continue; }  // 没电 → 暂停，不失败
            if (!HasWork(item))          { SetPaused(rt, true); continue; }  // 没料/未开工 → 暂停
            SetPaused(rt, false);

            rt.Acc += Time.deltaTime * GlobalSpeed;
            int guard = 0;
            while (rt.Acc >= rt.SecondsPerCycle && guard++ < 8) {           // 掉帧补偿，限次防卡
                rt.Acc -= rt.SecondsPerCycle;
                InvokeVanillaCycle(item);                                   // ★ 原版生产
                item.ModifyTag(MR_CYCLE_TAG, t => t.Enable().SetInt(t.GetInt() + 1), false);
            }
            item.ModifyTag(MR_ACC_TAG, t => t.Enable().SetFloat(rt.Acc), false);
        }
        yield return null;
    }
}
```

**门控定义**

```csharp
static bool HasWork(GameItem m) {
    // 进度型机器：原版状态就是判据（StartProgressTypeMachine 由"放料进槽"触发）
    if (m.IsTag(PROGRESS_TYPE_MACHINE_TAG))
        return MachineProgressHelper.GetMachineState(m) == "STATE_WORKING";
    // 夜间产出型：无通用判据，MVP 采用"让原版 delegate 自己判"策略：
    //   先生成一次不产生副作用的查询？不可行 → 直接调用，原版内部会判"没料就 return"
    //   代价：没料时也每 N 秒空调用一次（原版逻辑幂等、只在有料时产出），可接受。
    return true;
}
```

> 设计说明：夜间产出型机器的"有料"判定藏在各自 `onCycleEnd` 内部（例如 `MachineFurnace.Furnace()` 注册的 lambda 自己找输入槽）。**我们不去猜**，直接按时调用，让原版判——空调用是无副作用的（原版本来就是"没料就 return"）。这样不需要为每台机器写判据，也自动跟随版本变化。进度条此时显示"等待原料"而不是百分比（`GetProgress` 对非进度机器无意义）。

### 5.4 夜间屏蔽流程

```
用户点"结束一天"
  → EndNight() 
     → ModHook.OnGoingSleepEarly  ──► NightCycleGuard.MaskAll()
          对每个已接管机器: save(item.onCycleEnd{Early,,Late}SlotItemFunc); set null
     → [step 9/30/32] 原版 ForEach 派发 → 我们的机器全被跳过（不会二次产出）
     → ModHook.OnGoingSleepLate   ──► NightCycleGuard.RestoreAll()
  → 白天继续实时推进
```
夜间这段时间的"时间"是否要补给累加器？**默认不补**（睡觉本身是时间跳跃，若补会把白天攒的进度重复推进）；配置项 `catchUpOnNight`（默认 false）可选：过夜时按 `nightDuration` 一次性补 1 个周期。

**去重保险（借鉴 EZapi 的 attempt 标签思路）**：每次成功调用原版周期回调后写 `MR_LAST_CYCLE_DAY = StoreStation.dayCounter`；在 `catchUpOnNight` 或读档恢复时，若 `MR_LAST_CYCLE_DAY == 当前日` 则跳过本日补偿，避免"过夜/读档/异常中断"造成同一周期重复结算。

### 5.5 周期长度换算

| 配置 | 含义 | 默认 |
|---|---|---|
| `secondsPerCycle` | **一个"原版夜晚周期"折算成多少现实秒**。原版"一夜推进一次"→ 60 秒推进一次 | 60 |
| `perMachine.<id>.secondsPerCycle` | 单机覆盖 | 继承全局 |
| `globalSpeed` | 全局倍率（调试/风味） | 1.0 |
| 进度型机器 | 同一映射：每 `secondsPerCycle` 调一次 delegate；若该机器原版需 3 夜（`target/speed`），总时长 ≈ 3×60=180s，进度条按 `GetProgress` 真实百分比走 | — |

> 若某机器 `MachineProgressHelper.GetProgress` 返回 `target=3, speed=1`，进度条会呈现 0→33%→66%→100% 的台阶（原版整数进度）。要"丝滑"可在 UI 侧叠加 `acc/secondsPerCycle` 的小数插值（**只影响显示，不改存档进度**）——推荐这样做。
>
> 另已确认：`ContinueProgressTypeMachine` 全游戏**只有 2 个调用者**，都挂在日结回调上（样板 `PurpleBloodSynthesizer`：`target 300 / speed 100` = 3 天，示例源码见 `docs/recon/raw/native/PurpleBloodSynthesizer/`）→ 原版**不会**自动按秒推进，必须由我们的驱动来"按时调用"。

---

## 6. 电力方案（必须做决策）

原版是"**整夜一次性预算**"：`PowerHelper.HandlePower` 在夜结算里算一次 `可用功率 ≥ 总耗电`，然后从所有电源件扣一次电，并给机器打 `machinery_received_power`。白天没有任何功率扣减。

三个可选模式（配置 `powerMode`）：

| 模式 | 行为 | 优点 | 缺点 |
|---|---|---|---|
| **A. 门控 only（默认，推荐 MVP）** | 只检查 `isPowerOn` + 电池槽电量（`CanDrawPowerSource`），**不额外扣电**；夜间原版扣电照旧 | 最简单、最贴近原版冰箱先例、不会破坏经济平衡 | 白天"免费"运行，电费仍只按过夜算（等于增加了产能但不增耗电） |
| B. 按进度扣电 | 每完成一个周期，`TryRemoveEnergy` 从电池/电源件扣 `GetMachinePowerUsage`；并 patch 掉夜间对已接管机器的扣电 | 经济平衡 | 需要改 `PowerHelper.HandlePower`（prefix 跳过/扣减），侵入性高、易和"整夜预算"互相打架 |
| C. 折算补偿 | 白天实时扣，夜间 `HandlePower` 时把已接管机器的 `machinery_drawn_power` 临时视为 0（prefix 掩码 `machinery_received_power`） | 兼顾 | 实现复杂度最高 |

MVP 选 **A**（满足需求 4"没电暂停"，且不触碰原版结算）；在 `machines.json` 里留 `"powerMode": "gateOnly" | "drawPerCycle"` 字段，B/C 作为 M4 可选增强。若你更在意平衡，建议 B 阶段用"每日电量预算 = 耗电×周期数"的近似实现，不要让两套扣费同时生效（否则双重计费——`game-symbols.md` 明确列为结构性风险）。

---

## 7. 进度条 UI 详细方案

### 7.1 数据来源

```csharp
(float ratio, string caption) Describe(GameItem m, MachineRuntime rt) {
    if (m.IsTag(PROGRESS_TYPE_MACHINE_TAG)) {
        var (cur, tgt) = MachineProgressHelper.GetProgress(m);
        float frac = tgt <= 0 ? 0f : (float)cur / tgt;
        if (cur < tgt) frac += (rt.Acc / rt.SecondsPerCycle) * ((float)GetSpeed(m) / tgt); // 小数插值，仅显示
        return (Mathf.Clamp01(frac), $"{cur}/{tgt}");
    }
    return (Mathf.Clamp01(rt.Acc / rt.SecondsPerCycle), "周期");
}
```

### 7.2 MVP：tooltip（零 patch，原版风格）

```csharp
ModHook.Instance.OnCreateTooltipLate += (RichTextBuilder b, GameItem item) => {
    if (item == null || !item.IsTag("machinery")) return;
    if (!registry.TryGet(item, out var rt)) return;
    var (ratio, cap) = Describe(item, rt);
    b.AddProgressBar(ratio, /*length*/ 12, /*color*/ Palette.Accent,
                     /*bg*/ Palette.Dim, /*style*/ null, /*end*/ "", false, true);
    b.AppendText(rt.Paused ? "  [暂停]" : $"  {(int)(ratio*100)}%");
};
```
> `AddProgressBar` 签名实测：`AddProgressBar(Single ratio, Int32 length, ColorPalette color, ColorPalette backgroundColor, Char[] style, String end, Boolean addFullLength, Boolean bold)`；`ColorPalette`/`style` 的具体取值**需对照原版调用点**（`MachineProgressHelper.CreateMachineTooltip` 的 IL）确认，先跑通再加颜色。

### 7.3 v1：机器窗口内进度条（原生控件）

```csharp
[HarmonyPatch(typeof(MachineHelper), nameof(MachineHelper.CreateMachineryWindow))]
internal static class InjectWindowBar {
    [HarmonyPostfix] static void Postfix(MachineryPanel[] panels, ref PixelWindow __result) {
        // currentMachine 由 OnMachineActioned postfix 记录
        if (currentMachine == null || !registry.TryGet(currentMachine, out var rt)) return;
        var bar = new MachineryProgressBar(rt.Ratio, /*width*/ 120);
        // 用官方 Panel(...) 包一行，插到窗口面板列表末尾（需逆推 PixelWindow/PanelRow 的插入 API）
        // ⚠ 具体插入接口（PixelWindow 是否暴露 panels、MachineryPanelRow 能否 Add）需对照
        //    MachineHelper.CreateMachineryWindow 的 IL 确认；此处是该方案唯一的不确定点。
    }
}
```
**降级路径**：若 `PixelWindow` 不暴露可插入的面板集合（很可能），改为"**独立浮动进度面板**"（§7.4），或"只在 tooltip 显示"（§7.2 已足够满足需求 2"实时显示完成百分比"）。

### 7.4 v1.5：独立面板（`CustomUIManager`，可开关）

用 `CustomUIBuilder.AddProgressBar` + `CustomUIElement.SetProgress`，窗口 `UseMachineryStyle(true)` + `Style.Machinery`，列出所有运行中机器：名称/进度/剩余秒/状态（运行中·暂停·等待原料）。默认热键 `F9` 开关，不污染原版 UI。

### 7.5 风格约束

- 只用游戏内像素/终端风控件（`MachineryProgressBar`、`RichTextBuilder.AddProgressBar`、`CustomUI Style.Machinery`）；
- 禁止引入第三方 UI 库、禁止 IMGUI `OnGUI` 自绘窗口（与截图风格不符，且高分屏会糊）；
- 文案走 `Localization/<locale>.csv`（无表头 `key,value`，`#` 注释，`""` 转义），中英各一份。

---

## 8. 工程结构

```
mods/machine-realtime/                     ← 开发目录（放进仓库；发布时打包成游戏 Mods/machine_realtime/）
├─ manifest.xml                            ← 加载器唯一必需清单
├─ MachineRealtime.csproj                  ← netstandard2.1，引用游戏 DLL
├─ README.md                               ← 玩法/配置/兼容性说明（玩家向）
├─ CHANGELOG.md
├─ src/
│  ├─ ModEntry.cs                          ← IMod 入口：Init/OnEnable/OnDisable，组装一切
│  ├─ ModIdentifiers.cs                    ← Mod ID/版本/日志前缀常量
│  ├─ Config/ModSettings.cs                ← ModConfig.For(id).Define* 注册设置项
│  ├─ Config/MachineRule.cs + RuleTable.cs ← 读取 Content/machines.json（白名单/单机覆盖）
│  ├─ Machines/MachineRegistry.cs          ← 扫描 FindAllItem(true)、维护 MachineRuntime、处理物品销毁/场景切换
│  ├─ Machines/MachineRuntime.cs           ← 单机状态（原 delegate 备份/累加器/暂停标记）
│  ├─ Machines/RealtimeEngine.cs           ← 协程 Tick（§5.3）、调用原版回调、写标签
│  ├─ Machines/PowerGate.cs                ← 门控（§6 模式 A；预留 B/C 接口）
│  ├─ Machines/NightCycleGuard.cs          ← 夜间屏蔽/还原 + 异常兜底
│  ├─ Machines/VanillaCycle.cs             ← 与原版 EndNight lambda 等价的调用封装（含 isNightCycle 上下文）
│  ├─ UI/ProgressTooltipHook.cs            ← ModHook.OnCreateTooltipLate 注入进度条
│  ├─ UI/MachineryWindowInjector.cs        ← Harmony: OnMachineActioned + CreateMachineryWindow（v1）
│  ├─ UI/ProgressPanel.cs                  ← CustomUI 独立面板（v1.5）+ 热键
│  └─ Util/Tags.cs / Util/Guard.cs         ← 标签常量、异常安全包装、日志
├─ Content/
│  └─ machines.json                        ← 机器白名单 + 参数（策划/玩家可改）
├─ Localization/
│  ├─ en.csv
│  └─ zh.csv
└─ tests/
   └─ MANUAL-CHECKLIST.md                  ← 实机验收清单（见 §11）
```

**manifest.xml（官方脚手架口径：9 个元素全给）**
```xml
<?xml version="1.0" encoding="utf-8"?>
<Manifest>
  <ID>machine_realtime</ID>                     <!-- 必需：≤64，[A-Za-z0-9_-. ]，不以 . 开头；= 玩家磁盘上的文件夹名 -->
  <Name>机器实时运转 | Realtime Machines</Name>
  <Author><!-- 你的名字 --></Author>
  <ModVersion>0.1.0</ModVersion>
  <Description>夜间结算的机器改为白天持续实时推进，并显示实时进度条。</Description>
  <GameVersions><Version>0.46D</Version></GameVersions>
  <Prerequisites />                             <!-- 无前置：自闭合 -->
  <Assemblies><Assembly>MachineRealtime.dll</Assembly></Assemblies>   <!-- 必需：相对路径 .dll，文件必须存在 -->
  <Capabilities />                              <!-- 必需（可为空）；本项目不需要 files/network 等任何能力 -->
</Manifest>
```
> 加载器实际只强制 `<ID>`/`<Assemblies>`/`<Capabilities>`，但官方 `create-mod.bat` 模板把 9 个元素都写了 → 照官方口径走，避免未来版本收紧。
> 注意：**不要把 `0Harmony.dll` / `UnityEngine*.dll` / `Assembly-CSharp.dll` 打进 mod 目录或写进 `<Assemblies>`**——加载器会因"与游戏框架程序集同名"直接抛异常，扫描器也会报 `bundled-framework`。

**MachineRealtime.csproj（官方 `create-mod.bat` 模板，含自动部署）**
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>   <!-- Unity 2021.3 Mono；官方模板一致 -->
    <LangVersion>latest</LangVersion>
    <AssemblyName>MachineRealtime</AssemblyName>
    <RootNamespace>MachineRealtime</RootNamespace>
    <Nullable>disable</Nullable>
    <!-- 默认假设工程位于 <游戏根>\Modding\<Project>\；本项目在 DSHWork 下，用 -p:GameDir=... 覆盖 -->
    <GameDir>$(MSBuildProjectDirectory)\..\..</GameDir>
    <ManagedDir>$(GameDir)\Probably Stolen_Data\Managed</ManagedDir>
    <ModInstallDir>$(GameDir)\Mods\machine_realtime</ModInstallDir>
  </PropertyGroup>

  <ItemGroup>
    <Reference Include="Assembly-CSharp"><HintPath>$(ManagedDir)\Assembly-CSharp.dll</HintPath><Private>false</Private></Reference>
    <Reference Include="UnityEngine"><HintPath>$(ManagedDir)\UnityEngine.dll</HintPath><Private>false</Private></Reference>
    <Reference Include="UnityEngine.CoreModule"><HintPath>$(ManagedDir)\UnityEngine.CoreModule.dll</HintPath><Private>false</Private></Reference>
    <Reference Include="0Harmony"><HintPath>$(ManagedDir)\0Harmony.dll</HintPath><Private>false</Private></Reference>
    <!-- 需要 UI 时再加（官方模板只给 4 个；本项目 tooltip 需要 TextMeshPro/UI） -->
    <Reference Include="UnityEngine.UI"><HintPath>$(ManagedDir)\UnityEngine.UI.dll</HintPath><Private>false</Private></Reference>
    <Reference Include="Unity.TextMeshPro"><HintPath>$(ManagedDir)\Unity.TextMeshPro.dll</HintPath><Private>false</Private></Reference>
  </ItemGroup>

  <ItemGroup>
    <ModFile Include="manifest.xml;Content\**;Localization\**" />
    <None Remove="Content\**;Localization\**" />
  </ItemGroup>

  <!-- 每次 build 自动安装到 <游戏根>\Mods\machine_realtime\（官方模板同款） -->
  <Target Name="InstallMod" AfterTargets="Build">
    <MakeDir Directories="$(ModInstallDir)" />
    <Copy SourceFiles="$(TargetPath)" DestinationFolder="$(ModInstallDir)" />
    <Copy SourceFiles="@(ModFile)" DestinationFiles="@(ModFile->'$(ModInstallDir)\%(RecursiveDir)%(Filename)%(Extension)')" Condition="Exists('%(ModFile.FullPath)')" />
    <Message Importance="high" Text="Installed into $(ModInstallDir)" />
  </Target>
</Project>
```

**构建与部署（本机已就绪）**
```powershell
# 已 vendor 的 SDK 8.0.404（不装系统 SDK、不动全局环境）
$env:DOTNET_CLI_TELEMETRY_OPTOUT=1
scripts\tools\dotnet\dotnet.exe build mods\machine-realtime\MachineRealtime.csproj -c Release `
  -p:GameDir="D:\SteamLibrary\steamapps\common\Probably Stolen"
# InstallMod 目标会自动把 DLL + manifest + Content + Localization 拷进 <游戏根>\Mods\machine_realtime\
```

> **版本口径注意**：官方文档仓库 main 分支面向 `1.0.0.14` 测试分支，本地 0.46D **没有** `ModHelper.GetGameVersion / AddEnding / TriggerEnding / AddDebugPanel / LoadSoundSamples`、窗口控制、`ModHook.OnGameOver` 等 API → 本项目只用 0.46D 实测存在的 API（本文所有签名都来自本地 `Assembly-CSharp` 反射）。manifest `<GameVersions>` 写 `0.46D`。
> **开发闭环（最大的实操坑）**：新 mod 第一次**不会自动加载**。加载器有信任门（`ModTrust`）：无记录 → `Unknown` → 不加载。必须：
> 1) 启动游戏 → 游戏内 **Mods 面板** → 找到 `machine_realtime` → Review/Approve/Enable；
> 2) **重启游戏**（`SetModEnabled` 只置 `RestartRequired`）；
> 3) 之后每次改 DLL，指纹变化 → 状态变 `Changed` → 需重新批准 + 重启。开发期可在面板里给该 mod 打开 **developer mode**（`ModTrust.SetDeveloperMode`）减少摩擦。

---

## 9. 配置（`Content/machines.json` + ModConfig）

```jsonc
{
  "enabled": true,
  "secondsPerCycle": 60,              // 一个"原版夜晚周期"= 多少现实秒
  "globalSpeed": 1.0,
  "powerMode": "gateOnly",            // gateOnly | drawPerCycle | compensate
  "catchUpOnNight": false,            // 过夜时是否补一个周期
  "pauseWhenUiOpen": false,
  "machines": [
    { "id": "furnace",  "enabled": true,  "secondsPerCycle": 60 },
    { "id": "printer",  "enabled": true,  "secondsPerCycle": 90 },
    { "id": "wine_rack","enabled": false }          // 默认关：产出依赖陈化语义，先不碰
  ]
}
```
- 读不到/解析失败 → 回退内置默认（只开 `furnace`），日志告警，**不阻塞加载**。
- 加载方式：`Content/` 不是加载器自动加载的目录（只有 `LootTables/`、`Books/` 会被自动解析），由我们自己在 `Init/OnEnable` 里用 `ModHelper.ReadModFileText(Id, "Content/machines.json")` 读（只读、限定在 mod 安装目录内），再用 `UnityEngine.JsonUtility` 或 Newtonsoft 反序列化。这样不需要声明 `files` 能力。
- 玩家可调项同时注册进 `ModConfig`（`ModConfig.For(id).Define(...)` → 游戏内 Mods 面板齿轮 → 设置窗口，落到 `%LocalLow%\...\ModConfigs\machine_realtime.json`）。

---

## 10. 存档兼容策略（硬约束）

1. **不新增存档字段/不改任何原版标签语义**。自定义状态全部写成机器 `GameItem` 的新标签：`MR_ACC`（float 秒）、`MR_CYCLE`（int）、`MR_PAUSED`（bool）。
   - 依据：`SaveItemNode.itemState` 直接序列化整个 `TagSystem`（`_keys`/`_values` 平行数组），**新标签自动进档、原版读不到只当未知**。
   - 注意"空标签"序列化时被丢弃（未 Enable 且值全 0/空串）→ 读取用 `GetTagReadonly`（缺失预期返回默认值，**待实机验证**）。
2. **停用 Mod 可回滚**：机器仍在存档里，只是多了不认识的标签；原版夜结算照旧。唯一的残留是"卸载前正在计时的 `MR_ACC`"（无害）。
3. **不进存档的全局状态**（如"已接管机器列表"）放 `ModHelper.SetModData*`（存档内 `modData` 命名空间，`modId:key`）或 `ModData/<id>/` 文件；两者都不污染原版结构。
4. **不改 `.es3`**、不做存档迁移、不在读档时写盘。
5. 老存档兼容测试项：读档 → 机器正常枚举 → 进度从 0 起（因为原版存档里没有 `MR_ACC`）；过夜仍正常；卸载后读档正常。

---

## 11. 最小可运行版本（MVP）与里程碑

**建议：先做"通用框架 + 只启用 1 台机器"，而不是"只给 1 台机器写死代码"。**
理由：本作机器差异全在"标签 + 注册了哪个 delegate"，架构对 20 台机器是同一套；写死单机反而要重写。MVP 的"最小"体现在**只打开 1 台机器的配置开关 + 只做 tooltip 进度条**。

| 阶段 | 范围 | 验收标准（实机） |
|---|---|---|
| **M0 环境**（✅ 已完成 2026-11-28） | 侦察三份文档 + 第四份 EZapi 仓库分析；`.NET SDK 8.0.404` 已 vendor 到 `scripts/tools/dotnet`；游戏/工坊/存档路径确认 | `dotnet --version` 有输出；能读取 `Assembly-CSharp` 元数据 |
| **M1 骨架**（✅ 已交付 2026-11-28） | `IMod` 入口 + `manifest.xml` + 编译部署 + 信任门批准；启动时把"识别到的机器清单（identifier + 标签快照）"写日志/文件；无任何行为改动。见 §16 | 游戏启动日志出现 `[ModLoader] Initialized: ...`；`ModData/machine_realtime/machine-dump.txt` 生成且含 ≥10 台机器；过夜行为与未装 mod 完全一致 |
| **M2 单机实时**（✅ 代码已交付 2026-11-28，实机验收中） | 通用引擎 + `printer`/`furnace` 白名单：每 `secondsPerCycle`（默认 60s）调一次原版 `onCycleEndSlotItemFunc`；夜间屏蔽；tooltip 内嵌进度条；没电暂停。进度型机器加"空闲门控"（`STATE_READY` 时清零累加器、tooltip 显示"空闲"）；打印机的原版 tooltip 自带进度条时不重复画条，只补"百分比/剩余秒"文字 | ① 放料后**不睡觉**，进度条上涨并在满时产出（与原版一致）；② 拉总闸/拔电池 → 暂停（不失败）；③ 过夜无双份产出；④ 停用 mod 后读档正常；⑤ `machine-realtime: status` 能看到 `printer` 命中 |
| **M3 进度型机器** | 打开 `printer`（打印机）→ 走 `MachineProgressHelper` 真实 `current/target`，进度条显示真实百分比；验证 `STATE_WORKING` 门控 | 打印进度条百分比与原版过夜推进节奏一致；3 夜物件在 3×N 秒内完成；中途断电暂停后恢复继续 |
| **M4 电力细账 + 兼容** | `powerMode=drawPerCycle`（可选）；与 VanillaMachineAnimations / Pen_mod_QoL / VoidStorage 等已装 mod 共存测试；飞船机器（`isFromShip`）支持或明确不支持 | 无 Harmony 冲突日志；开/关 mod 反复读档无异常；与 16 个已装 mod 共同运行 30 分钟无报错 |
| **M5 发布** | 机器窗口内进度条或独立面板；本地化中英；README/CHANGELOG；仅本地 Mods 部署（不上工坊也可） | 干净安装流程可复现：复制文件夹 → 游戏内批准 → 生效 |

**M2 的测试技巧**：游戏自带 `DebugPanel.SkipNightMachine()`（`public static`，= 手动重放三批 `onCycleEnd*` 派发），可以 1 秒内验证"夜间是否二次产出"；`CheatMenu` mod 也在直接调它。

---

## 12. 风险与未确认清单（按严重度）

| 级别 | 风险 | 应对 |
|---|---|---|
| 高 | **双重产出**：夜间派发仍在（step 9/30/32） | `NightCycleGuard` 屏蔽 + 兜底还原；`DebugPanel.SkipNightMachine` 回归测试；屏蔽失败时 `IsTag` 标记跳过 → 见 M2 验收③ |
| 高 | **双重计费**：白天实时推进 + 夜间一次性扣电 | MVP 用 `gateOnly`（不扣电）规避；`drawPerCycle` 阶段必须同时中和夜间扣电（`PowerHelper.HandlePower` prefix 或 `machinery_drawn_power` 掩码） |
| 高 | **信任门/开发闭环**：新 mod 默认不加载、改 DLL 需重新批准 + 重启 | 固定 `<ID>`、开 developer mode、部署脚本一键复制、README 写清 |
| 中 | 调用 `onCycleEnd` 的"上下文"与原版夜间不同（`isNightCycle`、赃物刷新 `StolenHelper.UpdateStolenItem`、`MachineFridge.ClearColdMarkers` 等时序） | M2 先只做 furnace 并逐项对比产物；`VanillaCycle` 里模拟 `isNightCycle=true`；把"每次调用前先 `UpdateStolenItem`"作为可选项 |
| 中 | 机器 "有料" 判定缺失（非进度型机器） | 依赖原版 delegate 内部判定（空调用无副作用）；若某机器空调用会报错/扣料，单独加判据或从白名单移除 |
| 中 | `GetTagReadonly` 对不存在 key 的行为未逐行验证 | 第一次进游戏用调试函数读一个不存在标签，确认返回默认值而非异常 |
| 中 | `MachineryProgressBar` 原版零实例化 = 未验证可用（可能渲染尺寸/字体依赖上下文） | M2 先别用它，tooltip 进度条已够；M3 再在机器窗口试，失败就退回独立面板 |
| 低 | 飞船机器拿不到每秒 tick（`EmporiumEntry.Update` 只覆盖店内容器） | 我们的驱动是**自己的协程**（`ModHelper.StartCoroutine`），枚举用 `FindAllItem`/`GetAllPoweredOnMachinery(isFromShip:true)`，理论可覆盖；但飞船产物/Turn 语义不同，M4 再评估 |
| 低 | 0.46D 之后游戏更新导致标签名/方法签名变化 | 所有常量集中 `Tags.cs`；启动时做一次"API 自检"（反射查关键方法存在性），失败则禁用并日志告警 |
| 低 | 与其他机器类 mod（VanillaMachineAnimations patch `HandleHeating` 等）冲突 | 我们不 patch 机器逻辑方法，只接管 delegate 触发，冲突面很小；M4 实测 |

**明确列出"需对照游戏/文档确认"的点（不编造）**：
- `ModHook.OnGoingSleepEarly/Late` 相对机器派发的先后顺序（IL 行号已给出，但未实机验证）→ 备选 patch `EndNight`。
- `CurrentConverterHelper.isNightCycle` 的字段可见性（是否 `public static`）→ M2 现场确认，拿不到就不模拟上下文。
- `PixelWindow` 是否允许后插入 `MachineryPanel`（决定 §7.3 是否可行）。
- `RichTextBuilder.AddProgressBar` 的 `ColorPalette` / `char[] style` 合法取值（需照 `CreateMachineTooltip` 的 IL 取常量）。
- 机器 `identifier` 全表（`furnace` / `printer` / `wine_rack` 等字符串已从 `VanillaMachineAnimations` IL 中见到部分；完整表 M1 启动日志自动 dump）。
- EZapi 仓库的机器领域文档细节（Recon E 进行中，见 §13）。

---

## 13. 关于 EZapi 的裁决与可借鉴部分

**结论：本项目不使用 EZapi 作为依赖。这不是"配置不对"，而是运行时断裂。**

| 断点 | 事实 | 出处 |
|---|---|---|
| 加载层 | 发布形态是单个 `Mods/EZapi.dll`，入口 `EZapi.EZapiBootstrap : MelonLoader.MelonMod`；没有 `manifest.xml`、没有 `IMod` 实现 → 0.46D 原生加载器扫描不到、也不会初始化它 | `docs/recon/ezapi-repo.md` §2 |
| 程序集解析层 | csproj 只引用 `$(GameDir)\MelonLoader\...`（`Il2Cppmscorlib`/`Il2CppInterop.Runtime`/`MelonLoader`），`TargetFramework=net6.0`；这些程序集在 Mono 安装的 `_Data\Managed` 里不存在 | 同上 |
| 类型身份层 | 它操作的是 Il2CppInterop 生成的包装类型；即便全名相同（`GameItem`、`TagSystem`…），与 Mono `Assembly-CSharp` 的类型**不是同一个程序集身份**，不可互换 | 同上 |
| 时间线 | 223 个源文件里 156 个直接绑 Il2Cpp/MelonLoader，**0 个 `#if`、0 个 `IMod`**；HEAD 2026-10-23 < 游戏 1.0 发售 2026-10-28，已停更 | `docs/recon/ezapi-repo.md` §0/§2 |
| 作者自述 | "当前适配基线为 Demo050REV5-L；官方内置加载器的 IMod 入口与本项目 MelonLoader 的 MelonMod 入口分别使用" | 仓库 `docs/official-api-map.zh-CN.md` |

> 因此"把 EZapi 移植过来"= **重写一层适配**（入口换 `IMod`、Il2Cpp 包装类型全换 Mono 类型、`MelonLogger`→`ModLog`、`MelonEnvironment`→`ModHelper`、生命周期改 `ModHook`），不是 recompile；没有工程价值。

**但它仍是很好的"设计参考"（MIT 开源，值得读，不要引用 DLL）**

1. **它明确拒绝"夜间之外的第二套调度"**：文档原文"框架复用已核对的 `PlayerStore.EndNight` 生命周期入口，**不添加第二套每帧调度**"；机器 DTO 里**没有 progress/current/target 字段**，也**没有机器进度条**。→ 说明"白天实时推进"在它那套模型里是空白，我们必须自建（这也印证本项目的差异化价值）。
2. **值得抄的 3 个方法论**（`docs/recon/ezapi-repo.md` §3.2/§3.4）：
   - **attempt 去重标签**：它在夜间批次前写 `EZAPI_MACHINE_NIGHT_ATTEMPT_V1`（值 `SaveSlotId/RunId/Day`）并读回，防止同一夜重复结算/异常重试 → 映射到我们的 `MR_LAST_CYCLE_DAY`（int 标签：记录最近一次成功周期的游戏日），用于"过夜/读档/异常恢复后不重复推进"。
   - **电力门控公式**：`RequiredSourceAvailable() = !RequiresBattery || (battery != null && IsItemOwned && !IsFrozen && PowerHelper.CanDrawPowerSource(battery,0))` → 直接搬进 `PowerGate.Allows()`（与 `MachineFridge` 的每秒判定同源）。
   - **事务/故障隔离**：`EZAPI_MACHINE_FAULT_V1` + 只读快照 + "任一批失败立即停本机" → 我们的 tick 每周期前后校验关键标签/槽位，异常 → 暂停该机器 + 日志 + 下周期重试，绝不写坏档。
3. **它用 Harmony Prefix `PlayerStore.EndNight` 实现自己的 `BeforeNight` 生命周期** → 这给我们 §4.4 的"备选方案（patch EndNight）"提供了可行性旁证。
4. **机器声明/布局/配方分层、JSON 内容包 schema**（`schemas/` 下 `machine-layout.schema.json`、`machine-batch-result.schema.json` 等）对"将来新增机器"的 Mod 有参考价值；本项目只改既有机器行为，暂不需要。

详见 `docs/recon/ezapi-repo.md`（含 104 个抓取文件的 SHA256 清单与逐条 URL）。

---

## 14. 参考索引

| 文档 | 内容 |
|---|---|
| `docs/recon/game-symbols.md` | 游戏侧全部事实：机器=GameItem+标签、两套进度体系、delegate 派发器、夜结算 39 步顺序、电力、UI、存档、ModHook 全表、可调用签名清单、需 patch 的私有方法清单 |
| `docs/recon/mod-api.md` | 原生 Mod 平台：IMod 契约、Loader 时序、manifest schema、信任门、资源/本地化/内容包、配置/UI/持久化 API、最小工程与调试闭环 |
| `docs/recon/ezapi.md` | EZapi 二进制判定（IL2CPP/MelonLoader）、API 概览、与原生方案的对比 |
| `docs/recon/native-framework.md` | 社区权威文档仓库（`github.com/dragonpan2/probably-stolen-modding`）要点：官方 `create-mod.bat` 工程模板、机器=GameItem 的构造方式、四种模式=四种回调、`PlayerStore.EndNight` 逐指令时序、进度机器样板 `PurpleBloodSynthesizer` 源码、0.46D↔1.0.0.14 API 差异 |
| `docs/recon/raw/native/` | 官方指南/README/APIChanges/create-mod.bat 全文 + `PurpleBloodSynthesizer/` 5 个源文件 + 机器相关反射/IL dump |
| `docs/recon/ezapi-repo.md` | EZapi GitHub 仓库（MIT）深度分析：三层断裂的兼容性裁决、机器夜间批处理模型、attempt 去重/电力门控/事务隔离等可借鉴方法论、与本机原生 API 的对照 |
| `docs/recon/raw/109-machine-tick-matrix.tsv` | 机器 × tick 注册矩阵（哪台机器走夜间/每秒/回合） |
| `scripts/tools/dotnet/` | 已 vendor 的 .NET SDK 8.0.404（免安装） |
| `scripts/inspect_save.py` / `dump_save_keys.py` | 存档结构探针（ES3 JSON 解析辅助，验证存档兼容用） |

---

## 15. 已确认决策（2026-11-28）与下一步

用户拍板：

1. **电力**：MVP 用 **A. 门控 only**（不额外扣电，复用原版冰箱 `CanDrawPowerSource` 判定）；电力平衡/扣电（模式 B/C）延后迭代。
2. **首台机器：`printer`（打印机）**，因为进度型反馈最直观，能最快看到"熔炉式进度条"。
3. **进度条 MVP：tooltip 内嵌**（`RichTextBuilder.AddProgressBar`）；机器窗口内的独立进度条放 M4。

下一步（按序）：

1. **实机验证 M1**：启动游戏 → Mods 面板批准 `machine_realtime` → 重启 → 载入存档 → 确认 `machine-dump.txt` 生成。
   - 用 dump 的 §A 校正 `printer` 的真实 identifier（静态扫描对 printer 只有歧义证据，见 §16）。
2. **M2 实现（打印机实时化）**：
   - `RealtimeEngine`：每帧累加 `Time.deltaTime`，每 `secondsPerCycle`（默认 60s）执行一次 `printer` 的 `onCycleEndSlotItemFunc`（与原版 `EndNight` 派发参数一致）；
   - `NightCycleGuard`：`ModHook.OnGoingSleepEarly/Late` 中遮罩/还原 printer 的 `onCycleEndSlotItemFunc`；
   - `PowerGate`：`PlayerStore.isPowerOn` + 电池槽 `CanDrawPowerSource`（门控 only）；
   - `ProgressTooltipHook`：`ModHook.OnCreateTooltipLate` 给 printer 追加进度条 + 剩余秒数；
   - 配置：`Content/machines.json` 读取（M1 已占位）。
3. 给出 M2 的实机验收清单（不睡觉产出、没电暂停、过夜不双产出、停用回滚）。

---

## 16. M1 交付记录（2026-11-28）

### 16.1 已产出

| 产物 | 路径 |
|---|---|
| Mod 工程 | `mods/machine-realtime/`（manifest.xml / MachineRealtime.csproj / src/ / Content/ / Localization/ / README.md） |
| 构建产物 | `mods/machine-realtime/bin/Release/MachineRealtime.dll` |
| 已部署到游戏 | `D:\SteamLibrary\steamapps\common\Probably Stolen\Mods\machine_realtime\`（DLL + manifest + Content + Localization） |
| 一键构建部署 | `scripts/build_mod.ps1`（vendor SDK + 环境变量 + 编译 + Copy-Item 部署） |
| 静态 identifier 候选 | `docs/recon/machine-identifiers.md`（19 条高置信 + 5 条歧义 + 13 条未命中；原始数据 `docs/recon/raw/machine-identifier-candidates.tsv`） |
| API 签名快照 | `docs/recon/raw/m1-api-signatures.txt`（编译前核对用） |

### 16.2 加载器契约自检（用 Cecil 对产物 DLL 实测）

- ✅ 公开类型 `MachineRealtime.MachineRealtimeMod`，`implements IMod`
- ✅ `public` 无参构造函数
- ✅ DLL 原始字节内含 `IMod\0`（加载器 `IsWellFormed` 的硬要求）
- ✅ 程序集引用只有 `netstandard 2.1` / `Assembly-CSharp` / `UnityEngine.CoreModule`（未打包任何游戏框架 DLL）
- ✅ manifest `<ID>machine_realtime</ID>`、`<Assemblies>`、`<Capabilities/>` 齐全且合法

### 16.3 M1 行为（零侵入）

- 订阅 `ModHook.OnGameLoadedNormal`（静态事件）→ 等待 1.5~2s × 最多 6 次，直到 `PlayerStore.Instance` 与机器集合就绪；
- 用 `PlayerStore.FindAllItem(true)` 枚举，过滤 `machinery` / `PROGRESS_TYPE_MACHINE_TAG` / `IS_PROCESSING_TYPE_MACHINE`；
- 每台机器抓取：identifier、显示名、unitCount、itemTypes、7 类 delegate 是否注册、`MACHINE_PROGRESS_*` / `PROCESSING_*` 进度、电力标签、电池槽、全部标签；
- 输出：`ModData/machine_realtime/machine-dump.txt` + 日志摘要；**不写任何标签、不 patch 任何方法**；
- 额外：调试控制台命令 `machine-realtime: dump machines`；3 个设置项（是否 dump / 是否全部标签 / 每台标签上限）。

### 16.4 实机验证步骤（用户操作）

1. 启动游戏（Mods 面板应出现"机器实时运转"）→ Review / Approve / Enable → **重启游戏**；
2. 载入任意存档；
3. 检查日志 `Player.log`：`[ModLoader] Initialized: ...` + `[MachineRealtime] dump complete: ...`；
4. 检查 dump 文件：`%LocalLow%\Questing Goose Studio\Probably Stolen\ModData\machine_realtime\machine-dump.txt`；
5. 过夜一次，确认生产行为与未装 Mod 完全一致（回归基准）。

### 16.5 M1 已知限制

- `printer` 的 identifier 静态证据有歧义（只找到 `printer_on` / `printer_off` / `printer_module_*`），以运行时 dump 的 §A 为准；
- 只 dump 店主视角的 `FindAllItem(true)`（含店铺容器），飞船机器不在其中（M4 若需要再补 `GetAllPoweredOnMachinery(true)`）；
- dump 不包含"物品在哪个容器路径"，只到机器本身（M2 若需要可按需补）。

---


### 16.6 M2 交付记录（2026-11-28）

- **打印机 identifier 实测确认：`printer`**（从 `save_2.es3` 的 item JSON 提取：`itemTypes=["MACHINE"]`，
  标签含 `PROGRESS_TYPE_MACHINE_TAG / MACHINE_STATE_TAG / MACHINE_PROGRESS_CURRENT_TAG /
  BASE_PROCESSING_SPEED_TAG / CURRENT_PROCESSING_SPEED_TAG / PRINTER_TAG / machinery /
  machinery_drawn_power / MACHINE_RECHARGABLE_TAG`；未放料时没有 `MACHINE_PROGRESS_TARGET_TAG`，
  该标签由 `StartProgressTypeMachine` 在放料后写入）。
- M2 代码：`Config/Rules.cs`、`Machines/{RealtimeEngine,NightCycleGuard,PowerGate,VanillaCycle,
  MachineState,MachineFinder}.cs`、`UI/ProgressTooltip.cs`、`Debug/DebugCommands.cs`；
  `Content/machines.json` 默认开 `printer` + `furnace`，其它机器先关。
- 部署：DLL 43,008 B（版本 `0.2.0-m2`），已写入 `<游戏根>\Mods\machine_realtime\`。
- 部署补充：游戏运行时 DLL 被映射无法覆盖 → `scripts/deploy_when_closed.ps1`（等进程退出后自动复制）。
- M2 的两个设计细化：
  1. 进度型机器空闲门控：`STATE_READY` 时不累积、把 `MR_ACC` 清零，避免"没放料也涨进度"；
  2. 打印机的原版 tooltip 在 `STATE_WORKING` 时自带进度条（`RichTextBuilder.AddProgressBar`），
     我们不重复画条，只补"百分比/剩余秒/暂停/空闲"文字；非进度型机器（熔炉）才额外画条。
- 待实机验收：§11 M2 行的 ①~⑤。


### 16.7 P0 实机验收记录（2026-11-28，用户实测）

- 环境：0.46D Mono；DLL 58,880 B（含 Debug 测试开关）；`dev.txt` 已启用 F9 调试面板；
  ModConfig「实时进度一圈秒数」调 10；开启【Debug】关闭普通顾客生成 + `machine-realtime: skip night`。
- **P0 全部通过**：
  - P0-1 过夜双产出：通过（产物只按一个周期增加；`night guard: masked/restored` 正常）
  - P0-2 UI 稳定性：通过（悬浮各机器无卡顿、无 `tooltip render error`）
  - P0-3 引擎稳定性：通过（`heartbeat` 持续递增，无 `tick error`）
  - P0-4 存档兼容：通过（停用/启用 Mod 后读档正常）
  - P0-5 售货机防呆：通过（默认关闭，未参与实时结算）
  - P0-6 打印机产出不丢不重：通过（每件消耗 1 chip、产出 1 件）
- 仍待测试：P1（核心功能/UI 四态/M3 五台机器/拖拽回归/夜间进度保留）、P2（边界/兼容/长时间挂机）。
- 测试开关（`test_disable_customers`、`dev.txt`、`skip night`）仅用于 Debug，正式游玩需关闭/删除。


### 16.8 P1 验收进度（滚动更新）

- **P1 全部通过**（2026-11-28，用户确认）：P1-1~6（打印机即时启动/推进/暂停恢复/缺料等待/电力顺序/电池型 vs 电网型）、
  P1-7（UI 四态）、P1-8（蒸发器）、P1-9（水分收集器）、P1-10（净水器）、P1-11（解序器）、P1-12（熔炉）、
  P1-13（拖拽回归）、P1-14（夜间进度保留）。
- P1-11 附加结论：解序器产物**原版过夜同样回退到库存**（输出槽 `EmporiumTryAdd` 拒绝后按原版顺序回退），
  已通过"关引擎走原版" A/B 对照确认，**非实时化引入**。
- P1 阶段发现并修复：
  1. **暂停标签未 Enable 导致"进度停住但 UI 显示运行中"**（commit `99539bf`）；
  2. **引擎关闭时仍在夜间屏蔽**，导致"原版过夜也不产出"（commit `91ac07c`；现在关闭引擎=纯原版行为）；
  3. **能源转换器分支绕过电池门**，导致"进度走、产物停"（commit `6babd36`，改为转换器检查 + 机器电池门都要过）；
  4. **熔炉等非进度型机器无料也走进度 / 放料瞬间完成**：引入 `WorkDetector`（库存/标签签名比对）+
     `MR_IDLE` 空闲态 + 去重签名污染（commit `9d25645`、`9197587`、`4c2b42d`、`3951bf3`）；
  5. **输出槽被占导致进度型机器卡在 100%**：UI 新增"输出槽已满：请取走产物"提示（commit `25f15ca`）。
- 新增诊断补丁：`DesequencerOutputDiagPatch`（`diag desequencer finish`）与 `WorkDetector` 的 `sigdiff` 日志。
- 待进入 P2：全量 Mod 共存挂机、卖机器缓存清理、停用/重装读档、正常游玩回归（删 `dev.txt`、关测试开关）、
  `secondsPerCycle` 极端值、能源转换器/服务未订阅场景。


### 16.9 P2 说明（售货机不测）

- 用户决定**不测试 `vending_machine` 实时化**：售货机不是标准物品（其周期回调是 `VendingMachineHelper.HandleNight`
  真实售卖结算，涉及库存/现金/统计），实时化没有明确收益且风险高。
- 代码层面保持：`Content/machines.json` 中 `vending_machine.enabled = false`（默认关闭），规则支持但默认不启用；
  若以后要启用，需单独评估经济影响。


### 16.10 P2 验收进度（滚动更新）

- 已通过：**P2-1**（全量 Mod 共存挂机 10~15 分钟：`heartbeat` 持续、无 `tick error`、无崩溃/卡顿）；
  **P2-2**（运行中移除机器后的缓存清理：`matched` 下降、无报错、放回后恢复）；
  **P2-4**（正常游玩回归：删除 `dev.txt`、关闭测试顾客开关后：F9/F8 失效、顾客正常进店、无 `TEST MODE` 日志、
  实时推进/`heartbeat`/过夜进度保留均正常）；
  **P2-5**（极端周期秒数 5 / 300：5 秒无水帧爆发产物、300 秒进度正确、无卡顿）；
  **P2-3**（停用本 Mod → 读档 → 重新启用 → 再读档：两次读档均正常、无坏档）；
  **P2-8**（移走整个 mod 文件夹 → 纯原版读档 → 放回 → 再读档：原版忽略 `MR_*` 标签、重装后功能恢复）；
  **P2-7**（新档/切档：`matched` 重新统计、无跨档串进度、原存档不受影响）。
- **P2 验收完成**（P2-6 转换器场景按可选跳过，P2-9 售货机按决定不测）。
- 发布准备：版本号升至 `1.0.0`（manifest + ModInfo）、新增 `CHANGELOG.md`、README 状态更新、
  确认 debug 测试项默认关闭（`test_disable_customers=false`、`vending_machine=false`、无 `dev.txt`）。
- 已按用户决定跳过：P2-9（售货机实时化测试，见 §16.9）。
- P2-2 测试方式修正：**普通顾客不会购买机器**。依据：机器物品类型为 `MACHINE`，而
  `ContainerHelper.CanContainerStoredItem` 对 `IsGameItemType("MACHINE")` 直接 `return false`，
  机器无法放入展示柜/货架/背包等售卖位，顾客只购买售卖位上的物品；唯一机器交易渠道是
  Dr Jackson（`drJacksonMachinesBought`，买入机器）。因此 P2-2 改为**拾取/搬走一台运行中的机器**
  （等价于"从店里移除"），验证 `matched` 数量下降与缓存清理。
- P2-2 补充（2026-11-28 实测确认）：游戏**没有"家具库存"**，机器也不能放进容器/垃圾桶
  （`MACHINE` 类型被 `CanContainerStoredItem` 拒绝），即原版没有"把机器收走"的操作路径。
  因此 P2-2 的实际验证改为**规则重载**：`Content/machines.json` 把目标机器 `enabled` 置 false →
  调试面板 `machine-realtime: reload rules` → 下一条 `heartbeat` 的 `matched` 下降、`status` 中该机器消失、
  不再 `cycle fired`；改回 true 再重载 → `matched` 恢复。这条路径覆盖与"机器被移除"相同的
  `FindAll` 刷新 + 缓存清理代码。
