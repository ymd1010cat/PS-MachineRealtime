# Recon E：EZapi GitHub 仓库分析（兼容性裁决 / 机器领域模型 / 可借鉴设计）

- 仓库：<https://github.com/Commoner-ai/EZapi>（MIT；`default_branch=main`；HEAD `2523e001`，2026-10-23T14:34:28Z "Release EZapi 0.1.87…"；`pushed_at` 2026-10-23，`stargazers_count=2`，来源 <https://api.github.com/repos/Commoner-ai/EZapi> 与 <https://api.github.com/repos/Commoner-ai/EZapi/commits?per_page=5>）
- 抓取方式：`https://api.github.com/repos/Commoner-ai/EZapi/git/trees/main?recursive=1`（1180 entries，`truncated=false`）→ 源码归档 `https://codeload.github.com/Commoner-ai/EZapi/tar.gz/refs/heads/main`（2.27 MB，MIT 源码，**未下载任何 Releases 资产、未执行任何二进制**）→ 本地只读 grep/read。
- 原始件与逐文件 raw URL/字节数/SHA256(16) 清单：`docs/recon/raw/ezapi-repo/_MANIFEST.md`（104 个文件）。
- 抓取时间：2026-11-28。仓库最后提交早于游戏 1.0 正式发售（2026-10-28），见 §2.1 与 §7。
- 证据分级：EZapi 自己的 `current-status.zh-CN.md` 明写"当前 DLL 尚未完成实机验收"，本文把其自述验收数字只当**作者声明**，不当前置事实。

---

## 0. TL;DR（给主计划的 6 条）

1. **EZapi 不能用于本机 0.46D，且不是配置问题**：它是 MelonLoader/IL2CPP .NET6 框架，入口 `EZapi.EZapiBootstrap : MelonLoader.MelonMod`，csproj 只引用 `$(GameDir)\MelonLoader\...` 下的 Il2Cpp 程序集；223 个源文件里 **156 个**直接绑 Il2Cpp/Il2CppInterop/MelonLoader，**0 个 `#if`**、**0 个 `IMod`**。本机是 Mono + 原生 `IMod` 加载器 ⇒ 加载层、程序集解析层、类型身份层三重断裂。
2. **EZapi 的机器模型就是"夜间批处理"**，而且**明确拒绝**加每帧调度（"不添加第二套每帧调度"，`machine-automation`）；它**没有进度字段、没有机器进度条、没有 tick**。`machine-night-readonly` 讲的是"夜间批次数回调必须只读"，**不是**机器的"夜间模式开关"。
3. 因此 **EZapi 不能作为"白天实时推进"的实现参考**；能借的是它把"夜间批量做什么、失败怎么办、怎么不重复、怎么审计"做到极细的**方法论与数据结构**（幂等标签、只读快照、电力门控、事务状态机、声明/目录/运行时分层）。
4. 实时推进的实现路径在本机原生侧已经齐备且有官方先例：`onOneSecondItemFunc`（唯一每秒派发器 `EmporiumEntry.Update`）+ `MachineryProgressBar` / `MachineProgressHelper.InitProgressTypeMachine` + `MachineFridge` 的"每帧推进 + 没电暂停"范式（`docs/recon/game-symbols.md` §5、§6.1、§7.1、§9.1）。
5. **关键缺口**：机器声明/配方目录/夜间调度/事务执行器在 0.46D **没有原生对应**（要自建）；而布局（`MachineHelper.CreateMachineryWindow/Panel/SetupBatterySlot/SetupModuleBay/SetupManualSlot`）、进度条、每秒 tick、电力（`PowerHelper`）、标签持久化（`TagSystem`→`SaveItemNode`）、容器（`ContainerHelper`）**全部原生可用** —— 结论是"抄设计，不抄代码"。
6. 仓库已事实上停更（HEAD 2026-10-23 < 游戏 1.0 2026-10-28），后续不必再等它适配 Mono。

---

## 1. 仓库结构（与机器领域相关部分）

`git/trees` 统计（1047 blob）：`docs/` 487、`src/` 272、`work/` 237（离线测试工程，未抓）、`schemas/` 15、`developer-tools/` 8、`distribution/` 7、`examples/` 6、`scripts/` 5。

- 三个工程：`src/EZapi`（框架本 DLL）、`src/EZapi.Sample`（MelonMod 示例，另带一个 `manifest.xml`）、`src/EZapi.ContentValidator`（离线校验器，net8.0）。
- `docs/*.zh-CN.md` 是当前 API 指南，`docs/history/` 是历史版本（不可当现行能力），`docs/*.index.json` 是给 AI 的机读索引（如 `machine-night-readonly.index.json`、`machine-contract.index.json`）。
- `docs/public-api.index.json` 2.54 MB（323 types / 3353 declarations，附 `dllSha256`）；`docs/API.index.zh-CN.json` 1.16 MB（按任务分组的常用入口）。
- `schemas/` 只有 15 个：**没有** machine-registration / machine-recipes 的 JSON schema（可执行机器/配方是 C# 声明，`machine-registration.zh-CN.md` 第 65 行）；有 `machine-layout.schema.json`、`machine-batch-result.schema.json`、`machine-transaction-result.schema.json`、`recipe-guide.schema.json`、`pack.schema.json`、`items.schema.json`、`external-power-status.schema.json` 等。

---

## 2. 兼容性裁决：能否在 0.46D Mono 上直接跑

### 2.1 硬证据（逐条可点）

