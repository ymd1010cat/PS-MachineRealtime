# Recon D：Probably Stolen 原生 Mod 框架深挖（工程模板 / 机器模型 / 夜间结算 / UI / 配置持久化）

- 目标游戏：Probably Stolen 0.46D（Mono + 游戏内置 ModLoader），安装于 `D:\SteamLibrary\steamapps\common\Probably Stolen`
- 权威来源：社区文档仓 <https://github.com/dragonpan2/probably-stolen-modding>（94★，`pushed_at 2026-11-16`；排除 bin/obj 后仅 18 个文件），README + ModdingGuide（169 KB）+ APIChanges + `create-mod.bat` + 可编译样例 `Modding/LearnerMod/`
- 本地交叉验证：直接反射 `Probably Stolen_Data\Managed\Assembly-CSharp.dll` 的 Mono.Cecil 元数据与 IL（未运行游戏、未执行任何下载文件）
- 原始抓取物：`docs/recon/raw/native/`（全文文档、样例源码、反射/IL dump）
- 结论纪律：文档条目 = 原文事实；`[本地实测]` = 互操作性分析 0.46D 得到的事实；两者冲突时**以本地为准并标注**

---

## 0. TL;DR

1. **最小工程**：`netstandard2.1` classlib，引用 `Managed\Assembly-CSharp.dll`、`UnityEngine.dll`、`UnityEngine.CoreModule.dll`、`0Harmony.dll`（全部 `Private=false`），入口为唯一实现 `IMod` 的类；`manifest.xml` + DLL 放进 `<游戏根>\Mods\<Name>\`。官方 `create-mod.bat` 生成的 csproj 还带 `AfterTargets="Build"` 自动安装到 `Mods\<Project>\`。
2. **机器不是“注册”出来的**：原生框架**没有**机器注册 API，机器 = 一个 `GameItem`（`TypeHelper.MACHINE` + `ContainerHelper.CONTAINER_TAG` + `MachineHelper.STANDARD_MACHINE_TAG` + `"manufacture"` + 自定义 tag），带 `contentWindow`（自建 `PixelWindow`/`MachineryWindow`）、电池槽、模块槽，并把逻辑挂在 `GameItemFunc` 的回调字段上。
3. **四种“工作模式”是四种回调字段**［本地实测］：
   - **夜间/周期**：`onCycleEndEarlySlotItemFunc` / `onCycleEndSlotItemFunc` / `onCycleEndLateSlotItemFunc`，**每个游戏日各触发一次**，驱动者是 `PlayerStore.EndNight()` 的三次全物品遍历。
   - **持续（每秒）**：`onOneSecondItemFunc`，由 `EmporiumEntry.Update()` 的 `oneSecondTimer` 累积到 1 秒触发（原版加热板/冰箱/化学处理器/自动屠宰机用它）。
   - **主动（手动）**：`MachineHelper.MANUAL_TAG` + `SetupManualSlot`，以及 `onActivateSlotItemFunc` / `onToggleSlotItemFunc` / `onConfigureSlotItemFunc`。
   - **纯容器**：仅 `CONTAINER_TAG` + 内容窗口，无处理回调。
     （另有两条非店内模式：`onTurnEndSlotItemFunc` = 突袭战斗回合［实测由 `CombatManager.ManageTurn`/`TurnManager` 驱动］；`MachineryHelper.InitDrawTypeMachinery` / `InitProgressTypeMachinery` = 飞船/模块的“抽取/加工”型［实测仅 `ShipHelper.*` 使用］。）
4. **进度机器官方写法**：`MachineProgressHelper.InitProgressTypeMachine(machine, baseSpeed, useDefaultTooltip)` 建状态机（`STATE_READY`），在自己的 cycle 回调里手动 `ContinueProgressTypeMachine`（`current += currentSpeed`）→ `GetProgress` 得 `(current,target)` → `current >= target` 即完成 → `FinishProgressTypeMachine`（状态回 READY、current 归零）。**它不会自己按秒走：`ContinueProgressTypeMachine` 在全游戏里只有 2 个调用者，都挂在 `onCycleEndSlotItemFunc` 上［本地实测］。**
5. **夜间钩子**：`ModHook.OnHandlingNightlyServicesEarly` / `Late`（`Action`，无参数），在 `PlayerStore.EndNight()` 里**早段**（`HandleOtherServices` 之前）和**晚段**（约 20 个 `Handle*` 之后、`ExpeditionData.OnDayEnd` 之前）各触发一次；**事件是 void 委托、没有 cancel/ref 参数，无法从订阅里中断或替换原版结算**——要改流程只能用 Harmony Prefix 跳过 `PlayerStore.EndNight` 或相关子方法（属“改动核心循环”，官方标注为不支持，需自担兼容风险）。
6. **白天推进的建议**：官方文档**没有**给；但本地实测存在受支持的“每秒回调”通道（`onOneSecondItemFunc`），把机器改成每秒推进即可在白天工作，无需 Harmony。
7. ⚠️ **版本口径**：文档仓 main 面向 **1.0.0.14（100-Rev14，测试分支）**；本机 0.46D **缺少**文档里的一批新 API（`ModHelper.GetGameVersion`、`AddEnding`、`AddDebugPanel`、`LoadSoundSamples`、窗口控制、`ModHook.OnGameOver` 等，见 §9）。写代码前必须按 §9 的清单核对。

---

## 1. 素材来源与目录

仓库（`git` 快照，2026-11-28 下载）：

```
APIChanges.md / APIChanges.zh-CN.md        (50/51 KB)  版本间 API 变更（按日期倒序）
CodeOfConduct*.md                                       社区规则
create-mod.bat                              (12.7 KB)  工程脚手架（含 csproj/manifest/ModEntry 生成逻辑）
Modding\LearnerMod\                                    可编译样例工程
  ├─ LearnerMod.csproj / manifest.xml
  ├─ ModEntry.cs / Item.cs / PurpleBloodSynthesizer.cs
Mods\LearnerMod\                          样例的“已安装”形态（DLL + manifest + Textures/Items）
ModdingGuide.md / ModdingGuide.zh-CN.md    (169 KB)    主文档
README.md / README.zh-CN.md                 (11.5 KB)   入门
trust-list.json                             (31.9 KB)   开发者远程信任名单（运行时名单数据，非文档）
```

- 目录树：[GitHub API tree](https://api.github.com/repos/dragonpan2/probably-stolen-modding/git/trees/main?recursive=1)
- 原文（raw，稳定链接）：
  - [README.zh-CN.md](https://raw.githubusercontent.com/dragonpan2/probably-stolen-modding/main/README.zh-CN.md)
  - [ModdingGuide.zh-CN.md](https://raw.githubusercontent.com/dragonpan2/probably-stolen-modding/main/ModdingGuide.zh-CN.md)
  - [APIChanges.zh-CN.md](https://raw.githubusercontent.com/dragonpan2/probably-stolen-modding/main/APIChanges.zh-CN.md)
  - [create-mod.bat](https://raw.githubusercontent.com/dragonpan2/probably-stolen-modding/main/create-mod.bat)
  - [PurpleBloodSynthesizer.cs](https://raw.githubusercontent.com/dragonpan2/probably-stolen-modding/main/Modding/LearnerMod/PurpleBloodSynthesizer.cs)
  - [LearnerMod.csproj](https://raw.githubusercontent.com/dragonpan2/probably-stolen-modding/main/Modding/LearnerMod/LearnerMod.csproj) / [manifest.xml](https://raw.githubusercontent.com/dragonpan2/probably-stolen-modding/main/Modding/LearnerMod/manifest.xml) / [ModEntry.cs](https://raw.githubusercontent.com/dragonpan2/probably-stolen-modding/main/Modding/LearnerMod/ModEntry.cs)
- 本地全文副本：`docs/recon/raw/native/ModdingGuide.zh-CN.md`、`README.zh-CN.md`、`APIChanges.zh-CN.md`、`create-mod.bat`、`PurpleBloodSynthesizer/`（5 个源文件）

---

## 2. 最小可编译工程模板

### 2.1 目录结构

```
<游戏根>\                       (与 Probably Stolen.exe 同级)
├── Modding\<Project>\          ← 开发工程（仅开发者可见，游戏不读）
│   ├── <Project>.csproj
│   ├── manifest.xml
│   ├── ModEntry.cs
│   ├── Textures\Items\         ← 资源默认子目录
│   ├── Sounds\  Localization\  LootTables\  Books\
└── Mods\<Project>\             ← 构建产物自动安装到这里，游戏从这里加载
    ├── manifest.xml
    └── <Project>.dll
