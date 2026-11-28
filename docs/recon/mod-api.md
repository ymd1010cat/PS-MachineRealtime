# 《深空当铺：可能是偷的》(Probably Stolen) 0.46D 原生 Mod API 侦察报告

> 任务：把游戏内置 ModLoader / Mod API 的**真实签名与最小工程写法**挖清楚，回答"机器持续实时工作 + 进度条"这类 Mod 该照抄什么。
> 产出范围：本文档 + `docs/recon/raw/` 下的原始 Cecil 导出。**不修改游戏与创意工坊目录**。

## 0. 实测环境与证据

| 项 | 值 |
|---|---|
| 游戏 | `D:\SteamLibrary\steamapps\common\Probably Stolen`（Mono / Unity 2021.3.45f2） |
| 主程序集 | `Probably Stolen_Data\Managed\Assembly-CSharp.dll`（4.8 MB） |
| Harmony | `Managed\0Harmony.dll` v2.4.2.0（Assembly-CSharp 直接引用它） |
| 元数据读取 | `Managed\DseCecil.dll`（DseCecil 命名空间，Mono.Cecil 0.11.6 改名） |
| 创意工坊 | `D:\SteamLibrary\steamapps\workshop\content\4348910\<id>\`（16 个已安装） |
| 本地 Mods | `<游戏根>\Mods\`（当前 0 个） |
| 运行日志 | `%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen\Player.log` |
| 存档/配置根 | `%LocalLow%\Questing Goose Studio\Probably Stolen\`（`ModConfigs\`、`ModData\`、`*.es3`） |

证据标记约定：**✅实测** = Cecil 元数据/IL 直接读出；**⚠️推断** = 由 IL 控制流合理推断但未逐行确认；**❓未确认** = 见 §12 清单。

关键证据文件（均在 `docs/recon/raw/`，可用 `read` 查看）：

- `il-loader-discovery.txt` — `ModLoader.LoadModDll / AnyReferencesIMod / IsWellFormed / ContainsBytes` 的 IL
- `il-loader-flow.txt` — `LoadDiscoveredMods / LocalModFolders / WorkshopModFolders / LoadModFromFolder / ValidatePrerequisites / LoadTextures / LoadLocalization`
- `il-loader-manifest.txt` — `ParseManifestCore`（manifest 权威 schema）
- `il-loader-assets.txt` — `Awake / Start / EvaluateTrust / LoadTextures / LoadPaperTextures / ParseCsvValue`
- `il-trust.txt`、`il-config.txt`、`il-config2.txt`、`il-order.txt`、`il-helper-data.txt`、`il-loot.txt`、`il-sounds2.txt`、`il-paperbooks.txt`、`il-progressbar*.txt`
- `il-mod-freeperks.txt` + `mod-freeperks-members.txt` — 最小真实 mod 的完整反例（FreeStartingPerks）
- `members-*.txt` — 附录清单的原始导出（core / ui / misc / customui / configentry / modhelper）

日志锚点（实测 `Player.log`）：

```
[ModLoader] 16 mod(s) enabled
[ModLoader] Found 0 mod folder(s) in D:/SteamLibrary/steamapps/common/Probably Stolen/Probably Stolen_Data\..\Mods
[ModLoader] Found 16 installed Workshop item(s), 0 still downloading
[ModLoader] Loading: VoidStorage.dll
[ModSteamGuard] 85 Steam method(s) and 7 Process.Start overload(s) guarded in 507 ms
[ModLoader]   Harmony: 19 method(s) patched
[ModLoader]   Initialized: 虚空存储 / Void Storage v1.8.17
...
[ModLoader] === 16 mod(s) registered, 16 enabled ===
[ModLoader] 全息交易面板: 2 locale(s), 150 localization entries loaded
```

---

## 1. 结论速览（TL;DR）

1. **不需要 MelonLoader / EZapi**。游戏自带 `ModLoader : MonoBehaviour`，`Awake()` 内完成全部发现/加载/打补丁/初始化（✅ `il-loader-assets.txt` 的 `Awake`）。Mod 就是一个**普通类库 DLL + manifest.xml**，放在 `Mods\<文件夹>\` 或创意工坊目录。
2. **Mod 入口 = `public 类实现 IMod`**，`IMod` 只有 3 个成员：`Init(ModManifest)`、`OnEnable()`、`OnDisable()`（✅ `members-core.txt`）。**没有** CustomAttribute、没有注册文件、类名/命名空间随意。
3. **Loader 的发现规则**：对 manifest `<Assemblies>` 列出的每个 DLL 做 `Assembly.LoadFrom` → `GetTypes().Where(t => typeof(IMod).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)` → 取**第一个** → `Activator.CreateInstance(type)`（因此**必须有无参 public 构造函数**）→ `Init` → `OnEnable`（✅ `LoadModDll` IL）。
4. **Harmony 由 Loader 代管**：Loader 自动 `new Harmony("mod." + manifest.ID)` 并对**该 DLL 的程序集**执行 `PatchAll(assembly)`（✅ IL_0122–013B）。所以你只要在 DLL 里写 `[HarmonyPatch(typeof(目标), "方法")]` + `Prefix/Postfix`，**无需手动 Patch**；也允许自己再 `new Harmony(...)` 手动 patch（真实 mod 有这么做，如 Pen_mod_QoL_Tweaks）。
5. **manifest.xml 必填**：`<ID>`（规则严格）、`<Assemblies>`（≥1 个 `<Assembly>`，相对路径、.dll、不能越出 mod 目录、文件必须存在）、`<Capabilities>`（**元素必须存在**，可为自闭合空元素）。`<Name>/<Author>/<ModVersion>/<Description>/<GameVersions>/<Prerequisites>` 可选。根元素名可以是 `<Manifest>` 或 `<Mod>` 或任意（只读 `XDocument.Root`，✅ `ParseManifestCore`）。
6. **新 Mod 默认不会加载**：`ModLoader.Awake` 只加载 `EnabledMods` 里的 mod，且要通过 `EvaluateTrust` 信任门。全新本地 mod 没有 `ModTrustRecord` → `CompareFiles(null,…)` 返回 `Unknown` → **不加载**，必须在游戏内 Mods 面板里 Review + Approve/Enable（写 `ES3 "modOrder"`，提示 **restart required**）。这是开发闭环最大的坑（✅ `il-trust.txt`、`il-order.txt`）。
7. **资源约定**：`Textures\`（Texture2D）、`Textures\Items\`（Sprite，key 前缀 `Items/`）、`Textures\Paper\`（Sprite+Texture2D）、`Sounds\*.wav/ogg/mp3`、`Localization\<locale>.csv`、`LootTables\*.json`、`Books\*.json`。**这些都在 `Init/OnEnable` 之后才加载**，且 `OnModAssetsLoaded` 事件在音频异步加载完后才发（✅ `LoadModAssets` + `LoadSoundsCoroutine`）。
8. **进度条 UI 有官方控件**：`CustomUIBuilder.AddProgressBar(initial, id)` + `CustomUIElement.SetProgress(normalized, label)` / `CustomUIProgressBar.SetProgress/SetLabel`（✅ `members-customui*.txt`）。`ModUIManager` 只是"游戏自带的 Mod 列表面板"，**不是**给 mod 画 UI 的；mod 画 UI 用 `CustomUIManager` + `CustomUIBuilder`。
9. **机器行为无专用 API**：`ModHelper` 没有"机器"方法；加/改机器行为走 **Harmony 补丁**（真实案例 VanillaMachineAnimations 补 `furnace/evaporator/moisture_farm/water_purifier` 等机器的作业方法）。"持续实时"用 `ModHelper.StartCoroutine(modId, IEnumerator)`（跑在 ModLoader 上、随 mod 停用自动停止）。
10. **持久化两套**：① 存档内键值 `ModHelper.SetModData/GetModData*`（`PlayerStore.ModData()`，只有载入存档后可用，随存档 ES3 保存）；② 每 mod 独立文件夹 `ModHelper.GetModDataFolder(modId)` = `%LocalLow%\...\ModData\<安全id>\`，配 `WriteModDataFileText/Bytes` 等 API（✅ `il-helper-paths.txt`）。

---

## 2. Loader 完整时序（✅ 全部来自 IL）

`ModLoader` 是场景里的 `MonoBehaviour` 单例（`DontDestroyOnLoad`），**所有加载发生在 `Awake()`**，不是 `Start()`：

```
ModLoader.Awake()
├─ Instance 去重 / DontDestroyOnLoad
├─ CollectGameAssemblyNames()                    // 记录"游戏自己的程序集名"，mod 不得同名
├─ AppDomain.AssemblyResolve += ResolveModDependency   // 允许 mod 引用的依赖解析（含前置 mod 的 DLL 名）
├─ ModTrust.EnsureLoaded(); ModTrustList.LoadCache()
├─ LoadModOrder()                                // ES3 key "modOrder" -> EnabledMods + _modOrder
├─ 若启用列表非空且信任列表缓存过期：ModTrustList.TryFetchBlocking(3000)
├─ LoadDiscoveredMods()
│   ├─ LocalModFolders():  <游戏根>\Mods\*（不存在则创建并 return 空）
│   │     每个子目录 = 一个 mod；ParseManifest(目录)；失败则跳过
│   ├─ WorkshopModFolders(): ModWorkshop.GetInstalledItems() -> (workshopId, 目录)
│   │     每个目录 ParseManifest；同时 RequestDetails 拉 workshop 详情
│   ├─ OrderByPrerequisites()                    // 按 <Prerequisites> 拓扑排序
│   └─ 对每个 DiscoveredMod → LoadModFromFolder(folder, manifest, source, workshopId)
│         ├─ 重复 ID 检查（本地副本优先于工坊副本，其余跳过）
│         ├─ IsWellFormed(folder, manifest, source)
│         │    - manifest.Assemblies 的每个相对路径必须存在且不越出 mod 目录
│         │    - 至少一个被列出的 DLL 的**原始字节**里含 "IMod\0"（IModNameBytes = 49 4D 6F 64 00）
│         ├─ 未启用的 mod：登记 LoadedMod(IsEnabled=false)，记 UnlistedDlls 警告，结束
│         ├─ EvaluateTrust()（信任门，见 §4）；不通过 → 登记为"不加载"并结束
│         └─ 对每个 listed DLL → LoadModDll()
│               ├─ 程序集名不得与游戏程序集同名（否则抛异常）
│               ├─ VerifyUnchanged（文件指纹一致性，防加载中途被替换）
│               ├─ ModSteamGuard.Install()（首次把所有 Steamworks 写操作/Process.Start 打上守卫）
│               ├─ Assembly.LoadFrom(dllPath)
│               ├─ GetTypes().Where(t => typeof(IMod).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)
│               │    0 个 → 警告 "No IMod implementation found in X, skipping."（不致命，继续下一个 DLL）
│               │    >1 个 → 警告 "{n} IMod classes (...); only the first will be used."
│               ├─ IMod mod = (IMod)Activator.CreateInstance(firstType)   // public 无参构造
│               ├─ harmony = new Harmony("mod." + manifest.ID)
│               ├─ harmony.PatchAll(dllAssembly)                          // 自动打 HarmonyPatch
│               ├─ Log("[ModLoader]   Harmony: {n} method(s) patched")
│               ├─ mod.Init(manifest)
│               └─ mod.OnEnable()
│                     （异常 → harmony.UnpatchAll(harmonyId)，LoadError 写进 LoadedMod，日志 "Init failed"）
│         最后 new LoadedMod { Instance, Manifest, Assembly, HarmonyInstance, FolderPath, DllPath,
│                              IsEnabled, Source, WorkshopId, ... } 加入 ModLoader.mods
├─ ApplySavedOrder()                             // 按 ES3 "modOrder" 重排
├─ ValidatePrerequisites()                       // 只打警告，不阻止
├─ LoadModAssets()                               // 对每个 IsEnabled 的 mod，按顺序：
│   ├─ LoadTextures(mod)                         // Textures/ 根 + Items/ + Paper/
│   ├─ LoadLocalization(mod)                     // Localization/*.csv
│   ├─ ModLootFile.Load(mod)                     // LootTables/*.json
│   ├─ PaperBookRegistry.LoadMod(mod)            // Books/*.json
│   └─ StartCoroutine(LoadSoundsCoroutine(mod))  // Sounds/ 异步；结束时 FireOnModAssetsLoaded(mod)
├─ LogAudit()                                    // 写 mod-audit.log
└─ StartCoroutine(ModTrustList.Fetch())
```

补充：
- `LoadedMod` 里 `HarmonyInstance` 即使 mod 没有补丁也不为 null（Loader 在 Init 前就创建了）。
- `OnDisable()` 调用点：`ModLoader.StopRunningMod(mod, callOnDisable:true)`（信任列表变化、SteamGuard 触发、`ModSecurityDebug.Stop`）和 `ModLoader.OnApplicationQuit()`（✅ `il-lifecycle-callers.txt`）。
- 多个 DLL 时：只有**含 IMod 实现的那个 DLL** 会被 `PatchAll`；其它被列出的 DLL 会被 `LoadFrom`（供引用）但**其 `[HarmonyPatch]` 不会被自动应用**——补丁类请和 IMod 类放在同一个 DLL。**一个 mod 文件夹里应只有一个 DLL 含 IMod 实现**：IL 显示 `LoadModFromFolder` 对每个 listed DLL 都调 `LoadModDll`，若两个 DLL 都有 IMod 类会各自 `Init/OnEnable` 并生成两条 `LoadedMod`（同一 manifest），属于未定义行为。
- 补丁来源有两种（都实测存在）：① 属性式 `[HarmonyPatch]` 由 loader 的 `PatchAll` 应用（FreeStartingPerks 5 个、VanillaMachineAnimations 14 个，日志里 `Harmony: N method(s) patched` 就是它们）；② 自建 `Harmony` 实例手动 `Patch`（Pen_mod_QoL_Tweaks 的 `PenLabelerAssist.Patches::_harmony`）。

---

## 3. 最小工程（"照抄就能跑"）

### 3.1 目录结构

```
<游戏根>\Mods\MyMachineMod\          ← 文件夹名任意，一个文件夹一个 mod
├─ manifest.xml                      ← 必需（见 §5）
├─ MyMachineMod.dll                  ← 主 DLL（必须在 <Assemblies> 里列出）
├─ Assemblies\Support.dll            ← 可选：辅助 DLL（同样必须列出）
├─ Textures\
│   ├─ sprites.png                   ← Texture2D，key = "sprites"
│   ├─ Items\running.png             ← Sprite，key = "Items/running"
│   └─ Paper\guide.png               ← Sprite+Texture2D，key = "guide" / "Paper/guide"
├─ Sounds\beep.wav                   ← key = "beep"
├─ Localization\en.csv / zh.csv
├─ LootTables\extra.json
├─ Books\guide.json
└─ （运行时由 API 创建）%LocalLow%\...\ModData\MyMachineMod\
```

创意工坊同理（`workshop\content\4348910\<id>\manifest.xml`），上传时把整个文件夹丢进 Workshop。

### 3.2 manifest.xml（最小可用）

```xml
<?xml version="1.0" encoding="utf-8"?>
<Manifest>
  <ID>my.machine_mod</ID>
  <Name>我的机器 Mod / My Machine Mod</Name>
  <Author>you</Author>
  <ModVersion>0.1.0</ModVersion>
  <Description>机器持续工作并显示进度条。</Description>
  <GameVersions>
    <Version>0.46D</Version>
  </GameVersions>
  <Prerequisites />
  <Assemblies>
    <Assembly>MyMachineMod.dll</Assembly>
  </Assemblies>
  <Capabilities />
</Manifest>
```

> `<Capabilities />` 必须存在；用不到任何能力时写空元素。`<Prerequisites />`、`<GameVersions>` 可省，但建议保留（见 §5）。

### 3.3 csproj（编译参考）

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.1</TargetFramework>   <!-- Unity 2021.3 Mono；真实 mod 均引用 netstandard 2.1 -->
    <LangVersion>latest</LangVersion>
    <AssemblyName>MyMachineMod</AssemblyName>
    <EnableDefaultCompileItems>true</EnableDefaultCompileItems>
    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
    <DebugType>none</DebugType>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="Assembly-CSharp">
      <HintPath>D:\SteamLibrary\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\Assembly-CSharp.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="0Harmony">
      <HintPath>D:\SteamLibrary\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\0Harmony.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.CoreModule">
      <HintPath>D:\SteamLibrary\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\UnityEngine.CoreModule.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="UnityEngine.UI">
      <HintPath>D:\SteamLibrary\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\UnityEngine.UI.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <Reference Include="Unity.TextMeshPro">
      <HintPath>D:\SteamLibrary\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\Unity.TextMeshPro.dll</HintPath>
      <Private>false</Private>
    </Reference>
  </ItemGroup>
</Project>
```

**不要**把 `0Harmony.dll` 复制进 mod 文件夹并写进 `<Assemblies>`：Loader 会因其程序集名属于"游戏框架"而直接抛异常（✅ `LoadModDll` 的 `IsGameAssemblyName` 分支，`CollectGameAssemblyNames` 递归遍历 `Managed\` 下的 DLL 名）。同理不要打包 UnityEngine/Assembly-CSharp。

### 3.4 最小 IMod 实现

```csharp
using HarmonyLib;

public sealed class MyMachineMod : IMod          // 必须有无参 public 构造（真实 mod 均声明 public）
{
    public const string Id = "my.machine_mod";     // 与 manifest <ID> 完全一致

    private ModManifest _manifest;
    private ModLog _log;

    public void Init(ModManifest manifest)         // Loader 在 PatchAll 之后调用
    {
        _manifest = manifest;
        _log = new ModLog(manifest);               // new ModLog(ModManifest)
        _log.Log("init " + manifest.Name + " v" + manifest.ModVersion);

        // 配置项（可选）：注册到游戏的 Mod 设置面板
        var cfg = ModConfig.For(Id);
        cfg.Define("enabled", true, "我的机器 Mod",
                   () => ModHelper.GetLocalized(Id, "opt_enabled"),
                   () => ModHelper.GetLocalized(Id, "opt_enabled_tip"));
    }

    public void OnEnable()                         // 紧接 Init 之后调用
    {
        // 注意：ModHook.Instance 的初始化顺序未确认（见 §10.2 / §12），务必判空
        if (ModHook.Instance != null)
            ModHook.Instance.OnGameLoadedNormal += OnGameLoaded;
    }

    public void OnDisable()                        // 停用 mod / 退出游戏时调用
    {
        if (ModHook.Instance != null)
            ModHook.Instance.OnGameLoadedNormal -= OnGameLoaded;
        ModHelper.StopAllCoroutines(Id);           // 清掉本 mod 的所有协程
    }

    private void OnGameLoaded()
    {
        _log.Log("game loaded");
        ModHelper.StartCoroutine(Id, Tick());      // 持续实时工作
    }

    private System.Collections.IEnumerator Tick()
    {
        while (true)
        {
            // ... 读取机器状态、推进进度、刷新进度条 ...
            yield return null;                     // 每帧；也可 WaitForSeconds(0.1f)
        }
    }
}
```

### 3.5 Harmony 补丁（Loader 自动 PatchAll）

`[HarmonyPatch]` 可以打在**类上**（真实 mod 的主流写法，VMA 全部如此）或**方法上**（FreeStartingPerks），签名用 `HarmonyMethod`：

```csharp
using HarmonyLib;

// 真实目标与签名，均来自 VanillaMachineAnimations（0.46D，✅ mod-vma-members.txt）
[HarmonyPatch(typeof(MachineHelper), "OnMachineActioned")]
internal static class MachineCyclePatch
{
    [HarmonyPostfix]
    public static void Postfix(GameItem __0) { /* 机器完成一次动作 */ }
}

[HarmonyPatch(typeof(MachineHelper), "TryDrawCyclePower")]
internal static class FridgeCyclePatch
{
    [HarmonyPostfix]
    public static void Postfix(GameItem __0, bool __result) { /* 返回 false = 本次没耗电/没工作 */ }
}

[HarmonyPatch(typeof(MachineHeatingPlate), "HandleHeating")]
internal static class HeatingPatch
{
    [HarmonyPostfix]
    public static void Postfix(GameSlotInventory __0, int __1, GameItem __2) { /* 加热盘工作 */ }
}

[HarmonyPatch(typeof(SomeMachine), "CanStart")]     // 通用形态示例
internal static class CanStartPatch
{
    [HarmonyPrefix]
    public static bool Prefix(ref bool __result)      // return false 跳过原方法
    {
        __result = true;
        return true;
    }
}
```

参数速查：`__instance`（原对象）、`__0/__1…`（原参数）、`__result`（返回值，Postfix 可改 / Prefix 可设）、`___field`（私有字段）、`ref/out` 用同名参数加 `&`。真实 mod 用到的完整参数写法示例：`Postfix(GameItemElement __instance, List<TreeNodeRender> ___innateSpriteMods, …)`、`Prefix(string __0, string& __1)`、`Postfix(LoadedMod mod, CustomUIWindow ___handle)`。

**每帧/高频钩子（真实 mod 做法）**：VMA 直接补游戏的 `CustomUIManager::Update`、`InputActionManager::Update`、`KeyBindHelper::get_SuppressHotkeys`——这是"每帧干活"最省事的方式；不想依赖这些类型就用 §3.4 的 `ModHelper.StartCoroutine`。

真实反例（FreeStartingPerks，最小 mod 全貌见 `il-mod-freeperks.txt`）：

```
public sealed class FreeStartingPerks : IMod
  field private static const System.String Id = "free_starting_perks"
  field internal static ConfigEntry`1<System.Boolean> FreeSelection
  method public virtual System.Void Init(ModManifest manifest)   // ModConfig.For(Id).Define(...)
  method public virtual System.Void OnEnable()                   // 空
  method public virtual System.Void OnDisable()                  // 空

internal abstract sealed class AllowStartingPerks               // 补丁类 = static class
  [HarmonyLib.HarmonyPatch(NewGamePerksUI, "CanStart")]
  method private static System.Boolean Prefix(System.Boolean& __result)
```

### 3.6 迭代/调试闭环（重要）