| # | 证据 | 出处 |
|---|---|---|
| 1 | csproj：`<TargetFramework>net6.0</TargetFramework>`；全部引用为 `$(GameDir)\MelonLoader\Il2CppAssemblies\{Assembly-CSharp,Il2Cppmscorlib,Il2CppSystem,Il2CppSystem.Core,UnityEngine.*}.dll` 与 `$(GameDir)\MelonLoader\net6\{MelonLoader,Il2CppInterop.Runtime,Il2CppInterop.Common,0Harmony}.dll`。**没有任何** `_Data\Managed\`、`mscorlib`、Mono 或 `Assembly-CSharp` 的 Mono 版引用。 | <https://raw.githubusercontent.com/Commoner-ai/EZapi/main/src/EZapi/EZapi.csproj> |
| 2 | 入口：`[assembly:MelonInfo(typeof(EZapi.EZapiBootstrap),"EZapi","0.1.87","EZapi")]` + `public sealed class EZapiBootstrap:MelonMod`，重写 `OnInitializeMelon/OnUpdate/OnSceneWasLoaded/OnSceneWasInitialized/OnSceneWasUnloaded`；代码里用 `MelonEnvironment.UserDataDirectory/ModsDirectory`、`MelonLogger`。 | <https://raw.githubusercontent.com/Commoner-ai/EZapi/main/src/EZapi/EZapiBootstrap.cs>（`MelonInfo` 在第 10 行、类声明在第 28 行） |
| 3 | 示例 Mod 同为 `public sealed class ExampleMod:MelonMod`；其 `src/EZapi.Sample/manifest.xml` 只有 `ID/Name/Author/Version/Description` 五个字段，缺本机 manifest 契约**必填**的 `<Assemblies>`（≥1 个）与 `<Capabilities>`（**元素必须存在**，可为空；`ModVersion` 本身是可选，见 `docs/recon/mod-api.md` §2 第 5 条）⇒ 连"被原生加载器 ParseManifest 接受"这一步都不成立。 | <https://raw.githubusercontent.com/Commoner-ai/EZapi/main/src/EZapi.Sample/ExampleMod.cs>、<https://raw.githubusercontent.com/Commoner-ai/EZapi/main/src/EZapi.Sample/manifest.xml> |
| 4 | 构建脚本硬门禁：找不到 `$GameDir/MelonLoader/Il2CppAssemblies/Assembly-CSharp.dll` 直接 `throw 'Game IL2CPP assemblies missing. Install compatible MelonLoader and run the game once.'` | <https://raw.githubusercontent.com/Commoner-ai/EZapi/main/Build-EZapi.ps1> |
| 5 | 量化耦合（本地 grep）：`src/EZapi/*.cs` 共 223 个文件，**156 个**含 `using Il2Cpp` / `Il2CppInterop` / `MelonLoader`；`Il2Cpp` 出现 337 次，`MelonLoader|MelonMod|MelonLogger|MelonEnvironment` 出现 296 次；**`IMod` 出现 0 次；预处理指令（`^\s*#`）0 次**。 | 本地对 main tarball 统计（复现命令：在解包目录 `Select-String -Path src\*\*.cs -Pattern '\bIMod\b'`） |
| 6 | 官方自述：**"当前适配基线为 Demo050REV5-L；官方内置加载器的 IMod 入口与本项目 MelonLoader 的 MelonMod 入口分别使用。"** 即 EZapi 自己承认走的是另一条入口路线。 | <https://raw.githubusercontent.com/Commoner-ai/EZapi/main/docs/official-api-map.zh-CN.md>（第 3 行） |
| 7 | README：**"当前验证基线是 Probably Stolen Demo050REV5-L、MelonLoader IL2CPP .NET6；离线工具使用 .NET8"**；安装要求"先安装游戏适用的 MelonLoader IL2CPP .NET6"。 | <https://raw.githubusercontent.com/Commoner-ai/EZapi/main/README.zh-CN.md>、<https://raw.githubusercontent.com/Commoner-ai/EZapi/main/docs/install-and-debug.zh-CN.md>（第 14 行） |
| 8 | 运行时对象模型依赖：`NativeHooks.cs` 用 `Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod` / `UnityVersionHandler.Wrap((Il2CppMethodInfo*)…)`；`NativeDelegateBridge`（ClassInjector + 原生委托桥）；`Lifecycle.cs` 以 Harmony **Prefix patch `PlayerStore.EndNight`** 实现 `BeforeNight`。这些 API 在 Mono 运行时里**不存在**。 | <https://raw.githubusercontent.com/Commoner-ai/EZapi/main/src/EZapi/NativeHooks.cs>、<https://raw.githubusercontent.com/Commoner-ai/EZapi/main/src/EZapi/Lifecycle.cs>（第 95 行）、<https://raw.githubusercontent.com/Commoner-ai/EZapi/main/src/EZapi/CompatibilityPatches.cs> |
| 9 | 时间线：EZapi 全部版本 ≤ 2026-10-23；游戏 1.0 于 2026-10-28 发售（本机 0.46D 属于 1.0 线）。 | GitHub API 同上；游戏发售见 <https://store.steampowered.com/news/app/4348910> |

### 2.2 结论

**不能直接在 0.46D Mono + 原生 ModLoader 上运行；也不是"改配置/改路径"能解决的问题。** 断点分三层：

1. **加载层**：0.46D 原生 `ModLoader` 只加载 `Mods\<目录>\manifest.xml` 里 `<Assemblies>` 列出的 DLL，并要求其中存在实现 `IMod` 的类型（`docs/recon/mod-api.md`、`docs/recon/game-symbols.md` §12）。EZapi 的发布形态是单个 `Mods/EZapi.dll`，没有 manifest、没有 `IMod` ⇒ 不会被扫描/初始化。
2. **程序集解析层**：`MelonLoader.dll`、`Il2Cppmscorlib.dll`、`Il2CppInterop.Runtime/Common.dll` 在 Mono 安装里不存在（`Probably Stolen_Data\Managed` 里没有，也不会有）⇒ 即使强行 `Assembly.Load` 也会 `FileNotFoundException` / `TypeLoadException`。
3. **类型身份层**：EZapi 的 `GameItem`/`GameInventory`/`GameSlotInventory`/`TagSystem` 等是 Il2CppInterop 生成的包装类型，虽然**全名字符串**与 Mono `Assembly-CSharp` 的类型相同，但程序集身份不同，**不可互换**（不能在 Mono mod 里把 Mono `GameItem` 传给 EZapi 的方法，反之亦然）。

**"移植 EZapi" = 重写适配层**，不是 recompile：入口换 `IMod`（`Init/OnEnable/OnDisable`）、全部 Il2Cpp 类型换 Mono `Assembly-CSharp` 类型、删掉 ClassInjector/Harmony-on-Il2Cpp/`Il2CppStringArray`、`MelonLogger`→`ModLog`、`MelonEnvironment`→`ModHelper`、生命周期订阅改 `ModHook` 事件。这正是 §6 可借鉴清单的边界：**纯托管算法/schema/设计可搬，绑定 Il2Cpp 的代码不可搬**。

> 旁证：demo 时代社区框架（EZapi、PSApi）都走 MelonLoader；游戏正式版自带原生 ModLoader，两个生态互不兼容。所以这不是"EZapi 没适配好"，而是**运行时分叉**。

---

## 3. 机器领域模型精读（本任务重点）

> 覆盖：`machine-registration`、`machine-night-readonly`、`machine-status`、`machine-persistence`、`machine-required-power`、`machine-recipes`、`machine-recipe-readonly`、`machine-inventory-binding`、`machine-transactions`、`machine-material-graph`、`machine-materials`、`machine-liquid-output`、`machine-automation`、`machine-layouts-guide`、`machine-container-conditions`、`machine-contract`、`containers`、`content-packs`、`external-power`、`power`、`liquid-transfer`。

### 3.1 三层声明 + 六个入口

```
声明层   MachineDefinition(MachineId, Template, Recipes)
           ├─ MachineLayoutDefinition  窗口/槽位（ItemInput, Output{Kind,Size}, Battery{Size,Required},
           │                           Modules{Size,AllowedTypes}, LiquidInputs[], ManualSlot, Title/Localized*）
           └─ MachineRecipe(RecipeId, ItemInputs[], Output)      // 可执行配方，C# 委托
执行层   MachineBatchProcessor.Process(machine[, inventory]) → MachineBatchResult
调度层   MachineRuntimeApi.HandleNight(BeforeNight) → MachineNightCycle.Run
注册层   MachineRegistrationApi / MachineRecipeApi / RecipeGuideApi / MachineAutomationApi
事务层   IMachineBatchTransaction(Validate/Apply/Verify/Restore/Fault) / DefaultMachineTransaction
```

- `MachineDefinition` = 3 个构造参数 + 8 个 init 属性（共 11 个成员）：`MachineId/Template/Recipes/Power/ItemOptions/ConfigureItem/CreateItem/ProductionMarkupPercent/Guide/ResolveNightlyBatchCount/EnableNightly`（<https://raw.githubusercontent.com/Commoner-ai/EZapi/main/src/EZapi/MachineRegistration.cs> 第 10-21 行）。
- `MachineLayoutDefinition` = 11 个属性（`src/MachineLayoutDefinition.cs` 第 35-51 行）；内部网格 1..12、液体槽最多 8、布局 JSON ≤ 65536 字节。
- `MachineRecipe` = 3 个构造参数 + 8 个 init 属性（共 11 个成员，`src/MachineRecipeDefinition.cs` 第 64-76 行）：`MaterialContents/Guide/MachineCondition/RuleRevision/LiquidInputs/AuxiliaryItemIds/Transaction/AfterCommitted` + 三构造参数。
- 注册生命周期（`machine-registration.zh-CN.md` 第 14-47 行）：初始化主线程、**物品目录出现前** `RegisterMachine`；每次物品工厂调用（含读档重建）执行 `Create` → `ConfigureItem` → `MachineLayoutApi.Create`；生产在周目内同步调用。目录编辑与生产互斥（`_editing`/`_running`），框架停止后旧代际句柄全部失效，**更新 DLL 必须退出重开游戏**。

### 3.2 `machine-night-readonly` 精读：**"夜间"到底是什么**

标题原文是"**夜间批次数回调的只读契约**"（<https://raw.githubusercontent.com/Commoner-ai/EZapi/main/docs/machine-night-readonly.zh-CN.md>）。它约束的是回调 `MachineDefinition.ResolveNightlyBatchCount`：

- 只返回"本晚允许尝试的批次数"，**不得修改机器/材料/槽位/存档**；省略=1；有效范围 1..64；禁用夜间用 `EnableNightly=false`，**不要用返回 0 代替**（第 5 行）。
- 调度器**每批前重新解析**；后续返回更小值会提前停，增大值**不会**超过本晚第一次的上限；任何一批失败立刻停本台机器本晚循环；手动 `ProcessBatch` 永远只做一批、**不调用**该回调（第 12 行）。
- 回调前后各抓一次**完整机器物品图**：根与后代的身份、数量、所有权、形状、父库存、状态/字典身份、全部标签、基础价值、子窗口、图连接、库存锁；同时保留槽位绑定、电量、液体原有检查；任一变化 → 报 `nightly count resolver changed resources` 并停加工（第 14 行）。
- 图上限：4096 物品 / 8192 节点边 / 16384 标签，每物品 4096 标签；超限或非法在回调前拒绝；**同步执行、原生引用不跨回调保存、不是异步事务或崩溃恢复**（第 16 行）。
- "本晚尝试"标记在作者回调**之前**写入机器状态；失败和同晚重复事件不会追加生产，标记随游戏正常保存持久化；**框架不自动保存**；只读审计只发现并阻止后续生产，**不撤销作者直接写入的任意状态**（第 18 行）。

**调度实现**（`src/MachineRuntime.cs`，105 行）：

- `MachineRuntimeApi.Start()` 订阅自己的 `LifecyclePhase.BeforeNight`；该阶段由 **Harmony Prefix patch `PlayerStore.EndNight()`** 触发（`src/Lifecycle.cs` 第 95 行）—— 也就是"夜间结算最前面"，早于原生 `onCycleEndEarly/onCycleEnd/onCycleEndLate` 三次全物品遍历（`docs/recon/game-symbols.md` §10.2）。
- `HandleNight(context)` 流程：`RuntimeInstalled` 检查 → 非重入 → 从**活库存图**重新捕获（不信任上一个订阅者的惰性快照）→ 过滤 `MachineRegistrationApi.Contains(id)` 并按 `uniqueId` 排序 → 逐台重新解析实例 → 要求"玩家拥有、`unitCount==1`、`parentInventory` 非空、`TryNightly`、本夜未 `Attempted`" → 查 `EZAPI_MACHINE_FAULT_V1` 隔离 → 查布局 → **先写 `EZAPI_MACHINE_NIGHT_ATTEMPT_V1` 并读回**（值为 `SaveSlotId/RunId/Day`）→ `MachineNightCycle.Run(...)` → 记 `machineRuntime.history`（≤128 条）。
- `MachineNightCycle.Run`（27 行）：额度 1..64 校验；`while committed < initial`；每批前 `current()` 检查；成功后重解析额度并只允许收缩（`committed >= next` 即停）；失败立即返回。

**对我们的直接含义**：这套机制解决的正是"**同一个时间窗口内不要重复结算、失败不要自动重试、回调不要污染资源**"——在实时 tick 里，这三件事只会更严重（每秒一次）。它的"attempt 标签"可直接映射成实时方案的**结算版本号/去重键**。

### 3.3 支持"白天实时推进"吗？——**不支持，且刻意避免**

| 证据 | 原文/位置 |
|---|---|
| 明确不添加每帧调度 | "框架复用已核对的 `PlayerStore.EndNight` 生命周期入口，**不添加第二套每帧调度**，也不请求保存。" <https://raw.githubusercontent.com/Commoner-ai/EZapi/main/docs/machine-automation.zh-CN.md>（第 9 行） |
| 布局层刻意不接管工作周期 | "布局本身不会初始化机器工作周期。`MachineryHelper.InitMachinery`、`InitProgressTypeMachinery` 等官方入口各有不同语义，内容代码应在明确需要时选择；**不要为显示窗口而偷偷添加生产调度**。" <https://raw.githubusercontent.com/Commoner-ai/EZapi/main/docs/machine-layouts-guide.zh-CN.md>（第 36 行） |
| 源码里没有每秒 tick | 全仓 `src/EZapi/*.cs`：**0 处** `onOneSecond`；`InitMachinery`/`InitProgressType` 只出现在 `DebugMachineLayouts.cs:24`、`DebugNativeFurnace.cs:73`、`ManufacturingTerminalRuntime.cs:36`（测试夹具/共享终端），**不在** `MachineRegistration`/`MachineRecipes` 路径 |
| 没有进度概念 | `MachineBatchResult` 只有 `RecipeId/Error/Transaction`；`MachineView` 只有 `OwnerId/MachineId/Template/RecipeCount/Status/ProcessingAvailable/NightlyInstalled/RuntimeInstalled/Created/Failures/LastError`；全部机器 DTO 无 `progress/current/target` 字段（`src/MachineRecipeDefinition.cs` 第 95-101 行、`src/MachineRegistration.cs` 第 23-31 行） |
| 文档口径 | `machine-recipes`："在同步事务中提交**一次批次**"；`machine-status`："手动加工不依赖夜间生命周期" |

⇒ EZapi 的"进度"= **批次计数**，不是连续百分比；**它没有机器进度条**。想抄"实时推进"只能抄它的事务/门控/幂等，tick 与本机 UI 必须走原生（§5.1、§6）。

### 3.4 一次批次（`MachineBatchProcessor.ProcessCore`，296 行源码）的门控顺序

`src/MachineRecipes.cs` 第 110-273 行，按代码顺序：

1. `GameSession` 主线程 + `GameRunIdentity` 当前周目；重入/代际失效 → `EZAPI_RECIPE_REENTRANT_OR_STALE`。
2. 机器身份：`identifier == machineId`、`unitCount==1`、`GeneralHelper.IsItemOwned`、无拖拽。
3. 绑定布局：`MachineInventoryBinding.Resolve(machine, supplied, template)`（可借用自定义窗口的真实子库存）。
4. `EZAPI_MACHINE_FAULT_V1` 隔离检查（`MachineFaultGuard`）。
5. 输出槽种类（`GameGridInventory` 物品网格 或 `GameSlotInventory` 容器槽）。
6. 输入快照：`stock = ItemInput.childItems` 按 `uniqueId` 排序，**最多 64 堆**；负值拒绝。
7. 整图只读快照：`MachineMaterialGraph.CaptureState(machine)`（含普通材料标签）。
8. 电池：`Single(Battery)`，`energy`；`RequiredSourceAvailable() = !RequiresBattery || (battery != null && IsItemOwned && !IsFrozen && PowerHelper.CanDrawPowerSource(battery,0))`。
9. 液体槽快照 `Liquids.CaptureProduction`。
10. `MachineAutomationApi.Dispatch(BeforeBatch)`：作者可 `SelectRecipe(id)` 或单向 `Block()`，**不准改资源**；上下文过期 → `EZAPI_MACHINE_AUTOMATION_STALE`。
11. 按声明顺序匹配配方：容器输出前置检查 → `MachineCondition` → 材料资格矩阵 → `MachineIngredientMatching.Allocate` → 液体按序扣算（1000 parts = 1 ml）→ 产物数量 1..64 → 电耗（`MachinePowerMath.CalculateCost`，`cost>0` 时 `CanDrawPowerSource`）→ 液体内容物/容量 → 生成 `MachineRecipePlan`。
12. `Unchanged()` 复检（库存快照/材料堆基础价值/液体元数据/输出容器/电池电量/`readonlyState` 全等）→ 事务（默认 `DefaultMachineTransaction`，作者可自定义）。
13. 事务后 `AfterBatch` 分发（只对进入真实事务器的结果）；`Committed` 才成功。

### 3.5 材料分配算法（可直接移植的纯托管件）

`src/MachineIngredientMatching.cs`（54 行，internal）：

- 输入：`stock[]` 堆数量、`demand[]` 需求、`whole[]` 是否整堆、`eligible[,]` 资格矩阵。
- 先对"整堆需求"做**有界 DFS 组合枚举**（按可选数排序，剪枝 `available < remaining`），再对"可拆需求"做**整数最大流**（BFS 增广，源→堆→需求→汇）。
- 预算：8192 搜索节点 / 262144 边扫描，超限抛错，**要求整批拒绝，不允许部分分配**。
- 语义要点：同一堆不会被多条需求重复使用；宽条件不会贪心抢走严格条件的唯一材料。

### 3.6 电力门控（`machine-required-power` + `Power` + `PowerBatchMath`）

- **`MachineBatteryTemplate.Required`**（默认 `true`）：为 true 时**即使电耗为 0 也必须有有效电源**；为 false 时零电耗允许空槽、正电耗仍需足够能源。无电源 → `EZAPI_RECIPE_BATTERY_REQUIRED`，**不调用作者条件、不创建产物、不消费材料**（`machine-required-power.zh-CN.md` 第 27-37 行）。
- 有效电源 = 属于玩家、未被其它事务冻结、通过原生 `PowerHelper.CanDrawPowerSource(source, 0)`；原生认可的空电池可满足"在场"条件，但不能支付正电耗。
- 电耗规则 `MachinePowerRule(int Cost, Func<MachineBatchContext,int>? ResolveCost, bool PerOutput)`；`Power=null` 沿用原生 `MachineryHelper.GetMachinePowerUsage`（读 `machinery_drawn_power`），`Power=new(0)` 明确零电耗；`MachinePowerMath.CalculateCost`（`src/ProductionValue.cs` 域）。
- 扣电 `Power.TryDebit(source, amount)`（`src/Power.cs`，74 行）：要求主线程、当前周目、拥有且位于库存；`GetEnergy = GetAvailableEnergyFromItem(source, false)`；`CanDrawPowerSource` 预检；`amount==0` 也走 `CanDraw` 但不写；`DrawPowerSource` 后**严格读回** `after == before - amount`，否则 `SetPowerSourceAt` 回滚；身份（指针/实例/父库存/堆叠数）变化 → `RecoveryFailed`，不尝试恢复。
- 多电源确定性分配 `PowerBatchMath.Plan`（52 行，纯托管）：按 `InstanceId` 升序、贪心分配、总电量不足返回空列表、重复/非法身份拒绝 —— 可单测、可直搬。

### 3.7 事务与补偿（`machine-transactions` / `machine-materials` / `DefaultMachineTransaction`）

自定义接口 `IMachineBatchTransaction` 五方法（`machine-transactions.zh-CN.md` 第 34-41 行）：

| 方法 | 契约 |
|---|---|
| `bool Validate()` | 只读完整预检（材料/属性/容量/落点/电力/机器身份/冻结）；可能调用两次 |
| `void Apply(IReadOnlyList<GameItem> products)` | 唯一真实写入点；允许部分写入后异常 → 触发 `Restore` |
| `bool Verify()` | 从原生状态**读回**消耗/交付/能源/液体组成，不能只信返回值 |
| `bool Restore()` | 逐资源恢复并读回；把新产品 `Expel` 回游离态（**不得 Destroy**）；一个资源失败不跳过其它 |
| `void Fault(string reason)` | 恢复无法证实时的纯托管诊断，不再写库存 |

标准事务（框架内建）顺序（`machine-materials.zh-CN.md` 第 20 行；源码 `DefaultMachineTransaction.cs`）：
**只读预检 → 创建并配置新产物 → 规划落点 → 冻结机器完整图及新产物 → 通过原生 `TryAcceptOnce` 拆堆/移料进独立保管库存 → 按比例或指定成分扣液 → 扣电池电 → 逐件交付 → 读回核验 → 逐件 `Expel/Destroy` 已确认消费的材料 → 释放冻结 → `AfterCommitted` 一次**。

结果语义（`MachineTransactionStatus`：Committed/Rejected/Restored/RecoveryFailed/Reentrant + `MayRetry`）：
- `RecoveryFailed` **永不自动重试**，写 `EZAPI_MACHINE_FAULT_V1` 并隔离该实例（`src/MachineFaultGuard.cs`）。
- `AfterCommitted` 异常记为 `CompletionError`，仍是 `Committed`，不退款、不重跑。
- `Guarded` 装饰器在事务外层再套一层"前后快照相等"的 `Validate/Verify/Restore` 检查（`src/MachineRecipes.cs` 第 286-295 行）。
- 实机教训（文档第 42 行）：**不要依赖原生 `TagSystem.Clone()` 是深拷贝**，恢复要逐 `TagState.Clone()`。

### 3.8 持久化：只用原生标签，不写自己的存档

- 无自有存档文件/格式；状态全部写 `GameItem.state`（`TagSystem`），随原生 `SaveItemNode` 序列化（`docs/recon/game-symbols.md` §11）。**框架不请求保存**（多处文档重复强调）。
- 三个内部标签：
  - `EZAPI_MACHINE_NIGHT_ATTEMPT_V1` = `"SaveSlotId/RunId/Day"`（夜间去重键，先写后加工，读回校验）；
  - `EZAPI_MACHINE_FAULT_V1` = 隔离原因（≤2000 字符摘要）；
  - `EZAPI_MACHINE_LAYOUT_V1` = 布局 JSON（可选 null 字段省略，严格 Parse，≤65536 UTF-8 字节）。
- 布局迁移：已保存布局与新声明不同 → 抛 `EZAPI_MACHINE_LAYOUT_REVISION`，**不允许用重建窗口覆盖旧库存**（`src/MachineLayouts.cs` 第 39 行）。
- 稳定性约定：稳定子库存 ID 命名 `<machineId>.ezapi.machine.{input|output|battery|modules|manual|liquid.<slotId>}`；原生引用只当前同步调用有效，读档/换场景重新解析；`LifecycleContext.Items` 是**每个订阅回调内**的惰性快照。
- 自述验证矩阵（两晚 + 退出进程 + 冷启动读档、536 份 ES3 哈希不变）：`machine-persistence.zh-CN.md` 第 26-37 行 —— **只当作者声明**（见 §7）。

### 3.9 UI：有布局窗口、没有进度条

- 窗口构造（`src/MachineLayouts.cs`）：`PixelWindow(canMove, title)` → `machine.SetContentWindow(window)` → `GridPixelElement(2,2).SetSpacing(4,4)` 根；坐标表：`(0,0)` 材料网格、`(1,0)` 右列（产物 → 液体槽 → 说明书）、`(0,1)` 电池、`(1,1)` 模块；电池/模块/说明书调用官方 `MachineHelper.SetupBatterySlot/SetupModuleBay/SetupManualSlot`；最后 `ContainerHelper.InitContainerItemTagOnly(machine)` 并写布局标签。
- **没有进度条**：机器窗口里不出现 `MachineryProgressBar`；进度条只存在于原生 tooltip（`RichTextBuilder.AddProgressBar`）和 `CustomUIProgressBar`（`docs/recon/game-symbols.md` §9.1-9.3）。
- 图鉴 UI：`RecipeGuideApi`（`RegisterRecipes/RegisterJson/Open/Close/Snapshot`，分页、图片、双语），独立窗口，与机器窗口解耦。
- 状态查询：`MachineRegistrationApi.Snapshot()` 返回纯托管 `MachineView`（可 JSON 序列化），示例输出见 <https://raw.githubusercontent.com/Commoner-ai/EZapi/main/docs/examples/machine-registration-view.json>。
- 原生 UI 积木：`NativeUiComponents`（Row/Column/Center/Frame/Inset/Section/Label/Button）+ `schemas/native-ui.schema.json` + AI 预览（`native-ui-preview.zh-CN.md`）。

### 3.10 内容包与 schema（`content-packs` / `pack.schema.json`）

- 根目录 `Mods/EZapiPacks/<packId>/`，含 `pack.json`、`items.json`、`Localization/<locale>.csv`、`LootTables/*.json`、`Textures/Items/*.png`。
- `pack.json` 7 字段：`id`（小写点分 owner）、`name`、`ezapiVersion`（const "0.1"）、`version`、`minEzapiVersion`、`requires`（**能力名**白名单，schema enum 共 64 项，机器相关：`machines.layout / recipes.guide / machines.transactions / machines.recipes / machines.registration / machines.automation / machines.nightly / machines.manufacturing-terminal`）、`dependencies`（同根目录按 ID 拓扑排序，拒自依赖/重复/循环）。
- 校验：CLI `ezapi-validate --pack/--packs` 与运行时**共用**规则；整包预检失败不留半包（`content-packs.zh-CN.md` 第 40-51 行）。
- 边界：**机器/配方不能 JSON 导入**（"机器定义、回调和真实配方目前使用 C#"），JSON 只覆盖布局、图鉴与诊断输出；这批 schema 可作**我们做"机器内容包"时的字段设计参考**，但不是游戏原生能力。
- 储物容器：`ContainerDefinition{Width,Height,ShapeRows,Title,Draggable,AllowedTags,AllowedIds}` → `ContainerHelper.InitContainerItem`；`shapeRows` 语义 1=可用（适配层反转为原生 1=禁止遮罩）；与 `food/liquidContainer/activation/useCount` 互斥（`containers.zh-CN.md`）。

---

## 4. API 索引（机器域代表性清单）

提取件：`docs/recon/raw/ezapi-repo/api-index-machine-extract.json`（从 `docs/public-api.index.json` 的 323 types 中按 machine/night/power/recipe/production/progress/inventory/container/liquid/module/transaction/guide 筛出 **113 个类型**，含 `sources`、`summary`、属性/方法签名）。原文件：<https://raw.githubusercontent.com/Commoner-ai/EZapi/main/docs/public-api.index.json>（index 记录 `dllSha256=F77382F3505352417D2AB1F503AC0F43312D3B6D2675FC4C710F54CEB422E00E`，`counts: types 323 / declarations 3353`）。

| 类型 | 关键成员（原文） | 源码文件 |
|---|---|---|
| `EZapi.MachineRegistrationApi` | `RegisterMachine(ownerId, MachineDefinition)`, `RegisterAdditionalRecipes`, `ConfigureManufacturingTerminalMarkup`, `RegisteredRecipes`, `Recipes`, `GuideSnapshot`, `Snapshot()` | `src/EZapi/MachineRegistration.cs` |
| `EZapi.MachineDefinition` | record(MachineId, Template, Recipes) + `Power/ItemOptions/ConfigureItem/CreateItem/ProductionMarkupPercent/Guide/ResolveNightlyBatchCount/EnableNightly` | 同上 |
| `EZapi.MachineLayoutDefinition` | `Title/LocalizedTitle/Draggable/ItemInput/Output/LiquidInputs/Battery/Modules/ManualSlot/LocalizedBatteryLabel/LocalizedManualLabel` | `src/EZapi/MachineLayoutDefinition.cs` |
| `EZapi.MachineLayoutApi` | `Create(GameItem, MachineLayoutDefinition)`, `TryGetInventory`, `RefreshLocalization` | `src/EZapi/MachineLayouts.cs` |
| `EZapi.MachineRecipeApi` | `RegisterRecipes`, `CreateBatchProcessor`, `ProcessBatch`, `Snapshot`, `InstallInputAdmission` | `src/EZapi/MachineRecipes.cs` |
| `EZapi.MachineBatchProcessor` | `Process(GameItem)`, `Process(GameItem, MachineInventory)` | 同上 |
| `EZapi.MachineRecipe` | `RecipeId/ItemInputs/Output/MaterialContents/Guide/MachineCondition/RuleRevision/LiquidInputs/AuxiliaryItemIds/Transaction/AfterCommitted` | `src/EZapi/MachineRecipeDefinition.cs` |
| `EZapi.MachinePowerRule` | record(int Cost, Func<MachineBatchContext,int>? ResolveCost, bool PerOutput) | 同上 |
| `EZapi.Power` | `GetMachineCost`, `GetEnergy`, `TryDebit` | `src/EZapi/Power.cs` |
| `EZapi.PowerBatchMath` / `PowerSourceAmount` / `PowerSourceDebit` | `Plan(IEnumerable<PowerSourceAmount>, int cost)` | `src/EZapi/PowerBatchMath.cs` |
| `EZapi.IMachineBatchTransaction` | `Validate/Apply/Verify/Restore/Fault` | `src/EZapi/MachineTransactions.cs` |
| `EZapi.MachineTransactionApi` / `MachineTransactionResult` / `MachineTransactionStatus` | `Run(...)`；`Committed/Rejected/Restored/RecoveryFailed/Reentrant` | 同上 |
| `EZapi.MachineAutomationApi` / `MachineAutomationContext` / `MachineAutomationPhase` | `Subscribe(ownerId, machineId, phase, callback, priority)`；`SelectRecipe/Block/IsCurrent/BatchResult` | `src/EZapi/MachineAutomation.cs` |
| `EZapi.MachineRuntimeApi` | `RuntimeInstalled`, `TryGetInventory`, `ProcessBatch`, `CreateBatchProcessor` | `src/EZapi/MachineRuntime.cs` |
| `EZapi.MachineView` | `OwnerId/MachineId/Template/RecipeCount/Status/ProcessingAvailable/NightlyInstalled/Created/Failures/LastError/RuntimeInstalled` | `src/EZapi/MachineRegistration.cs` |
| `EZapi.ExternalPowerApi` / `IPowerTransaction` | `Register/IsConnector/GetEnergy/InitializeConnector`；`Validate/Debit/Verify/Restore/Fault` | `src/EZapi/ExternalPower.cs` |
| `EZapi.MachineIngredient` / `MachineItemOutput` / `MachineContainerOutput` / `MachineLiquidIngredient` / `MachineLiquidAmount` | 见数据结构 | `src/EZapi/MachineRecipeDefinition.cs` |
| `EZapi.ProductionValueApi` / `MachinePowerMath` | `InputValue/Calculate/SetBasis/ReadBasis`；`CalculateCost` | `src/EZapi/ProductionValue.cs` |
| 内部（不可搬但值得读） | `MachineNightCycle`, `MachineFaultGuard`, `MachineNightResources`, `MachineMaterialGraph`, `MachineMaterialEscrow`, `MachineIngredientMatching`, `DefaultMachineTransaction`, `NativeTagBackup` | 见 `src/`（已复制到 raw） |

机读索引风格（值得抄的文档工程，不值抄文件）：`docs/machine-night-readonly.index.json` 把契约写成可校验字段（`default/minimum/maximum/disable/sideEffects/mutationResult/doesNotRestoreAuthorWrites/evidenceCounts/remaining`），`docs/machine-contract.index.json` 给"任务→首选入口→生命周期边界"和 `invariants[]`。

---

## 5. 可借鉴清单（MIT 源码 → 原生 IMod 方案）

### 5.1 值得移植（按对我们的价值排序）

| # | 设计点 | 为什么值得 | 在本机怎么落地 |
|---|---|---|---|
| 1 | **attempt 幂等键**：`EZAPI_MACHINE_NIGHT_ATTEMPT_V1 = "SaveSlotId/RunId/Day"`，**先写标签再干活**、读回校验，失败也占位 | 实时推进 = 每秒都可能触发；没有幂等键会重复结算/重复产出。机制上可行（`TagSystem` 进 `SaveItemNode` 已由本机侦察确认），跨进程去重效果是作者自述 | 自定义标签 `..._TICK_V1`：`{slotId}/{runId}/{day}/{lastSettledTick}` 或"已结算到第 N 秒"；先写后算，读回校验；`SaveItemNode` 自动序列化 |
| 2 | **必需电源谓词**：`RequiresBattery && owned && !frozen && PowerHelper.CanDrawPowerSource(src,0)`，且"零电耗也要有电源"是可配置语义 | 实时推进必须"没电暂停、来电恢复"，这是干净的门控点；原生同名 API 全在 | 每 tick 先查该谓词，`false` → 不推进（保持进度），不扣电；与 `MachineFridge` 的 `CanDrawPowerSource` 范式一致 |
| 3 | **回调只读 + 前后快照比对**（`MachineMaterialGraph.CaptureState` / `MachineNightResources`，标签值变化也算脏） | 实时 tick 里任何回调污染都会被放大 N 倍；"检测并阻止"比"事后修"现实 | 写一个 `MachineSnapshot`：每个子库存快照 + 每件 `TagSystem` 逐 `TagState` 备份 + 价值 + 电量 + 液体元数据；比较失败 → 暂停并记 `LastError`。注意 `TagSystem.Clone()` 非深拷贝 |
| 4 | **事务状态机 + `MayRetry` 语义 + `RecoveryFailed` 隔离**（含 `EZAPI_MACHINE_FAULT_V1` 与人工恢复） | 实时推进把"一次大事务"拆成"多次小事务"，失败路径必须显式；"不自动重试/不退款/隔离"是正确的工程口径 | 每 tick 的扣料+产出作为一个小事务；失败进入 `faulted` 状态并在 UI/日志提示；不自动补发 |
| 5 | **额度收缩循环**（`MachineNightCycle.Run`：成功后重解析、可缩不可增、失败即停） | 实时推进可以"每秒结算固定 1 步"，但"资源复查失败就停"的收缩/中止语义可直接照抄 | 移植成 `TickCycle.Run(steps=1, process, current)`；或在时间加速（`DeltaTime` 累积）时按"最多 N 步"截断 |
| 6 | **`PowerBatchMath.Plan` 确定性多电源分配**（纯函数，按 InstanceId 升序贪心） | 白天没有原生 `HandlePower` 的全局分配；实时扣电必须自己规划；纯托管、可单测 | 直接搬算法（注意我们的电量来源可能是多个电池/电站，原生 `PowerHelper.GetAllPowerSourceItem` 可枚举） |
| 7 | **`MachineIngredientMatching.Allocate`**（有界 DFS + 整数最大流） | 如果实时方案按"每次消耗一份配方"推进，选料逻辑需要"整堆/可拆/条件"混合分配；这是现成且带预算的实现 | 直搬（纯 `int[]`/`bool[,]`，零原生依赖）；预算 8192/262144 |
| 8 | **声明/目录/运行时三层分离 + 编辑期禁入**（`_editing`/`_running`/generation 快照/深拷贝声明） | 我们的 Mod 同样面临"运行中改配方/热重载 DLL"问题；它的代际失效与"目录不可在生产回调里改"是正确约束 | 自建 `MachineRegistry`：静态声明 + `long generation` + 注册时深拷贝；`OnDisable` 使旧句柄失效 |
| 9 | **布局 JSON + 稳定子库存 ID 命名 + 布局版本标记 + 迁移拒绝** | 原生存档按 inventory ID / TagSystem 走；命名与版本标记决定老存档兼容 | 抄命名 `<machineId>.modid.machine.{input|output|...}`；`MACHINE_LAYOUT_V1` 存 JSON 便于诊断；布局变更时显式迁移而不是重建覆盖 |
| 10 | **"纯托管 DTO + JSON 快照"诊断**（`MachineView`、`MachineBatchResult`、`machine-*.index.json` 的证据分级） | 便于写调试面板、给 lead/后续 AI 读；也避免把原生引用泄露进快照 | 自建 `MachineView` 记录：ID/状态/进度/电量/最后错误/上次结算 tick；`docs/recon` 风格保留 |
| 11 | **内容包 schema 模式**（pack.json 7 字段 + 能力白名单 + 依赖拓扑 + CLI/运行时共用校验） | 若后续要做"机器内容包"，这是现成的 schema 设计 | 文字借鉴；游戏原生只认 `manifest.xml`，JSON 包须自建加载器 |
| 12 | **容器声明**（`ContainerDefinition` + `ContainerHelper.InitContainerItem` + `shapeRows` 语义反转） | 机器需要输入/输出容器时可直接用原生 helper；它把"声明 1=可用 vs 原生 1=禁止"的坑写清楚 | 直用原生 `ContainerHelper.InitContainerItem`（0.46D 有，见 `type-ContainerHelper.txt`） |

### 5.2 不值得移植（IL2CPP 互操作专属 / 与本机无关）

| # | 东西 | 理由 |
|---|---|---|
| 1 | 全部暴露 Il2Cpp 类型的 DTO 与委托签名（`GameItem`/`GameInventory`/`GameSlotInventory`/`MachineInventory`/`Il2CppStringArray`/`Func<GameItem,bool>`） | 类型身份不同，Mono 下必须换成 `Assembly-CSharp` 的 Mono 类型；DTO 形状可留，类型必须重写 |
| 2 | `NativeDelegateBridge`（ClassInjector + 原生委托桥）、`NativeHooks`（`Il2CppInteropUtils`/`UnityVersionHandler`/`Il2CppMethodInfo*`）、`NativeAccess` | Il2CppInterop 专属 API，Mono 下不存在；Mono 用普通 C# delegate / Harmony |
| 3 | MelonMod 生命周期与宿主设施（`OnInitializeMelon`/`OnUpdate`/`OnSceneWasLoaded`/`MelonEnvironment`/`MelonLogger`） | 换 `IMod.Init/OnEnable/OnDisable` + `ModLog` + `ModHelper`；本机原生 loader 不提供 MelonLoader 语义 |
| 4 | `LifecycleApi` 用 Harmony Prefix patch `PlayerStore.EndNight` 取 `BeforeNight` | 本机 `ModHook.OnGoingSleepEarly/OnHandlingNightlyServicesEarly/OnGoingSleepLate` 直接可用（`docs/recon/raw/native/modhook-events.txt`），无需 patch、更稳 |
| 5 | 外部电力 12 钩子（10 个 `PowerHelper` + 熔炉委托 + `Destroy` 拦截）与 `ExternalPowerApi` | 依赖 IL2CPP 方法元数据注入；本机无此需求，做了反而高危 |
| 6 | `PixelWindow/GridPixelElement/PixelElement` 的封装实现（`TryCast<PixelElement>()` 等） | Mono 下同名类型可用，但 EZapi 的 `Il2Cpp` cast/属性语义要重写；建议按它验证过的**结构**（2×2 根、坐标表、右列竖排）自己写 ~100 行 |
| 7 | 它那套 `work/` 离线测试替身与 67 套 suite、开发者自动化脚本 | 绑定其自身架构与特定存档槽/窗口坐标；不值得搬，但"离线纯托管测试 + 真机分层证据"的流程值得学 |
| 8 | 全部机器/配方 JSON 导入设想 | EZapi 自己也没做（可执行配方是 C#）；我们若做需独立设计，别把它当现成方案 |

---

## 6. EZapi 接口 ↔ 本机 0.46D 原生 API 对照表

> 原生一侧证据：`docs/recon/game-symbols.md`（§3/§4/§5/§6/§7/§8/§9/§10/§14）、`docs/recon/mod-api.md`、`docs/recon/raw/native/*`。

| EZapi 概念/接口 | 用途 | 本机 0.46D 对应 | 判定 |
|---|---|---|---|
| `MachineLayoutApi.Create` / `MachineLayoutDefinition` | 建机器窗口与槽位 | `PixelWindow`、`GridPixelElement`、`GameGridInventory`、`GameSlotInventory`、`MachineHelper.CreateMachineryWindow/Panel/IconPanel/PowerPanel/WrapInIntake`、`SetupBatterySlot/SetupModuleBay/SetupManualSlot`、`ContainerHelper.InitContainerItemTagOnly` | **有原生**；需自己写布局代码（结构可抄 EZapi） |
| `MachineLayoutApi.TryGetInventory` | 按布局标记读回槽位并校验 | `GameItem.contentWindow` 遍历 + `MachineHelper.GetBatterySlot/GetModuleInv` | **半有**：读槽 API 在，布局校验要自写 |
| `MachineDefinition` + `MachineRegistrationApi.RegisterMachine` | 一台机器的完整声明与注册 | **无对应**；物品/工厂走 `ModItemDirectory`/`ItemDirectory` + `ModHook.OnModItemDirectoryInit` | **缺口**：自建注册表 + 工厂 |
| `MachineRecipeApi.RegisterRecipes` / `ProcessBatch` | 可执行配方目录 + 同步加工 | **无对应**；原生只有 `onCycleEnd*`/`onTurnEnd`/`onOneSecond` 委托与各机器类自己的公式 | **缺口**：自建配方与事务器 |
| `MachineAutomationApi.Subscribe(BeforeBatch/AfterBatch)` | 加工前后插入作者逻辑 | 无对应；可在自建批次函数里留 hook | **缺口**（自建，成本低） |
| `LifecyclePhase.BeforeNight`（Harmony Prefix on `PlayerStore.EndNight`） | 夜间调度时机 | `ModHook.OnGoingSleepEarly` / `OnHandlingNightlyServicesEarly` / `OnGoingSleepLate`；流程见 `PlayerStore.EndNight()`（§10.2） | **有事件，无需 patch** |
| `ResolveNightlyBatchCount` / `EnableNightly` | 每晚批数与开关 | **无对应**；可用机器标签自存（`TagSystem` 随存档） | **缺口**（自建，简单） |
| `MachinePowerRule` / `Power.GetMachineCost` | 每批电耗 | `MachineryHelper.GetMachinePowerUsage(item)`（读 `machinery_drawn_power`） | **有** |
| `MachineBatteryTemplate.Required` 判定 | 必须有可用电源 | `PowerHelper.CanDrawPowerSource(src,0)` + `GeneralHelper.IsItemOwned` + 冻结/归属检查 | **有**（冻结需自建） |
| `Power.TryDebit`（读回+回滚） | 单电源安全扣电 | `PowerHelper.GetAvailableEnergyFromItem`、`CanDrawPowerSource`、`DrawPowerSource`、`SetPowerSourceAt` | **有同名 API**，读回/回滚逻辑要自写（可照抄） |
| `PowerBatchMath.Plan` | 多电源分配 | **无**（原生夜间 `PowerHelper.HandlePower` 自己做全局分配） | **缺口**：纯托管，可直搬算法 |
| 标准事务（冻结/保管/回滚） | 加工原子性 | 原生无公开"冻结/托管"API（EZapi 称冻结许可为内部实现）；物品移动靠 `GameInventory`/`TryAcceptOnce`/`Expel` | **缺口**：需新侦察 `GameInventory` 锁语义（见 §7） |
| `MachineRecipe.MaterialContents=ConsumeGraph` | 连内装物一起消费 | 原生 `GameItem.childItems`/`childItemInventoryNode` 图可在 Mono 侧遍历；无现成事务 | **半有**：数据结构在，事务自写 |
| 液体输入/输出 | 扣液、向已有容器加液 | `WaterHelper.AddLiquid/Remove/EmptyContainer/GetTotalVolume`、`GameItem.ModifyTag`、`LiquidMetadata` 用标签 | **有** |
| `MachineNightResources.Capture` | 只读资源审计 | 无对应；基于 `TagSystem`/`GameItem` 字段自写（注意 `TagSystem.Clone()` 非深拷贝） | **缺口**（自写快照器） |
| `MachineryProgressBar` 进度条 | 机器窗口进度 UI | `MachineryProgressBar(value,width)` + `SetValue/SetColor/SetWidth`；`CustomUIProgressBar`；tooltip `RichTextBuilder.AddProgressBar` | **有现成控件**，且原版未使用（`§9.1`） |
| 机器进度状态机 | 进度推进/完成判定 | `MachineProgressHelper.InitProgressTypeMachine/StartProgressTypeMachine/ContinueProgressTypeMachine/FinishProgressTypeMachine/IsProgressTypeMachineFinished/GetProgress`（`MACHINE_PROGRESS_*` 标签） | **有整套官方进度 API**（店内线） |
| 每 tick 推进 | 实时 | `GameItem.onOneSecondItemFunc`（唯一派发器 `EmporiumEntry.Update`，`slot==null`）；先例 `MachineFridge`（`CanDrawPowerSource` 门控 + 每秒推进） | **有原生范式**（这才是实时方案的落点） |
| 夜间结算 | 夜间批量 | `onCycleEndEarly/onCycleEnd/onCycleEndLateSlotItemFunc` 由 `PlayerStore.EndNight()` 三次遍历派发；手动重放用 `DebugPanel.SkipNightMachine()` | **有** |
| 持久化 | 状态进存档 | `GameItem.state`(`TagSystem`) → `SaveItemNode` 序列化；ES3 存档 | **有**（写标签即可） |
| 容器声明 | 储物容器 | `ContainerHelper.InitContainerItem` / `InitContainerItemTagOnly` / `AllowOnlyTaggedItemsOr` 等 | **有** |
| 内容包（`EZapiPacks` + `pack.json`） | JSON 声明式内容 | **无对应**（原生 mod = `manifest.xml` + DLL + `Localization/*.csv` + `Textures/`） | **缺口/可选自建** |

---

## 7. 未确认清单（不要当事实用）

1. **EZapi 自述的实机验收全部未独立复现**：`current-status.zh-CN.md` 明写"当前 DLL 尚未完成实机验收"；`machine-persistence` 的"两晚 + 冷启动 + 536 份 ES3 不变"、`machine-contract` 的 1557 项、各 `*.index.json` 里的 `evidenceCounts` 都是**作者声明**，且其证据文件 `availability: "not-distributed"`。本文只把它们当"作者认为该这样"。
2. **0.46D 是否有 `GameInventory`/`GameSlotInventory` 的插入/移出锁（EZapi 的 `IsInsertLocked/IsRemoveLocked`/冻结许可所依赖）未证实**：本机侦察文件（`docs/recon/raw/`）没有 `GameInventory` 成员转储。做"冻结/托管库存"前需要补一次针对 `GameInventory`/`GameSlotInventory` 的成员侦察，或改用"批次期间不移动 + 前后快照比对"的弱保证。
3. **`MachineFurnace` 等原版机器的 `CreateMachineInventoryWindow` 是否可复用为新机器窗口**（EZapi 自己造窗口）：0.46D 有该方法（`type-MachineFurnace.txt`/`100-focus-type-members.txt`），但其 tuple 返回与私有槽语义未逐条验证；我们优先用 `MachineHelper` 系列。
4. **Demo050REV5-L 与 0.46D 的 API 差异未逐项比对**：EZapi 全部代码在 2026-10-23 前（游戏 1.0/0.46D 之前），其引用的原生方法签名（如 `WaterHelper.AddLiquid`、`MachineHelper.SetupBatterySlot`、`PurpleBloodSynthesizer.FinishSynthesis`）在 0.46D 中多数能对上（本报告 §6 已标"有"），但**没有做过方法体级逐一对齐**；如果将来要移植某段算法，仍需按 0.46D 的 `Assembly-CSharp` 重新核对签名。
5. **EZapi 仓库是否恢复维护未知**：HEAD 停在 2026-10-23（游戏发售后未见提交），star 2；不排除作者放弃 MelonLoader 线。
6. **0.46D 白天是否存在"全局供电分配"**：`PowerHelper.HandlePower` 只在夜间/回合调用（`§8.3`），白天没有 fan-out；"实时机器耗电"要么只在夜间一次性扣（原生 `MachineFridge` 模式：白天只查 `CanDrawPowerSource` 不扣电），要么自建按 tick 扣电。两种口径对玩法影响不同，需要 lead 定策略——EZapi 也没给答案（它只在批次事务里扣电）。
7. **`MachineProgressHelper`（店内进度）与 `MachineryProgressBar` 的组合是否在 0.46D 实际显示**：`MachineryProgressBar` 在本程序集内无实例化（`§9.1` 推断为预留/遗留），需要进游戏验证一次，再作为"进度条 UI"的首选或备选。

---

## 8. 对本项目"机器改白天实时推进 + 进度条"的落地建议（基于以上证据）

1. **不要试图复用 EZapi 的夜间调度**：它的时机是 `BeforeNight`（EndNight 最前面），语义是"每晚一批"；实时推进应注册 `onOneSecondItemFunc`（`EmporiumEntry.Update` 派发），并参考 `MachineFridge`：先 `PowerHelper.CanDrawPowerSource(battery, 1)` 判电，没电直接 `return` 不推进。
2. **进度条用原生现成件**：`MachineryProgressBar`（`new MachineryProgressBar(ratio,width)` + `SetValue`）塞进 `MachineHelper.Panel/CreateMachineryWindow`；或店内进度线用 `MachineProgressHelper.InitProgressTypeMachine` + `ContinueProgressTypeMachine` + `FinishProgressTypeMachine` + `IsProgressTypeMachineFinished`，两者都无需自绘。先做一次"进度条在 0.46D 真实可见"的验证（§7.7）。
3. **幂等与重入**：把 EZapi 的 attempt 键改造成 `MACHINE_TICK_V1 = {slotId}/{runId}/{day}/{lastTick}` 或按 `uniqueId` 内存版本号 + 标签落盘；每秒结算前先写后算、读回校验；失败不补发、只暂停并记录。
4. **电力门控三分支**：无电池/`CanDrawPowerSource(0)==false` → 暂停；有电但白天不扣电（原生 `Fridge` 口径）或按 tick 扣（自定口径）——把决策显式记在机器标签里，别混。
5. **快照审计**：每 tick 前后对输入/输出/电池/液体做轻量快照（不复用 EZapi 的 4096/8192 重审计，按 tick 成本裁剪）；发现被外部改脏就停 tick 并报错。
6. **对 lead 的取舍问题**：白天扣电（实时消耗电力，改变原版经济）vs 白天只做门控、夜间统一扣电（保守、贴近原版）——EZapi 不提供答案，本报告也不替 lead 定；建议先做"只门控"版本，作为可控的第一步。

---

## 9. 原始件索引（已保存）

- 目录：`docs/recon/raw/ezapi-repo/`（清单与 raw URL：`_MANIFEST.md`；树文件：`_tree.json`）
- `docs/`：41 个（机器/电力/容器/内容包领域指南 + `*.index.json` + official-api-map、install-and-debug、current-status 等）
- `docs/examples/`：7 个示例 JSON（machine-registration-view、machine-layout、machine-layout-bilingual、machine-automation-view、recipe-guide、external-power-status、registration）
- `src/`：35 个关键 `.cs`/`.csproj`（NightCycle、Runtime、Automation、Registration、Recipes、RecipeDefinition、LayoutDefinition、Layouts、Power、PowerBatchMath、DefaultMachineTransaction、FaultGuard、Lifecycle、NativeHooks、CompatibilityPatches 等）
- `src-sample/`：8 个示例（`ExampleMod.cs`、`manifest.xml`、`Machine*Examples.cs`、`PowerExamples.cs`）
- `schemas/`：9 个（pack、items、machine-layout、machine-batch-result、machine-transaction-result、recipe-guide、external-power-status、native-ui、manufacturing-terminal-output）
- `api-index-machine-extract.json`：机器域 113 类型签名提取
- 根：`README.zh-CN.md`、`AGENTS.md`、`Build-EZapi.ps1`