```

来源：[README.zh-CN.md L43-59、L216-235](https://raw.githubusercontent.com/dragonpan2/probably-stolen-modding/main/README.zh-CN.md)；`create-mod.bat` L124-130 创建同结构。置信度：高。`[本地实测]` 游戏日志显示本地 mod 只从 `<游戏根>/Mods` 找（`Found 0 mod folder(s) in ...\Mods`），创意工坊 mod 从 `steamapps/workshop/content/4348910/<id>/` 加载，两者 manifest 同构。

### 2.2 `.csproj`（官方脚手架版本，推荐）

`create-mod.bat` L134-181 逐行 `echo` 出来的完整模板（原文语义）：

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>
    <LangVersion>latest</LangVersion>
    <AssemblyName>MyMod</AssemblyName>          <!-- = 项目名 -->
    <RootNamespace>MyMod</RootNamespace>
    <Nullable>disable</Nullable>
    <!-- Where the game is. The default assumes this project sits in <game>\Modding\<Project>\ -->
    <GameDir>$(MSBuildProjectDirectory)\..\..</GameDir>
    <ManagedDir>$(GameDir)\Probably Stolen_Data\Managed</ManagedDir>
    <ModInstallDir>$(GameDir)\Mods\MyMod</ModInstallDir>
  </PropertyGroup>

  <ItemGroup>
    <Reference Include="Assembly-CSharp">
      <HintPath>$(ManagedDir)\Assembly-CSharp.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine">
      <HintPath>$(ManagedDir)\UnityEngine.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.CoreModule">
      <HintPath>$(ManagedDir)\UnityEngine.CoreModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="0Harmony">
      <HintPath>$(ManagedDir)\0Harmony.dll</HintPath>
      <Private>false</Private>
    </Reference>
  </ItemGroup>

  <!-- Files that ship with the mod besides the DLL: the manifest and the asset folders. -->
  <ItemGroup>
    <ModFile Include="manifest.xml;preview.png;Textures\**;Sounds\**;Localization\**;LootTables\**;Books\**" />
    <None Remove="Textures\**;Sounds\**;Localization\**;LootTables\**;Books\**" />
  </ItemGroup>

  <!-- After every build, install the mod into <game>\Mods\<Project>\ so the game picks it up. -->
  <Target Name="InstallMod" AfterTargets="Build">
    <MakeDir Directories="$(ModInstallDir)" />
    <Copy SourceFiles="$(TargetPath)" DestinationFolder="$(ModInstallDir)" />
    <Copy SourceFiles="@(ModFile)" DestinationFiles="@(ModFile->'$(ModInstallDir)\%(RecursiveDir)%(Filename)%(Extension)')" Condition="Exists('%(ModFile.FullPath)')" />
    <Message Importance="high" Text="Installed into $(ModInstallDir)" />
  </Target>

</Project>
```

- 关键点：**4 个引用、全部 `Private=false`**（绝不能把游戏 DLL 拷进 mod 文件夹，扫描器拒绝同名/未列出 DLL）；`TargetFramework=netstandard2.1`；构建后自动拷贝 DLL + manifest + 资源目录。
- 简化版（README L78-106，手写工程）没有 `GameDir/ModInstallDir` 与 `InstallMod` target，`HintPath` 写成相对路径 `..\..\Probably Stolen_Data\Managed\...`，产物需手动复制到 `Mods\<Name>\`。
- 置信度：高（两处原文一致）。

### 2.3 `manifest.xml` 最小内容

`create-mod.bat` L184-208 生成；README L124-141 同构：

```xml
<?xml version="1.0" encoding="utf-8"?>
<Manifest>
  <ID>my_cool_mod</ID>                       <!-- 必填；ASCII 字母/数字/_/-/.，不以 . 开头，≤64；玩家磁盘上的文件夹名 -->
  <Name>My Mod</Name>
  <Author>YourName</Author>
  <ModVersion>1.0</ModVersion>
  <Description>One-line description.</Description>
  <GameVersions>
    <Version>0.46D</Version>                  <!-- 见 §9：本机 0.46D，文档示例写 1.0.0 -->
  </GameVersions>
  <Prerequisites />                           <!-- 前置 mod id，每个一条 <Mod> -->
  <Assemblies>
    <Assembly>MyMod.dll</Assembly>            <!-- 必填；文件夹里其他 DLL 不列出 = 启用被拒绝 -->
  </Assemblies>
  <Capabilities />                            <!-- 必填；通常为空 -->
</Manifest>
```

- `ID` 规则与必填性：README L144；`<Assemblies>` 必填且“文件夹中其他任何 DLL 都会导致启用被拒绝”（L158）；`<Capabilities>` 必填（L159）。
- `Assemblies` 允许子目录路径（`Assemblies/CheatMenu.dll` 见本地创意工坊 mod `3830328508`，`[本地实测]`）。
- 文档说 `<Assembly>` 路径不能是绝对路径、不能含 `..`、必须以 `.dll` 结尾（ModdingGuide 故障排查表 L1814）；与 0.46D 本地一致（manifest 解析在 Assembly-CSharp 内，未逐条核对，置信度中）。

### 2.4 入口类骨架（脚手架生成的原文）

`create-mod.bat` L210-259：

```csharp
using System;
using UnityEngine;
using HarmonyLib;

namespace MyMod
{
    /// Entry point of the mod. The loader finds the one class implementing IMod, creates it,
    /// applies the [HarmonyPatch] classes of this assembly, then calls Init and OnEnable.
    /// All of that happens in the main menu: no save is loaded yet, so do not touch game
    /// state here. Subscribe to ModHook events instead.
    public class ModEntry : IMod
    {
        public static ModEntry Instance { get; private set; }
        public ModManifest Manifest { get; private set; }
        public ModLog Log { get; private set; }

        public void Init(ModManifest manifest)
        {
            Instance = this;
            Manifest = manifest;
            Log = new ModLog(manifest);
            Log.Log($"{manifest.Name} v{manifest.ModVersion} loaded.");
        }

        public void OnEnable()
        {
            // Runs right after Init, still in the main menu. Register hooks, items, loot edits,
            // options and configuration here.
            //   ModHook.OnGameLoadedInit += OnGameLoaded;
            //   ModHelper.AddLootEntry(Manifest.ID, "junkTable", "my_item", 10);
            Log.Log("Enabled.");
        }