1. 编译出 DLL → 放进 `<游戏根>\Mods\<文件夹>\`（或创意工坊目录）→ 确保 `manifest.xml` 的 `<Assemblies>` 写对。
2. 启动游戏 → 打开游戏内 **Mods 面板**（`ModUIManager.OpenPanel`，由游戏 UI 触发）→ 找到你的 mod → **Review/Enable/Approve**（首次会弹能力提示）。
3. `SetModEnabled` 会写 ES3 并置 `RestartRequired=true`，**需要重启游戏**才真正加载（✅ `il-order.txt`）。
4. 之后每次改 DLL：直接在 Mods 面板里禁用再启用（改文件后指纹变化 → 信任门状态会变 `Changed`，需重新 Review/Approve）→ 重启。
5. 本地开发快速通道：Mods 面板里可对某个 mod 开 **developer mode**（`ModTrust.SetDeveloperMode` / `ModLoader.SetDeveloperMode`），该 mod 即使被扫描器拒绝也会加载（✅ `EvaluateTrust` IL：`record.developerMode && source==Local`）。

> 结论：**第一次上线/每次改 DLL 后，必须在游戏内批准并重启**；这是 loader 的安全设计，不是 bug。开发时建议保留一个固定 `<ID>`，避免信任记录失效。

---

## 4. 信任门（Trust Gate）与启用流程

`ModLoader.EvaluateTrust(folder, manifest, source, workshopId, unlistedDlls)` 决定"是否 Load"（✅ `il-loader-assets.txt` 第 128–706 行）：

| 条件 | 结果 |
|---|---|
| `ModTrustList.Check` 命中 block（黑名单） | `TrustState.Blocked`，撤销批准，强制禁用 |
| 指纹哈希在 `ModTrust.Stopped`（曾被 SteamGuard 判定违规） | `TrustState.Stopped` |
| 信任列表暂停（kill switch / paused） | `TrustState.Paused` |
| 工坊 mod 声明了"需官方核验"的能力（files/network 等）且未经核验 | `TrustState.Unknown`，不加载 |
| `ModTrust.Get(id)` 无记录 → `CompareFiles(null,…)` 返回 `Unknown` | **不加载**（等待玩家批准） |
| 记录存在但 `source/workshopId/combinedHash/folderHash` 不一致 → `Updated(3)`/`Changed(4)` | `Changed` 不加载；`Updated` 重新扫描后可能加载 |
| 指纹一致 → `Match(2)` | 直接加载，刷新 folderHash |
| 开发者模式 + 本地 mod | 加载（即使扫描器拒绝） |
| 扫描器 `Refused` / 有未声明能力 / 新能力超出批准范围 | `Changed`，不加载 |

批准入口：`ModLoader.CheckEnable(mod)` → `ModUIManager` 的 Review 流程 → `ModLoader.ApproveAndEnable(mod, check)`（带 `[ModRestricted("loader-target", …)]`，只能由玩家点击触发）。AI/自动化不能替玩家批准（`RequireNoMod` 会在 mod 调用栈里拒绝）。

**ModScanner 会扫描什么**（✅ `members-misc.txt` 的 `ModScanner` flags，VERSION=4）：
`payload-resource`、`opaque-resource`、`stealer-strings`、`opaque-string`、`unpatch-all`、`loader-target`、`bundled-framework`、`unreadable`、`unlisted-reference`、`workshop-publish`、`steam-account`、`payload-file`、`oversized`、`process-start`、`reflection-external`、`native`、`dynamic-code`。

实用避坑：
- 不要在 mod 里打包 `0Harmony.dll` 等框架 DLL（`bundled-framework`）。
- 不要调用 `Harmony.UnpatchAll()` 不带 id（`unpatch-all`）。
- 不要 `Process.Start` / 开浏览器（`process-start`，需 `process` 能力）。
- 不要反射游戏外程序集 / 调原生库（`reflection-external`、`native`，需对应能力）。
- 用 `ModHelper` 的数据文件 API（§6.7）而不是自己 `File.*` 到处写，可减少 `files` 能力判定（真实例：SmartInventoryArrange 往 `ModData/<id>/` 写文件但 manifest 未声明 `files`，仍能加载）。

---

## 5. manifest.xml 完整 Schema（✅ `ParseManifestCore` IL）

根元素：任意名字（`<Manifest>`、`<Mod>` 都被接受；代码只取 `XDocument.Root`）。

| 节点 | 必需 | 解析规则（逐条来自 IL） |
|---|---|---|
| `<ID>` | **是** | `Trim()`；空 → 拒绝；必须通过 `ModLoader.IsValidModId`：长度 1–64、首字符不能是 `.`、字符集仅 `A-Za-z0-9_- .`、且不能是 `.` / `..` |
| `<Name>` | 否 | `Trim()`，默认 `""`（`GetModLabel` 回退到 ID） |
| `<Author>` | 否 | `Trim()`，默认 `""` |
| `<ModVersion>` | 否 | `Trim()`，默认 `""`（只用于日志/UI 显示） |
| `<Description>` | 否 | `Trim()`，默认 `""` |
| `<GameVersions>` | 否 | 子元素 `<Version>` 的 `Value.Trim()`，过滤空串；**Loader 不校验**，仅 UI 用 `VersionMatchesGame` 显示是否匹配 |
| `<Prerequisites>` | 否 | 子元素 `<Mod>` 的 `Value.Trim()`，过滤空串；存 ID 列表 |
| `<Assemblies>` | **是** | 必须有 ≥1 个 `<Assembly>`；每个值：以 `.dll` 结尾、非绝对路径、不含 `..`；去重；`IsWellFormed` 再校验"文件存在且不越出 mod 目录"；缺失/为空 → 拒绝 |
| `<Capabilities>` | **是**（可为空） | 子元素 `<Capability>`，`Distinct`；每个值必须在 `ModCapability.All` 中，否则拒绝（错误信息会列出所有合法值） |

解析失败不会抛异常：`ParseManifestCore` 返回 null 并把原因写进 `problem`（日志 `[ModLoader] <原因>, skipping folder.` 或 `skipping.`）。常见拒绝日志：

- `No manifest.xml found in ...`
- `manifest.xml in ... is missing a required <ID> element`
- `manifest.xml in ... has an invalid <ID> '...' (letters, digits, '_', '-' and '.', not starting with '.', at most 64 characters)`
- `manifest.xml of '...' has no <Assemblies> element ...`
- `manifest.xml of '...' lists no <Assembly> under <Assemblies>`
- `manifest.xml of '...' lists an invalid assembly path '...' (relative .dll paths inside the mod folder only)`
- `manifest.xml of '...' has no <Capabilities> element (write <Capabilities/> when the mod needs none)`
- `manifest.xml of '...' declares an unknown capability '...' (known: ...)`

### 5.1 Capability 枚举（`ModCapability`，✅ 常量 + DisplayName IL）

值是小写字符串（写进 manifest 的 `<Capability>` 文本）：

| 值 | 玩家可见说明（英文原文） | 备注 |
|---|---|---|
| `files` | Read and write files anywhere on this computer | 扫描器会检测未声明的文件访问 |
| `network` | Access the internet | 工坊 mod 需官方核验 |
| `process` | Open web links in your browser | 实际对应 `process-start`/URL 打开 |
| `dynamic-code` | Load or generate code at runtime | |
| `native` | Call native system libraries | |
| `reflection-external` | Reach into system and engine internals through reflection | |
| `steam` | Use Steam features with your account (achievements, friends, overlay) | 真实例：`hagicode_stonlen7_outing_picker` 声明了 `steam` |
| `steam-auth` | Prove that you own the game to this mod's online service | 配 `ModHelper.RequestSteamAuthTicket` |
| `threads` | Keep running code in the background, even after the game switches the mod off | 配 `ModHelper.RunInBackground` |

另有 `ModCapability.All`、`Unscannable`、`Retiring` 三个数组、`RiskOf(capability) → ModCapability/Risk {Low, Medium, High, Severe}`（RiskOf 具体映射见 §12 未确认）。

### 5.2 Prerequisites 的真实语义

- 只影响**加载顺序**（`OrderByPrerequisites` 拓扑排序）和**程序集名解析**（`PrerequisiteAssemblyNames` 把前置 mod 的 DLL 名加入 `ListedAssemblyNames`，`ResolveModDependency` 在解析依赖程序集时按名字找已加载的前置 mod 目录）。
- `ValidatePrerequisites` 发现前置未加载/未启用时**只打警告**，不会阻止本 mod 加载（✅ `il-loader-flow.txt`：`"[ModLoader] '{Name}' requires '{id}' which is not loaded/enabled."`）。
- 想"软依赖"：manifest 写 `<Prerequisites><Mod>other.mod.id</Mod></Prerequisites>`，代码里用 `ModHelper.Lookup<T>(otherId, key)` / `ModReflect` 等做存在性判断。

---

## 6. 资源、内容与数据约定（✅ 加载器 IL）

### 6.1 Textures / Sprites

`LoadTextures(mod)` 依次处理：

| 目录 | 产物 | key |
|---|---|---|
| `Textures\`（根，不递归） | `LoadedMod.Textures`（`Texture2D`） | 文件名去扩展名 |
| `Textures\Items\` | `LoadedMod.Sprites`（`Sprite`，`FilterMode.Point`+`WrapMode.Clamp`，像素风） | `"Items/" + 文件名去扩展名` |
| `Textures\Paper\` | `LoadedMod.PaperSprites`（`Sprite`，线性过滤）**且** `Textures["Paper/"+name]` | 文件名去扩展名 / `"Paper/"+name` |

只支持 `*.png`、`*.jpg`（根目录与 Items 相同；Paper 只 png/jpg）。加载在 `Init/OnEnable` **之后**（`LoadModAssets`）。

取图方式：
- 直接：`ModLoader.Mods.Find(m => m.Manifest.ID == Id).Sprites["Items/running"]`、`.Textures["sprite"]`。
- UI 辅助：`CustomUIManager.Instance.GetModSprite(modId, key)`（先找 `Sprites` 再找 `PaperSprites`），或 `GetSprite("modId:key")`（含冒号即当 mod 资源解析）；`CustomUIBuilder.AddImage("modId:Items/running")` 内部即走 `GetSprite`。
- 注意：`Textures\` 根目录只产生 **Texture2D**，`GetModSprite` 不返回它；要 Sprite 请放 `Items/`（或自己在运行时用 `Sprite.Create`）。

### 6.2 Sounds

`Sounds\*.wav|*.ogg|*.mp3` → `UnityWebRequestMultimedia.GetAudioClip("file://…")` 异步加载 → `LoadedMod.Sounds[文件名]` + `AudioDirectory.RegisterModClip("modId:key", clip)`（✅ `il-sounds2.txt`）。播放：`ModHelper.PlaySound(modId, soundKey)`（内部 `AudioManager.Instance.Play(GetSoundIdentifier(modId, key))`，标识符 = `"modId:key"`），另有 `PlaySound2/PlaySound3`。音频最后加载完时对每个 mod 触发 `ModHook.OnModAssetsLoaded(mod)`。

### 6.3 Localization/*.csv

- 文件名（去扩展名）= locale code（`en.csv`、`zh.csv`、`de.csv`…；运行时取 `LocalizationSettings.SelectedLocale.Identifier.Code`）。
- 格式：**无表头**；每行 `key,value`，以**第一个逗号**分割。
  - 空行、以 `#` 开头（`TrimStart()` 后）的行跳过。
  - key 为逗号前 `Trim()`；空 key 警告并跳过。
  - value = `ParseCsvValue`：`Trim()`；若整体以 `"` 开头且结尾，去掉首尾引号并把 `""` 还原成 `"`；最后把字面量 `\n` 替换成换行。
- 读取时机：`LoadModAssets`（Init 之后）。因此 **`Init` 里调用 `GetLocalized` 只会拿到 key**；配置项 label/tooltip 用 `Func<string>` 惰性求值就是为了等到之后。
- 查找顺序：当前 locale → `en` → 找不到返回 key 本身（每个 key 只警告一次，✅ `GetLocalized` IL）。
- 示例（真实 `FreeStartingPerks\Localization\en.csv`）：

  ```csv
  free_selection,Show perks as free and unlimited
  free_selection_tip,"When enabled, starting perks display no point cost and do not count toward the limit. …"
  ```

  调用：`ModHelper.GetLocalized("free_starting_perks", "free_selection")`。

### 6.4 LootTables/*.json（内容包，自动加载）

`ModLootFile.Load(mod)` 读 `LootTables\*.json`（按文件名大小写不敏感排序），`UnityEngine.JsonUtility.FromJson<ModLootFileJson>`，然后 `LootRegistry.RegisterTable/RegisterGroup/ClearTable/AddEntry/…`（带 modId 归属）。数据结构（✅ `members-misc.txt`）：

```jsonc
{
  "tables": [ { "id": "my_table", "entries": [ { "id": "item_id", "weight": 1.0 } ] } ],
  "groups": [ { "id": "my_group", "entries": [ { "id": "table_or_item", "weight": 1.0 } ] } ],
  "patches": [ {
      "table": "vanilla_table_id",   // 与 group 二选一，必须恰好一个
      "group": "",
      "clear": false,
      "add": [ { "id": "item_id", "weight": 2.0 } ],
      "remove": [ "item_id" ],
      "setWeight": [ { "id": "item_id", "weight": 0.5 } ]
  } ]
}
```

`id` 为空的 table/group 被跳过并警告；patch 的 `table`/`group` 必须恰好一个；JSON 解析失败只跳过该文件。加载后 `LootRegistry.OnVanillaLoaded` 会触发 `ModHook.OnLootTablesLoaded`；每次 roll 触发 `ModHook.OnLootRolled(LootRollContext)`。

### 6.5 Books/*.json（PaperBook，自动加载）

`PaperBookRegistry.LoadMod(mod)` 读 `Books\*.json`（`PaperBookRegistry.BooksFolder = mod.FolderPath + "Books"`），解析成 `PaperBookData` 并注册；打开时触发 `ModHook.OnPaperOpened(bookId, PaperUI)`。也可以代码注册：`ModHelper.RegisterPaperBook(modId, ModHelper.ParsePaperBook(json))`、`ModHelper.OpenPaper(modId, bookId)`、`ModHelper.CreatePaper(...)`、`ModHelper.SpawnPaperItem(...)`。

### 6.6 AssetBundle

`ModHelper.LoadModAssetBundle(modId, relativePath)` 从**本 mod 文件夹**加载 AssetBundle（相对路径，越界会抛错）。需要自己管理 `AssetBundle` 生命周期（API 只负责 Load）。

### 6.7 数据持久化（两套，别混）

**A. 存档内键值（per-save，随存档 ES3 保存）**

```
ModHelper.SetModData    (modId, key, string)      GetModData (modId,key,fallback="")
ModHelper.SetModDataInt / GetModDataInt
ModHelper.SetModDataFloat / GetModDataFloat
ModHelper.SetModDataBool / GetModDataBool
ModHelper.HasModData / RemoveModData / GetModDataKeys / ClearModData
```

实现：`PlayerStore.Instance.ModData()` 这个 `Dictionary<string,string>`，key = `"modId:key"`。**只有载入一个存档后才可用**，否则 `[ModHelper] Mod data is only available while a run is loaded`（✅ `il-helper-data.txt`）。适合"本局进度/已见过的状态"。

**B. mod 专属文件夹（跨存档/跨局的文件）**

```
ModHelper.GetModFolder(modId)            // = LoadedMod.FolderPath（mod 安装目录，只读用）
ModHelper.GetModDataFolder(modId)        // = persistentDataPath/ModData/<SafeFolderName(id)>/，自动创建
ModHelper.ModFileExists(modId, rel)      // 读 mod 安装目录内的文件（只读）
ModHelper.ReadModFileBytes / ReadModFileText
ModHelper.ModDataFileExists / ReadModDataFileBytes / ReadModDataFileText
ModHelper.WriteModDataFileBytes / WriteModDataFileText
ModHelper.DeleteModDataFile / ListModDataFiles
```

- 路径实测：`C:\Users\<user>\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\smart_inventory_arrange\...`（`SafeFolderName` 把非法文件名字符与 `.` 换成 `_`）。
- **写操作做了 caller 校验**（`RequireOwnDataFolder` → `ModLoader.CallingModId()` 栈回溯），只能写自己的文件夹；`relativePath` 经 `RequireInside` 防目录穿越（✅ `il-helper-paths.txt`）。
- 建议：进度条/机器状态这类"局内实时"用 A；需要缓存、日志、导出、跨局设置的用 B。

---

## 7. 配置项与玩家设置界面

### 7.1 ModConfig（mod 自己的设置面板）

```csharp
var cfg = ModConfig.For(Id);                          // ID 必须合法（同 manifest 规则）
ConfigEntry<bool>  e1 = cfg.Define("enabled", true, "My Machine Mod", () => Text("opt_on"), () => Text("opt_on_tip"));
ConfigEntry<int>   e2 = cfg.Define("interval_ms", 100, "My Machine Mod", () => Text("opt_int"), 50, 2000, () => Text("opt_int_tip"));
ConfigEntry<float> e3 = cfg.Define("speed", 1f, "My Machine Mod", () => Text("opt_speed"), 0.1f, 5f);
ConfigEntry<string>e4 = cfg.Define("mode", "auto", "My Machine Mod", () => Text("opt_mode"), new[]{"auto","always"}, () => Text("opt_mode_tip"), true);
ConfigEntry<MyEnum> e5 = cfg.DefineEnum("plan", MyEnum.A, "My Machine Mod", () => Text("opt_plan"));
```

- 泛型重载签名见附录 `ModConfig` / `ConfigEntry<T>`；`section` 是字符串（面板里的分组标题，真实 mod 直接用 mod 名）。
- `label` / `tooltip` 是 `Func<string>`（惰性本地化）。
- 数据读写：`entry.Value`（get/set）、`entry.Set(v)`、`entry.Reset()`、`event OnChanged`；`cfg.Save()`、`cfg.ResetToDefaults()`。
- 文件：`Application.persistentDataPath/ModConfigs/<modId>.json`，格式（`JsonUtility`，pretty）：

  ```jsonc
  { "entries": [ { "key": "enabled", "value": "true" }, { "key": "speed", "value": "1" } ] }
  ```

  实测存在：`%LocalLow%\...\ModConfigs\chezhou.cheat-menu.json`、`smart_inventory_arrange.json`。
- 玩家入口：游戏内 **Mods 面板** → 选中 mod → 齿轮 → `ModConfigWindow.Open(loadedMod)`（`public static CustomUIWindow Open(LoadedMod mod)`，窗口 id `"mod_config:" + modId`，`Style.Meta`，需要 `config.HasEntries`）。点 Apply → `ModConfig.Save()` → `ModHook.OnModConfigApplied(modId)`（✅ `il-configwindow.txt`）。
- 想给设置面板加**自定义控件**（如快捷键捕获、动画预览）：真实 mod 的做法是用 Harmony 补 `ModConfigWindow` 的 `BuildEntry / ReadWidget / WriteWidget`（VMA 的 `AppearanceShortcut*Patch`，`Prefix(CustomUIBuilder __0, ConfigEntry __2)`、`Prefix(CustomUIElement __1, object& __result)` 等），这也是允许的——API 没有开放"自定义 ConfigEntry 类型"。（✅ `mod-vma-members.txt`）

### 7.2 注册进"游戏设置"页（不是 mod 面板）

```csharp
ModHelper.AddGameOptionSection(Id, "gameplay", () => Text("sec_title"));   // 也可用内置 section
ModHelper.AddGameOptionToggle(Id, "gameplay", "on", () => Text("opt_on"),
    () => e1.Value, v => e1.Set(v), () => Text("opt_on_tip"));
ModHelper.AddGameOptionSlider(Id, "gameplay", "speed", () => Text("opt_speed"),
    () => e3.Value, v => e3.Set(v), 0.1f, 5f);
ModHelper.AddGameOptionDropdown(Id, "gameplay", "mode", () => Text("opt_mode"),
    () => new List<string>{"auto","always"}, () => 0, i => { });
ModHelper.AddGameOptionKeyBind(Id, "gameplay", "hotkey", () => Text("opt_key"),
    () => KeyCode.F7, k => { });
ModHelper.RemoveGameOption(Id, "on");
ModHelper.RemoveGameOptions(Id);
```

- ID 命名：`ModHelper.GameOptionId(modId, optionId) = modId + ":" + optionId`；section 若是原版 section（`gameplay`/`audio`/`display`/`dialogue`/`keybind`，常量 `OPTION_SECTION_*`）则原样使用，否则变成 `modId + ":sectionId"`（✅ `il-gameoption.txt`）。
- 这些函数只是把 get/set 委托注册进 `GameOptionRegistry`，**不会自动持久化**；要保存请让 get/set 读写你的 `ConfigEntry`。

### 7.3 调试控制台

```csharp
ModHelper.AddDebugFunction(Id, ModHelper.DEBUG_CATEGORY_MODDING, "spawn furnace", () => ModHelper.SpawnItem("furnace"));
ModHelper.RemoveDebugFunctions(Id);
```

分类常量：`Store/Command/Spawn/Special/Modding/Marketing`。控制台是 QFSW Quantum Console（`QuantumConsole.Instance`），`ModLoader.Start()` 会在有 mod 时激活它。

---

## 8. UI 工具箱与进度条（重点）

### 8.1 三个 UI 层次，别搞混

| 类型 | 用途 | 能否给 mod 画内容 |
|---|---|---|
| `ModUIManager` | 游戏自带的 **Mod 管理面板**（开关/排序/信任/预览图） | ❌ 不是通用 UI 库；不要拿来画自己的进度条 |
| `ModConfigWindow` | **mod 设置对话框**（由 Mods 面板齿轮打开），内部用 CustomUI 构建 | ⚠️ 只能通过 `Open(LoadedMod)` 打开自己已注册的配置 |
| `CustomUIManager` + `CustomUIBuilder` + `CustomUIWindow` + `CustomUIElement` | 游戏通用 UI 构建器（真实 mod 全在用） | ✅ **进度条/按钮/滑条/文本都用这个** |

### 8.2 CustomUIManager（✅ `members-customui2.txt`）

```csharp
public class CustomUIManager : MonoBehaviour
{
    public static CustomUIManager Instance { get; private set; }

    // 快捷构建（layerId 缺省 "overlay"）
    public static CustomUIBuilder Window(string id, string title = "", string layerId = "overlay");
    public CustomUIBuilder CreateWindow(string id, string title = "", string layerId = "overlay",
                                        GameObject windowPrefabOverride = null, Style style = Style.Auto);
    public CustomUIWindow GetWindow(string id);
    public CustomUIElement GetElement(string windowId, string elementId);
    public bool IsOpen(string id);  public void CloseWindow(string id);  public void CloseAllWindows();

    public Sprite GetSprite(string key);
    public Sprite GetModSprite(string modId, string spriteKey);
    public Sprite GetModSprite(string modId, string spriteKey, bool quiet);

    public enum Style { Auto = 0, Game = 1, Meta = 2, Machinery = 3 }
    public enum ElementKind { Label=0, Button=1, CloseButton=2, Image=3, Toggle=4, Slider=5,
                              Input=6, Dropdown=7, ProgressBar=8, ScrollView=9, Header=10,
                              Warning=11, Separator=12, Panel=13 }

    public const string LAYER_FRONT="front", LAYER_PAPER="paper", LAYER_REAR="rear",
                        LAYER_META="meta", LAYER_MENU="menu", LAYER_OVERLAY="overlay";
}
```

> `GetSprite` 支持 `"modId:key"` 语法：含冒号时按 `GetModSprite` 解析（✅ `il-getsprite.txt`）。

### 8.3 CustomUIBuilder：进度条就在这里

```csharp
public class CustomUIBuilder
{
    public CustomUIBuilder SetSize(float width, float height);
    public CustomUIBuilder SetPosition(Vector2 anchoredPosition);
    public CustomUIBuilder Center();
    public CustomUIBuilder OnClose(Action callback);
    public CustomUIBuilder SetCloseOnEscape(bool value = true);
    public CustomUIBuilder SetDraggable(bool draggable);
    public CustomUIWindow Show();
    public CustomUIWindow GetWindow();
    public CustomUIBuilder UseMetaPrefabs(bool meta = true);
    public CustomUIBuilder UseMachineryStyle(bool machinery = true);

    public CustomUIBuilder AddLabel(string text, string id = "");
    public CustomUIBuilder AddHeader(string text, string id = "");
    public CustomUIBuilder AddWarning(string text, string id = "");
    public CustomUIBuilder AddSeparator(string id = "", int verticalPadding = 0);
    public CustomUIBuilder AddButton(string text, Action onClick, string id = "");
    public CustomUIBuilder AddCloseButton(Action onClick, string id = "");
    public CustomUIBuilder AddIconButton(Sprite sprite, float size, Action onClick,
                                         Sprite highlightSprite = null, string id = "");
    public CustomUIBuilder AddImage(Sprite sprite, float width = -1, float height = -1, string id = "");
    public CustomUIBuilder AddImage(string spriteKey, float width = -1, float height = -1, string id = "");
    public CustomUIBuilder AddToggle(string label, bool initial, Action<bool> onChanged = null, string id = "");
    public CustomUIBuilder AddSlider(float min, float max, float initial, Action<float> onChanged = null,
                                     bool wholeNumbers = false, string id = "");
    public CustomUIBuilder AddInput(string placeholder, string initial = "", Action<string> onChanged = null,
                                    string id = "", Action<string> onTyping = null);
    public CustomUIBuilder AddDropdown(IList<string> options, int initialIndex = 0,
                                       Action<int> onChanged = null, string id = "");
    public CustomUIBuilder AddProgressBar(float initial = 0, string id = "");   // ← ElementKind.ProgressBar
    public CustomUIBuilder AddSpace(float pixels);
    public CustomUIBuilder AddFlexibleSpace();
    public CustomUIBuilder WithTooltip(string tooltipText);

    public CustomUIBuilder BeginRow(float spacing = 4, TextAnchor alignment = 0);
    public CustomUIBuilder BeginColumn(float spacing = 4, TextAnchor alignment = 0);
    public CustomUIBuilder BeginPanel(float width = -1, float height = -1, TextAnchor alignment = (TextAnchor)4,
                                      float padding = 8, float spacing = 4, string id = "");
    public CustomUIBuilder BeginGrid(int columns, float cellWidth, float cellHeight, float spacing = 4);
    public CustomUIBuilder BeginScroll(float height);
    public CustomUIBuilder BeginScrollFlexible(float minHeight = 0);
    public CustomUIBuilder BeginTabs(float spacing = 4);
    public CustomUIBuilder BeginTab(string tabName);
    public CustomUIBuilder End();
    public CustomUIBuilder EndTabs();
    public CustomUIElement Last { get; private set; }
}
```

进度元素：

```csharp
public class CustomUIElement
{
    public CustomUIElement SetProgress(float normalized, string labelText = "");  // 0..1
    public CustomUIElement SetText(string value);       public string GetText();
    public CustomUIElement SetVisible(bool visible);    public CustomUIElement SetInteractable(bool interactable);
    public CustomUIElement SetFloat(float value, bool notify = false);
    public CustomUIElement SetFixedWidth(float width);
    public CustomUIElement SetTooltip(string tooltipText);
    ...
}

public class CustomUIProgressBar : MonoBehaviour
{
    public UnityEngine.UI.Image fillImage;
    public TMPro.TextMeshProUGUI label;                 // 可选文本，如 "45%"
    public void SetProgress(float normalized);
    public void SetLabel(string text);
}
```

### 8.4 可直接照抄的进度条窗口

```csharp
private CustomUIWindow _win;
private CustomUIElement _bar;

private void OpenProgressWindow()
{
    if (CustomUIManager.Instance == null) return;                  // 场景里没有就放弃

    var b = CustomUIManager.Window("my.machine_mod.progress", "机器进度", "overlay");
    b.SetSize(420f, 140f).Center().SetDraggable(true).SetCloseOnEscape(true);
    b.AddHeader("运行中的机器");
    b.AddLabel("—", "caption");
    b.AddProgressBar(0f, "bar");                                   // id = "bar"
    _win = b.Show();                                               // 显示并拿到窗口句柄
    _bar = _win.Get("bar");                                        // 之后用 id 取元素
}

private void RefreshProgress(float normalized, string caption)
{
    if (_win == null || !_win.IsAlive) return;
    _bar.SetProgress(Mathf.Clamp01(normalized), $"{normalized:P0}");   // 元素级
    _win.Get("caption")?.SetText(caption);
}

private void CloseProgressWindow()
{
    if (_win != null && _win.IsAlive) _win.Close();
    _win = null; _bar = null;
}
```

驱动刷新（二选一）：

```csharp
// A. 协程（推荐；跑在 ModLoader 上，mod 停用自动停）
ModHelper.StartCoroutine(Id, ProgressLoop());

private IEnumerator ProgressLoop()
{
    while (_win != null && _win.IsAlive)
    {
        RefreshProgress(ComputeProgress(), "熔炉");
        yield return null;              // 每帧；或 yield return new WaitForSeconds(0.1f);
    }
}

// B. Harmony 补丁：在游戏高频方法后刷新
[HarmonyPatch(typeof(SomeMachineUI), "Update")]
internal static class BarRefreshPatch
{
    [HarmonyPostfix] public static void Postfix() => RefreshStatic();
}
```

> 直接调 `CustomUIProgressBar.SetProgress` 或 `CustomUIElement.SetProgress` 都可以；后者更安全（元素被关掉时会 `Warn` 而不抛异常，✅ `il-progressbar2.txt`）。

---

## 9. 机器行为的挂钩入口（结合机器侦察）

**结论：`ModHelper` / `IMod` 里没有任何"机器"API**（完整成员见附录；只有物品/金钱/掉落/时间段/难度/纸页等）。做"新增/改写机器行为"只有一条正路：**Harmony 补丁游戏内部机器类型**。

现有证据（真实 mod）：

- `VanillaMachineAnimations` 用 `[HarmonyPatch]` 补 `furnace / evaporator / moisture_farm / water_purifier / fridge` 等机器的周期/加热/UI 方法（见 `docs/recon/raw/96-mod-vma-patch-il.txt` 与 `modusage-vma.txt`），并用 `CustomUIManager` 做设置窗口。
- **已实测可直接照抄的机器/高频补丁目标**（0.46D，`mod-vma-members.txt`）：
  - `MachineHelper.OnMachineActioned` → `Postfix(GameItem __0)`：机器完成一次动作/循环
  - `MachineHelper.TryDrawCyclePower` → `Postfix(GameItem __0, bool __result)`：本帧机器是否耗电/工作
  - `MachineHeatingPlate.HandleHeating` → `Postfix(GameSlotInventory __0, int __1, GameItem __2)`：加热盘
  - `CustomUIManager.Update`、`InputActionManager.Update` → `Postfix()`：**每帧钩子**（VMA 用它做连续刷新）
  - `GameItemElement.HandleInnateModSprite` / `ValidateSelectLocked` → 物品图标/选择锁
- 机器内部类型/方法/进度字段的完整清单在机器侦察的产出里（`docs/recon/raw/10-machinery-types.txt`、`61-il-machineprogresshelper.txt`、`62-il-machinehelper.txt`、`105-il-realtime-machines.txt`、`90-mono-update-machinery-callees.txt`；对应主文档以机器侦察员产出为准）。

推荐组合（"机器持续实时工作 + 进度条"）：

| 需求 | 做法 |
|---|---|
| 让机器"持续工作" | ① 改原版机器的判定条件/产出逻辑 → Harmony `Prefix/Postfix` 补机器方法；② 新增自己的机器 → 用 `ModItemDirectory`/`ModHook.OnModItemDirectoryInit` 注册物品并在其行为方法里驱动；③ 需要每帧推进 → `ModHelper.StartCoroutine(Id, Loop())` 或补游戏 `Update` 链上的高频方法 |
| 读取机器进度 | 反射/直接访问机器实例的进度字段；跨程序集私有成员可用 `ModReflect.Get/Call`（见 §10.3），或在 Harmony 参数里拿 `__instance` 直接访问 |
| 显示进度条 | `CustomUIManager.Window(...).AddProgressBar(...)` + `CustomUIElement.SetProgress(n, label)`（§8.4） |
| 机器停用/重载时清理 | `IMod.OnDisable()` + `ModHelper.StopAllCoroutines(Id)`；事件里 `-=` |
| 让进度条在关掉 UI 后继续算 | 进度数据由机器状态决定（补丁/协程算），UI 只是显示；UI 关闭后停止刷新即可 |

Harmony 参数速查（0Harmony 2.4.2，真实 mod 已用 `__result/__0/___frame` 等）：

```
__instance / __0,__1…   原方法 this / 参数
__result                返回值（Postfix 可改；Prefix 可设后 return false）
___field                私有字段（三下划线）
ref/out 参数            同名参数 + &（如 Prefix(ref bool __result)）
```

> 每个 mod 的补丁由 loader 用 `Harmony("mod."+ID)` 统一 `PatchAll`；不要在 `OnDisable` 里调用无参 `Harmony.UnpatchAll()`（会被扫描器标 `unpatch-all`，且会误伤别的 mod）。要撤销自己的补丁用 `LoadedMod.HarmonyInstance.UnpatchSelf()` 或 `UnpatchAll("mod." + Id)`。

---

## 10. 其它 API 速查

### 10.1 ModHelper 能力总表（完整签名见附录）

按用途分组（全部 `public static`）：

- **物品/金钱**：`AddCredit(int, bool playSound=true)`、`SpawnItem(id)`、`SetItemOwnerShip`、`MoveItemToFrontCounter/BackCounter/Inventory/Trash/DisplayCase/Afterhours`、`SetSource(item, modId, modName)`、`SetClientSource(client, modId)`
- **本地化/音频**：`GetCurrentLocale()`、`GetLocalized(modId,key,args)`、`GetSoundIdentifier`、`PlaySound/2/3`
- **调试**：`AddDebugFunction`、`RemoveDebugFunctions`
- **配置/设置**：`GetConfig(modId)`、`GameOptionId`、`AddGameOptionSection/Toggle/Slider/Dropdown/KeyBind`、`RemoveGameOption(s)`
- **掉落**：`RegisterLootTable/Group`、`Add/Remove/Set/SetLootWeight…`、`RollLootTable/Group`、`SpawnFromLootTable/Group`
- **网络升级**：`AddNetworkUpgrade`、`SetNetworkTabLabel`、`IsNetworkUpgradeUnlocked`、`GetNetworkUpgrade`、`Open/CloseWildNetwork`
- **开局**：`AddStartingScenario`、`GetStartingScenarioId`、`AddStartingPerk`、`GetStartingPerkIds`、`Open/CloseNewGamePerks`、`Open/CloseNewGameSpecialization`
- **难度**：`AddDifficulty`、`ModifyDifficulty`、`GetDifficultyId/Rules`、`IsDifficultyAtLeast`
- **鉴定**：`AddAppraisalItem`、`GetAppraiserRank`
- **时段外出**：`AddAfterhourLocation`（带 `buildPanel: Action<CustomUIBuilder>` 回调，可直接挂进度条）、`AddAfterhourEvent`、`AfterhourEffect`、`Start/EndAfterhourEvent`、`GetAfterhourCounter/SetAfterhourCounter`、`ReturnFromAfterhour`
- **纸页**：`RegisterPaperBook/ParsePaperBook/OpenPaper/CreatePaper/SpawnPaperItem/GetPaperBookIds`
- **数据**：§6.7；**协程/线程**：`StartCoroutine/StopCoroutine/StopAllCoroutines/Delay/RunInBackground/RunOnMainThread`
- **跨 mod 服务**：`Expose(modId,key,service)`、`Lookup<T>(modId,key)`、`OnMessage/OffMessage/SendMessage`、`IsModRunning(modId)`
- **文件**：§6.7；**Steam**：`RequestSteamAuthTicket(serverIdentity, cb)`、`CancelSteamAuthTicket`

### 10.2 ModHook 事件表（40 个，✅ `members-customui2.txt`）

`ModHook.Instance`（`MonoBehaviour` 单例）上的 `event`，用 `+=` 订阅：

```
OnModItemDirectoryInit(ModItemDirectory)              // 物品目录初始化（注册 mod 物品的钩子）
OnGenerateCustomerVeryEarly/Early/Normal/Late/VeryLate(StoreClientManager)
OnGameLoadedInit/Early/Normal/Late
OnShutterOpenedEarly/Late, OnShutterClosedEarly/Late
OnGoingSleepEarly/Late, OnWakingUpEarly/Late
OnLeavingStoreEarly/Late, OnReturningStoreEarly/Late
OnHandlingNightlyServicesEarly/Late
OnPlaceInventorInventoryItemEarly/Late(List<GameItem>)
OnCreateTooltipEarly/Late(RichTextBuilder, GameItem)
OnCreateDevTooltipEarly/Late(RichTextBuilder, GameItem)
OnModAssetsLoaded(LoadedMod)                          // 本 mod 纹理/本地化/掉落/书/音频加载完
OnModConfigApplied(string modId)                      // 设置面板点 Apply 之后
OnLootTablesLoaded, OnLootRolled(LootRollContext)
OnPaperOpened(string bookId, PaperUI)
OnNetworkUpgradeUnlocked(string), OnNewGameStarted(string), OnDifficultyApplied(string)
OnAfterhourArrive/Leave Early/Late(string), OnAfterhourEventStarted/Ended(string,string)
```

> ⚠️ `ModHook.Instance` 的初始化顺序与 `ModLoader.Awake` 的相对先后**未确认**（两个都是场景 MonoBehaviour）。订阅前判空，或在 `OnEnable` 里延迟一帧再订阅。

### 10.3 ModReflect（给 mod 的受限反射门面）

`ModReflect.FindType / Types(modId) / Get<T> / GetStatic<T> / Set / SetStatic / Call / CallStatic / New / Method<TDelegate> / StaticMethod<TDelegate> / Target(...) / Describe()`。

- 只允许访问游戏程序集 + 白名单引擎类型；对 Easy Save 等"原始文件工具"会抛 `ModReflectAccessException` 并提示改用 `ModHelper.SetModData` 或 ModData 文件 API（✅ `il-moddata-callers.txt`）。
- 适合访问机器的私有字段/方法而不必加程序集引用；但**过度反射可能被扫描器标 `reflection-external`**，优先直接引用。

### 10.4 ModLog

`new ModLog(manifest)`（ctor 接收 `ModManifest`）→ `Log/Warning/Error(object)`。真实 mod 常在 `Init` 里创建并持有。

### 10.5 ModLoader 公开面（给工具/高级用）

`Mods`、`Instance`、`EnabledMods`、`ModsPath`、`RestartRequired`、`MarkRestartRequired()`、`IsModEnabled(id)`、`GetModLabel(manifest)`、`IsValidModId(id)`、`ParseManifestForTools(folder, out problem)`、`ListedAssemblyPaths/UnlistedAssemblyFiles`、`AssembliesOf(mod)`、`ModIdOfAssembly(asm)`、`CallingModId()`、`CheckEnable(mod)`、`SetModEnabled/ReorderMods/ApproveAndEnable/SetDeveloperMode/ForgetMod`（后五个带 `[ModRestricted("loader-target")]`，只能玩家操作）。

### 10.6 ModScanner / ModSteamGuard / ModWorkshop / ModTrust*

见附录原始清单；本文 §4 已列扫描 flag。`ModSteamGuard.Install()` 由 loader 在第一次加载 mod DLL 时调用（日志 `[ModSteamGuard] 85 Steam method(s) and 7 Process.Start overload(s) guarded`），它给 Steamworks 写操作与 `Process.Start` 打前缀守卫，违规会 `OnSteamGuardTripped` → 停 mod 并记录 `Stopped`。

---

## 11. 真实 mod 对照（反推结论）

| Mod | 印证了什么 |
|---|---|
| **FreeStartingPerks**（3828870935） | 最小 mod 模板：`public sealed class : IMod` + `Id` 常量 + `Init` 里 `ModConfig.For(Id).Define(...)` + 空 `OnEnable/OnDisable` + 4 个 `internal static [HarmonyPatch]` 补丁类（`Prefix(ref bool __result)` 直接 return false） |
| **VanillaMachineAnimations**（3839773708） | 机器向 mod 的正确姿势：Harmony 补机器方法（`Postfix(GameItem __0)`、`Postfix(GameSlotInventory __0,int __1,GameItem __2)`…）+ `CustomUIManager`/`CustomUIBuilder` 设置窗口 + 自带 PNG 动画帧（`Textures/Items/vanilla__*__frames.png`） |
| **HologramTrade**（3837476079） | 纯 UI mod：`CustomUIManager.Window/CreateWindow` + `CustomUIElement.SetFloat/SetIndex/SetOptions`；`ModLog` 挂在 `ModEntry` 上 |
| **DeepSeekMemoryMerchant**（3843143960） | 大型内容 mod：`ModItemDirectory` 注册物品、`ModLog`、对话/贴图全部自解析（`*.tsv` 不归 API 管）、无 Capabilities |
| **Pen_mod_QoL_Tweaks**（3829957165） | 手动 Harmony 路线：自己持有 `Harmony` 实例 + `HarmonyMethod Prefix/Postfix/Finalizer`，说明 loader 的 `PatchAll` 不是唯一方式 |
| **VoidStorage**（3845212835） | `Harmony: 19 method(s) patched`，DLL 放根目录；`Textures\Items\void_storage.png` |
| **CheatMenu**（3830328508） | DLL 放 `Assemblies\CheatMenu.dll`（manifest 写相对路径 `Assemblies/CheatMenu.dll`，证明可放子目录） |

**"可模仿的最小工程"结论**：照抄 FreeStartingPerks 的结构即可——

```
public sealed class XxxMod : IMod
  + const string Id
  + Init(ModManifest)      // ModConfig.Define / ModHook 订阅 / ModLog
  + OnEnable() / OnDisable()
  + internal static class XxxPatch  [HarmonyPatch(typeof(目标), "方法")] Prefix/Postfix
manifest: <ID> + <Assemblies><Assembly>Xxx.dll</Assembly></Assemblies> + <Capabilities/>
放到 <游戏根>\Mods\Xxx\，进游戏 Mods 面板启用并重启
```

---

## 12. 未确认清单（❓）

1. **`ModHook.Instance` 与 `ModLoader.Awake` 的初始化先后**：Init/OnEnable 时 `ModHook.Instance` 是否已非 null 未实测（无法运行游戏验证）。建议判空，或在 `OnEnable` 里 `ModHelper.StartCoroutine(Id, WaitOneFrame())` 后订阅。
2. **能力 → 扫描判定的精确阈值**：`ModScanner` 的 VERSION=4 规则、`ModCapability/Risk` 对每个能力的映射（`RiskOf` 只读到 switch 结构，未逐值转写）、`Unscannable`/`Retiring` 数组的精确成员顺序（cctor 只读到尾部：`ReflectionExternal/Native/DynamicCode/Threads` 属 Retiring）。
3. **`ModHelper` 的 `files` 能力豁免边界**：SmartInventoryArrange 写 `ModData/<id>/` 未声明 `files` 仍加载（实测现象），但 `ReadModFileText/WriteModDataFile*` 是否被扫描器视为 `files` 未从 `ModScanner` IL 逐行确认。
4. **`GameVersions` 是否在别处被强制**：loader 未校验；仅 `ModUIManager.VersionMatchesGame` 展示用。是否存在"版本不符直接拒绝"的其它路径未全部排查。
5. **`Harmony` 的 `PatchAll` 是否对 `<Assemblies>` 中非 IMod DLL 也生效**：按 `LoadModDll` IL，`PatchAll` 只在"找到 IMod 类的那个 DLL"分支执行；但未排查是否存在别处对其它 DLL 再次 PatchAll（结论倾向不会）。
6. **`EstimateTrust`/`ModTrustList` 的网络行为**：信任列表会访问 `raw.githubusercontent.com/dragonpan2/probably-stolen-modding/…`；离线时用缓存。私服/离线环境行为未实测。
7. **`OnDisable` 后协程/事件是否 100% 清理**：`StopRunningMod` 里有 `DestroyBehavioursOf(assemblies)` 与 `ModHook.RemoveHandlersOf`，但 `ModHelper.StopAllCoroutines` 是否在其中被调用未逐行确认；建议 mod 自己在 `OnDisable` 里清理。
8. **`ModData` 存档内字典的序列化格式**：确认存在 `PlayerStore.ModData()` 与 `SaveFile.es3`，但未解出 ES3 内部键名（不影响使用 API）。
9. **`ModItemDirectory` 的物品注册细节**：只确认了 `InitDirectory() → ModHook.FireOnModItemDirectoryInit` 与 `PaperBookRegistry` 的用法；mod 物品定义（JSON schema/字段）属于"物品/内容"侦察范围，本文未展开。
10. **`CustomUI` 的 layer/style 取值组合**与真实 mod 完全一致的最佳实践（Hologram/VMA 用 `Window`+默认 style，ModConfigWindow 用 `Style.Meta`+`optionUIPrefab`；layer 参数的有效值来自 `CustomUIManager.GetAvailableLayers()`，未逐个实测）。

---

## 13. 附录

见下文「附录 A：Cecil 原始成员清单」。以下清单**逐条来自 DseCecil 导出**，未做任何手改；`private` 成员也保留（判断 API 稳定性用），`<>c`/迭代器状态机等编译器生成类型已过滤。原始文件：`docs/recon/raw/members-core.txt`、`members-ui.txt`、`members-misc.txt`、`members-customui.txt`、`members-customui2.txt`、`members-modhelper.txt`、`members-configentry.txt`。

---

## 附录 A：Cecil 原始成员清单（逐条实测）

> 以下内容由 `docs/recon/raw/dump_members.ps1` 通过 DseCecil 从 `Assembly-CSharp.dll` 直接导出，未做人工改写。
> 行格式：`method public static 返回类型 方法名(参数)`、`field public static 类型 名称 = 常量`、`prop 类型 名称 { get/set }`。
> `<>c` / 迭代器状态机等编译器生成类型已过滤；`private` 成员保留（判断 API 稳定性用）。


### A.1 核心契约：IMod / LoadedMod / ModManifest / ModCapability / ModSource / ModLoader / ModTrust / ModTrustState / ModTrustRecord / ModSteamRules

```text
public interface IMod
  method public abstract System.Void Init(ModManifest manifest)
  method public abstract System.Void OnEnable()
  method public abstract System.Void OnDisable()

public class LoadedMod
  field public IMod Instance
  field public ModManifest Manifest
  field public System.Reflection.Assembly Assembly
  field public HarmonyLib.Harmony HarmonyInstance
  field public System.String FolderPath
  field public System.String DllPath
  field public System.Boolean IsEnabled
  field public System.String LoadError
  field public ModSource Source
  field public System.UInt64 WorkshopId
  field public System.UInt64 ShadowedWorkshopId
  field public ModTrustState TrustState
  field public System.String TrustNote
  field public ModFingerprint Fingerprint
  field public ModTrustRecord TrustRecord
  field public ModListVerdict ListVerdict
  field public ModScanResult LastScan
  field public System.Collections.Generic.List`1<System.String> UnlistedDlls
  field public System.Collections.Generic.Dictionary`2<System.String,UnityEngine.Texture2D> Textures
  field public System.Collections.Generic.Dictionary`2<System.String,UnityEngine.Sprite> Sprites
  field public System.Collections.Generic.Dictionary`2<System.String,UnityEngine.Sprite> PaperSprites
  field public System.Collections.Generic.Dictionary`2<System.String,UnityEngine.AudioClip> Sounds
  field public System.Collections.Generic.Dictionary`2<System.String,System.Collections.Generic.Dictionary`2<System.String,System.String>> Localization
  method public System.Void .ctor()