        public void OnDisable()
        {
            // Runs when the game shuts down. Unsubscribe what you subscribed in OnEnable.
            Log.Log("Disabled.");
        }
    }
}
```

- 生命周期语义：`Init` 一次（主菜单，游戏系统尚未初始化）；`OnEnable` 紧随其后；`OnDisable` 仅游戏关闭时（模组菜单停用到下次启动才生效）——README L195-203。
- `[HarmonyPatch]` 类由加载器在创建入口后自动应用；补丁只对**已启用**的模组生效（故障排查表 L1833）。
- 置信度：高。

### 2.5 构建 / 安装 / 调试流程

1. `cd <游戏根>\Modding\<Project>` → `dotnet build -c Release`（需要 .NET SDK 6+）→ 产物 `bin\Release\netstandard2.1\<Project>.dll`
2. 脚手架工程的 `InstallMod` target 自动把 DLL+manifest+资源复制到 `<游戏根>\Mods\<Project>\`；手写工程需手动复制
3. 启动游戏 → **模组菜单** → 选中模组 → **启用**（扫描器先扫 DLL 与 manifest，能力未声明会拒绝）→ **重启**生效
4. 反复重编译时 DLL 哈希变化会要求重新“审核并启用”；在模组详情面板打开一次**开发者模式**后，该文件夹的后续重编译被信任
5. 调试工具：游戏根放空的 `dev.txt`（启动时只检查一次）→ **F8** 调试控制台（日志/命令：`mod-scan <id>`、`loot-list`、`mod-trust` 等）、**F9** 开发菜单（生成物品、改状态、Modding Panel）；`Player.log` 在 `%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen\Player.log`。开发者工具在正式版可用，**demo/playtest 构建没有**（ModdingGuide L132-174、L144）

| 置信度 | 说明 |
|---|---|
| 高 | csproj/manifest/入口/安装路径/构建命令/菜单启用流程均为文档原文 |
| 中 | “F8/F9 在本机 0.46D 可用”未实机验证（需要放 `dev.txt` 并启动游戏，本次不做）；`Player.log` 已证实加载器行为 |

### 2.6 内容包（Content / JSON）约定

原生框架没有 EZapi 式“内容包（pack）”统一格式；对应能力被拆成**固定资源目录 + 可选 JSON 数据文件**（加载器自动读取，无需代码）：

| 目录 | 内容 | 说明 |
|---|---|---|
| `Textures/Items/*.png` | 物品精灵图 | 键=文件名（不含扩展名）；**不递归**；`SetSpriteAndShapeFromMod(modId, key)` 绑定，并由不透明像素推导物品形状 |
| `Textures/Paper/*.png` | 纸质手册美术 | 平滑 UI 精灵，键=文件名 |
| `Textures/*.png` | 通用贴图 | 无内置显示 API，供自己代码用（`LoadedMod.Textures[key]`） |
| `Sounds/*.wav|.ogg|.mp3` | 音效/音乐 | 标识 `<modId>:<key>`；`ModHelper.PlaySound(modId,key)` |
| `Localization/<lang>.csv` | 本地化 | 语言代码固定（en/zh/fr/de/ru/ja/es/ptBR/ko/it/pl）；`键,文本`，UTF-8 无表头，`\n` 换行 |
| `LootTables/*.json` | 掉落表编辑 | `{tables,groups,patches}` 三段结构（ModdingGuide L647-675） |
| `Books/*.json` | 纸质手册布局 | 用游戏内 Paper Editor 排版后保存的 JSON |

来源：ModdingGuide L274-312（目录/资源规则）、L383-443（本地化）、L647-675（掉落 JSON）。置信度：高。**没有** `.pss`、`pack.json`、`events/` 之类 EZapi/PSApi 形态的内容包（那是 IL2CPP demo 时代框架，见 `docs/recon/ezapi.md`）。

---

## 3. 生命周期与 Hook 清单

### 3.1 `ModHook` 全部事件（44 个）［本地实测］

反射自 0.46D `Assembly-CSharp.dll`（完整清单：`docs/recon/raw/native/modhook-events.txt`；与文档 L549-575 的钩子表一致，但文档含本地没有的 `OnGameOver`，见 §9）。

| 分组 | 事件 | handler | 时机（文档 / 本地） |
|---|---|---|---|
| 物品目录 | `OnModItemDirectoryInit` | `Action<ModItemDirectory>` | 物品目录初始化，注册物品工厂（文档） |
| 顾客生成 | `OnGenerateCustomerVeryEarly/Early/Normal/Late/VeryLate` | `Action<StoreClientManager>` | 生成顾客，可按层级排序 |
| 读档 | `OnGameLoadedInit/Early/Normal/Late` | `Action` | 存档载入完成；此时游戏系统已存在 |
| 卷帘门 | `OnShutterOpenedEarly/Late`、`OnShutterClosedEarly/Late` | `Action` | 开/关店门 |
| 睡眠 | `OnGoingSleepEarly/Late` | `Action` | 入睡（实测：`PlayerStore.EndNight()` 开头/结尾） |
| 醒来 | `OnWakingUpEarly/Late` | `Action` | 醒来（实测：`StartOfDayUIManager.OpenUI`） |
| **夜间服务** | **`OnHandlingNightlyServicesEarly/Late`** | `Action` | **处理夜间维护**（实测：`PlayerStore.EndNight()` 中段），详见 §4 |
| 离店/回店 | `OnLeavingStoreEarly/Late`、`OnReturningStoreEarly/Late` | `Action` | 夜间出门/返回 |
| 夜间地点 | `OnAfterhourArriveEarly/Late`、`OnAfterhourLeaveEarly/Late` | `Action<string>`（地点 ID） | 到达/离开夜间地点 |
| 夜间事件 | `OnAfterhourEventStarted/Ended` | `Action<string,string>` | 地点事件开始/结束 |
| 物品提示框 | `OnCreateTooltipEarly/Late`、`OnCreateDevTooltipEarly/Late` | `Action<RichTextBuilder,GameItem>` | 构建 tooltip，可追加行 |
| 掉落 | `OnLootTablesLoaded`、`OnLootRolled` | `Action` / `Action<LootRollContext>` | 表加载完 / 每次掷取（可改 `context.itemId`） |
| 资源 | `OnModAssetsLoaded` | `Action<LoadedMod>` | 某模组全部资源就位（每模组一次） |
| 配置 | `OnModConfigApplied` | `Action<string>`（modId） | 配置面板“应用” |
| 人脉 | `OnNetworkUpgradeUnlocked` | `Action<string>` | 升级被购买 |
| 开局 | `OnNewGameStarted` | `Action<string>`（scenarioId） | 新局开始、初始物品放置后 |
| 难度 | `OnDifficultyApplied` | `Action<string>` | 一局开始/读档，应用难度 |
| 手册 | `OnPaperOpened` | `Action<string,PaperUI>` | 纸质手册面板构建（首次及每次重建） |
| 发明家货品 | `OnPlaceInventorInventoryItemEarly/Late` | `Action<List<GameItem>>` | 杰克逊博士备货（可 `AddDirectSellingItemToTable`） |

### 3.2 钩子订阅规则（文档 L464-577）

- 在 `OnEnable` 订阅、`OnDisable` 退订；每个处理函数在**独立 try/catch** 中运行（异常只记日志，不影响其他订阅者/游戏）。
- 层级（`VeryEarly → Early → Normal → Late → VeryLate`）用于多模组排序；无要求时用 `Normal`/`Early`。
- 钩子在**游戏过程中**触发（此时系统已存在），与 `Init/OnEnable`（主菜单、系统未初始化）不同。

---

## 4. 夜间结算（`PlayerStore.EndNight`）——精确时序［本地实测］

来源：原生接口分析 `PlayerStore.EndNight()` + `PlayerStore/<>c.<EndNight>b__289_0/1/2`，完整 IL：`docs/recon/raw/native/il-endnight-and-onesecond.txt`；与文档 L549-575 的钩子表互相印证。置信度：**高**（IL 逐指令）。

### 4.1 调用顺序（只列关键节点）

```
1.  隐藏顾客 / 清除逮捕状态 / RunStats.OnDayEnded
2.  ModHook.FireOnGoingSleepEarly()            → OnGoingSleepEarly
3.  ReactorHelper.OnNight(); UpdatePowerState(); CurrentConverterHelper.isNightCycle = true
4.  ┌ cycle 遍历 #1（Early）
    │  ForEach(FindAllItem(true)) → item.onCycleEndEarlySlotItemFunc(item, item.parentInventory, item.GetIncompleteSlotInInventory())
5.  Wild 服务冷却结算
6.  ModHook.FireOnHandlingNightlyServicesEarly()  → OnHandlingNightlyServicesEarly
7.  HandleOtherServices / HandleJanitorial / HandlePower / HandleInsurance /
    HandleBuyerReferal / HandleSellerReferal / HandleCriminielNetwork / HandleVandalism /
    HandleButcherHunting / LouBombHelper.OnNight / LouOperativeHelper.OnNight /
    UseCountHelper.OnNight / HandleInspectionEarlyWarning / HandleWantedPersonVistedCheck /
    HandleUpgradeTip / HandleSecurityWarning / HandleAugWarning / HandleOperation /
    HandleAfterhourDebuff / StartingPerkContent.HandleAgoraphobiaReady
8.  ModHook.FireOnHandlingNightlyServicesLate()   → OnHandlingNightlyServicesLate
9.  ExpeditionData.OnDayEnd(); (每 7 天) ExchangeManager.ResetPromotional(); HealthData.OnSleep();
    StorePhoneClient.OnEndDay(); EmporiumEntry.ClearFrontInv(); DebrisHelper.OnNight();
    ChemicalHelper.RunNightlyChemicalSimulation(); MachineFridge.ClearColdMarkers()
10. HopperHelper.RunWindow(1)
11. ┌ cycle 遍历 #2（Normal）
    │  先 StolenHelper.UpdateStolenItem(item)，再 item.onCycleEndSlotItemFunc(...)
12. HopperHelper.RunWindow(2)
13. ┌ cycle 遍历 #3（Late）
    │  item.onCycleEndLateSlotItemFunc(...)
14. HopperHelper.RunWindow(3)
15. isNightCycle=false; MachineFridge.HandleColdFeatureExpiry(); storeState=2; ...
16. ModHook.FireOnGoingSleepLate()              → OnGoingSleepLate
```

- **三个 cycle 回调签名**：`Action<GameItem, GameInventory, SlotMarker>`；slot 参数 = `item.GetIncompleteSlotInInventory()`（可能为 null，回调需容错）。
- `FindAllItem(true)`：遍历玩家拥有的全部物品（含容器内物品，参数 `true` 语义为“包含嵌套”，置信度中——未逐行走 `FindAllItem` 实现）。
- 每个回调**每天只触发一次**（每次 `EndNight` 一次）；只对**已存在的 GameItem 实例**触发，遍历发生在 EndNight 内，所以“玩家离线期间产出”只能在下次 `EndNight` 补算。
- `OnWakingUp*` 不在 `EndNight` 内，而在次日 `StartOfDayUIManager.OpenUI`。

### 4.2 夜间钩子能做什么 / 不能做什么

| 问题 | 结论 | 证据 |
|---|---|---|
| 签名 | `event Action OnHandlingNightlyServicesEarly/Late`（无参数、无返回值） | 反射 `modhook-events.txt` |
| 触发顺序 | Early 在 `HandleOtherServices…` 之前；Late 在全部 `Handle*` 与天赋处理之后、`ExpeditionData.OnDayEnd` 之前 | EndNight IL |
| 能否中断/替换原版结算 | **不能**。事件是普通委托，没有 cancel/ref 参数；订阅者异常被隔离，不会改变游戏流程 | 事件签名 + 文档“异常隔离” |
| 想改流程的可行手段 | Harmony Prefix 跳过 `PlayerStore.EndNight` 或其子方法（官方把“改动商店核心循环”列为**不支持**）；或让自己的机器在 `cycle` 回调内自行完成逻辑（推荐） | ModdingGuide L260-271（不支持清单） |
| 想“白天推进机器” | 官方文档无建议；可用 §5.3 的 `onOneSecondItemFunc`（每秒回调，原版在用，无需 Harmony） | 本地实测 |

---

## 5. 机器模型：四种工作模式的真实字段与语义

### 5.1 机器 = GameItem + Tag + 内容窗口 + 回调

原生框架**没有** machine registry / recipe registry API（数据库式注册不存在；EZapi 的 `MachineRegistrationApi` 是 IL2CPP 时代的第三方框架能力，不属本机）。机器就是在 `OnModItemDirectoryInit` 里 `dir.Add(id, factory)` 注册一个 `GameItem` 工厂，工厂返回带以下特征的物品：

```csharp
GameItem machine = ItemDirectory.CreateEmptyItem()      // 或 CreateEmptyItem(null)
    .SetContentWindow(itemWindow)                        // 机器 UI（灰盒/机械风窗口）
    .SetSpriteAndShape("Items/items_tool2", "printer_off");

machine.SetGameItemType(TypeHelper.MACHINE);
machine.EnableTag(ContainerHelper.CONTAINER_TAG);        // 可装物品（内容窗口）
machine.EnableTag("manufacture");                        // 制造类（原版机器都打）
machine.EnableTag(MachineHelper.STANDARD_MACHINE_TAG);   // 标准机器
machine.EnableTag("<自定义机器 TAG>");                    // 自己的识别 tag

MachineHelper.SetupBatterySlot(batterySlot, machine);     // 电池槽（PowerHelper 通道）
MachineryHelper.InitMachinery(machine, drawnPower, isTogglable: false);  // 电力/待机
// 可选：模块槽
ContainerHelper.AllowOnlyTaggedItemsOr(moduleGrid, new[]{ ModuleHelper.MODULE_TYPE_UNIVERSAL }, true);
```

来源（写法）：官方样例 `PurpleBloodSynthesizer.cs` L29-54、`MachineFurnace.Furnace`/`MachinePrinter.Printer`/`MachinePurifier.WaterPurifier` 的 IL（三者 tag/power 组合几乎一致）［本地实测］。置信度：高。
注意：**注册机器不需要 `MachineRegistrationApi`**；扫描器把“机器、物品、钩子、对游戏代码的 Harmony 补丁、配置、模组数据、精灵图、音效、本地化、掉落文件、手册、自定义 UI”全部列为**不需要能力**（ModdingGuide L1447）。

### 5.2 四种模式（官方文档没有汇总表，以下由本地 IL 归纳）

| 模式 | 触发字段 | 触发时机（实测） | 典型原版机器 | 电力 | 语义 |
|---|---|---|---|---|---|
| **夜间/周期** | `onCycleEndEarlySlotItemFunc` / `onCycleEndSlotItemFunc` / `onCycleEndLateSlotItemFunc` | `PlayerStore.EndNight()` 三次遍历，各一次/游戏日；Normal 档前先跑 `StolenHelper.UpdateStolenItem` | `MachineFurnace`、`MachinePurifier`、`MachinePrinter`、`MachineDesequencer`、`MachineDnaManipulator`（进度型另加）、`MachineHydroponic`、`MachineWineRack`、`MachineFridge`（另有每秒回调） | 回调内自查 `MachineHelper.CanPower` / `PowerHelper.DrawPowerSource` | “每天结算一次”的批次处理 |
| **持续（每秒）** | `onOneSecondItemFunc` | `EmporiumEntry.Update()`：`oneSecondTimer += Time.deltaTime`，≥1s 时对所有物品调用 `onOneSecondItemFunc(item, item.parentInventory, null)`（第三参固定 null） | `MachineHeatingPlate`（加热液体）、`MachineFridge`、`MachineChemFinisher`、`MachineAutoButcher` | 同上（自行扣电） | “每秒推进”的持续过程（温度/冷却/连续加工） |
| **主动（手动/交互）** | `MachineHelper.MANUAL_TAG` + `MachineHelper.SetupManualSlot(manualSlot)` / `CreateManual(nameLoc, flavorLoc)`；`onActivateSlotItemFunc`、`onToggleSlotItemFunc`、`onConfigureSlotItemFunc`；`onSlotAddItemFunc/onSlotRemoveItemFunc`（槽位事件） | 玩家操作时 | 需要手动工具/开关的机器 | — | 玩家点击/放入/切换才发生 |
| **纯容器** | 仅 `ContainerHelper.CONTAINER_TAG` + 内容窗口 | 无处理回调 | 箱子/储藏类 | — | 只存储 |

附加模式（非店内机器，但会出现在“机器”代码里）：

| 模式 | API | 触发 | 使用方 |
|---|---|---|---|
| 战斗回合 | `onTurnEndSlotItemFunc` | 突袭战斗回合结束（`CombatEventHandler.HandleTurnEndEvents` ← `CombatManager.ManageTurn`；`TurnManager.NextTurn*`） | 飞船系统/装备（`ShipHelper.*`、`EquipmentHelper`、`NavDiskHelper`…） |
| 抽取/蓄能 | `MachineryHelper.InitDrawTypeMachinery(item, drawnPower, targetPower, slotedCheck)` → `IS_DRAW_TYPE_MACHINE`、`DRAW_CURRENT_INT`、`DRAW_TARGET_INT`、`DRAW_CONSUMPTION_BACKUP_INT` + 自带 `onTurnEndSlotItemFunc` | 战斗回合 | 仅 `ShipHelper.InitNavigationSystem` |
| 加工（飞船） | `MachineryHelper.InitProgressTypeMachinery(item, drawnPower, progressSpeed, isBatteryPowered)` → `IS_PROCESSING_TYPE_MACHINE`、`PROCESSING_CURRENT_PROGRESS_INT`、`PROCESSING_MAX_PROGRESS_INT`、`PROCESSING_PROGRESS_SPEED_INT`、`IS_BATTERY_POWERED_TAG`、`LOW_POWER_MODE_BOOL`；推进函数 `MachineryHelper.UpdateProcessingTypeMachine`（`progress += speed`，封顶；未完成输出则 `ConsumePoweredTag` 后返回） | 绑定在 `onTurnEndSlotItemFunc` | 仅 `ShipHelper.InitHydroponicSystem` / `InitBioPrinterSystem` |

置信度：**高**（回调字段、调用者、触发点均为 IL/元数据实测）；“典型原版机器”归属来自 `gameitem func setter` 调用者清单，逐一可查。

### 5.3 “白天推进”的最短路径（我们的场景）

- 给自建机器挂 `machine.onOneSecondItemFunc = (item, inv, slot) => { ... }`：每秒执行一次（`slot` 为 `null`），可在白天持续 `MachineProgressHelper.ContinueProgressTypeMachine`（先 `CanPower`，再 `PowerHelper.DrawPowerSource`）。
- 参考原版 `MachineHeatingPlate.HeatingPlate`：同样用 `onOneSecondItemFunc`，内部用 `CONTAINER_TEMP_TAG` 温度累积（`HandleHeating` 由该回调驱动，IL 见 `il-machine-helpers.txt` L981-1045）。
- 局限（置信度中）：只在 `EmporiumEntry.Update` 运行期间（商店场景）触发；不是游戏时钟，暂停/读档时行为未验证；`GetAllItems()` 是否包含所有容器内物品未逐行验证。

### 5.4 Tag 体系（`TagState`）［本地实测］

- `GameItem` 侧：`EnableTag(string, bool force)`、`DisableTag`、`IsTag`、`ModifyTag(string, Action<TagState>, bool force)`、`GetTagReadonly(string)`。
- `TagState` 支持 7 种值 + 启用位：`valueEnabled/valueInt/valueFloat/valueLong/valueDouble/valueBool/valueString`；链式 `Enable().SetInt(...)`、`SetString`、`SetDouble`、`GetInt/GetDouble/...`、`Clone/Reset/Destroy`（`docs/recon/raw/native/type-TagState.txt`）。
- 进度相关常量（`MachineProgressHelper`）：`PROGRESS_TYPE_MACHINE_TAG`、`MACHINE_STATE_TAG`、`STATE_READY`、`STATE_WORKING`、`MACHINE_PROGRESS_CURRENT_TAG`、`MACHINE_PROGRESS_TARGET_TAG`、`BASE_PROCESSING_SPEED_TAG`、`CURRENT_PROCESSING_SPEED_TAG`、`PROGRESS_TYPE_DEFAULT_TOOLTIP`、`PROGRESS_ITEM_*`（蓝图/源物品用）。
- 电力/机器常量（`MachineHelper`）：`POWERED`、`MACHINE_PERFORMANCE_RATIO_INT`、`MACHINE_EFFICIENCY_RATIO_INT`、`MACHIME_QUALITY_RATIO_INT`（注意源码里常量名拼写为 `MACHIME_QUALITY_RATIO_INT`，值是 `MACHINE_QUALITY_RATIO_INT`）、`MACHINE_PERFORMANCE_REDUCES_POWER_TAG`、`MACHINE_RECHARGABLE_TAG`、`MODULE_UPGRADE_STAGE_INT`、`LOCKED_WORKING_TAG`、`STANDARD_MACHINE_TAG`、`MANUAL_TAG`、`DEFAULT_MODULE_BAY_CONFIG`/`_WIDTH`、`MODULE_BAY_1/2_CONFIG`/`_WIDTH`。
- 机器运行常量（`MachineryHelper`）：`MACHINERY_TAG="machinery"`、`MACHINERY_DRAWN_POWER`、`MACHINERY_DRAWN_POWER_BASE`、`IS_MACHINERY_POWERED`、`IS_MACHINERY_RECEIVED_POWER`、`WILL_MACHINERY_RECEIVED_POWER`、`IS_DRAW_TYPE_MACHINE`、`IS_PROCESSING_TYPE_MACHINE` 等（`type-MachineryHelper.txt`）。

### 5.5 耗电与电池槽［本地实测］

- `MachineHelper.SetupBatterySlot(GameSlotInventory slot, GameItem machine)`：把电池槽登记到机器（原版共 **21 处**调用：`MachineFurnace`/`MachinePurifier`/`MachinePrinter`/`MachineDesequencer`/`MachineDnaManipulator`/`MachineHydroponic`/`MachineFridge`/`MachineMoistureFarm`/`MachineEvaporator`/`MachineProjector`/`MachineRAS`/`MachineWineRack`/`MachineAlarm`/`MachineDealMaker`/`MachineBottlePrinter`/`MachineBoxDispenser`，以及工具/自动售货机类；`[本地实测]` 调用者清单）。
- `MachineHelper.CanPower(machine, batterySlot)`：`batterySlot.childItem != null && PowerHelper.CanDrawPowerSource(batteryItem, MachineryHelper.GetMachinePowerUsage(machine))`。
- `MachineHelper.CanPower(machine)`：内部 `GetBatterySlot(machine)` 后走二参版本。
- `MachineHelper.TryDrawCyclePower(machine, batterySlot)`：`PowerHelper.DrawPowerSource(batteryItem, usage)`，返回是否成功（样板未用，属官方工具）。
- `MachineHelper.OnMachineActioned(machine, moduleGrid)`：遍历模块槽 → `ModuleEffectHelper.ActivateOnUseAction(module, grid, machine)`（模块特效/动画），并 `Debug.Log("Machine actioned, activating module effects.")`。
- 模块加成：`machine.ModifyTag(MachineHelper.MACHINE_PERFORMANCE_RATIO_INT, s => s.Enable().SetInt(1))` 设定“模块性能倍率生效比例”；模块槽增删时 `ModuleEffectHelper.OnAddedModuleToGrid/OnRemovedModuleFromGrid` + `ModuleHelper.ComputeModuleEffect/ApplyBasicModuleEffect` + `MachineryHelper.UpdatePowerUsageProcessTypeMachine`（样板 L50-75）。
- 置信度：高（IL 逐条）。

### 5.6 作业槽 / 产物槽 / 模块槽 / 电池槽 —— 没有统一 schema

- 原版机器的槽位是**手搭 UI**：`PixelWindow` + `GridPixelElement` + `GameSlotInventory`/`GameGridInventory`（样板 `CreateMachineInventoryWindow`，L138-170；原版 `MachineFurnace.CreateMachineInventoryWindow(8,8,1,1,5)` 等各不相同）。
- 新 API 提供机械化布局助手（文档 L908-937）：`MachineHelper.CreateMachineryWindow(canMove, panels)` / `(canMove, displayOrder, panels)`、`MachineHelper.Panel(label, content, role, styleInventories)`、`PowerPanel`、`NotePanel`、`IconPanel`、`WrapInIntake`；控件 `MachineryButton`/`MachineryRadioButton`/`MachineryProgressBar`/`MachinerySlider`/`MachineryRangeSlider`/`MachineryTabs`/`MachineryText`/`MachineryStack.Vertical|Horizontal`。
- `role` 字符串决定面板语义（原版用 `"module"`、`"input"`、`"control"` 等；`((MachineryPanelRow)window.childElement).GetPanel("role")` 可取回）；面板顺序即存档顺序，**发布后新面板只能加在末尾**（文档 L934-936）。
- 置信度：高（文档原文 + 原版 IL）。

---

## 6. 进度型机器：`PurpleBloodSynthesizer` 逐段解读

原文（186 行）：`docs/recon/raw/native/PurpleBloodSynthesizer/PurpleBloodSynthesizer.cs`；[raw URL](https://raw.githubusercontent.com/dragonpan2/probably-stolen-modding/main/Modding/LearnerMod/PurpleBloodSynthesizer.cs)。所属样例工程还能编译，`Mods\LearnerMod\LearnerMod.dll` 已随仓库提供。

### 6.1 关键代码（原文摘录）

```csharp
public const int BASE_POWER_USAGE      = 8;
public const int BASE_PROCESSING_SPEED = 100;
public const int TARGET_PROGRESS       = 300; // 3 cycles (days) at base speed of 100

// L39-54：机器声明
machine.SetGameItemType(TypeHelper.MACHINE);
machine.EnableTag(ContainerHelper.CONTAINER_TAG);
machine.EnableTag("manufacture");
machine.EnableTag(MachineHelper.STANDARD_MACHINE_TAG);
machine.EnableTag(PURPLE_BLOOD_SYNTHESIZER_TAG);
MachineHelper.SetupBatterySlot(batterySlot, machine);
MachineryHelper.InitMachinery(machine, BASE_POWER_USAGE);
MachineProgressHelper.InitProgressTypeMachine(machine, BASE_PROCESSING_SPEED, useDefaultTooltip: false);
machine.ModifyTag(MachineHelper.MACHINE_PERFORMANCE_RATIO_INT, state => state.Enable().SetInt(1)); // 模块加速全额生效
```

```csharp
// L77-126：每个游戏日触发一次的 cycle 回调（EndNight Normal 档）
machine.onCycleEndSlotItemFunc = (item, parentInventory, slot) =>
{
    int energyUsage = MachineryHelper.GetMachinePowerUsage(item);
    if (MachineHelper.CanPower(item, batterySlot) == false) return;          // 无电池/电量不足 → 本日不推进

    GameItem outputTester = DirectoryMaster.Item("purple_blood");
    bool outputHasRoom = GraphUtils.CanAccept(outputGrid, outputTester);     // 输出槽位预检
    outputTester.Destroy();
    if (outputHasRoom == false) return;

    GameItem chemSupply = GraphUtils.FindChildType<GameItem>(inputGrid,
        c => c.IsGameItemType(TypeHelper.CHEMICAL_SUPPLIES));                // 输入槽找原料

    string state = MachineProgressHelper.GetMachineState(item);               // STATE_READY / STATE_WORKING

    if (state.Equals(MachineProgressHelper.STATE_READY))
    {
        if (chemSupply == null) return;
        PowerHelper.DrawPowerSource(batterySlot.childItem, energyUsage);      // 扣本周期电

        item.ModifyTag(MachineProgressHelper.MACHINE_STATE_TAG,           s => s.Enable().SetString(MachineProgressHelper.STATE_WORKING));
        item.ModifyTag(MachineProgressHelper.MACHINE_PROGRESS_CURRENT_TAG, s => s.Enable().SetInt(0));
        item.ModifyTag(MachineProgressHelper.MACHINE_PROGRESS_TARGET_TAG,  s => s.Enable().SetInt(TARGET_PROGRESS));

        MachineProgressHelper.ContinueProgressTypeMachine(item);              // +100（=CURRENT_PROCESSING_SPEED）
        MachineHelper.OnMachineActioned(machine, moduleGrid);                  // 触发模块特效/动画

        if (MachineProgressHelper.IsProgressTypeMachineFinished(item))         // current >= target ?
            FinishSynthesis(item, chemSupply, outputGrid);
    }
    else if (state.Equals(MachineProgressHelper.STATE_WORKING))
    {
        PowerHelper.DrawPowerSource(batterySlot.childItem, energyUsage);
        MachineProgressHelper.ContinueProgressTypeMachine(item);              // 第 2、3 天继续 +100
        MachineHelper.OnMachineActioned(machine, moduleGrid);

        if (MachineProgressHelper.IsProgressTypeMachineFinished(item))
        {
            if (chemSupply == null) { MachineProgressHelper.FinishProgressTypeMachine(item); return; } // 原料没了 → 复位
            FinishSynthesis(item, chemSupply, outputGrid);
        }
    }
};

// L131-136：完成
public static void FinishSynthesis(GameItem machine, GameItem chemSupply, GameGridInventory outputGrid)
{
    MachineProgressHelper.FinishProgressTypeMachine(machine);   // 状态回 STATE_READY、current 归零
    chemSupply.Destroy();                                       // 消耗 1 份原料
    GraphUtils.TryAcceptAll(outputGrid, DirectoryMaster.Item("purple_blood")); // 产物入输出槽
}
```

### 6.2 逐段语义（含 `MachineProgressHelper` 的真实行为，IL 实测）

| 步骤 | 事实（`docs/recon/raw/native/il-machine-helpers.txt`） |
|---|---|
| `InitProgressTypeMachine(machine, baseSpeed, useDefaultTooltip)` | `EnableTag(PROGRESS_TYPE_MACHINE_TAG)`；`MACHINE_STATE_TAG := STATE_READY`（Enabled）；`MACHINE_PROGRESS_CURRENT_TAG := 0`；按 `useDefaultTooltip` 开关 `PROGRESS_TYPE_DEFAULT_TOOLTIP`；`BASE_PROCESSING_SPEED_TAG := baseSpeed`；`CURRENT_PROCESSING_SPEED_TAG := baseSpeed` |
| `GetMachineState(item)` | 读 `MACHINE_STATE_TAG` 的字符串（`STATE_READY` / `STATE_WORKING`） |
| `ContinueProgressTypeMachine(item)` | `currentProgressSpeed := CURRENT_PROCESSING_SPEED_TAG.GetInt()`；`MACHINE_PROGRESS_CURRENT_TAG := current + currentProgressSpeed`（**只加，不封顶**） |
| `GetProgress(item)` | 返回 `(current, target)`（`ValueTuple<int,int>`） |
| `IsProgressTypeMachineFinished(item)` | `current >= target`（`clt` 取反） |
| `FinishProgressTypeMachine(item)` | `MACHINE_STATE_TAG := STATE_READY`；`MACHINE_PROGRESS_CURRENT_TAG := 0`（target 保留） |
| `StartProgressTypeMachine(machine, sourceItem)` | 状态置 WORKING；要求 `sourceItem.IsTag(PROGRESS_ITEM_TAG)`，否则 `Debug.Log("The source item is not a progress item")` 并返回；`current := 0`；`target := sourceItem.PROGRESS_ITEM_TARGET_TAG` |
| 推进时机 | `ContinueProgressTypeMachine` 全游戏仅 2 个调用者：`MachineDnaManipulator.WorkOneCycle`、`MachineHydroponic.GrowOneCycle`，两者都挂在 `onCycleEndSlotItemFunc` 上（各原版机器自己的 cycle 回调）→ **官方语义 = 每个游戏日推进一次，不存在自动按秒推进** |
| 目标值来源 | 两条路线：① 样板的自设 tag（`target=300`、`speed=100` → 3 天）；② 原版 `MachinePrinter`：`InitProgressTypeMachine(machine, 24, true)` + 蓝图芯片物品 `InitProgressSourceItem(...)`，`StartProgressTypeMachine(machine, chipItem)` 从芯片 `PROGRESS_ITEM_TARGET_TAG` 取 target，完成时 `MachinePrinter.FinishPrinting` 调 `GetFinishedItem(blueprintItem)` 产出（`ModuleDirectory.PrinterChip*` 是 chip 工厂的调用者） |

### 6.3 电力与模块（样板里的其它细节）

- 电力：`MachineryHelper.GetMachinePowerUsage(item)` 取当前功耗；`MachineHelper.CanPower(item, batterySlot)` 判可支付；`PowerHelper.DrawPowerSource(batteryItem, energyUsage)` 实扣。
- 模块：`moduleGrid.onSlotAddItemEndFunc` / `onSlotRemoveItemEndFunc` 维护模块特效与功耗（样板 L56-75）；`MachineHelper.OnMachineActioned` 在每次推进后触发模块“使用”特效/动画。
- 输出路由：样板直接 `GraphUtils.TryAcceptAll(outputGrid, ...)`。官方 API 变更日志建议机器产出走 `GraphUtils.EmporiumTryAdd`（漏斗/溢出），仅当自行放置产出时需要（APIChanges「2026 年 11 月 1 日」条目，适用于本机版本，置信度中——未逐条核对本地 `GraphUtils` 是否有该方法）。

### 6.4 样板**没做**的事（我们要补的）

- 没有 `onOneSecondItemFunc`（所以只在夜晚/日结推进，不能“白天持续工作”）。
- 没有“离线/多台机器批量调度”——`EndNight` 只遍历已存在的 GameItem，因此**玩家离线期间的产出需要我们自己按存档数据补算**。
- 没有自定义进度 UI：用的是 `useDefaultTooltip:false` + 默认机器窗口；进度条要自己加（`MachineryProgressBar` 或 `CustomUIManager.AddProgressBar`）。
- 没有做存档兼容设计（机器状态全靠 `TagState` 随物品保存；`FinishProgressTypeMachine` 的复位语义就是“状态持久化在物品 tag 上”）。

---

## 7. UI：机器窗口 / 进度条 / 自定义窗口

### 7.1 机器窗口（Machinery 风格）——官方推荐

文档 L908-937 原文要点 + 本地类型 dump（`type-MachineHelper.txt`、`type-MachineryProgressBar.txt`）：

```csharp
GameSlotInventory battery = new GameSlotInventory();
GameGridInventory modules = new GameGridInventory(MachineHelper.DEFAULT_MODULE_BAY_CONFIG, MachineHelper.DEFAULT_MODULE_BAY_WIDTH);
GameGridInventory input   = new GameGridInventory(6, 4);

MachineryProgressBar progress = new MachineryProgressBar(0f);          // ctor(Single value, Int32 width=默认)
MachineryText status = MachineryText.Status("status", "idle");
MachineryButton start = new MachineryButton("Start", () => { /* ... */ });

PixelWindow window = MachineHelper.CreateMachineryWindow(canMove: true,
    MachineHelper.PowerPanel(battery),                                 // 电池图标面板（节点 0）
    MachineHelper.Panel("Modules", modules, "module"),                 // 文字标签 + 凹槽
    MachineHelper.Panel("Input", input, "input"),
    MachineHelper.Panel("Control", MachineryStack.Vertical(start, progress, status), "control"));

item.SetContentWindow(window);
MachineHelper.SetupBatterySlot(battery, item);
```

- 进度条：`new MachineryProgressBar(0f)`（可带 width）→ `SetValue(0..1)`、`SetColor(Color)`、`SetWidth(int)`、`SetFillWidth(bool)`；`value` 为 0..1（`type-MachineryProgressBar.txt`）。
- 进度条放进面板：`MachineHelper.Panel("Control", MachineryStack.Vertical(progress), "control")`。
- 机器内槽位读取：`MachineHelper.GetBodyStorage(machine, i)` / `GetBatterySlot` / `GetModuleInv` / `GetSlot`。
- **mod 能否往“原版机器窗口”里插 widget？**
  - **自建机器**：完全支持（窗口是你构建的）。
  - **原版机器窗口**：文档未提供接口；理论上可 `window.GetPanel("role")` 后向 `MachineryPanelRow` 追加元素（反射到 `MachineryPanelRow`/`MachineryPanel` 的公开成员存在，`[本地实测]`），但未文档化、未验证，属易碎做法；建议改为 Harmony patch 原版机器的 factory 或在自定义窗口里只读展示（`MachineHelper.GetBodyStorage` 读取库存）。
  - 置信度：自建=高；原版注入=中低（未验证，不建议依赖）。

### 7.2 自定义窗口（非机器，例如“生产总览”面板）

文档 L755-803：`CustomUIManager.Window(id, title, layer)` 链式构建；控件 `AddLabel/AddHeader/AddWarning/AddSeparator/AddButton/AddCloseButton/AddIconButton/AddImage/AddToggle/AddSlider/AddInput/AddDropdown/AddProgressBar/AddSpace/AddFlexibleSpace`；布局 `BeginRow/BeginColumn/BeginPanel/BeginGrid/BeginScroll/BeginScrollFlexible/BeginTabs`；窗口 `SetSize/SetPosition/Center/SetDraggable/SetCloseOnEscape/OnClose/Show`；句柄更新 `window.Get(id).SetProgress(0.7f,"70%")`。
- 进度条推荐做法：`AddProgressBar(0.3f, id:"progress")` 建 → 之后 `window.Get("progress").SetProgress(v)` 更新（文档 L768、L788）。
- 层：`LAYER_PAPER`（场景/纸张，最常用）、`LAYER_FRONT`、`LAYER_REAR`、`LAYER_META`（选项/退出菜单）、`LAYER_MENU`（主菜单）、`LAYER_OVERLAY`（跨场景）。
- 场景层窗口随场景销毁 → 在 `OnGameLoaded*` 里重建。
- 置信度：高（文档 + 类型 dump `type-CustomUIManager.txt` / `type-CustomUIWindow.txt` / `type-CustomUIBuilder.txt`）。

---

## 8. 配置与持久化

### 8.1 模组配置（`ModConfig`）—— 全局、跨存档、自动面板

文档 L1343-1398；本地 `ModConfig` 类型 dump（`type-ModConfig.txt`）：

```csharp
ModConfig config = ModHelper.GetConfig(manifest.ID);          // Init 中定义
ConfigEntry<float> speed = config.Define("courier_speed", 1f, "General", () => "Courier speed",
    min: 0.1f, max: 3f, tooltip: () => "Multiplier on courier travel time.");