public abstract sealed class ModCapability
  field public static const System.String Files = "files"
  field public static const System.String Network = "network"
  field public static const System.String Process = "process"
  field public static const System.String DynamicCode = "dynamic-code"
  field public static const System.String Native = "native"
  field public static const System.String ReflectionExternal = "reflection-external"
  field public static const System.String Steam = "steam"
  field public static const System.String SteamAuth = "steam-auth"
  field public static const System.String Threads = "threads"
  field public static readonly System.String[] All
  field public static readonly System.String[] Unscannable
  field public static readonly System.String[] Retiring
  method public static System.Boolean IsKnown(System.String capability)
  method public static System.Boolean IsDeprecated(System.String capability)
  method public static System.Boolean IsRefused(System.String capability)
  method public static System.String DisplayName(System.String capability)
  method public static ModCapability/Risk RiskOf(System.String capability)
  method public static System.String FormatList(System.Collections.Generic.IEnumerable`1<System.String> capabilities)
  method public static System.String FormatIds(System.Collections.Generic.IEnumerable`1<System.String> capabilities)
  method public static System.Collections.Generic.IEnumerable`1<System.String> Order(System.Collections.Generic.IEnumerable`1<System.String> capabilities)
  method public static System.Collections.Generic.List`1<System.String> Undeclared(System.Collections.Generic.IEnumerable`1<System.String> detected, System.Collections.Generic.IEnumerable`1<System.String> declared)
  method private static System.Void .cctor()
  public enum ModCapability/Risk : System.Enum
    = Low = 0
    = Medium = 1
    = High = 2
    = Severe = 3

public class ModLoader : UnityEngine.MonoBehaviour
  field private static ModLoader <Instance>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static readonly System.Collections.Generic.List`1<LoadedMod> mods
  field private static System.Collections.Generic.HashSet`1<System.String> <EnabledMods>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Collections.Generic.List`1<System.String> _modOrder
  field private static System.Boolean <RestartRequired>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Int32 _rejectedLocalFolders
  field public static const System.Double START_FETCH_IF_OLDER_THAN_HOURS = 6
  field public static const System.Int32 START_FETCH_TIMEOUT_MS = 3000
  field private static System.Collections.Generic.HashSet`1<System.String> gameAssemblyNames
  field private static System.Nullable`1<System.ValueTuple`2<System.String,ModManifest>> loadingMod [System.Runtime.CompilerServices.TupleElementNamesAttribute(DseCecil.CustomAttributeArgument DseCecil.CustomAttributeArgument)]
  field private static ModFingerprint loadingFingerprint
  field private static readonly System.Collections.Generic.Dictionary`2<System.String,HarmonyLib.Harmony> harmonies
  field private static readonly System.Collections.Generic.Dictionary`2<System.String,ModFingerprint> fingerprints
  field private System.Single nextGuardCheck
  field private static System.Int32 privilegedDepth [System.ThreadStaticAttribute]
  field private static System.Action OnTrustRefreshed [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static const System.Int64 AUDIT_MAX_BYTES = 524288
  field private static readonly System.Byte[] IModNameBytes
  prop static ModLoader Instance { public get; private set; }
  prop static System.Collections.Generic.List`1<LoadedMod> Mods { public get; no-set set; }
  prop static System.Collections.Generic.HashSet`1<System.String> EnabledMods { public get; private set; }
  prop static System.String ModsPath { public get; no-set set; }
  prop static System.Boolean RestartRequired { public get; private set; }
  prop static System.String AuditPath { public get; no-set set; }
  method public static System.Void MarkRestartRequired()
  method public static System.Boolean IsGameAssemblyName(System.String assemblyName)
  method public static System.String CallingModId()
  method private static System.String TranspilingModOf(System.Diagnostics.StackFrame frame, System.Reflection.MethodBase replacement, System.Collections.Generic.List`1<System.ValueTuple`2<LoadedMod,System.String>> folders)
  method public static System.String ModIdOfAssembly(System.Reflection.Assembly assembly)
  method private static System.String ModIdOfAssembly(System.Reflection.Assembly assembly, System.Collections.Generic.List`1<System.ValueTuple`2<LoadedMod,System.String>> folders)
  method private static System.Collections.Generic.List`1<System.ValueTuple`2<LoadedMod,System.String>> ModFolders()
  method public static System.Boolean IsValidModId(System.String id)
  method private static System.Collections.Generic.HashSet`1<System.String> CollectGameAssemblyNames()
  method private System.Void Awake()
  method private System.Void Start()
  method private System.Void Update()
  method public static System.String GetModLabel(ModManifest manifest)
  method private static System.String DescribeException(System.Exception e)
  method private static System.Void ReportLoadError(LoadedMod mod, System.Exception e, System.String context)
  method private System.Void LoadModOrder()
  method internal static System.IDisposable Privileged()
  method internal static System.Void RequireNoMod(System.String action)
  method public static System.Void SetModEnabled(System.String id, System.Boolean enabled) [ModRestrictedAttribute("loader-target", "enables or disables mods, which only the player does")]
  method private static System.Void DisableSilently(System.String id)
  method public static System.Void ReorderMods(System.Collections.Generic.List`1<System.String> orderedIDs) [ModRestrictedAttribute("loader-target", "reorders mods, which only the player does")]
  method public static System.Boolean IsModEnabled(System.String id)
  method private static ModLoader/TrustGate EvaluateTrust(System.String folderPath, ModManifest manifest, ModSource source, System.UInt64 workshopId, System.Collections.Generic.List`1<System.String> unlisted)
  method private static System.Collections.Generic.List`1<System.String> ListedAssemblyNames(ModManifest manifest)
  method public static System.Collections.Generic.List`1<System.String> PrerequisiteAssemblyNames(ModManifest manifest)
  method private static System.Collections.Generic.IEnumerable`1<LoadedMod> RunningPrerequisites(ModManifest manifest) [System.Runtime.CompilerServices.IteratorStateMachineAttribute(ModLoader/<RunningPrerequisites>d__55)]
  method public static ModEnableCheck CheckEnable(LoadedMod mod)
  method private static ModEnableCheck CheckEnableCore(LoadedMod mod, ModEnableCheck check)
  method public static System.Void ApproveAndEnable(LoadedMod mod, ModEnableCheck check) [ModRestrictedAttribute("loader-target", "approves a mod, which only the player does")]
  method public static System.Boolean SetDeveloperMode(LoadedMod mod, System.Boolean on) [ModRestrictedAttribute("loader-target", "turns developer mode on, which only the player does")]
  method private static System.Reflection.Assembly ResolveModDependency(System.Object sender, System.ResolveEventArgs args)
  method private static System.UInt64 WorkshopOwner(System.UInt64 workshopId)
  method private static System.Void ReapplyListVerdicts()
  method internal static System.Void StopRunningMod(LoadedMod mod, System.Boolean callOnDisable)
  method public static System.Collections.Generic.List`1<System.Reflection.Assembly> AssembliesOf(LoadedMod mod)
  method private static System.Int32 DestroyBehavioursOf(System.Collections.Generic.ICollection`1<System.Reflection.Assembly> assemblies)
  method internal static System.Void OnSteamGuardTripped(System.String modId, System.String call, System.Boolean processLaunch)
  method private static System.Void LogAudit()
  method private System.Void OnDestroy()
  method private static ModManifest ParseManifest(System.String folderPath)
  method public static ModManifest ParseManifestForTools(System.String folderPath, System.String& problem)
  method private static ModManifest ParseManifestCore(System.String folderPath, System.String& problem, System.Boolean& missing)
  method private System.Void LoadDiscoveredMods()
  method private System.Collections.Generic.IEnumerable`1<System.String> LocalModFolders()
  method private static System.Collections.Generic.List`1<ModLoader/DiscoveredMod> OrderByPrerequisites(System.Collections.Generic.List`1<ModLoader/DiscoveredMod> discovered)
  method private System.Void ApplySavedOrder()
  method private System.Collections.Generic.List`1<System.ValueTuple`2<System.UInt64,System.String>> WorkshopModFolders()
  method public static System.Void ForgetMod(System.String id) [ModRestrictedAttribute("loader-target", "drops a mod from the list, which only the player does")]
  method public static System.Collections.Generic.List`1<System.String> ListedAssemblyPaths(System.String folderPath, ModManifest manifest)
  method public static System.Collections.Generic.List`1<System.String> UnlistedAssemblyFiles(System.String folderPath, ModManifest manifest)
  method private static System.Collections.Generic.IEnumerable`1<System.String> FolderDlls(System.String folderPath)
  method private static System.Boolean AnyReferencesIMod(System.Collections.Generic.IEnumerable`1<System.String> dllPaths)
  method private static System.Boolean ContainsBytes(System.Byte[] data, System.Byte[] pattern)
  method private static System.Boolean IsWellFormed(System.String folderPath, ModManifest manifest, ModSource source)
  method private System.Void LoadModFromFolder(System.String folderPath, ModManifest manifest, ModSource source, System.UInt64 workshopId)
  method private System.Void LoadModDll(System.String dllPath, System.String modFolder, ModManifest manifest, ModSource source, System.UInt64 workshopId, ModFingerprint checkedFiles)
  method private static System.Void VerifyUnchanged(System.String dllPath, System.String modFolder, ModFingerprint checkedFiles)
  method private System.Void ValidatePrerequisites()
  method private System.Void LoadModAssets()
  method private System.Void LoadTextures(LoadedMod mod)
  method private System.Void LoadTexturesFromFolder(LoadedMod mod, System.String folderPath, System.String keyPrefix, System.Boolean pixelArt = False)
  method private System.Void LoadPaperTextures(LoadedMod mod, System.String folderPath)
  method private System.Void LoadLocalization(LoadedMod mod)
  method private static System.String ParseCsvValue(System.String raw)
  method private System.Collections.IEnumerator LoadSoundsCoroutine(LoadedMod mod) [System.Runtime.CompilerServices.IteratorStateMachineAttribute(ModLoader/<LoadSoundsCoroutine>d__102)]
  method private System.Void OnApplicationQuit()
  method public System.Void .ctor()
  method private static System.Void .cctor()
  method internal static System.Void <CollectGameAssemblyNames>g__AddFolder|34_0(System.String folder, System.Boolean recursive, ModLoader/<>c__DisplayClass34_0& ) [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  method internal static System.Void <OrderByPrerequisites>g__Visit|81_0(System.Int32 index, ModLoader/<>c__DisplayClass81_0& ) [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  event System.Action OnTrustRefreshed
  sealed class ModLoader/PrivilegedScope implements System.IDisposable
    method public virtual System.Void Dispose()
    method public System.Void .ctor()
   class ModLoader/TrustGate
    field public System.Boolean Load
    field public ModTrustState State
    field public System.String Note
    field public ModFingerprint Fingerprint
    field public ModTrustRecord Record
    field public ModListVerdict Verdict
    field public ModScanResult Scan
    method public System.Void .ctor()
   struct ModLoader/DiscoveredMod : System.ValueType
    field public System.String Folder
    field public ModSource Source
    field public System.UInt64 WorkshopId
    field public ModManifest Manifest

public class ModManifest
  field public System.String ID
  field public System.String Name
  field public System.String Author
  field public System.String ModVersion
  field public System.String Description
  field public System.Collections.Generic.List`1<System.String> GameVersions
  field public System.Collections.Generic.List`1<System.String> Prerequisites
  field public System.Collections.Generic.List`1<System.String> Assemblies
  field public System.Collections.Generic.List`1<System.String> Capabilities
  method public System.Void .ctor()

public enum ModSource : System.Enum
  = Local = 0
  = Workshop = 1

public abstract sealed class ModSteamRules
  field private static const System.String NS = "Steamworks."
  field private static readonly System.Collections.Generic.HashSet`1<System.String> UgcWriteMethods
  field private static readonly System.Collections.Generic.HashSet`1<System.String> UgcGameMethods
  field private static readonly System.Collections.Generic.HashSet`1<System.String> RemoteStorageWriteMethods
  field private static readonly System.Collections.Generic.HashSet`1<System.String> UserAccountMethods
  field private static readonly System.Collections.Generic.HashSet`1<System.String> FriendsMessagingMethods
  field private static readonly System.Collections.Generic.HashSet`1<System.String> MatchmakingMessagingMethods
  field private static readonly System.Collections.Generic.HashSet`1<System.String> InternalTypes
  field private static readonly System.Collections.Generic.HashSet`1<System.String> GuardTypes
  field public static readonly System.String[] RuntimeGuardedTypes
  field public static readonly System.String[] InternalStrings
  method public static ModSteamUse Classify(System.String declaringTypeFullName, System.String methodName)
  method private static System.Boolean IsUgcWrite(System.String method)
  method private static System.Boolean IsRemoteStorageWrite(System.String method)
  method public static System.Boolean IsGuardedAtRuntime(System.String typeName, System.String methodName)
  method public static System.Boolean IsGuardType(System.String fullName)
  method public static System.Boolean IsSteamNativeLibrary(System.String module)
  method private static System.Void .cctor()

public abstract sealed class ModTrust
  field public static const System.String ES3_KEY = "modTrust"
  field private static ModTrust/Store store
  field private static System.Boolean loaded
  field public static const System.String MAC_ES3_KEY = "modTrustMac"
  field private static System.Boolean <TamperedOnLoad>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  prop static System.Collections.Generic.IReadOnlyList`1<ModTrustRecord> Records { public get; no-set set; }
  prop static System.Boolean TamperedOnLoad { public get; private set; }
  prop static System.Collections.Generic.IReadOnlyList`1<ModTrust/StoppedEntry> Stopped { public get; no-set set; }
  method public static System.Void EnsureLoaded()
  method private static System.Void Save()
  method private static System.String ComputeMac(System.String json)
  method private static System.String SafeDeviceId()
  method public static ModTrustRecord Get(System.String id)
  method public static ModTrustRecord Approve(LoadedMod mod, ModFingerprint fingerprint, System.Collections.Generic.IEnumerable`1<System.String> detected) [ModRestrictedAttribute("loader-target", "writes an approval, which only the player's click does")]
  method public static System.Void Refresh(ModTrustRecord record, ModFingerprint fingerprint, System.Collections.Generic.IEnumerable`1<System.String> detected) [ModRestrictedAttribute("loader-target", "rewrites an approval")]
  method public static System.Void StoreFolderHash(ModTrustRecord record, ModFingerprint fingerprint) [ModRestrictedAttribute("loader-target", "rewrites an approval")]
  method public static System.Void MarkStopped(System.String id, System.String hash, System.String reason) [ModRestrictedAttribute("loader-target", "records a stop, which only the game's tripwire does")]
  method public static System.Boolean IsStopped(System.String hash, ModTrust/StoppedEntry& entry)
  method public static System.Boolean Revoke(System.String id) [ModRestrictedAttribute("loader-target", "revokes an approval, which only the player or the game does")]
  method public static System.Boolean SetDeveloperMode(System.String id, System.Boolean on) [ModRestrictedAttribute("loader-target", "turns developer mode on, which only the player does")]
  method public static ModTrustState CompareFiles(ModTrustRecord record, ModFingerprint fingerprint, ModSource source, System.UInt64 workshopId)
  method public static System.Boolean CapabilitiesWithin(ModTrustRecord record, System.Collections.Generic.IEnumerable`1<System.String> detected)
  method private static System.Void .cctor()
  public class ModTrust/StoppedEntry
    field public System.String id
    field public System.String hash
    field public System.String reason
    field public System.String at
    method public System.Void .ctor()
   class ModTrust/Store
    field public System.Collections.Generic.List`1<ModTrustRecord> records
    field public System.Collections.Generic.List`1<ModTrust/StoppedEntry> stopped
    method public System.Void .ctor()

public class ModTrustRecord
  field public System.String id
  field public System.String source
  field public System.String workshopId
  field public System.String manifestHash
  field public System.Collections.Generic.List`1<System.String> files
  field public System.String combinedHash
  field public System.String folderHash
  field public System.Collections.Generic.List`1<System.String> declared
  field public System.Collections.Generic.List`1<System.String> detected
  field public System.String gameVersion
  field public System.String approvedAt
  field public System.String updatedAt
  field public System.Boolean developerMode
  field public System.Int32 scannerVersion
  prop System.Nullable`1<System.DateTime> ApprovedAtUtc { public get; no-set set; }
  prop System.Nullable`1<System.DateTime> UpdatedAtUtc { public get; no-set set; }
  method private static System.Nullable`1<System.DateTime> ParseTime(System.String text)
  method public System.Void .ctor()

public enum ModTrustState : System.Enum
  = NotChecked = 0
  = Unknown = 1
  = Match = 2
  = Updated = 3
  = Changed = 4
  = DeveloperMode = 5
  = Blocked = 6
  = Paused = 7
  = Stopped = 8
```


### A.2 ModHelper（全部公开 API：物品 / 本地化 / 音频 / 设置 / 掉落 / 时段 / 纸页 / 数据 / 协程 / 消息）

```text
public class ModHelper
  field public static const System.String MOD_ID_TAG = "MOD_ID_TAG"
  field public static const System.String MOD_NAME_TAG = "MOD_NAME_TAG"
  field private static readonly System.Collections.Generic.HashSet`1<System.String> warnedLocalizationKeys
  field public static const System.String DEBUG_CATEGORY_STORE = "Store"
  field public static const System.String DEBUG_CATEGORY_COMMAND = "Command"
  field public static const System.String DEBUG_CATEGORY_SPAWN = "Spawn"
  field public static const System.String DEBUG_CATEGORY_SPECIAL = "Special"
  field public static const System.String DEBUG_CATEGORY_MODDING = "Modding"
  field public static const System.String DEBUG_CATEGORY_MARKETING = "Marketing"
  field public static const System.String OPTION_SECTION_GAMEPLAY = "gameplay"
  field public static const System.String OPTION_SECTION_AUDIO = "audio"
  field public static const System.String OPTION_SECTION_DISPLAY = "display"
  field public static const System.String OPTION_SECTION_DIALOGUE = "dialogue"
  field public static const System.String OPTION_SECTION_KEYBIND = "keybind"
  field private static readonly System.Collections.Generic.Dictionary`2<System.String,System.Collections.Generic.List`1<UnityEngine.Coroutine>> modCoroutines
  field private static readonly System.Collections.Generic.Dictionary`2<System.String,System.Threading.CancellationTokenSource> modCancellation
  field private static readonly System.Collections.Concurrent.ConcurrentQueue`1<System.ValueTuple`2<System.String,System.Action>> mainThreadQueue [System.Runtime.CompilerServices.TupleElementNamesAttribute(DseCecil.CustomAttributeArgument DseCecil.CustomAttributeArgument)]
  field private static readonly System.Collections.Generic.Dictionary`2<System.String,System.Object> exposedServices
  field private static readonly System.Collections.Generic.Dictionary`2<System.String,System.Collections.Generic.List`1<System.ValueTuple`2<System.String,System.Action`2<System.String,System.Object>>>> messageHandlers [System.Runtime.CompilerServices.TupleElementNamesAttribute(DseCecil.CustomAttributeArgument DseCecil.CustomAttributeArgument)]
  field private static readonly System.Collections.Generic.HashSet`1<System.String> lookupRefusals
  method public static System.Void AddCredit(System.Int32 amount, System.Boolean playSound = True)
  method public static GameItem SpawnItem(System.String id)
  method public static GameItem SetItemOwnerShip(GameItem item, System.Boolean isOwn)
  method public static System.Void MoveItemToFrontCounter(GameItem item)
  method public static System.Void MoveItemToBackCounter(GameItem item)
  method public static System.Void MoveItemToInventory(GameItem item)
  method public static System.Void MoveItemToTrash(GameItem item)
  method public static System.Void MoveItemToDisplayCase(GameItem item)
  method public static System.Void MoveItemToAfterhours(GameItem item)
  method public static UnityEngine.Localization.Locale GetCurrentLocale()
  method public static System.String GetLocalized(System.String modId, System.String key, System.Object[] args)
  method public static System.String GetSoundIdentifier(System.String modId, System.String soundKey)
  method public static System.Boolean PlaySound(System.String modId, System.String soundKey)
  method public static System.Boolean PlaySound2(System.String modId, System.String soundKey)
  method public static System.Boolean PlaySound3(System.String modId, System.String soundKey)
  method public static System.Void SetSource(GameItem item, System.String modId, System.String modName)
  method public static System.Void SetClientSource(StoreClient client, System.String modId)
  method public static System.Void AddDebugFunction(System.String modId, System.String category, System.String name, System.Action action, System.Boolean tall = False)
  method public static System.Int32 RemoveDebugFunctions(System.String modId)
  method public static ModConfig GetConfig(System.String modId)
  method public static System.String GameOptionId(System.String modId, System.String optionId)
  method private static System.String GameOptionSectionId(System.String modId, System.String sectionId)
  method public static System.Void AddGameOptionSection(System.String modId, System.String sectionId, System.Func`1<System.String> label)
  method public static System.Void AddGameOptionToggle(System.String modId, System.String sectionId, System.String optionId, System.Func`1<System.String> label, System.Func`1<System.Boolean> get, System.Action`1<System.Boolean> set, System.Func`1<System.String> tooltip = )
  method public static System.Void AddGameOptionSlider(System.String modId, System.String sectionId, System.String optionId, System.Func`1<System.String> label, System.Func`1<System.Single> get, System.Action`1<System.Single> set, System.Single min = 0, System.Single max = 1, System.Boolean wholeNumbers = False, System.Func`1<System.String> tooltip = , System.Func`2<System.Single,System.String> valueText = )
  method public static System.Void AddGameOptionSlider(System.String modId, System.String sectionId, System.String optionId, System.Func`1<System.String> label, System.Func`1<System.Single> get, System.Action`1<System.Single> set, System.Single min, System.Single max, System.Boolean wholeNumbers, System.Func`1<System.String> tooltip)
  method public static System.Void AddGameOptionDropdown(System.String modId, System.String sectionId, System.String optionId, System.Func`1<System.String> label, System.Func`1<System.Collections.Generic.IList`1<System.String>> options, System.Func`1<System.Int32> get, System.Action`1<System.Int32> set, System.Func`1<System.String> tooltip = )
  method public static System.Void AddGameOptionKeyBind(System.String modId, System.String sectionId, System.String optionId, System.Func`1<System.String> label, System.Func`1<UnityEngine.KeyCode> get, System.Action`1<UnityEngine.KeyCode> set, System.Func`1<System.String> tooltip = )
  method public static System.Boolean RemoveGameOption(System.String modId, System.String optionId)
  method public static System.Int32 RemoveGameOptions(System.String modId)
  method public static System.Void RegisterLootTable(System.String modId, System.String tableId, System.ValueTuple`2<System.String,System.Single>[] entries)
  method public static System.Void AddNetworkUpgrade(System.String modId, System.String id, System.Int32 cost, System.String subtitle, System.Func`1<System.String> title, System.Func`1<System.String> description, System.Action onUnlock, System.String tab = , System.String iconKey = , System.String[] prerequisites = , System.Int32 cooldownDays = 0, System.Func`1<System.String> subtitleLabel = , System.Func`1<System.String> alreadyBought = , System.Boolean recommended = False)
  method public static System.Void SetNetworkTabLabel(System.String tab, System.Func`1<System.String> label)
  method public static System.Int32 RemoveNetworkUpgrades(System.String modId)
  method public static System.Boolean IsNetworkUpgradeUnlocked(System.String id)
  method public static NetworkUpgrade GetNetworkUpgrade(System.String id)
  method public static System.Void OpenWildNetwork()
  method public static System.Void CloseWildNetwork()
  method public static System.Void AddStartingScenario(System.String modId, System.String id, System.Func`1<System.String> title, System.Func`1<System.String> description, System.Func`1<System.String>[] startWith, System.Action onStart, System.String iconKey = , System.Func`1<System.String> tag = , StartingScenario/TagTone tagTone = 1, System.Boolean skipIntro = False, System.Boolean comingSoon = False)
  method public static System.Int32 RemoveStartingScenarios(System.String modId)
  method public static System.String GetStartingScenarioId()
  method public static System.Boolean IsStartingScenario(System.String id)
  method public static System.Void OpenNewGameSpecialization()
  method public static System.Void CloseNewGameSpecialization()
  method public static System.Void AddStartingPerk(System.String modId, System.String id, System.Int32 cost, StartingPerk/StartingPerkType type, System.Func`1<System.String> name, System.Func`1<System.String> description, System.String iconKey = , System.String[] incompatiblePerks = , System.Int32 extraPerkSlots = 0, System.Boolean mindEditable = False)
  method public static System.Int32 RemoveStartingPerks(System.String modId)
  method public static System.Boolean IsStartingPerkActive(System.String id)
  method public static System.Collections.Generic.List`1<System.String> GetStartingPerkIds()
  method public static System.Void OpenNewGamePerks()
  method public static System.Void CloseNewGamePerks()
  method public static System.Void AddDifficulty(System.String modId, System.String id, System.Int32 order, System.Func`1<System.String> title, System.Func`1<System.String> subtitle, System.Action`1<DifficultyRules> configure = , System.String basedOn = "normal", System.Func`1<System.String>[] notes = , System.String iconKey = )
  method public static System.Void ModifyDifficulty(System.String id, System.Action`1<Difficulty> modify)
  method public static System.Int32 RemoveDifficulties(System.String modId)
  method public static System.String GetDifficultyId()
  method public static DifficultyRules GetDifficultyRules()
  method public static System.Boolean IsDifficultyAtLeast(System.String id)
  method public static System.Void AddAppraisalItem(System.String modId, System.String id, System.String itemId, System.Int32 unlockRank, System.Func`1<GameItem> createRandom, System.Func`2<GameItem,System.Int32> getCorrectValue, System.Func`2<GameItem,System.Boolean> isType = , System.String guideItemId = , System.Func`1<System.String> displayName = )
  method public static System.Int32 RemoveAppraisalItems(System.String modId)
  method public static System.Int32 GetAppraiserRank()
  method public static DelegateAfterhourLocation AddAfterhourLocation(System.String modId, System.String id, System.Func`1<System.String> title, System.Action onArrive = , System.Action onLeave = , System.Action`1<CustomUIBuilder> buildPanel = , System.String imageKey = , System.String backgroundKey = , System.String ambienceId = , System.Func`1<System.Boolean> isDiscovered = , System.Func`1<System.Boolean> isAvailable = )
  method public static System.Void AddAfterhourLocation(AfterhourLocation location)
  method public static PaperUI OpenPaper(System.String modId, System.String bookId)
  method public static PaperUI OpenPaper(System.String fullId)
  method public static System.Void ClosePaper(System.String modId, System.String bookId)
  method public static System.Boolean IsPaperOpen(System.String modId, System.String bookId)
  method public static PaperUI GetOpenPaper(System.String modId, System.String bookId)
  method public static System.Void OnPaperOpened(System.String modId, System.String bookId, System.Action`1<PaperUI> callback)
  method public static System.Void RegisterPaperBook(System.String modId, PaperBookData data)
  method public static PaperBookData ParsePaperBook(System.String json)
  method public static System.Int32 RemovePaperBooks(System.String modId)
  method public static System.Collections.Generic.List`1<System.String> GetPaperBookIds(System.String modId)
  method public static PaperUI CreatePaper(System.String modId, System.String bookId, System.String background, System.Single width = 0, System.Single height = 0)
  method public static GameItem SpawnPaperItem(System.String modId, System.String bookId)
  method public static System.Int32 RemoveAfterhourLocations(System.String modId)
  method public static AfterhourLocation GetAfterhourLocation(System.String id)
  method public static System.String GetCurrentAfterhourLocationId()
  method public static System.Boolean IsOutsideStore()
  method public static System.Void ReturnFromAfterhour(System.Boolean askAboutGroundItems = True)
  method public static System.Boolean RegisterAfterhourAmbience(System.String modId, System.String id, System.String soundKey)
  method public static System.Boolean RegisterAfterhourAmbience(System.String id, UnityEngine.AudioClip clip)
  method public static System.Int32 GetAfterhourVisits(System.String locationId)
  method public static System.Int32 GetAfterhourCounter(System.String locationId, System.String key, System.Int32 fallback = 0)
  method public static System.Void SetAfterhourCounter(System.String locationId, System.String key, System.Int32 value)
  method public static AfterhourEventDefinition AddAfterhourEvent(System.String modId, System.String id, System.String locationId, System.Func`1<System.String> title, System.Int32 durationDays, System.Func`1<System.String> description = , System.Collections.Generic.IEnumerable`1<AfterhourEffect> effects = , System.Single dailyChancePercent = 0, System.Nullable`1<AfterhourEventTone> tone = , System.Func`1<System.Boolean> canStart = , System.Action onStart = , System.Action onEnd = , System.Collections.Generic.IEnumerable`1<AfterhourWeekday> weekdays = , System.Boolean closesLocation = False)
  method public static AfterhourEffect AfterhourEffect(System.Func`1<System.String> text, System.String modifierKey = , System.Single modifierValue = 0, AfterhourEffectPolarity polarity = 0)
  method public static System.Int32 RemoveAfterhourEvents(System.String modId)
  method public static System.Boolean StartAfterhourEvent(System.String eventId, System.Int32 durationDays = 0)
  method public static System.Boolean EndAfterhourEvent(System.String eventId)
  method public static System.Void EndAllAfterhourEvents(System.String locationId)
  method public static System.Boolean IsAfterhourEventActive(System.String eventId)
  method public static System.Collections.Generic.List`1<System.String> GetActiveAfterhourEventIds(System.String locationId)
  method public static System.Single GetAfterhourModifier(System.String locationId, System.String key)
  method public static System.Void AddLootEntry(System.String modId, System.String tableId, System.String itemId, System.Single weight)
  method public static System.Void RemoveLootEntry(System.String modId, System.String tableId, System.String itemId)
  method public static System.Void SetLootWeight(System.String modId, System.String tableId, System.String itemId, System.Single weight)
  method public static System.Void ClearLootTable(System.String modId, System.String tableId)
  method public static System.Void RegisterLootGroup(System.String modId, System.String groupId, System.ValueTuple`2<System.String,System.Single>[] entries)
  method public static System.Void AddLootGroupEntry(System.String modId, System.String groupId, System.String tableId, System.Single weight)
  method public static System.Void RemoveLootGroupEntry(System.String modId, System.String groupId, System.String tableId)
  method public static System.Void SetLootGroupWeight(System.String modId, System.String groupId, System.String tableId, System.Single weight)
  method public static System.Void ClearLootGroup(System.String modId, System.String groupId)
  method public static System.Collections.Generic.List`1<LootEntry> GetLootEntries(System.String tableId)
  method public static System.Collections.Generic.List`1<LootEntry> GetLootGroupEntries(System.String groupId)
  method public static System.String RollLootTable(System.String tableId)
  method public static System.String RollLootGroup(System.String groupId)
  method public static GameItem SpawnFromLootTable(System.String tableId)
  method public static GameItem SpawnFromLootGroup(System.String groupId)
  method public static System.Boolean RequestSteamAuthTicket(System.String serverIdentity, System.Action`1<System.Byte[]> onTicket)
  method public static System.Void CancelSteamAuthTicket()
  method private static System.String ModDataKey(System.String modId, System.String key)
  method private static System.Collections.Generic.Dictionary`2<System.String,System.String> ModDataStore(System.Boolean warn)
  method public static System.Void SetModData(System.String modId, System.String key, System.String value)
  method public static System.String GetModData(System.String modId, System.String key, System.String fallback = )
  method public static System.Boolean HasModData(System.String modId, System.String key)
  method public static System.Boolean RemoveModData(System.String modId, System.String key)
  method public static System.Collections.Generic.List`1<System.String> GetModDataKeys(System.String modId)
  method public static System.Int32 ClearModData(System.String modId)
  method public static System.Void SetModDataInt(System.String modId, System.String key, System.Int32 value)
  method public static System.Int32 GetModDataInt(System.String modId, System.String key, System.Int32 fallback = 0)
  method public static System.Void SetModDataFloat(System.String modId, System.String key, System.Single value)
  method public static System.Single GetModDataFloat(System.String modId, System.String key, System.Single fallback = 0)
  method public static System.Void SetModDataBool(System.String modId, System.String key, System.Boolean value)
  method public static System.Boolean GetModDataBool(System.String modId, System.String key, System.Boolean fallback = False)
  method public static UnityEngine.Coroutine StartCoroutine(System.String modId, System.Collections.IEnumerator routine)
  method public static System.Void StopCoroutine(System.String modId, UnityEngine.Coroutine coroutine)
  method public static System.Void StopAllCoroutines(System.String modId)
  method public static UnityEngine.Coroutine Delay(System.String modId, System.Single seconds, System.Action action)
  method public static System.Boolean RunInBackground(System.String modId, System.Action`1<System.Threading.CancellationToken> work, System.Action onFinished = )
  method public static System.Void RunOnMainThread(System.String modId, System.Action action)
  method internal static System.Void DrainMainThread()
  method internal static System.Void StopBackgroundWork(System.String modId)
  method private static UnityEngine.Coroutine StartCoroutineInternal(System.String modId, System.Collections.IEnumerator routine)
  method private static System.Void StopModCoroutines(System.String modId)
  method private static System.Void Untrack(System.String modId, UnityEngine.Coroutine coroutine)
  method private static System.Threading.CancellationToken CancellationFor(System.String modId)
  method private static System.Collections.IEnumerator Guarded(System.String modId, System.Collections.IEnumerator routine, System.Action onEnd) [System.Runtime.CompilerServices.IteratorStateMachineAttribute(ModHelper/<Guarded>d__152)]
  method private static System.Collections.IEnumerator DelayRoutine(System.Single seconds, System.Action action) [System.Runtime.CompilerServices.IteratorStateMachineAttribute(ModHelper/<DelayRoutine>d__153)]
  method public static System.Void Expose(System.String modId, System.String key, System.Object service)
  method public static T Lookup<T>(System.String modId, System.String key)
  method public static System.Boolean IsModRunning(System.String modId)
  method public static System.Void OnMessage(System.String listenerModId, System.String channel, System.Action`2<System.String,System.Object> handler)
  method public static System.Void OffMessage(System.String listenerModId, System.String channel, System.Action`2<System.String,System.Object> handler = )
  method public static System.Int32 SendMessage(System.String senderModId, System.String channel, System.Object payload)
  method internal static System.Void ForgetModServices(System.String modId)
  method private static System.Void RequireCaller(System.String modId, System.String action)
  method public static System.String GetModFolder(System.String modId)
  method public static System.String GetModDataFolder(System.String modId)
  method public static System.Boolean ModFileExists(System.String modId, System.String relativePath)
  method public static System.Byte[] ReadModFileBytes(System.String modId, System.String relativePath)
  method public static System.String ReadModFileText(System.String modId, System.String relativePath)
  method public static UnityEngine.AssetBundle LoadModAssetBundle(System.String modId, System.String relativePath)
  method public static System.Boolean ModDataFileExists(System.String modId, System.String relativePath)
  method public static System.Byte[] ReadModDataFileBytes(System.String modId, System.String relativePath)
  method public static System.String ReadModDataFileText(System.String modId, System.String relativePath)
  method public static System.Void WriteModDataFileBytes(System.String modId, System.String relativePath, System.Byte[] bytes)
  method public static System.Void WriteModDataFileText(System.String modId, System.String relativePath, System.String text)
  method public static System.Boolean DeleteModDataFile(System.String modId, System.String relativePath)
  method public static System.Collections.Generic.List`1<System.String> ListModDataFiles(System.String modId)
  method private static System.String SafeFolderName(System.String modId)
  method private static System.Void RequireOwnDataFolder(System.String modId)
  method private static System.Boolean OwnsDataFolder(System.String modId)
  method private static System.String RequireInside(System.String root, System.String relativePath, System.String modId)
  method private static System.String ResolveInside(System.String root, System.String relativePath)
  method public System.Void .ctor()
  method private static System.Void .cctor()
```


### A.3 配置与设置 UI：ModConfig / ConfigEntry / ConfigEntry<T> / ModConfigWindow / ModElement / CustomUIProgressBar

```text
public abstract class ConfigEntry
  field private System.String <Key>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private System.String <Section>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private System.Func`1<System.String> <Label>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private System.Func`1<System.String> <Tooltip>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private System.Boolean <RequiresRestart>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private ModConfig <Config>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private System.Boolean <HasRange>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private System.Single <Min>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private System.Single <Max>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private System.String[] <Choices>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  prop System.String Key { public get; internal set; }
  prop System.String Section { public get; internal set; }
  prop System.Func`1<System.String> Label { public get; internal set; }
  prop System.Func`1<System.String> Tooltip { public get; internal set; }
  prop System.Boolean RequiresRestart { public get; internal set; }
  prop ModConfig Config { public get; internal set; }
  prop System.Boolean HasRange { public get; private set; }
  prop System.Single Min { public get; private set; }
  prop System.Single Max { public get; private set; }
  prop System.String[] Choices { public get; internal set; }
  prop System.Type ValueType { public get; no-set set; }
  prop System.Object BoxedValue { public get; no-set set; }
  prop System.Object BoxedDefault { public get; no-set set; }
  method internal System.Void SetRange(System.Single min, System.Single max)
  method public System.String Serialize()
  method internal abstract System.Boolean TryDeserialize(System.String text)
  method internal abstract System.Boolean ApplyBoxed(System.Object value)
  method public static System.String Format(System.Object value)
  method protected System.Void .ctor()

public class ConfigEntry`1 : ConfigEntry
  field private T value
  field private readonly T <Default>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private System.Action`1<T> OnChanged [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  prop T Value { public get; no-set set; }
  prop T Default { public get; no-set set; }
  prop System.Type ValueType { public get; no-set set; }
  prop System.Object BoxedValue { public get; no-set set; }
  prop System.Object BoxedDefault { public get; no-set set; }
  method internal System.Void .ctor(T defaultValue)
  method public System.Void Set(T newValue)
  method public System.Void Reset()
  method internal override System.Boolean ApplyBoxed(System.Object boxed)
  method internal System.Boolean ApplyValue(T newValue)
  method internal override System.Boolean TryDeserialize(System.String text)
  method private T Sanitize(T candidate)
  event System.Action`1<T> OnChanged

public class CustomUIProgressBar : UnityEngine.MonoBehaviour
  field public UnityEngine.UI.Image fillImage
  field public TMPro.TextMeshProUGUI label [UnityEngine.TooltipAttribute("Optional text over the bar, e.g. "45%".")]
  method public System.Void SetProgress(System.Single normalized)
  method public System.Void SetLabel(System.String text)
  method public System.Void .ctor()

public class ModConfig
  field private static readonly System.Collections.Generic.Dictionary`2<System.String,ModConfig> configs
  field private readonly System.String <ModId>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private readonly System.Collections.Generic.List`1<ConfigEntry> entries
  field private readonly System.Collections.Generic.Dictionary`2<System.String,System.String> rawValues
  prop static System.String RootFolder { public get; no-set set; }
  prop System.String ModId { public get; no-set set; }
  prop System.String FilePath { public get; no-set set; }
  prop System.Collections.Generic.IReadOnlyList`1<ConfigEntry> Entries { public get; no-set set; }
  prop System.Boolean HasEntries { public get; no-set set; }
  prop System.Collections.Generic.IEnumerable`1<System.String> Sections { public get; no-set set; }
  method public static ModConfig For(System.String modId)
  method public static ModConfig Find(System.String modId)
  method public static System.Boolean HasSettings(System.String modId)
  method private System.Void .ctor(System.String modId)
  method public ConfigEntry Get(System.String key)
  method public ConfigEntry`1<System.Boolean> Define(System.String key, System.Boolean defaultValue, System.String section, System.Func`1<System.String> label, System.Func`1<System.String> tooltip = , System.Boolean requiresRestart = False)
  method public ConfigEntry`1<System.Int32> Define(System.String key, System.Int32 defaultValue, System.String section, System.Func`1<System.String> label, System.Nullable`1<System.Int32> min = , System.Nullable`1<System.Int32> max = , System.Func`1<System.String> tooltip = , System.Boolean requiresRestart = False)
  method public ConfigEntry`1<System.Single> Define(System.String key, System.Single defaultValue, System.String section, System.Func`1<System.String> label, System.Nullable`1<System.Single> min = , System.Nullable`1<System.Single> max = , System.Func`1<System.String> tooltip = , System.Boolean requiresRestart = False)
  method public ConfigEntry`1<System.String> Define(System.String key, System.String defaultValue, System.String section, System.Func`1<System.String> label, System.String[] choices = , System.Func`1<System.String> tooltip = , System.Boolean requiresRestart = False)
  method public ConfigEntry`1<TEnum> DefineEnum<TEnum>(System.String key, TEnum defaultValue, System.String section, System.Func`1<System.String> label, System.Func`1<System.String> tooltip = , System.Boolean requiresRestart = False)
  method private T Register<T>(T entry, System.String key, System.String section, System.Func`1<System.String> label, System.Func`1<System.String> tooltip, System.Boolean requiresRestart)
  method private System.Void Load()
  method public System.Void Save()
  method public System.Void ResetToDefaults()
  method private static System.Void .cctor()
   class ModConfig/ConfigFile
    field public System.Collections.Generic.List`1<ModConfig/ConfigFileEntry> entries
    method public System.Void .ctor()
   class ModConfig/ConfigFileEntry
    field public System.String key
    field public System.String value
    method public System.Void .ctor()

public abstract sealed class ModConfigWindow
  field public static const System.String WINDOW_ID_PREFIX = "mod_config:"
  field private static const System.Single SLIDER_WIDTH = 224
  field private static const System.Single FIELD_WIDTH = 245
  field private static const System.Single BUTTON_WIDTH = 220
  field private static const System.Single SECTION_GAP = 12
  field private static const System.Int32 SEPARATOR_PADDING = 2
  field private static const System.String TOOLTIP_LINK_PREFIX = "modcfg:"
  method public static CustomUIWindow Open(LoadedMod mod)
  method private static System.Void BuildEntry(CustomUIBuilder b, ModConfig config, ConfigEntry entry)
  method private static System.Boolean IsNumber(System.Type type)
  method private static System.Object ReadWidget(ConfigEntry entry, CustomUIElement element)
  method private static System.Void WriteWidget(ConfigEntry entry, CustomUIElement element, System.Object value)
  method private static System.Void Apply(CustomUIWindow window, ModConfig config)
  method private static System.Void ResetWidgets(CustomUIWindow window, ModConfig config)
  method private static T Safe<T>(System.Func`1<T> getter, T fallback)

public class ModElement : UnityEngine.MonoBehaviour implements UnityEngine.EventSystems.IBeginDragHandler, UnityEngine.EventSystems.IEventSystemHandler, UnityEngine.EventSystems.IDragHandler, UnityEngine.EventSystems.IEndDragHandler
  [UnityEngine.RequireComponent(UnityEngine.CanvasGroup)]
  field public TMPro.TextMeshProUGUI modNameTMP
  field private System.String <ModID>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private System.String <ModName>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private UnityEngine.RectTransform rectTransform
  field private UnityEngine.CanvasGroup canvasGroup
  field private UnityEngine.Canvas rootCanvas
  field private UnityEngine.Transform activeParent
  field private UnityEngine.GameObject placeholder
  field private System.Boolean isDragging
  field private System.Single lastClickTime
  field private static const System.Single DoubleClickThreshold = 0.3
  prop System.String ModID { public get; private set; }
  prop System.String ModName { public get; private set; }
  method private System.Void Awake()
  method public System.Void Init(System.String id, System.String name)
  method public System.Void OnClick()
  method public virtual System.Void OnBeginDrag(UnityEngine.EventSystems.PointerEventData eventData)
  method public virtual System.Void OnDrag(UnityEngine.EventSystems.PointerEventData eventData)
  method public virtual System.Void OnEndDrag(UnityEngine.EventSystems.PointerEventData eventData)
  method private System.Int32 GetInsertIndex(UnityEngine.Vector2 screenPos)
  method public System.Void .ctor()