ConfigEntry<bool> fast = config.Define("fast_delivery", false, "General", () => "Fast delivery");
ConfigEntry<string> theme = config.Define("theme", "Classic", "Look", () => "Theme", choices: new[]{"Classic","Neon"});
ConfigEntry<Difficulty> diff = config.DefineEnum("difficulty", Difficulty.Normal, "Gameplay", () => "Difficulty", requiresRestart: true);
speed.OnChanged += v => Recalculate();                        // 玩家按“应用”/Set/ResetToDefaults 时
float v = speed.Value;
```

- `Define` 重载：`bool`；`int/float`（带 `min/max` → 滑块，无范围 → 文本框）；`string`（带 `choices` → 下拉）；`DefineEnum<T>`。
- 文件：`<persistentDataPath>/ModConfigs/<模组ID>.json`（本机实测存在 `%LocalLow%\...\ModConfigs\`），可读键值对；**跨存档槽共享**；缺失键取默认、越界截断、坏值回退默认；未定义键保留。
- `requiresRestart: true` 只用于启动时读的值；面板有“恢复默认/应用”；只有在 `Init`（已激活）后才可用。
- `ModHook.OnModConfigApplied(modId)` 每次应用触发一次（文档 L1393）。
- 面板入口：主菜单“模组”菜单里模组的齿轮按钮；`ModConfigWindow.BuildEntry/ReadWidget/WriteWidget` 是原版 UI（`[本地实测]` 被 `VanillaMachineAnimations` 用于加自定义配置控件）。
- 置信度：高。

### 8.2 按局持久化（`ModData`）—— 随存档、按 modId 命名空间

文档 L718-754 + 本地 `ModHelper`/`PlayerStore` 反射：

- 存储实现（`[本地实测]`）：`PlayerStore.modData` 是 `Dictionary<string,string>`；`ModHelper.ModDataKey(modId,key)` 生成 `"modId:key"` 形式的键（与任务里“存档中 playerStore.modData 是 modid:key → string”完全吻合）。
- API：`SetModData/GetModData(modId,key[,fallback])`、`SetModDataInt/Float/Bool` + 对应 `Get*`；`HasModData`、`RemoveModData`、`GetModDataKeys`、`ClearModData`。
- 语义（文档）：**按局保存**——每次游戏保存（每晚）写入、载入恢复、新游戏为空；`OnGameLoadedInit` 起可读；主菜单/读档前调用无效并告警；值是字符串，结构化数据自己 JSON 序列化（`JsonUtility`）；禁用模组保留数据；建议只存几 KB。
- 文件型数据（不进存档）：`GetModDataFolder`/`ReadModDataFileText|Bytes`/`WriteModDataFileText|Bytes`/`DeleteModDataFile`/`ListModDataFiles`/`ModFileExists`/`GetModFolder`/`LoadModAssetBundle`——**不需要 `files` 能力**（只接受相对路径；读写别人的模组数据文件夹受限制）。
- 置信度：高（文档 + 本地字段/方法签名）。

### 8.3 持久化选型建议（针对“机器跨天工作”）

| 数据 | 放哪 |
|---|---|
| 机器自身进度/状态/配方 | 物品 `TagState`（随物品保存；样板就是这么做的）——不要塞 ModData |
| 跨机器/全局调度状态（如“上次结算日”、“离线累计”） | `ModData`（`"modId:key"`，随存档；每晚写入） |
| 玩家偏好（开关、倍率） | `ModConfig`（全局，跨存档） |
| 大块日志/导出 | `GetModDataFolder()` 下写文件 |

---

## 9. 文档版本 vs 本地 0.46D：必须注意的差异 ⚠️

**版本口径**：文档仓 main 的 `APIChanges.zh-CN.md` 顶部是 “2026年11月：100-Rev14（1.0.0.14），**测试分支**”；README/ModdingGuide 的 `<GameVersions>` 示例写 `1.0.0`。而本机游戏自报 **0.46D**（`globalgamemanagers`；官方也说明“100-Rev14 之前游戏一直报告 0.46D”）。

**反射比对结果**（本地 0.46D `Assembly-CSharp.dll`，见 `type-ModHelper.txt` / `modhook-events.txt`）：

| 文档中的能力 | 本地 0.46D | 影响 |
|---|---|---|
| `ModHelper.GetGameVersion` / `IsGameVersionAtLeast` / `GameVersionMatches` | **不存在** | 不能按版本分支；manifest 写 `0.46D`（或 `0.46`），别写 `1.0.0.14` |
| `ModHelper.AddEnding` / `TriggerEnding` / `GetEndingIds` / `IsGameOver`、`ModHook.OnGameOver` | **不存在** | 不能做自定义结局 |
| 窗口/显示器控制 `GetMonitors`/`GetWindowClientRect`/`SetWindowClientRect`/`SetWindowClientPosition`/`ReleaseWindow`/`IsWindowControlSupported` | **不存在** | 不能做多屏/窗口移动 |
| `ModHelper.AddDebugPanel` / `OpenDebugPanel` / `RemoveDebugPanel`（F9 自定义面板） | **不存在** | 只能用 `AddDebugFunction/RemoveDebugFunctions`（这两个存在） |
| `ModHelper.LoadSoundSamples` / `IsSoundCompressed`（声音采样/压缩音效） | **不存在** | 只能 `PlaySound*` |
| `ModHelper.AddAfterhourEvent` / `RegisterAfterhourAmbience` / `Expose/Lookup/SendMessage/IsModRunning` / `StartCoroutine/Delay/RunInBackground/RunOnMainThread` | **存在** | 可用（后台工作注意：`threads` 能力自 2026-12-10 拒绝，用这些替代） |
| `ModHelper` 中我们关心的机器/物品/掉落/选项/天赋/难度/夜间地点/手册/配置/ModData API | **全部存在**（仅 `LoadSoundSamples`/`IsSoundCompressed` 等新版缺席） | 本任务能力不受阻 |

**另外两条文档与 0.46D 的口径提醒**：
- 文档说“模组菜单把 `<GameVersions>` 与 `1.0.0.14` 比较、`0.46D` 不着色”；本地实测 `Player.log` 未打印版本比较，创意工坊 mod 普遍写 `0.46D`（16 个中 11 个），说明当前主分支仍按 `0.46D` 对齐。**结论：manifest 写 `0.46D` 最稳**。
- 文档的“能力/扫描器”规则中，`native`/`dynamic-code`/`reflection-external`/`threads` 自 **2026-12-10** 起拒绝；本地版本（11/27 安装）仍带警告接受。**从第一天就按“不使用这四种能力”来写**，避免 12 月后失效。

---

## 10. 未确认清单

| 项 | 状态 | 影响/建议 |
|---|---|---|
| `EmporiumEntry.GetAllItems()` 是否包含容器内物品（`onOneSecondItemFunc` 的覆盖范围） | 未逐行验证（置信度中） | 若要做“每秒全机器推进”，先用 1 台机器实测 |
| `PlayerStore.FindAllItem(true)` 的“true”是否包含容器内物品 | 未逐行验证 | 影响 cycle 回调的覆盖范围；建议实测 |
| `onOneSecondItemFunc` 在暂停/读档/切场景时的行为 | 未验证 | 需要实机测；用幂等推进（按时间差）而非“每次 +1”更稳 |
| 原版机器窗口注入 widget 的可行性/稳定性 | 未验证，未文档化 | 不建议；改为自建机器或只读展示 |
| 文档承诺但 0.46D 缺失的 API 是否有替代 | 部分有（见 §9） | 按 §9 清单写代码；`dotnet build` 会直接报编译错误，等于自动兜底 |
| `GraphUtils.EmporiumTryAdd`/`HopperHelper.TryRouteOverflow` 在 0.46D 是否存在 | 未核对 | 若要让产出走漏斗，先反射确认（`Assembly-CSharp.dll`） |
| `create-mod.bat` 在本机（中文系统、Steam 库在 D:）的交互行为 | 未运行（纪律：不执行下载/脚本） | 可手写等价工程；或主计划批准后运行 |
| `dev.txt` 免 F8/F9 在当前 Steam 正式版是否生效 | 未实机（文档只说 demo/playtest 无） | 需要时先实机确认 |
| 文档中 `1.0.0.14` 与本地 `0.46D` 的精确 build 对应 | 未逐 build 核对（`appmanifest` buildid 26525552，lastupdated≈2026-11-27） | manifest 写 `0.46D` 即可 |

---

## 11. 对本项目（机器持续工作/夜间结算 Mod）的直接建议

1. **走自建机器 + `onCycleEndSlotItemFunc` + `onOneSecondItemFunc` 双通道**：
   - 夜晚：`onCycleEndSlotItemFunc` 里按“离线累计天数”补算（读 `ModData` 里上次结算日）；
   - 白天：`onOneSecondItemFunc` 里按真实秒 + 电力条件推进进度（与夜晚用同一套 tag 状态机，做幂等）。
2. **进度状态全部放 `TagState`**（`MachineProgressHelper` 的 `MACHINE_STATE_TAG`/`MACHINE_PROGRESS_CURRENT_TAG`/`MACHINE_PROGRESS_TARGET_TAG`），保证存档兼容；跨机器/全局数据放 `ModData`（`modId:key`）。
3. **电力**：`MachineHelper.CanPower` 预检 → `PowerHelper.DrawPowerSource` 扣电 → `MachineHelper.OnMachineActioned` 触发模块特效；模块倍率用 `MACHINE_PERFORMANCE_RATIO_INT`。
4. **UI**：机器窗口用 `MachineHelper.CreateMachineryWindow` + `MachineryProgressBar`；总览面板用 `CustomUIManager.Window(...).AddProgressBar(...)`。
5. **不要**用 MelonLoader/EZapi/PSApi；不要用 `native/dynamic-code/reflection-external/threads` 能力；不要 Harmony 改 `PlayerStore.EndNight`（除非必要且接受兼容风险）。
6. 先跑通官方 `LearnerMod`（含 `PurpleBloodSynthesizer`）作为“可编译性 + 机器注册 + 进度”基线，再替换逻辑。