```


### A.4 日志 / 钩子 / 反射 / 游戏 Mod 面板：ModLog / ModHook / ModReflect / ModInternal / ModSourceHelper / ModUIManager / ModItemDirectory

```text
public class ModHook : UnityEngine.MonoBehaviour
  field private static ModHook <Instance>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<ModItemDirectory> OnModItemDirectoryInit [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<StoreClientManager> OnGenerateCustomerVeryEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<StoreClientManager> OnGenerateCustomerEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<StoreClientManager> OnGenerateCustomerNormal [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<StoreClientManager> OnGenerateCustomerLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<StoreClientManager> OnGenerateCustomerVeryLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnGameLoadedInit [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnGameLoadedEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnGameLoadedNormal [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnGameLoadedLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnShutterOpenedEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnShutterOpenedLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnShutterClosedEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnShutterClosedLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnGoingSleepEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnGoingSleepLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnWakingUpEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnWakingUpLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnLeavingStoreEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnLeavingStoreLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnReturningStoreEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnReturningStoreLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnHandlingNightlyServicesEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnHandlingNightlyServicesLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<System.Collections.Generic.List`1<GameItem>> OnPlaceInventorInventoryItemEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<System.Collections.Generic.List`1<GameItem>> OnPlaceInventorInventoryItemLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`2<RichTextBuilder,GameItem> OnCreateTooltipEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`2<RichTextBuilder,GameItem> OnCreateTooltipLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`2<RichTextBuilder,GameItem> OnCreateDevTooltipEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`2<RichTextBuilder,GameItem> OnCreateDevTooltipLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<LoadedMod> OnModAssetsLoaded [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<System.String> OnModConfigApplied [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnLootTablesLoaded [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<LootRollContext> OnLootRolled [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`2<System.String,PaperUI> OnPaperOpened [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<System.String> OnNetworkUpgradeUnlocked [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<System.String> OnNewGameStarted [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<System.String> OnDifficultyApplied [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<System.String> OnAfterhourArriveEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<System.String> OnAfterhourArriveLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<System.String> OnAfterhourLeaveEarly [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`1<System.String> OnAfterhourLeaveLate [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`2<System.String,System.String> OnAfterhourEventStarted [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action`2<System.String,System.String> OnAfterhourEventEnded [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  prop static ModHook Instance { public get; private set; }
  method private System.Void Awake()
  method internal static System.Int32 RemoveHandlersOf(System.Collections.Generic.ICollection`1<System.Reflection.Assembly> assemblies)
  method private static System.Void SafeInvoke(System.String hookName, System.Action handlers)
  method private static System.Void SafeInvoke<T>(System.String hookName, System.Action`1<T> handlers, T arg)
  method private static System.Void SafeInvoke<T1,T2>(System.String hookName, System.Action`2<T1,T2> handlers, T1 arg1, T2 arg2)
  method private static System.Void SafeInvokeGenerateCustomer(System.String hookName, System.Action`1<StoreClientManager> handlers, StoreClientManager manager)
  method private static System.Void LogHandlerError(System.String hookName, System.Delegate handler, System.Exception e)
  method internal static System.Void FireOnModItemDirectoryInit(ModItemDirectory directory)
  method internal static System.Void FireOnGenerateCustomerVeryEarly(StoreClientManager manager)
  method internal static System.Void FireOnGenerateCustomerEarly(StoreClientManager manager)
  method internal static System.Void FireOnGenerateCustomerNormal(StoreClientManager manager)
  method internal static System.Void FireOnGenerateCustomerLate(StoreClientManager manager)
  method internal static System.Void FireOnGenerateCustomerVeryLate(StoreClientManager manager)
  method internal static System.Void FireOnGameLoadedInit()
  method internal static System.Void FireOnGameLoadedEarly()
  method internal static System.Void FireOnGameLoadedNormal()
  method internal static System.Void FireOnGameLoadedLate()
  method internal static System.Void FireOnShutterOpenedEarly()
  method internal static System.Void FireOnShutterOpenedLate()
  method internal static System.Void FireOnShutterClosedEarly()
  method internal static System.Void FireOnShutterClosedLate()
  method internal static System.Void FireOnGoingSleepEarly()
  method internal static System.Void FireOnGoingSleepLate()
  method internal static System.Void FireOnWakingUpEarly()
  method internal static System.Void FireOnWakingUpLate()
  method internal static System.Void FireOnLeavingStoreEarly()
  method internal static System.Void FireOnLeavingStoreLate()
  method internal static System.Void FireOnReturningStoreEarly()
  method internal static System.Void FireOnReturningStoreLate()
  method internal static System.Void FireOnHandlingNightlyServicesEarly()
  method internal static System.Void FireOnHandlingNightlyServicesLate()
  method internal static System.Void FireOnPlaceInventorInventoryItemEarly(System.Collections.Generic.List`1<GameItem> items)
  method internal static System.Void FireOnPlaceInventorInventoryItemLate(System.Collections.Generic.List`1<GameItem> items)
  method internal static System.Void FireOnCreateTooltipEarly(RichTextBuilder builder, GameItem item)
  method internal static System.Void FireOnCreateTooltipLate(RichTextBuilder builder, GameItem item)
  method internal static System.Void FireOnCreateDevTooltipEarly(RichTextBuilder builder, GameItem item)
  method internal static System.Void FireOnCreateDevTooltipLate(RichTextBuilder builder, GameItem item)
  method internal static System.Void FireOnModAssetsLoaded(LoadedMod mod)
  method internal static System.Void FireOnModConfigApplied(System.String modId)
  method internal static System.Void FireOnLootTablesLoaded()
  method internal static System.Void FireOnLootRolled(LootRollContext context)
  method internal static System.Void FireOnPaperOpened(System.String bookId, PaperUI ui)
  method internal static System.Void FireOnNetworkUpgradeUnlocked(System.String upgradeId)
  method internal static System.Void FireOnNewGameStarted(System.String scenarioId)
  method internal static System.Void FireOnDifficultyApplied(System.String difficultyId)
  method internal static System.Void FireOnAfterhourArriveEarly(System.String locationId)
  method internal static System.Void FireOnAfterhourArriveLate(System.String locationId)
  method internal static System.Void FireOnAfterhourLeaveEarly(System.String locationId)
  method internal static System.Void FireOnAfterhourLeaveLate(System.String locationId)
  method internal static System.Void FireOnAfterhourEventStarted(System.String locationId, System.String eventId)
  method internal static System.Void FireOnAfterhourEventEnded(System.String locationId, System.String eventId)
  method public System.Void .ctor()
  event System.Action`1<ModItemDirectory> OnModItemDirectoryInit
  event System.Action`1<StoreClientManager> OnGenerateCustomerVeryEarly
  event System.Action`1<StoreClientManager> OnGenerateCustomerEarly
  event System.Action`1<StoreClientManager> OnGenerateCustomerNormal
  event System.Action`1<StoreClientManager> OnGenerateCustomerLate
  event System.Action`1<StoreClientManager> OnGenerateCustomerVeryLate
  event System.Action OnGameLoadedInit
  event System.Action OnGameLoadedEarly
  event System.Action OnGameLoadedNormal
  event System.Action OnGameLoadedLate
  event System.Action OnShutterOpenedEarly
  event System.Action OnShutterOpenedLate
  event System.Action OnShutterClosedEarly
  event System.Action OnShutterClosedLate
  event System.Action OnGoingSleepEarly
  event System.Action OnGoingSleepLate
  event System.Action OnWakingUpEarly
  event System.Action OnWakingUpLate
  event System.Action OnLeavingStoreEarly
  event System.Action OnLeavingStoreLate
  event System.Action OnReturningStoreEarly
  event System.Action OnReturningStoreLate
  event System.Action OnHandlingNightlyServicesEarly
  event System.Action OnHandlingNightlyServicesLate
  event System.Action`1<System.Collections.Generic.List`1<GameItem>> OnPlaceInventorInventoryItemEarly
  event System.Action`1<System.Collections.Generic.List`1<GameItem>> OnPlaceInventorInventoryItemLate
  event System.Action`2<RichTextBuilder,GameItem> OnCreateTooltipEarly
  event System.Action`2<RichTextBuilder,GameItem> OnCreateTooltipLate
  event System.Action`2<RichTextBuilder,GameItem> OnCreateDevTooltipEarly
  event System.Action`2<RichTextBuilder,GameItem> OnCreateDevTooltipLate
  event System.Action`1<LoadedMod> OnModAssetsLoaded
  event System.Action`1<System.String> OnModConfigApplied
  event System.Action OnLootTablesLoaded
  event System.Action`1<LootRollContext> OnLootRolled
  event System.Action`2<System.String,PaperUI> OnPaperOpened
  event System.Action`1<System.String> OnNetworkUpgradeUnlocked
  event System.Action`1<System.String> OnNewGameStarted
  event System.Action`1<System.String> OnDifficultyApplied
  event System.Action`1<System.String> OnAfterhourArriveEarly
  event System.Action`1<System.String> OnAfterhourArriveLate
  event System.Action`1<System.String> OnAfterhourLeaveEarly
  event System.Action`1<System.String> OnAfterhourLeaveLate
  event System.Action`2<System.String,System.String> OnAfterhourEventStarted
  event System.Action`2<System.String,System.String> OnAfterhourEventEnded

public class ModInternal
  method public static System.Void CreateTooltipEarly(RichTextBuilder builder, GameItem item)
  method public static System.Void CreateDevTooltipEarly(RichTextBuilder builder, GameItem item)
  method public static System.Void CreateTooltipLate(RichTextBuilder builder, GameItem item)
  method public static System.Void CreateDevTooltipLate(RichTextBuilder builder, GameItem item)
  method public System.Void .ctor()

public class ModItemDirectory : ItemDirectory
  method protected override System.Void InitDirectory()
  method public System.Void .ctor()

public class ModLog
  field private readonly System.String modName
  method public System.Void .ctor(ModManifest manifest)
  method public System.Void Log(System.Object message)
  method public System.Void Warning(System.Object message)
  method public System.Void Error(System.Object message)

public abstract sealed class ModReflect
  field private static const System.Reflection.BindingFlags Declared = 62
  field private static readonly System.Collections.Generic.Dictionary`2<System.Type,System.Collections.Generic.Dictionary`2<System.String,System.Reflection.MemberInfo>> valueMembers
  field private static readonly System.Collections.Generic.Dictionary`2<System.Type,System.Collections.Generic.Dictionary`2<System.String,System.Reflection.MethodInfo>> methodsBySignature
  field private static readonly System.Collections.Generic.HashSet`1<System.String> logged
  method public static System.Type FindType(System.String fullName)
  method public static System.Collections.Generic.IEnumerable`1<System.Type> Types(System.String modId = )
  method public static System.Boolean Has(System.Object target, System.String member)
  method public static System.Object Get(System.Object target, System.String member)
  method public static T Get<T>(System.Object target, System.String member)
  method public static System.Object GetStatic(System.Type type, System.String member)
  method public static T GetStatic<T>(System.Type type, System.String member)
  method public static T GetStatic<T>(System.String typeName, System.String member)
  method public static System.Void Set(System.Object target, System.String member, System.Object value)
  method public static System.Void SetStatic(System.Type type, System.String member, System.Object value)
  method public static System.Void SetStatic(System.String typeName, System.String member, System.Object value)
  method public static System.Object Call(System.Object target, System.String method, System.Object[] args)
  method public static System.Object Call(System.Object target, System.String method, System.Type[] signature, System.Object[] args)
  method public static System.Object CallStatic(System.Type type, System.String method, System.Object[] args)
  method public static System.Object CallStatic(System.Type type, System.String method, System.Type[] signature, System.Object[] args)
  method public static System.Object CallStatic(System.String typeName, System.String method, System.Object[] args)
  method public static System.Object New(System.Type type, System.Object[] args)
  method public static System.Object New(System.String typeName, System.Object[] args)
  method public static TDelegate Method<TDelegate>(System.Object target, System.String method)
  method public static TDelegate StaticMethod<TDelegate>(System.Type type, System.String method)
  method public static TDelegate StaticMethod<TDelegate>(System.String typeName, System.String method)
  method public static System.Reflection.MethodBase Target(System.Type type, System.String method, System.Type[] signature = )
  method public static System.Reflection.MethodBase Target(System.String typeName, System.String method, System.Type[] signature = )
  method private static System.Object ReadMember(System.Type type, System.Object instance, System.String member)
  method private static System.Void WriteMember(System.Type type, System.Object instance, System.String member, System.Object value)
  method private static System.Reflection.MemberInfo FindValueMember(System.Type type, System.String member)
  method private static System.Object Invoke(System.Type type, System.Object instance, System.String method, System.Type[] signature, System.Object[] args)
  method private static System.Reflection.MethodInfo FindBySignature(System.Type type, System.String method, System.Type[] signature, System.Boolean isStatic, System.String caller = )
  method private static System.Collections.Generic.IEnumerable`1<System.Reflection.MethodInfo> MethodsNamed(System.Type type, System.String method) [System.Runtime.CompilerServices.IteratorStateMachineAttribute(ModReflect/<MethodsNamed>d__32)]
  method private static System.Reflection.MethodBase ChooseOverload(System.Reflection.MethodBase[] candidates, System.Object[] args, System.String what)
  method private static System.Boolean ArgumentsMatch(System.Reflection.ParameterInfo[] parameters, System.Object[] args, System.Boolean exact)
  method private static System.Boolean ParametersMatch(System.Reflection.ParameterInfo[] parameters, System.Type[] signature)
  method private static System.Type[] DelegateParameters<TDelegate>()
  method private static System.Type RequireType(System.String typeName)
  method private static T Convert<T>(System.Object value, System.String member)
  method private static ModReflectAccessException Missing(System.Type type, System.String member)
  method private static System.Object Unwrap(System.Func`1<System.Object> invoke)
  method private static System.Void Require(System.Type declaring, System.String caller, System.String what)
  method private static System.Boolean InScope(System.Type type, System.String caller, System.String& why)
  method private static System.Boolean IsGameAssembly(System.Reflection.Assembly assembly)
  method private static System.Boolean IsAllowedEngineType(System.Type type)
  method private static System.Boolean IsRunningPrerequisite(System.String caller, System.String modId)
  method private static System.Collections.Generic.IEnumerable`1<System.Reflection.Assembly> GameAssemblies()
  method private static System.Collections.Generic.IEnumerable`1<System.Reflection.Assembly> ScopeAssemblies(System.String caller) [System.Runtime.CompilerServices.IteratorStateMachineAttribute(ModReflect/<ScopeAssemblies>d__47)]
  method private static System.Collections.Generic.List`1<System.Reflection.Assembly> ModAssemblies(LoadedMod mod)
  method private static System.Collections.Generic.IEnumerable`1<System.Type> LoadableTypes(System.Reflection.Assembly assembly)
  method public static System.String Describe()
  method private static System.Void .cctor()

public abstract sealed class ModSourceHelper
  field private static readonly System.Collections.Generic.Dictionary`2<System.Reflection.Assembly,LoadedMod> modByAssembly
  field private static System.Int32 modByAssemblyCount
  method public static LoadedMod FindModByAssembly(System.Reflection.Assembly assembly)
  method private static LoadedMod FindModByLocation(System.Reflection.Assembly assembly)
  method public static LoadedMod FindModByDelegate(System.Delegate handler)
  method public static System.String GetModDisplayName(System.String modId)
  method public static System.String GetItemModName(GameItem item)
  method public static System.Void CreateTooltip(RichTextBuilder builder, GameItem item)
  method public static System.Void MarkNewClients(System.Collections.Generic.List`1<StoreClient> clientStack, System.Collections.Generic.HashSet`1<StoreClient> before, System.Delegate handler)
  method public static System.Void MarkFromFactory(StoreClient client, System.Delegate factory)
  method public static System.String GetClientModName(StoreClient client)
  method public static System.Void RecordClientSource(StoreClient client)
  method private static System.Void .cctor()

public class ModUIManager : UnityEngine.MonoBehaviour
  field private static const System.Single COLUMN_WIDTH = 388
  field private static const System.Single COLUMN_GAP = 14
  field private static const System.Single BLOCK_GAP = 32
  field private static const System.Single ROW_HEIGHT = 34
  field private static const System.Single ROW_ICON_SIZE = 20
  field private static const System.Single SEARCH_ICON_SIZE = 48
  field private static const System.Single LIST_PANEL_PADDING = 4
  field private static const System.Single PREVIEW_PADDING = 8
  field private static const System.Single FALLBACK_CONTENT_WIDTH = 1464
  field private static const System.Single DEPENDENCY_HEADER_HEIGHT = 34
  field private static const System.Single GEAR_BUTTON_SIZE = 42
  field private static const System.Single BOTTOM_BUTTON_WIDTH = 260
  field private static const System.String COLOR_OK = "#4CBF6A"
  field private static const System.String COLOR_BAD = "#D9483F"
  field private static const System.String COLOR_LABEL = "#AFADA4"
  field private static const System.String COLOR_VALUE = "#D9D9D9"
  field private static readonly UnityEngine.Color DEPENDENCY_HEADER_COLOR
  field private static readonly UnityEngine.Color DEPENDENCY_HEADER_TEXT_COLOR
  field private static readonly UnityEngine.Color SCROLLBAR_COLOR
  field private static const System.Single SCROLLBAR_TRACK_WIDTH = 4
  field private static const System.Single SCROLLBAR_HANDLE_WIDTH = 10
  field public UnityEngine.GameObject panel
  field public UnityEngine.GameObject content [UnityEngine.TooltipAttribute("Editor-built area the whole mod UI is built into. Sized and placed in the editor; a layout group is added at runtime.")]
  field public UnityEngine.GameObject modElementPrefab
  field public UnityEngine.GameObject activeModLayoutObject [UnityEngine.HideInInspector]
  field public UnityEngine.GameObject inactiveModLayoutObject [UnityEngine.HideInInspector]
  field private static ModUIManager <Instance>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private CustomUIWindow handle
  field private UnityEngine.UI.ScrollRect inactiveScroll
  field private UnityEngine.UI.ScrollRect activeScroll
  field private UnityEngine.RectTransform dependenciesContainer
  field private readonly System.Collections.Generic.List`1<ModUIManager/Row> rows
  field private readonly System.Collections.Generic.Dictionary`2<System.String,UnityEngine.Sprite> previewCache
  field private readonly System.Collections.Generic.Dictionary`2<System.String,UnityEngine.Sprite> localPreviewCache
  field private readonly System.Collections.Generic.HashSet`1<System.String> previewDownloads
  field private System.Single previewImageWidth
  field private System.Single previewMaxImageHeight
  field private System.String filter
  field private System.String selectedModID
  prop static ModUIManager Instance { public get; private set; }
  prop System.Boolean IsFiltering { public get; no-set set; }
  method private System.Void Awake()
  method public System.Void OpenPanel()
  method public System.Void ClosePanel()
  method private System.Void Update()
  method private System.Void EnsureBuilt()
  method private System.Void BuildListBlock(CustomUIBuilder b, CustomUIManager manager)
  method private static UnityEngine.GameObject BuildListColumn(CustomUIBuilder b, UnityEngine.UI.ScrollRect& scroll)
  method private System.Void BuildDetailBlock(CustomUIBuilder b, CustomUIManager manager, System.Single blockWidth)
  method private static System.Void StyleScrollbar(UnityEngine.UI.ScrollRect scroll)
  method private static System.Void SetFixedWidth(UnityEngine.RectTransform rect, System.Single width, System.Single flexibleHeight = -1)
  method private static System.Void SetFlexible(UnityEngine.RectTransform rect, System.Single width, System.Single height)
  method public System.Void PopulateLayoutList()
  method private ModUIManager/Row CreateRow(LoadedMod mod, UnityEngine.Transform parent)
  method private static UnityEngine.UI.Image CreateIcon(System.String name, UnityEngine.Transform parent, UnityEngine.Sprite sprite, System.Boolean raycast)
  method private static System.Boolean IsWorkshopMod(LoadedMod mod)
  method private static System.UInt64 SubscriptionId(LoadedMod mod)
  method private static System.Boolean IsActive(LoadedMod mod)
  method private static System.String LoadErrorLine(LoadedMod mod)
  method private System.Void RefreshRowIssues()
  method private ModUIManager/Row FindRow(System.String modID)
  method private System.Void ApplyFilter(System.String text)
  method private System.Void ApplyFilterToRows()
  method private System.Boolean Matches(ModElement element)
  method private static System.Boolean Contains(System.String haystack, System.String needle)
  method private static System.Void ScrollToTop(UnityEngine.UI.ScrollRect scroll)
  method public System.Void OnModElementClicked(System.String modID, ModElement element)
  method public System.Void OnModElementDoubleClicked(System.String modID, ModElement element)
  method private System.Void SelectMod(System.String modID)
  method private System.Void ShowMod(LoadedMod mod)
  method private static System.String InfoLine(System.String key, System.String value)
  method private static System.String InfoLineOrDefault(System.String key, System.String english, System.String value)
  method private System.Void ShowTrust(LoadedMod mod)
  method private static System.String TrustLine(LoadedMod mod)
  method internal static System.String FormatDate(System.Nullable`1<System.DateTime> utc)
  method private static System.String TrustIssue(LoadedMod mod)
  method private System.Void BeginEnable(LoadedMod mod, System.Action onApproved)
  method private UnityEngine.Transform DialogRoot()
  method public static System.String EnablePromptText(System.String modLabel, System.Collections.Generic.IEnumerable`1<System.String> capabilities)
  method private System.Void MoveRow(ModUIManager/Row row, System.Boolean active)
  method private System.Void ReviewSelectedMod()
  method private System.Void ToggleDeveloperMode()
  method private System.Void OnTrustListChanged()
  method private System.Void SetDependenciesVisible(System.Boolean visible)
  method private static System.String FormatGameVersions(ModManifest manifest)
  method private static System.Boolean VersionMatchesGame(System.String version)
  method private static System.String NormalizeVersion(System.String version)
  method private static System.Boolean ModHasSettings(System.String modID)
  method private static System.Collections.Generic.List`1<System.String> DeprecatedCapabilities(LoadedMod mod)
  method private static System.String GetModIssue(LoadedMod mod)
  method private System.Void ApplyPreview(LoadedMod mod)
  method private UnityEngine.Sprite GetPreview(LoadedMod mod)
  method private System.Collections.IEnumerator DownloadPreview(LoadedMod mod, System.String url) [System.Runtime.CompilerServices.IteratorStateMachineAttribute(ModUIManager/<DownloadPreview>d__96)]
  method private System.Void OnWorkshopDetailsUpdated()
  method private System.Void OnDisable()
  method private UnityEngine.Sprite GetLocalPreview(LoadedMod mod)
  method private static System.Void SetFixedHeight(UnityEngine.RectTransform rect, System.Single height)
  method private System.Void ToggleSelectedMod()
  method public System.Void OnModOrderChanged()
  method private System.Void ConfirmAutoSort()
  method private System.Void AutoSortActiveMods()
  method private System.Void OpenSelectedModSettings()
  method private System.Void OpenSelectedModPage()
  method private System.Void ConfirmUnsubscribe()
  method private System.Void UnsubscribeMod(LoadedMod mod)
  method private System.Void OnWorkshopItemInstalled(System.UInt64 publishedFileId)
  method private System.Void OnDestroy()
  method private System.Void RefreshNotes()
  method public System.Void OpenModFolder() [ModRestrictedAttribute("process-start", "opens a folder with the shell")]
  method public System.Void .ctor()
  method private static System.Void .cctor()
  method private System.Boolean <ToggleDeveloperMode>b__85_0(LoadedMod m) [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  method private System.Boolean <OnTrustListChanged>b__86_0(LoadedMod m) [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  method private System.Boolean <OnWorkshopDetailsUpdated>b__97_0(LoadedMod m) [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  method internal static System.Void <AutoSortActiveMods>g__Visit|104_0(LoadedMod mod, ModUIManager/<>c__DisplayClass104_0& ) [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  method private System.Boolean <OpenSelectedModSettings>b__105_0(LoadedMod m) [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  method private System.Boolean <OpenSelectedModPage>b__106_0(LoadedMod m) [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
   class ModUIManager/Row
    field public LoadedMod mod
    field public ModElement element
    field public UnityEngine.GameObject warningIcon
    field public ModRowHoverTooltip warningTooltip
    method public System.Void .ctor()
```


### A.5 安全与工坊：ModScanner / ModScanResult / ModScanFinding / ModSteamGuard / ModSteamAuth / ModSteamUse / ModWorkshop / ModTrustList / ModEnableCheck / ModListVerdict / ModRestrictedAttribute / ModFingerprint / ModEnablePromptUI / ModRefusalUI / ModWarningUI / ModRowHoverTooltip / ModSecurityDebug

```text
public class ModEnableCheck
  field public LoadedMod Mod
  field public ModFingerprint Fingerprint
  field public ModScanResult Scan
  field public ModListVerdict Verdict
  field public System.Collections.Generic.List`1<System.String> Undeclared
  field public System.Collections.Generic.List`1<System.String> PromptCapabilities
  field public System.Collections.Generic.List`1<System.String> NeedsVerification
  field public System.String Refusal
  field public System.Boolean NeedsPrompt
  method public System.Void .ctor()

public abstract sealed class ModEnablePromptUI
  field public static const System.Single PANEL_WIDTH = 950
  field public static const System.Single PADDING = 30
  field public static const System.Single SPACING = 15
  field public static const System.Single BUTTON_WIDTH = 275
  field private static UnityEngine.GameObject backdrop
  field private static UnityEngine.Transform root
  field private static System.String label
  field private static System.Collections.Generic.List`1<System.String> capabilities
  field private static System.UInt64 workshopId
  field private static System.Nullable`1<ModWorkshop/ItemStats> previewStats
  field private static System.Action onActivate
  field private static System.Boolean waitingForDetails
  prop static System.Boolean IsOpen { public get; no-set set; }
  method public static System.Boolean Show(UnityEngine.Transform canvasRoot, System.String modLabel, System.Collections.Generic.IEnumerable`1<System.String> declared, System.UInt64 publishedFileId, System.Action activate, System.Nullable`1<ModWorkshop/ItemStats> preview = )
  method private static System.Boolean Build()
  method private static System.Void AddWorkshopLines(CustomUIBuilder b)
  method private static System.String Emphasis(ModCapability/Risk risk, System.String text)
  method private static ModCapability/Risk Age(System.DateTime createdUtc, System.String& ago)
  method private static System.String AgoText(System.TimeSpan elapsed, System.Int32 months)
  method private static ModCapability/Risk RatingRisk(System.UInt32 ratings)
  method public static UnityEngine.Color ColorOf(ModCapability/Risk risk)
  method public static System.String FormatCapabilities(System.Collections.Generic.IEnumerable`1<System.String> declared)
  method private static System.Void WaitForDetails(System.Boolean wait)
  method private static System.Void OnDetailsUpdated()
  method private static System.Void Activate()
  method public static System.Void Close()

public class ModFingerprint
  field public System.String ManifestHash
  field public System.Collections.Generic.List`1<System.ValueTuple`2<System.String,System.String>> Files [System.Runtime.CompilerServices.TupleElementNamesAttribute(DseCecil.CustomAttributeArgument DseCecil.CustomAttributeArgument)]
  field public System.String Combined
  field public System.String FolderHash
  method public static ModFingerprint Compute(System.String folderPath, ModManifest manifest, System.Boolean localFolder = False)
  method private static System.String HashFolder(System.String folderPath, System.Collections.Generic.HashSet`1<System.String> excluded, System.Boolean skipDotFolders)
  method public System.Collections.Generic.List`1<System.String> FileEntries()
  method public static System.String HashFile(System.String path)
  method public static System.String HashBytes(System.Byte[] bytes)
  method private static System.String ToHex(System.Byte[] bytes)
  method internal static System.String ToHexPublic(System.Byte[] bytes)
  method public System.String HashOf(System.String relativePath)
  method public System.Void .ctor()

public enum ModListVerdict : System.Enum
  = None = 0
  = Verified = 1
  = Blocked = 2

public abstract sealed class ModRefusalUI
  field private static UnityEngine.GameObject backdrop
  field private static System.String report
  prop static System.Boolean IsOpen { public get; no-set set; }
  method public static System.Boolean Show(UnityEngine.Transform canvasRoot, System.String modLabel, System.String reason, System.String log)
  method private static System.Void Copy(CustomUIElement button)
  method public static System.String BuildLog(ModEnableCheck check)
  method private static System.String ScrubUserProfile(System.String text)
  method public static System.Void Close()

public sealed class ModRestrictedAttribute : System.Attribute
  [System.AttributeUsageAttribute]
  field private readonly System.String <Rule>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private readonly System.String <Reason>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  prop System.String Rule { public get; no-set set; }
  prop System.String Reason { public get; no-set set; }
  method public System.Void .ctor(System.String rule, System.String reason = )

public class ModRowHoverTooltip : UnityEngine.MonoBehaviour implements UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IEventSystemHandler, UnityEngine.EventSystems.IPointerExitHandler
  field public System.String text
  method public virtual System.Void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData)
  method public virtual System.Void OnPointerExit(UnityEngine.EventSystems.PointerEventData eventData)
  method private System.Void OnDisable()
  method public System.Void .ctor()

public class ModScanFinding
  field public System.String Kind
  field public System.String Location
  field public System.String Target
  field public System.Boolean IsHardFlag
  method public override System.String ToString()
  method public System.Void .ctor()

public abstract sealed class ModScanner
  field public static const System.String FLAG_PAYLOAD_RESOURCE = "payload-resource"
  field public static const System.String FLAG_OPAQUE_RESOURCE = "opaque-resource"
  field public static const System.String FLAG_STEALER_STRINGS = "stealer-strings"
  field public static const System.String FLAG_OPAQUE_STRING = "opaque-string"
  field public static const System.String FLAG_UNPATCH_ALL = "unpatch-all"
  field public static const System.String FLAG_LOADER_TARGET = "loader-target"
  field public static const System.String FLAG_BUNDLED_FRAMEWORK = "bundled-framework"
  field public static const System.String FLAG_UNREADABLE = "unreadable"
  field public static const System.String FLAG_UNLISTED_REFERENCE = "unlisted-reference"
  field public static const System.String FLAG_WORKSHOP_PUBLISH = "workshop-publish"
  field public static const System.String FLAG_STEAM_ACCOUNT = "steam-account"
  field public static const System.String FLAG_PAYLOAD_FILE = "payload-file"
  field public static const System.String FLAG_OVERSIZED = "oversized"
  field public static const System.String FLAG_PROCESS_START = "process-start"
  field public static const System.String FLAG_REFLECTION_EXTERNAL = "reflection-external"
  field public static const System.String FLAG_NATIVE = "native"
  field public static const System.String FLAG_DYNAMIC_CODE = "dynamic-code"
  field public static readonly System.Boolean REFUSE_UNSCANNABLE_CAPABILITIES
  field public static const System.Int32 VERSION = 4
  field public static const System.Int32 MAX_FOLDER_FILES = 50000
  field private static const System.Int64 MAX_OPAQUE_FILE_BYTES = 8388608
  field public static readonly System.String[] GuardTypes
  field private static readonly System.String[] ExecutableExtensions
  field public static readonly System.String[] ReflectionAllowedExternalPrefixes
  prop static System.Boolean REFUSE_REFLECTION_EXTERNAL { public get; no-set set; }
  method public static ModScanResult Scan(System.Collections.Generic.IEnumerable`1<System.String> dllPaths, System.Collections.Generic.IEnumerable`1<System.String> allowedReferences = , System.String folderPath = , System.Boolean localFolder = False)
  method private static System.Void ScanFolderFiles(ModScanResult result, System.String folderPath, System.Collections.Generic.List`1<System.String> listedDlls, System.Boolean localFolder)
  method private static System.Collections.Generic.IEnumerable`1<System.String> EnumerateModFiles(System.String root, System.Boolean skipDotFolders) [System.Runtime.CompilerServices.IteratorStateMachineAttribute(ModScanner/<EnumerateModFiles>d__28)]
  method private static System.Byte[] ReadHead(System.String path, System.Int32 max)
  method private static System.Collections.Generic.IEnumerable`1<System.String> ResolverDirectories(System.Collections.Generic.IEnumerable`1<System.String> dllPaths)
  method private static System.Void .cctor()
  method internal static System.Void <ScanFolderFiles>g__Flag|27_0(System.String flag, System.String location, System.String target, ModScanner/<>c__DisplayClass27_0& ) [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  method internal static System.Void <ResolverDirectories>g__Add|30_0(System.String path, ModScanner/<>c__DisplayClass30_0& ) [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  sealed class ModScanner/Pass
    field private readonly ModScanResult result
    field private readonly DseCecil.AssemblyDefinition assembly
    field private readonly System.String fileName
    field private readonly System.Collections.Generic.HashSet`1<System.String> allowedReferences
    field private static readonly System.String[] StealerPatterns
    field private static readonly System.String[] FileTypes
    field private static readonly System.String[] FilePrefixes
    field private static readonly System.String[] AssetBundlePathMethods
    field private static readonly System.String[] ES3PathMethods
    field private static readonly System.String[] SteamAuthHelperMethods
    field private static readonly System.String[] TrustKeys
    field private static readonly System.String[] PathStringTypes
    field private static readonly System.String[] NetworkPrefixes
    field private static readonly System.String[] NetworkTypes
    field private static readonly System.String[] NetworkExceptions
    field private static readonly System.String[] ProcessTypes
    field private static readonly System.String[] DynamicCodePrefixes
    field private static readonly System.String[] DynamicCodeExceptions
    field private static readonly System.String[] ReflectionExternalPrefixes
    field private static readonly System.String[] AssemblyLoadMethods
    field private static readonly System.String[] AppDomainLoadMethods
    field private static readonly System.String[] NativeTypes
    field private static readonly System.String[] TypeMemberLookups
    field private static readonly System.String[] ExternalScopePrefixes
    field private static readonly System.String[] ExternalNamePrefixes
    field private static readonly System.String[] ThreadStartTypes
    field private static readonly System.String[] TaskStartMethods
    field private static readonly System.String[] TaskFactoryMethods
    field private static readonly System.String[] ThreadPoolMethods
    field private readonly System.Collections.Generic.Dictionary`2<System.String,System.ValueTuple`2<System.String,System.String>> restrictionCache [System.Runtime.CompilerServices.TupleElementNamesAttribute(DseCecil.CustomAttributeArgument DseCecil.CustomAttributeArgument)]
    method public System.Void .ctor(ModScanResult result, DseCecil.AssemblyDefinition assembly, System.String fileName, System.Collections.Generic.HashSet`1<System.String> allowedReferences)
    method public System.Void Run()
    method private System.Void ScanResources(DseCecil.ModuleDefinition module)
    method private System.Void CheckBlob(System.String name, System.Byte[] data)
    method internal static System.Boolean IsExecutableHeader(System.Byte[] d)
    method internal static System.Boolean IsKnownMedia(System.Byte[] d)
    method internal static System.Boolean MostlyPrintable(System.Byte[] d, System.Int32 max = 256)
    method internal static System.Double Entropy(System.Byte[] data)
    method private System.Void ScanType(DseCecil.TypeDefinition type)
    method private ModScanner/Pass/PatchTarget CheckPatchAttributes(System.Collections.Generic.IEnumerable`1<DseCecil.CustomAttribute> attributes, System.String location, ModScanner/Pass/PatchTarget inherited)
    method private System.Void CheckJsonAttributes(System.Collections.Generic.IEnumerable`1<DseCecil.CustomAttribute> attributes, System.String location)
    method private static System.Boolean ContainsPointer(DseCecil.TypeReference type)
    method private System.Void ScanMethod(DseCecil.TypeDefinition type, DseCecil.MethodDefinition method, ModScanner/Pass/PatchTarget classTarget = )
    method private System.Void CheckTypeUse(System.String location, DseCecil.TypeReference declaring, System.String target)
    method private System.Void CheckString(System.String location, System.String value)
    method private static System.Boolean IsBase64Alphabet(System.String s)
    method private static System.Boolean IsDynamicCodeType(System.String typeName)
    method private static System.Boolean IsNetworkType(System.String typeName)
    method private System.Void CheckCall(System.String location, System.Collections.Generic.IList`1<DseCecil.Cil.Instruction> instructions, System.Int32 index, DseCecil.MethodReference mr, System.Collections.Generic.HashSet`1<DseCecil.Cil.Instruction> branchTargets)
    method private System.Void ReflectionExternal(System.String location, System.String target, System.Boolean newRule = False)
    method private System.Void Native(System.String location, System.String target, System.Boolean newRule = False)
    method private System.Void DynamicCode(System.String location, System.String target, System.Boolean newRule = False)
    method private System.Void Pending(System.String rule, System.String location, System.String target)
    method private System.Void Retiring(System.String capability, System.String location, System.String target, System.Boolean allowCapability = False, System.Boolean newRule = False)
    method private System.Boolean ClassifyDangerousTarget(System.String location, System.String target, System.String fullName)
    method private static System.Boolean IsThreadStart(System.String typeName, System.String methodName)
    method private System.Void ApplyRestriction(System.String rule, System.String reason, System.String location, System.String target)
    method private System.Void CheckPatchedRestriction(System.String location, ModScanner/Pass/PatchTarget patch)
    method private DseCecil.TypeDefinition ResolveGameType(System.String name)
    method private static DseCecil.CustomAttribute FindRestrictionAttribute(System.Collections.Generic.IEnumerable`1<DseCecil.CustomAttribute> attributes)
    method private static System.String RuleOf(DseCecil.CustomAttribute mark)
    method private static System.String ReasonOf(DseCecil.CustomAttribute mark)
    method private System.Boolean TryGetRestriction(DseCecil.MethodReference mr, System.String& rule, System.String& reason)
    method private static System.Boolean IsAllowedExternalName(System.String typeName)
    method private static System.Boolean IsAllowedExternalType(DseCecil.TypeReference type)
    method private System.Void ClassifyReceiver(System.String location, System.String target, System.Collections.Generic.IList`1<DseCecil.Cil.Instruction> instructions, System.Int32 index, DseCecil.MethodReference mr, System.Collections.Generic.HashSet`1<DseCecil.Cil.Instruction> branchTargets)
    method private DseCecil.TypeReference TypeofTarget(System.Collections.Generic.IList`1<DseCecil.Cil.Instruction> instructions, DseCecil.Cil.Instruction producer, System.Collections.Generic.HashSet`1<DseCecil.Cil.Instruction> branchTargets)
    method private DseCecil.Cil.Instruction ResolveThroughLocals(System.Collections.Generic.IList`1<DseCecil.Cil.Instruction> instructions, DseCecil.Cil.Instruction producer, System.Collections.Generic.HashSet`1<DseCecil.Cil.Instruction> branchTargets, System.Int32 depth = 0)
    method private static System.Boolean TryLocalIndex(DseCecil.Cil.Instruction ins, System.Boolean isLoad, System.Int32& index, System.Boolean allowAddress = False)
    method private System.Boolean TryResolveTypeSource(System.Collections.Generic.IList`1<DseCecil.Cil.Instruction> instructions, DseCecil.Cil.Instruction producer, System.Collections.Generic.HashSet`1<DseCecil.Cil.Instruction> branchTargets, DseCecil.TypeReference& type, System.String& literalName)
    method private System.Boolean IsKnownBareTypeName(System.String bare)
    method private System.Void ClassifyTypeReference(System.String location, System.String target, DseCecil.TypeReference type, System.Boolean newRule = False, System.String member = )
    method private System.Void ClassifyStringTarget(System.String location, System.String target, DseCecil.Cil.Instruction producer, System.Boolean newRule = False, System.String member = )
    method private System.Void ClassifyLiteralTypeName(System.String location, System.String target, System.String literal, System.Boolean newRule = False, System.String member = )
    method private System.Void ClassifyReflectedMember(System.String location, System.String target, System.String typeName, System.String member, System.Boolean newRule)
    method private static System.Boolean IsEs3Type(DseCecil.TypeReference type)
    method private System.Boolean IsExternalScope(DseCecil.TypeReference type)
    method private static System.Boolean IsGuardType(DseCecil.TypeReference type)
    method private static System.Boolean IsGuardTypeName(System.String name)
    method private static System.Boolean IsValueType(DseCecil.TypeReference type)
    method private static DseCecil.Cil.Instruction FindProducer(System.Collections.Generic.IList`1<DseCecil.Cil.Instruction> instructions, System.Int32 callIndex, System.Int32 argIndex, System.Int32 totalArgs, System.Collections.Generic.HashSet`1<DseCecil.Cil.Instruction> branchTargets)
    method private static System.Collections.Generic.HashSet`1<DseCecil.Cil.Instruction> BranchTargets(System.Collections.Generic.IList`1<DseCecil.Cil.Instruction> instructions)
    method private static System.Int32 PushCount(DseCecil.Cil.Instruction ins)
    method private static System.Int32 PopCount(DseCecil.Cil.Instruction ins)
    method private System.Void Capability(System.String capability, System.String location, System.String target)
    method private System.Void Hard(System.String flag, System.String location, System.String target)
    method private static System.Boolean StartsWith(System.Byte[] data, System.String ascii)
    method internal static System.Boolean ContainsAscii(System.Byte[] data, System.String ascii)
    method private static System.String Truncate(System.String s, System.Int32 max)
    method private static System.Void .cctor()
    method internal static System.Object <CheckPatchAttributes>g__Unwrap|13_0(DseCecil.CustomAttributeArgument argument) [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
    sealed class ModScanner/Pass/PatchTarget
      field public DseCecil.TypeReference Type
      field public System.String TypeName
      field public System.String MethodName
      method public ModScanner/Pass/PatchTarget Clone()
      method public System.Void .ctor()

public class ModScanResult
  field public System.Collections.Generic.HashSet`1<System.String> Capabilities
  field public System.Collections.Generic.List`1<ModScanFinding> Findings
  field public System.Collections.Generic.List`1<ModScanFinding> HardFlags
  field public System.String Error
  field public System.Int32 MethodsScanned
  field public System.Collections.Generic.List`1<ModScanFinding> Pending
  prop System.Boolean Refused { public get; no-set set; }
  prop System.Collections.Generic.List`1<System.String> DeprecatedCapabilities { public get; no-set set; }
  prop System.Boolean UsesDeprecatedCapability { public get; no-set set; }
  prop System.Boolean UsesDeprecatedReflection { public get; no-set set; }
  method public System.String FormatFindings(System.Int32 max = 12)
  method public System.Void .ctor()

public abstract sealed class ModSecurityDebug
  method public static System.String Scan(System.String idOrFolder) [QFSW.QC.CommandAttribute]
  method public static System.String Reflect() [QFSW.QC.CommandAttribute]
  method public static System.String Stop(System.String id) [QFSW.QC.CommandAttribute]
  method public static System.String Trust(System.String id = ) [QFSW.QC.CommandAttribute]
  method public static System.String SteamGuard() [QFSW.QC.CommandAttribute]
  method public static System.String TrustList() [QFSW.QC.CommandAttribute]
  method public static System.String TrustListLoad(System.String path) [QFSW.QC.CommandAttribute]
  method public static System.String TrustListFetch() [QFSW.QC.CommandAttribute]
  method public static System.String PreviewWarning() [QFSW.QC.CommandAttribute]
  method private static UnityEngine.Transform PreviewCanvasRoot()
  method public static System.String PreviewRefusal(System.String modId = "") [QFSW.QC.CommandAttribute]
  method public static System.String PreviewPrompt(System.String capabilities = "", System.Single uploadedDaysAgo = -1, System.Int32 ratings = 0) [QFSW.QC.CommandAttribute]

internal abstract sealed class ModSteamAuth
  field private static const System.Int32 MAX_TICKET_BYTES = 1024
  field private static const System.Single TIMEOUT_SECONDS = 20
  field private static System.Boolean issuing [System.ThreadStaticAttribute]
  field private static System.Int32 mainThreadId
  field private static Steamworks.Callback`1<Steamworks.GetAuthSessionTicketResponse_t> response
  field private static readonly System.Collections.Generic.Dictionary`2<System.String,ModSteamAuth/Pending> byMod
  prop static System.Boolean IsIssuing { internal get; no-set set; }
  prop static System.Boolean OnMainThread { private get; no-set set; }
  method internal static System.Void Install()
  method internal static System.Boolean Request(System.String serverIdentity, System.Action`1<System.Byte[]> onTicket)
  method private static System.Void OnResponse(Steamworks.GetAuthSessionTicketResponse_t r)
  method internal static System.Void Update()
  method internal static System.Void Cancel()
  method internal static System.Void CancelFor(System.String modId)
  method internal static System.Void CancelAll()
  method private static System.Void CancelTicket(ModSteamAuth/Pending p)
  method private static System.Void Answer(ModSteamAuth/Pending p, System.Byte[] ticket)
  method private static System.Void .cctor()
  sealed class ModSteamAuth/Pending
    field public System.String modId
    field public System.String label
    field public Steamworks.HAuthTicket handle
    field public System.Byte[] ticket
    field public System.Action`1<System.Byte[]> onResult
    field public System.Single deadline
    field public System.Boolean confirmed
    method public System.Void .ctor()

public abstract sealed class ModSteamGuard
  field public static const System.String HARMONY_ID = "dse.steamguard"
  field private static HarmonyLib.Harmony harmony
  field private static HarmonyLib.HarmonyMethod prefix
  field private static HarmonyLib.HarmonyMethod processPrefix
  field private static HarmonyLib.HarmonyMethod openUrlPrefix
  field private static System.Reflection.MethodBase openUrlMethod
  field private static readonly System.Collections.Generic.List`1<System.Reflection.MethodBase> guarded
  field private static readonly System.Collections.Generic.List`1<System.Reflection.MethodBase> guardedProcess
  field private static readonly System.Collections.Concurrent.ConcurrentQueue`1<System.ValueTuple`3<System.String,System.String,System.Boolean>> pending [System.Runtime.CompilerServices.TupleElementNamesAttribute(DseCecil.CustomAttributeArgument DseCecil.CustomAttributeArgument DseCecil.CustomAttributeArgument)]
  field private static readonly System.Collections.Generic.HashSet`1<System.String> reported
  field private static System.Int32 blockedCount
  field private static System.Int32 mainThreadId
  prop static System.Int32 GuardedCount { public get; no-set set; }
  prop static System.Int32 BlockedCount { public get; no-set set; }
  method public static System.Void Install()
  method public static System.Void Verify()
  method public static System.Void Drain()
  method private static System.Void Report(System.String modId, System.String call, System.Boolean process)
  method private static System.Void Handle(System.String modId, System.String call, System.Boolean process)
  method private static System.Boolean Prefix(System.Reflection.MethodBase __originalMethod)
  method private static System.Boolean PrefixOpenUrl(System.String url)
  method private static System.Boolean PrefixProcess(System.Reflection.MethodBase __originalMethod)
  method private static System.String CallingMod()
  method private static System.Void .cctor()

public enum ModSteamUse : System.Enum
  = None = 0
  = Capability = 1
  = WorkshopPublish = 2
  = Account = 3

public abstract sealed class ModTrustList
  field public static const System.String URL = "https://raw.githubusercontent.com/dragonpan2/probably-stolen-modding/main/trust-list.json"
  field private static const System.String PUBLIC_KEY_MODULUS_BASE64 = "td0YND9zDm46UuHrDQWwWahdYhsHkMOEXSxZXxPUtF1j/eQO77GMWE0Lp3FTKd1IbW6CPq1lsKJtSRs8I9Hbl4IUWg24c5jyVDM0wpymOCzajaKeKSPeh5ChVP9y1+KPgovKghWdHHyzeWBhGsNC//Y24HA2Sjkt8wezZTaNh8UeRS2oVwUGyH64YFUO8XYSnQIVXkEtP2tdpxTwPLwQHyp9dBEoY+Bs06WqKouqWpmAlABpsVl/fU9rPSaOLmJChCouh4ZKWNDRrmkgPAKN1oNAY9JfkCdK+O9zl6c1UjFujJvTa5ix3zf+Z7ymYuNlC6D9Jk5tK7GjbDrTo660Ew=="
  field private static const System.Int32 FETCH_TIMEOUT_SECONDS = 5
  field private static const System.Int32 STALE_AFTER_DAYS = 30
  field private static ModTrustList/Payload current
  field private static System.Boolean cacheLoaded
  field private static System.Boolean fetching
  field private static System.Action OnChanged [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Boolean <IsUnsignedDevList>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.String <LastFetchError>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field public static readonly System.Boolean WORKSHOP_VERIFIED_ONLY_CAPABILITIES
  field public static readonly System.String[] VerifiedOnlyCapabilities
  prop static System.Boolean IsConfigured { public get; no-set set; }
  prop static System.Boolean HasList { public get; no-set set; }
  prop static System.Nullable`1<System.DateTime> Issued { public get; no-set set; }
  prop static System.Boolean IsUnsignedDevList { public get; private set; }
  prop static System.String LastFetchError { public get; private set; }
  prop static System.String CachePath { private get; no-set set; }
  prop static System.Nullable`1<System.Double> CacheAgeHours { public get; no-set set; }
  prop static System.Boolean KillSwitchActive { public get; no-set set; }
  prop static System.String KillSwitchMessage { public get; no-set set; }
  prop static System.Boolean IsStale { public get; no-set set; }
  method public static System.Void LoadCache()
  method public static System.Collections.IEnumerator Fetch() [System.Runtime.CompilerServices.IteratorStateMachineAttribute(ModTrustList/<Fetch>d__36)]
  method private static System.Void Apply(System.String json, System.Boolean fromNetwork)
  method public static System.Boolean LoadUnsigned(System.String path, System.String& error) [ModRestrictedAttribute("loader-target", "replaces the trust list")]
  method public static ModListVerdict Check(System.String id, ModFingerprint fingerprint, System.UInt64 workshopId, System.UInt64 ownerSteamId, System.String& reason)
  method public static ModListVerdict Check(System.String id, System.String author, ModFingerprint fingerprint, System.UInt64 workshopId, System.UInt64 ownerSteamId, System.String& reason)
  method public static System.Collections.Generic.List`1<System.String> NeedsVerificationFor(ModSource source, System.Collections.Generic.IEnumerable`1<System.String> declared, ModListVerdict verdict)
  method public static System.Boolean TryFetchBlocking(System.Int32 timeoutMilliseconds) [ModRestrictedAttribute("loader-target", "stalls the game on the network")]
  method public static System.String AuthorKey(System.String author)
  method public static System.Boolean IsPaused(ModListVerdict verdict)
  method private static System.Boolean TryParse(System.String json, System.Boolean requireSignature, ModTrustList/Payload& payload, System.String& error)
  method private static System.Void Normalize(ModTrustList/Payload payload)
  method private static System.Boolean Verify(System.Byte[] data, System.Byte[] signature)
  method private static System.Nullable`1<System.DateTime> ParseIssued(System.String text)
  method public static System.String Describe()
  method private static System.Void .cctor()
  event System.Action OnChanged
  public class ModTrustList/BlockedEntry
    field public System.String id
    field public System.String hash
    field public System.String reason
    method public System.Void .ctor()
  public class ModTrustList/VerifiedEntry
    field public System.String id
    field public System.String hash
    method public System.Void .ctor()
  public class ModTrustList/WorkshopEntry
    field public System.String id
    field public System.String reason
    method public System.Void .ctor()
  public class ModTrustList/PublisherEntry
    field public System.String steamId
    field public System.String reason
    method public System.Void .ctor()
  public class ModTrustList/FileEntry
    field public System.String hash
    field public System.String reason
    method public System.Void .ctor()
  public class ModTrustList/AuthorEntry
    field public System.String author
    field public System.String reason
    method public System.Void .ctor()
  public class ModTrustList/KillSwitch
    field public System.Boolean allMods
    field public System.Boolean exceptVerified
    field public System.String message
    method public System.Void .ctor()
  public class ModTrustList/Payload
    field public System.String issued
    field public System.Collections.Generic.List`1<ModTrustList/BlockedEntry> blocked
    field public System.Collections.Generic.List`1<ModTrustList/VerifiedEntry> verified
    field public System.Collections.Generic.List`1<ModTrustList/WorkshopEntry> blockedWorkshopItems
    field public System.Collections.Generic.List`1<ModTrustList/PublisherEntry> blockedPublishers
    field public System.Collections.Generic.List`1<ModTrustList/FileEntry> blockedFiles
    field public System.Collections.Generic.List`1<ModTrustList/AuthorEntry> blockedAuthors
    field public ModTrustList/KillSwitch killSwitch
    method public System.Void .ctor()
   class ModTrustList/Envelope
    field public System.String payload
    field public System.String signature
    method public System.Void .ctor()

public abstract sealed class ModWarningUI
  field public static const System.Int32 TEXT_VERSION = 2
  field public static const System.String ES3_KEY = "modUiWarningAcceptedVersion"
  field private static const System.Single PANEL_WIDTH = 760
  field private static const System.Single BUTTON_WIDTH = 260
  field private static readonly UnityEngine.Color BACKDROP_COLOR
  field private static UnityEngine.GameObject backdrop
  field private static System.Boolean dontShowAgain
  field private static System.Boolean previewing
  prop static System.Boolean IsAccepted { public get; no-set set; }
  prop static System.Boolean IsOpen { public get; no-set set; }
  method public static System.Void ShowIfNeeded(UnityEngine.Transform canvasRoot)
  method public static System.Boolean ShowPreview(UnityEngine.Transform canvasRoot)
  method private static System.Boolean Show(UnityEngine.Transform canvasRoot, System.Boolean preview)
  method internal static UnityEngine.GameObject CreateDialog(UnityEngine.Transform canvasRoot, System.String id, System.Single width, CustomUIBuilder& builder)
  method private static System.Void Confirm()
  method public static System.Void Close()
  method private static System.Void .cctor()

public abstract sealed class ModWorkshop
  field public static const System.UInt32 MAIN_APP_ID = 4348910
  field public static const System.String HUB_URL = "https://steamcommunity.com/app/4348910/workshop/"
  field private static System.Action`1<System.UInt64> OnItemInstalled [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static System.Action OnDownloadsChanged [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static readonly System.Collections.Generic.HashSet`1<System.UInt64> pendingDownloads
  field private static Steamworks.Callback`1<Steamworks.ItemInstalled_t> itemInstalledCallback
  field private static Steamworks.Callback`1<Steamworks.DownloadItemResult_t> downloadResultCallback
  field private static Steamworks.CallResult`1<Steamworks.RemoteStorageUnsubscribePublishedFileResult_t> unsubscribeResult
  field private static System.Action`1<System.Boolean> pendingUnsubscribe
  field private static System.Action OnDetailsUpdated [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field private static Steamworks.CallResult`1<Steamworks.SteamUGCQueryCompleted_t> detailsResult
  field private static readonly System.Collections.Generic.Queue`1<Steamworks.PublishedFileId_t[]> detailsBatches
  field private static Steamworks.PublishedFileId_t[] detailsInFlight
  field private static readonly System.Collections.Generic.HashSet`1<System.UInt64> detailsPending
  field private static readonly System.Collections.Generic.HashSet`1<System.UInt64> detailsDone
  field private static readonly System.Collections.Generic.Dictionary`2<System.UInt64,System.String> previewUrls
  field private static readonly System.Collections.Generic.Dictionary`2<System.UInt64,ModWorkshop/ItemStats> itemStats
  field public static const System.String OWNERS_ES3_KEY = "workshopOwners"
  field private static System.Collections.Generic.Dictionary`2<System.UInt64,System.UInt64> owners
  field private static System.Boolean ownersDirty
  prop static System.Int32 PendingDownloads { public get; no-set set; }
  prop static System.Boolean IsAvailable { public get; no-set set; }
  method public static System.String ItemPageUrl(System.UInt64 publishedFileId)
  method public static System.Collections.Generic.List`1<System.ValueTuple`2<System.UInt64,System.String>> GetInstalledItems()
  method public static System.Void EnsureCallbacks()
  method private static System.Void OnSteamItemInstalled(Steamworks.ItemInstalled_t data)
  method private static System.Void OnSteamDownloadResult(Steamworks.DownloadItemResult_t data)
  method public static System.Void Unsubscribe(System.UInt64 publishedFileId, System.Action`1<System.Boolean> done) [ModRestrictedAttribute("loader-target", "unsubscribes a Workshop item, which only the player does")]
  method private static System.Void OnUnsubscribed(Steamworks.RemoteStorageUnsubscribePublishedFileResult_t data, System.Boolean ioFailure)
  method public static System.Void RequestDetails(System.Collections.Generic.IEnumerable`1<System.UInt64> publishedFileIds)
  method public static System.Boolean IsDetailsPending(System.UInt64 publishedFileId)
  method public static System.Boolean HasDetails(System.UInt64 publishedFileId)
  method public static System.Boolean TryGetPreviewUrl(System.UInt64 publishedFileId, System.String& url)
  method public static System.Boolean TryGetStats(System.UInt64 publishedFileId, ModWorkshop/ItemStats& stats)
  method private static System.Void EnsureOwners()
  method private static System.Void SaveOwners()
  method public static System.Boolean TryGetOwner(System.UInt64 publishedFileId, System.UInt64& ownerSteamId)
  method private static System.Void SendNextDetailsBatch()
  method private static System.Void OnDetailsReceived(Steamworks.SteamUGCQueryCompleted_t data, System.Boolean ioFailure)
  method private static System.Void FinishDetailsBatch(System.Boolean ok)
  method public static System.Void OpenItemPage(System.UInt64 publishedFileId)
  method public static System.Void OpenHub()
  method private static System.Void OpenUrl(System.String url)
  method private static System.Void .cctor()
  event System.Action`1<System.UInt64> OnItemInstalled
  event System.Action OnDownloadsChanged
  event System.Action OnDetailsUpdated
  public struct ModWorkshop/ItemStats : System.ValueType
    field public System.DateTime createdUtc
    field public System.UInt32 votesUp
    field public System.UInt32 votesDown
    prop System.UInt32 Ratings { public get; no-set set; }
   class ModWorkshop/OwnerStore
    field public System.Collections.Generic.List`1<System.String> entries
    method public System.Void .ctor()
```


### A.6 内容 JSON：ModLootFile / ModLootFileJson / ModLootListJson / ModLootEntryJson / ModLootPatchJson

```text
public class ModLootEntryJson
  field public System.String id
  field public System.Single weight
  method public System.Void .ctor()

public abstract sealed class ModLootFile
  field public static const System.String FOLDER = "LootTables"
  method public static System.Void Load(LoadedMod mod)
  method private static System.Boolean HasId(ModLootListJson list, System.String fileName, LoadedMod mod, System.String kind)
  method private static System.Boolean ApplyPatch(ModLootPatchJson patch, System.String modId, System.String fileName, LoadedMod mod)
  method private static System.Collections.Generic.List`1<LootEntry> ToEntries(ModLootEntryJson[] entries)

public class ModLootFileJson
  field public ModLootListJson[] tables
  field public ModLootListJson[] groups
  field public ModLootPatchJson[] patches
  method public System.Void .ctor()

public class ModLootListJson
  field public System.String id
  field public ModLootEntryJson[] entries
  method public System.Void .ctor()

public class ModLootPatchJson
  field public System.String table
  field public System.String group
  field public System.Boolean clear
  field public ModLootEntryJson[] add
  field public System.String[] remove
  field public ModLootEntryJson[] setWeight
  method public System.Void .ctor()
```


### A.7 通用 UI 工具箱：CustomUIManager / CustomUIBuilder / CustomUIWindow / CustomUIElement / CustomUIWindowFrame

```text
public class CustomUIBuilder
  field private readonly CustomUIManager manager
  field private readonly CustomUIWindow window
  field private readonly System.Collections.Generic.Stack`1<UnityEngine.RectTransform> parents
  field private readonly System.Collections.Generic.Stack`1<CustomUIBuilder/TabContext> tabContexts
  field private CustomUIElement <Last>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  prop CustomUIElement Last { public get; private set; }
  prop CustomUIWindow Handle { public get; no-set set; }
  prop UnityEngine.RectTransform CurrentParent { private get; no-set set; }
  prop UnityEngine.RectTransform CurrentContainer { public get; no-set set; }
  method public System.Void .ctor(CustomUIManager manager, CustomUIWindow window)
  method public System.Void .ctor(CustomUIManager manager, CustomUIWindow window, UnityEngine.RectTransform container)
  method public static System.Void ClearContainer(UnityEngine.RectTransform container)
  method public static System.Void RebuildLayout(UnityEngine.RectTransform root)
  method public CustomUIBuilder SetSize(System.Single width, System.Single height)
  method public CustomUIBuilder SetPosition(UnityEngine.Vector2 anchoredPosition)
  method public CustomUIBuilder Center()
  method public CustomUIBuilder OnClose(System.Action callback)
  method public CustomUIBuilder SetCloseOnEscape(System.Boolean value = True)
  method public CustomUIBuilder SetDraggable(System.Boolean draggable)
  method public CustomUIWindow Show()
  method public CustomUIWindow GetWindow()
  method public CustomUIBuilder UseMetaPrefabs(System.Boolean meta = True)
  method public CustomUIBuilder UseMachineryStyle(System.Boolean machinery = True)
  method private CustomUIElement Spawn(CustomUIManager/ElementKind kind, System.String id)
  method public CustomUIBuilder AddLabel(System.String text, System.String id = )
  method public CustomUIBuilder AddHeader(System.String text, System.String id = )
  method public CustomUIBuilder AddWarning(System.String text, System.String id = )
  method public CustomUIBuilder AddSeparator(System.String id = , System.Int32 verticalPadding = 0)
  method public CustomUIBuilder AddButton(System.String text, System.Action onClick, System.String id = )
  method public CustomUIBuilder AddCloseButton(System.Action onClick, System.String id = )
  method public CustomUIBuilder AddIconButton(UnityEngine.Sprite sprite, System.Single size, System.Action onClick, UnityEngine.Sprite highlightSprite = , System.String id = )
  method public CustomUIBuilder AddImage(UnityEngine.Sprite sprite, System.Single width = -1, System.Single height = -1, System.String id = )
  method public CustomUIBuilder AddImage(System.String spriteKey, System.Single width = -1, System.Single height = -1, System.String id = )
  method public CustomUIBuilder AddToggle(System.String label, System.Boolean initial, System.Action`1<System.Boolean> onChanged = , System.String id = )
  method public CustomUIBuilder AddSlider(System.Single min, System.Single max, System.Single initial, System.Action`1<System.Single> onChanged = , System.Boolean wholeNumbers = False, System.String id = )
  method public CustomUIBuilder AddInput(System.String placeholder, System.String initial = "", System.Action`1<System.String> onChanged = , System.String id = , System.Action`1<System.String> onTyping = )
  method public CustomUIBuilder AddDropdown(System.Collections.Generic.IList`1<System.String> options, System.Int32 initialIndex = 0, System.Action`1<System.Int32> onChanged = , System.String id = )
  method public CustomUIBuilder AddProgressBar(System.Single initial = 0, System.String id = )
  method public CustomUIBuilder AddSpace(System.Single pixels)
  method public CustomUIBuilder AddFlexibleSpace()
  method public CustomUIBuilder WithTooltip(System.String tooltipText)
  method private UnityEngine.GameObject NewChild(System.String name)
  method private static System.Void ConfigureGroup(UnityEngine.UI.HorizontalOrVerticalLayoutGroup group, System.Single spacing, UnityEngine.TextAnchor alignment = 0)
  method public CustomUIBuilder BeginRow(System.Single spacing = 4, UnityEngine.TextAnchor alignment = 0)
  method public CustomUIBuilder BeginColumn(System.Single spacing = 4, UnityEngine.TextAnchor alignment = 0)
  method public CustomUIBuilder BeginPanel(System.Single width = -1, System.Single height = -1, UnityEngine.TextAnchor alignment = 4, System.Single padding = 8, System.Single spacing = 4, System.String id = )
  method public CustomUIBuilder BeginGrid(System.Int32 columns, System.Single cellWidth, System.Single cellHeight, System.Single spacing = 4)
  method public CustomUIBuilder BeginScroll(System.Single height)
  method public CustomUIBuilder BeginScrollFlexible(System.Single minHeight = 0)
  method private CustomUIBuilder BeginScrollInternal(System.Action`1<UnityEngine.UI.LayoutElement> configure)
  method public CustomUIBuilder End()
  method public CustomUIBuilder BeginTabs(System.Single spacing = 4)
  method public CustomUIBuilder BeginTab(System.String tabName)
  method public CustomUIBuilder EndTabs()
  method private static System.Void SelectTab(CustomUIBuilder/TabContext ctx, System.Int32 index)
   class CustomUIBuilder/TabContext
    field public UnityEngine.RectTransform tabBar
    field public UnityEngine.RectTransform pageHost
    field public System.Collections.Generic.List`1<System.ValueTuple`2<UnityEngine.UI.Button,UnityEngine.GameObject>> tabs [System.Runtime.CompilerServices.TupleElementNamesAttribute(DseCecil.CustomAttributeArgument DseCecil.CustomAttributeArgument)]
    method public System.Void .ctor()

public class CustomUIElement
  field public System.String id
  field public UnityEngine.GameObject root
  field public TMPro.TextMeshProUGUI text
  field public UnityEngine.UI.Image image
  field public UnityEngine.UI.Button button
  field public UnityEngine.UI.Toggle toggle
  field public UnityEngine.UI.Slider slider
  field public TMPro.TMP_InputField input
  field public TMPro.TMP_Dropdown dropdown
  field public CustomUIProgressBar progressBar
  field private static const System.Single DISABLED_ALPHA = 0.45
  prop System.Boolean IsAlive { public get; no-set set; }
  prop UnityEngine.RectTransform Rect { public get; no-set set; }
  method public static CustomUIElement Bind(UnityEngine.GameObject go, System.String id)
  method private System.Boolean Warn(System.Boolean missing, System.String what)
  method public CustomUIElement SetVisible(System.Boolean visible)
  method public CustomUIElement SetInteractable(System.Boolean interactable)
  method public CustomUIElement SetText(System.String value)
  method public System.String GetText()
  method public CustomUIElement SetTextColor(UnityEngine.Color color)
  method public CustomUIElement SetSprite(UnityEngine.Sprite sprite)
  method public CustomUIElement SetSprite(System.String spriteKey)
  method public CustomUIElement SetImageColor(UnityEngine.Color color)
  method public CustomUIElement OnClick(System.Action callback)
  method public System.Boolean GetBool()
  method public CustomUIElement SetBool(System.Boolean value, System.Boolean notify = False)
  method public CustomUIElement OnToggle(System.Action`1<System.Boolean> callback)
  method public System.Single GetFloat()
  method public CustomUIElement SetFloat(System.Single value, System.Boolean notify = False)
  method public CustomUIElement OnSlider(System.Action`1<System.Single> callback)
  method public System.String GetString()
  method public CustomUIElement SetString(System.String value, System.Boolean notify = False)
  method public CustomUIElement OnInput(System.Action`1<System.String> callback)
  method public CustomUIElement OnInputChanged(System.Action`1<System.String> callback)
  method public System.Int32 GetIndex()
  method public CustomUIElement SetIndex(System.Int32 index, System.Boolean notify = False)
  method public CustomUIElement SetOptions(System.Collections.Generic.IList`1<System.String> options)
  method public CustomUIElement OnDropdown(System.Action`1<System.Int32> callback)
  method public CustomUIElement SetProgress(System.Single normalized, System.String labelText = )
  method public CustomUIElement SetTooltip(System.String tooltipText)
  method public CustomUIElement SetPreferredSize(System.Single width, System.Single height)
  method public CustomUIElement SetFixedWidth(System.Single width)
  method public CustomUIElement SetFlexible(System.Single width, System.Single height)
  method public System.Void .ctor()

public class CustomUIManager : UnityEngine.MonoBehaviour
  field private static CustomUIManager <Instance>k__BackingField [System.Runtime.CompilerServices.CompilerGeneratedAttribute]
  field public static const System.String LAYER_FRONT = "front"
  field public static const System.String LAYER_PAPER = "paper"
  field public static const System.String LAYER_REAR = "rear"
  field public static const System.String LAYER_META = "meta"
  field public static const System.String LAYER_MENU = "menu"
  field public static const System.String LAYER_OVERLAY = "overlay"
  field public UnityEngine.GameObject windowPrefab [UnityEngine.HeaderAttribute("Element prefabs (see docs/custom-ui.md for each prefab's contract)")]
  field public UnityEngine.GameObject labelPrefab
  field public UnityEngine.GameObject buttonPrefab
  field public UnityEngine.GameObject imagePrefab
  field public UnityEngine.GameObject togglePrefab
  field public UnityEngine.GameObject sliderPrefab
  field public UnityEngine.GameObject inputFieldPrefab
  field public UnityEngine.GameObject dropdownPrefab
  field public UnityEngine.GameObject progressBarPrefab
  field public UnityEngine.GameObject scrollViewPrefab
  field public UnityEngine.GameObject tooltipPrefab
  field public UnityEngine.GameObject closeButtonPrefab
  field public UnityEngine.GameObject metaButtonPrefab [UnityEngine.HeaderAttribute("Meta element prefabs (options-menu look)")]
  field public UnityEngine.GameObject metaDropdownPrefab
  field public UnityEngine.GameObject metaScrollViewPrefab
  field public UnityEngine.GameObject metaSeparatorPrefab
  field public UnityEngine.GameObject metaSliderPrefab
  field public UnityEngine.GameObject metaTMPElementPrefab
  field public UnityEngine.GameObject metaTMPHeaderPrefab
  field public UnityEngine.GameObject metaTMPWarningPrefab
  field public UnityEngine.GameObject metaTogglePrefab
  field public UnityEngine.GameObject metaCloseButtonPrefab
  field public UnityEngine.GameObject metaTextfieldPrefab
  field public UnityEngine.GameObject metaPanelPrefab
  field public UnityEngine.Sprite spriteGreenCheck
  field public UnityEngine.Sprite spriteRedXMark
  field public UnityEngine.Sprite spriteMagnifier
  field public UnityEngine.Sprite spriteMagnifierHL
  field public UnityEngine.Sprite spriteWarning
  field public UnityEngine.Sprite spriteSetting
  field public UnityEngine.Sprite spriteSettingHL
  field public UnityEngine.Sprite spriteSteam
  field public UnityEngine.Sprite spriteFile
  field public UnityEngine.GameObject optionUIPrefab [UnityEngine.TooltipAttribute("Window prefab for the game options (GameOptionUIManager): CustomUIWindowFrame on the root, Content with a VerticalLayoutGroup.")]
  field public UnityEngine.GameObject networkUIPrefab [UnityEngine.TooltipAttribute("Window prefab for Wild's Network (WildNetworkUI): CustomUIWindowFrame plus WildNetworkFrame on the root. Generated by Build > Generate Wild Network UI Prefab.")]
  field public UnityEngine.GameObject newGameSpecializationPrefab [UnityEngine.TooltipAttribute("Window prefab for the new game specialization step (NewGameSpecializationUI, menu scene): CustomUIWindowFrame plus NewGameSpecializationFrame on the root. Generated by Build > Generate New Game Specialization UI Prefab.")]
  field public UnityEngine.GameObject newGamePerksPrefab [UnityEngine.TooltipAttribute("Window prefab for the new game perks step (NewGamePerksUI, menu scene): CustomUIWindowFrame plus NewGamePerksFrame on the root. Generated by Build > Generate New Game Perks UI Prefab.")]
  field public UnityEngine.GameObject newGameDifficultyPrefab [UnityEngine.TooltipAttribute("Window prefab for the new game difficulty step (NewGameDifficultyUI, menu scene): CustomUIWindowFrame plus NewGameDifficultyFrame on the root. Generated by Build > Generate New Game Difficulty UI Prefab.")]
  field public UnityEngine.GameObject creditsPrefab [UnityEngine.TooltipAttribute("Window prefab for the credits screen (CreditsUI, menu scene): CustomUIWindowFrame plus CreditsFrame on the root. Generated by Build > Generate Credits UI Prefab.")]
  field public UnityEngine.GameObject loadGamePrefab [UnityEngine.TooltipAttribute("Window prefab for the load game screen (LoadGameUI, menu scene): CustomUIWindowFrame plus LoadGameFrame on the root. Generated by Build > Generate Load Game UI Prefab.")]
  field public System.Boolean testMode [UnityEngine.HeaderAttribute("Test mode")] [UnityEngine.TooltipAttribute("Dev aid: opens a showcase window on startup with one of each assigned prefab, for visual checking.")]
  field private UnityEngine.Canvas overlayCanvas [UnityEngine.HeaderAttribute("Persistent overlay")] [UnityEngine.TooltipAttribute("Canvas for LAYER_OVERLAY windows and the tooltip. Created at runtime if left empty. Must be a child of this object so it persists.")] [UnityEngine.SerializeField]
  field private System.Collections.Generic.List`1<CustomUIManager/SpriteEntry> spriteEntries [UnityEngine.HeaderAttribute("Sprites (string key -> sprite, same idea as SpriteDict)")] [UnityEngine.SerializeField]
  field private readonly System.Collections.Generic.Dictionary`2<System.String,UnityEngine.Sprite> spriteDict
  field private static readonly System.Collections.Generic.Dictionary`2<System.String,CustomUICanvasAnchor> anchors
  field private readonly System.Collections.Generic.Dictionary`2<System.String,CustomUIWindow> windowsById
  field private readonly System.Collections.Generic.List`1<CustomUIWindow> windowOrder
  field private UnityEngine.GameObject tooltipInstance
  field private TMPro.TextMeshProUGUI tooltipText
  field private CustomUITooltipTrigger tooltipOwner
  field private UnityEngine.GameObject holdRingInstance
  field private UnityEngine.UI.Image holdRingFill
  field private static UnityEngine.Sprite holdRingSprite
  field private static const System.Single HOLD_RING_SIZE = 40
  field private static System.Int32 consumedEscapeFrame
  field private System.Collections.Generic.Dictionary`2<System.String,UnityEngine.Sprite> metaSprites
  field private static const System.Single DEFAULT_TOOLTIP_MAX_TEXT_WIDTH = 360
  field private static const System.Single DEFAULT_TOOLTIP_PADDING = 12
  field private static readonly UnityEngine.Color DEFAULT_TOOLTIP_PLATE
  field private static readonly UnityEngine.Color DEFAULT_TOOLTIP_BORDER
  field private static readonly UnityEngine.Color DEFAULT_TOOLTIP_TEXT
  prop static CustomUIManager Instance { public get; private set; }
  prop System.Collections.Generic.IReadOnlyDictionary`2<System.String,UnityEngine.Sprite> MetaSprites { public get; no-set set; }
  method public static System.Boolean IsMetaLayer(System.String layerId)
  method public UnityEngine.GameObject GetPrefab(CustomUIManager/ElementKind kind, System.Boolean meta)
  method private System.Void Awake()
  method private System.Void Start()
  method private System.Void CreateTestWindow()
  method private System.Void OnDestroy()
  method private System.Void OnSceneUnloaded(UnityEngine.SceneManagement.Scene scene)
  method private System.Void Update()
  method public static CustomUIBuilder Window(System.String id, System.String title = , System.String layerId = "overlay")
  method public CustomUIBuilder CreateWindow(System.String id, System.String title = , System.String layerId = "overlay", UnityEngine.GameObject windowPrefabOverride = , CustomUIManager/Style style = 0)
  method public UnityEngine.GameObject SpawnElement(CustomUIManager/ElementKind kind, UnityEngine.Transform parent, CustomUIWindow window, System.String name)
  method public CustomUIBuilder BuildInto(UnityEngine.RectTransform container, System.Boolean useMetaPrefabs = True, System.String id = )
  method public CustomUIWindow GetWindow(System.String id)
  method public System.Boolean IsOpen(System.String id)
  method public System.Void CloseWindow(System.String id)
  method public System.Void CloseAllWindows()
  method public CustomUIElement GetElement(System.String windowId, System.String elementId)
  method public System.Void NotifyWindowClosed(CustomUIWindow window)
  method private System.Void PruneDeadWindows()
  method private System.Void HandleEscape()
  method public System.Boolean HasEscapeTarget()
  method public static System.Void RegisterAnchor(CustomUICanvasAnchor anchor)
  method public static System.Void UnregisterAnchor(CustomUICanvasAnchor anchor)
  method public static System.Collections.Generic.List`1<System.String> GetAvailableLayers()
  method private CustomUICanvasAnchor ResolveAnchor(System.String layerId)
  method private UnityEngine.RectTransform OverlayRoot()
  method public UnityEngine.RectTransform GetLayerRoot(System.String layerId)
  method public static System.Boolean HasLayer(System.String layerId)
  method private System.Void EnsureOverlayCanvas()
  method public static UnityEngine.UI.CanvasScaler AddScreenScaler(UnityEngine.GameObject canvasObject)
  method private System.Void BuildSpriteDict()
  method private System.Void BuildMetaSprites()
  method public UnityEngine.Sprite GetSprite(System.String key)
  method public UnityEngine.Sprite GetSprite(System.String key, System.Boolean quiet)
  method public UnityEngine.Sprite GetModSprite(System.String modId, System.String spriteKey)
  method public UnityEngine.Sprite GetModSprite(System.String modId, System.String spriteKey, System.Boolean quiet)
  method public System.Void ShowTooltip(System.String text, CustomUITooltipTrigger owner)
  method private static UnityEngine.GameObject BuildDefaultTooltip(UnityEngine.RectTransform parent)
  method public System.Void HideTooltip(CustomUITooltipTrigger owner)
  method private System.Void UpdateTooltip()
  method private System.Void PositionTooltip()
  method public System.Void ShowHoldRing(System.Single progress)
  method private System.Void FollowDock(UnityEngine.Transform popup)
  method public System.Void HideHoldRing()
  method private System.Void EnsureHoldRing()
  method private UnityEngine.UI.Image CreateHoldRingImage(System.String name, UnityEngine.RectTransform parent, UnityEngine.Sprite sprite)
  method private UnityEngine.Sprite GetHoldRingSprite()
  method public System.Void .ctor()
  method private static System.Void .cctor()
  public enum CustomUIManager/Style : System.Enum
    = Auto = 0
    = Game = 1
    = Meta = 2
    = Machinery = 3
  public enum CustomUIManager/ElementKind : System.Enum
    = Label = 0
    = Button = 1
    = CloseButton = 2
    = Image = 3
    = Toggle = 4
    = Slider = 5
    = Input = 6
    = Dropdown = 7
    = ProgressBar = 8
    = ScrollView = 9
    = Header = 10
    = Warning = 11
    = Separator = 12
    = Panel = 13
  public class CustomUIManager/SpriteEntry
    field public System.String key
    field public UnityEngine.Sprite sprite
    method public System.Void .ctor()

public class CustomUIWindow
  field public System.String id
  field public System.String layerId
  field public UnityEngine.GameObject root
  field public CustomUIWindowFrame frame
  field public System.Boolean closeOnEscape
  field public System.Boolean useMetaPrefabs
  field public System.Boolean useMachineryStyle
  field public System.Action onClose
  field private readonly System.Collections.Generic.Dictionary`2<System.String,CustomUIElement> elements
  prop System.Boolean IsAlive { public get; no-set set; }
  prop System.Boolean IsVisible { public get; no-set set; }
  prop UnityEngine.RectTransform Rect { public get; no-set set; }
  prop UnityEngine.RectTransform ContentRoot { public get; no-set set; }
  method public System.Void RegisterElement(CustomUIElement element)
  method public CustomUIElement Get(System.String elementId)
  method public System.Void Show()
  method public System.Void Hide()
  method public System.Void Toggle()
  method public System.Void Close()
  method public System.Void SetTitle(System.String title)
  method public System.Void SetSize(System.Single width, System.Single height)
  method public System.Void SetPosition(UnityEngine.Vector2 anchoredPosition)
  method public System.Void Center()
  method public System.Void BringToFront()
  method public System.Void .ctor()

public class CustomUIWindowFrame : UnityEngine.MonoBehaviour
  field public UnityEngine.RectTransform contentRoot [UnityEngine.TooltipAttribute("Where builder content is instantiated. Should carry a VerticalLayoutGroup (childControlWidth/Height on, childForceExpandHeight off).")]
  field public TMPro.TextMeshProUGUI titleText [UnityEngine.TooltipAttribute("Optional title text on the window header.")]
  field public UnityEngine.UI.Button closeButton [UnityEngine.TooltipAttribute("Optional close button. CustomUIWindow wires it to Close() automatically.")]
  field public UIDragHandler dragHandle [UnityEngine.TooltipAttribute("Optional drag handler (usually on the header). Toggled by CustomUIBuilder.SetDraggable.")]
  method public System.Void .ctor()
```


---

### 附录 B：原始证据文件索引（`docs/recon/raw/`）

| 文件 | 内容 |
|---|---|
| `raw/il-loader-discovery.txt` | ModLoader.LoadModDll / AnyReferencesIMod / IsWellFormed / ContainsBytes 的 IL（发现与实例化规则） |
| `raw/il-loader-flow.txt` | LoadDiscoveredMods / LocalModFolders / WorkshopModFolders / LoadModFromFolder / ValidatePrerequisites / LoadTextures / LoadLocalization |
| `raw/il-loader-manifest.txt` | ParseManifestCore（manifest schema 权威来源） |
| `raw/il-loader-assets.txt` | Awake / Start / EvaluateTrust / LoadTextures / LoadPaperTextures / ParseCsvValue |
| `raw/il-trust.txt` | ModTrust.EnsureLoaded / Get / CompareFiles |
| `raw/il-order.txt` | LoadModOrder / SetModEnabled / ApplySavedOrder / IsModEnabled（ES3 “modOrder”） |
| `raw/il-config.txt` | ModConfig.For / Find / Load / Save（含配置文件格式） |
| `raw/il-config2.txt` | ModConfig.get_FilePath / get_RootFolder |
| `raw/il-configwindow.txt` | ModConfigWindow.Open / Apply（window id / Apply 流程） |
| `raw/il-gameoption.txt` | GameOptionId / GameOptionSectionId / AddGameOptionToggle |
| `raw/il-helper-data.txt` | ModHelper.GetLocalized / ModData / GetConfig / PlaySound |
| `raw/il-helper-paths.txt` | GetModFolder / GetModDataFolder / SafeFolderName / WriteModDataFileText / StartCoroutineInternal |
| `raw/il-helper-coroutines.txt` | ModHelper 协程 / 主线程队列相关 IL |
| `raw/il-loot.txt` | ModLootFile.Load / HasId / ApplyPatch / ToEntries |
| `raw/il-sounds2.txt` | LoadSoundsCoroutine（Sounds 目录、音频格式、注册） |
| `raw/il-paperbooks.txt` | PaperBookRegistry.LoadMod / EnsureHooked |
| `raw/il-booksfolder.txt` | PaperBookRegistry.BooksFolder |
| `raw/il-progressbar.txt` | CustomUIBuilder.AddProgressBar / AddSlider |
| `raw/il-progressbar2.txt` | CustomUIElement.SetProgress / SetFloat / GetFloat |
| `raw/il-getsprite.txt` | CustomUIManager.GetSprite / GetModSprite（“modId:key” 语法） |
| `raw/il-capability.txt` | ModCapability.IsKnown / DisplayName / RiskOf / cctor 数组 |
| `raw/il-validid.txt` | ModLoader.IsValidModId / GetModLabel / ListedAssemblyNames / PrerequisiteAssemblyNames |
| `raw/il-lifecycle-callers.txt` | Init / OnEnable / OnDisable 的调用点 |
| `raw/il-assets-events.txt` | OnModAssetsLoaded / OnLootTablesLoaded 触发点 |
| `raw/il-moddata-callers.txt` | ModData 文件 API 与 ModReflect 的提示字符串 |
| `raw/mod-freeperks-members.txt` | FreeStartingPerks（最小真实 mod）类型 / 成员 / 特性 |
| `raw/il-mod-freeperks.txt` | FreeStartingPerks 的 Init / OnEnable / 补丁 IL |
| `raw/mod-vma-members.txt` | VanillaMachineAnimations 类型 / 成员 / 全部 HarmonyPatch 目标（机器补丁权威样例） |
| `raw/modusage-vma.txt` | VMA 对 CustomUI* / ModConfig 的使用统计 |
| `raw/modusage-hologram.txt` | HologramTrade 对 CustomUI* 的使用 |
| `raw/modusage-deepseek.txt` | DeepSeekMemoryMerchant 对 ModLog / CustomUI* / ModItemDirectory 的使用 |
| `raw/modusage-pen.txt` | Pen_mod_QoL_Tweaks 手动 Harmony 用法 |
| `raw/96-mod-vma-patch-il.txt` | VMA 补丁方法 IL（机器周期 / 加热 / UI） |

> 以上 `raw/` 目录内另有机器侦察（task-1）产出的 `10-*`、`60-*`、`61-*`、`62-*`、`63-*`、`80-*`、`90-*`、`91-*`、`100-*`~`107-*` 等文件；本报告引用但不复制其内容。
