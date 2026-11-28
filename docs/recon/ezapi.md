# Recon B：EZapi 框架 / MelonLoader / 原生 ModLoader / 机器类 Mod 侦察

- 目标游戏：《深空当铺：可能是偷的》(Probably Stolen)，Steam appid 4348910，安装于 `D:\SteamLibrary\steamapps\common\Probably Stolen`
- 侦察范围：EZapi 的真实身份、安装前提、API 表面、现有 Mod 样例、机器/生产/夜间类既有 mod
- 方法：只读（未运行游戏、未执行任何下载的 exe）；对游戏与 Mod 程序集使用 Mono.Cecil（`DseCecil.dll`）读元数据；网络用 GitHub API / 官方文档仓 / xmodhub 镜像；Nexus 直连被 Cloudflare 403 拦截
- 产出时间：2026-11-28

---

## 0. 一句话结论（给主计划）

**不需要 MelonLoader，也不需要 EZapi。** 本机游戏是 **Mono 构建 + 游戏内置原生 ModLoader**（0.46D）；EZapi 是 **IL2CPP + MelonLoader 时代（demo/早期构建）的社区框架**，其 DLL 入口是 `MelonLoader.MelonMod`、引用 `Il2Cppmscorlib`/`Il2CppInterop`，在 Mono + 原生 ModLoader 下**无法加载也没有入口**。我们的机器/生产 mod 应直接写原生 `IMod`，用 `ModHook` + `ModHelper` + `CustomUIManager` + Harmony；官方样例里已有一个**可编译的“进度型机器”** 完整范本。

置信度：**高**（多重独立证据，见 §4）。

---

## 1. 当前游戏环境事实（实测）

| 事实 | 证据 | 置信度 |
|---|---|---|
| Mono 构建，非 IL2CPP | 存在 `Probably Stolen_Data\Managed\Assembly-CSharp.dll`（4,820,224 B）、`MonoBleedingEdge\`；**不存在** `GameAssembly.dll` 与 `Probably Stolen_Data\il2cpp_data\` | 高 |
| Unity 2021.3.45f2 | `Player.log`：`Initialize engine version: 2021.3.45f2 (88f88f591b2e)` | 高 |
| 游戏自报版本 **0.46D** | `Probably Stolen_Data\globalgamemanagers` 内含字符串 `0.46D`（无 `1.0.0.x` 字符串）；官方 API 变更日志明确“在 100-Rev14 之前，无论实际版本是什么，游戏报告的都是 `0.46D`” — [APIChanges.zh-CN.md](https://github.com/dragonpan2/probably-stolen-modding/blob/main/APIChanges.zh-CN.md) | 高 |
| 自带**原生 ModLoader**，不依赖 MelonLoader | `Player.log`：`[ModLoader] 16 mod(s) enabled` / `Found 0 mod folder(s) in .../Mods` / `Found 16 installed Workshop item(s)` / `Loading: X.dll` / `Harmony: N method(s) patched` / `Initialized: 名称 v版本`；`Assembly-CSharp.dll` 内含 `IMod`、`ModLoader`、`LoadedMod`、`ModManifest`、`ModHelper`、`ModConfig`、`ModUIManager`、`ModLog`、`ModHook`、`ModReflect`、`ModScanner`、`ModSteamGuard`、`ModWorkshop` 等 56 个 Mod 相关类型 | 高 |
| 未安装 MelonLoader | 游戏根目录只有 `Mods\`（空）、`MonoBleedingEdge\`、`Probably Stolen_Data\`、exe、`UnityPlayer.dll` | 高 |
| 16 个已启用 mod 全部是“原生 Mono mod” | 逐个反射 16 个创意工坊 DLL 的 AssemblyReferences：全部为 `netstandard`/`mscorlib` + `Assembly-CSharp` + `0Harmony`（+ Unity 模块）；**没有任何一个引用 MelonLoader 或 Il2Cpp*** | 高 |
| 本地 mod 目录结构约定 | `Player.log` 显示本地 mod 从 `<游戏根>\Mods\` 读取；创意工坊 mod 位于 `D:\SteamLibrary\steamapps\workshop\content\4348910\<id>\`，结构 = `manifest.xml` + DLL + `Localization\*.csv` + `Textures\` + 数据文件 | 高 |
| 模组配置/数据落盘位置 | `%AppData%\..\LocalLow\Questing Goose Studio\Probably Stolen\` 下有 `ModConfigs\`、`ModData\`、`mod-trust-list.json`、`mod-audit.log` | 高 |

> 附注：`Managed\` 里的 `0Harmony.dll` 与 `DseCecil.dll` 都是游戏自带（`ScriptingAssemblies.json` 中列出），即游戏的 ModLoader/扫描器自身使用 Harmony + Cecil，不是外部注入物。官方文档也把 `DseCecil` 调用计为 `files` 能力 — [APIChanges.zh-CN.md](https://github.com/dragonpan2/probably-stolen-modding/blob/main/APIChanges.zh-CN.md)。

---

## 2. EZapi 的确切身份

| 项 | 值 | 来源 | 置信度 |
|---|---|---|---|
| Nexus mod id | **1111**（`https://www.nexusmods.com/probablystolen/mods/1111`） | 任务线索 + xmodhub 页面图片路径含 `1111-…`（与 Nexus 图片命名规则一致） | 高 |
| 名称 | `EZapi` | xmodhub 镜像页标题 | 高 |
| 作者/维护者 | **DarKn3ght**（Nexus 显示名）；GitHub 组织/账号 `Commoner-ai` | [xmodhub EZapi 页](https://www.xmodhub.cn/game-mods/probably-stolen-mods/ezapi/)；[GitHub API](https://api.github.com/repos/Commoner-ai/EZapi) | 高 |
| 最新版本 | **0.1.87-preview.1**（程序集版本 `0.1.87`） | [GitHub release v0.1.87-preview.1](https://github.com/Commoner-ai/EZapi/releases/tag/v0.1.87-preview.1)（published 2026-10-23T14:35:56Z）；DLL 内 `AssemblyFileVersion 0.1.87.0` | 高 |
| 最后更新 | 2026-10-23（xmodhub：2026-10-23 14:56:09 北京时间） | 同上 + xmodhub 镜像 | 高 |
| 目标运行时 | **IL2CPP + MelonLoader**（安装文档原文：“为游戏的 IL2CPP 版本安装兼容的 MelonLoader 版本”；需求 “使用 .NET 6 运行时的兼容 MelonLoader 安装”“离线校验器需要 .NET 8”） | [xmodhub 镜像的描述原文](https://www.xmodhub.cn/game-mods/probably-stolen-mods/ezapi/)（Nexus 描述的中英双语文案）、game.zip 内 [INSTALL.zh-CN.md](https://github.com/Commoner-ai/EZapi/blob/v0.1.87-preview.1/docs/install-and-debug.zh-CN.md) | 高 |
| 依赖 | `MelonLoader 0.7.3.0`、`0Harmony 2.10.2.0`、`Il2CppInterop.Runtime/Common 1.5.1.0`、`Il2Cppmscorlib 4.0.0.0`、`Il2CppSystem`、`System.Text.Json 6`、`Unity.Localization`、`Unity.ResourceManager`、TMP/UI 等 | EZapi.dll 程序集引用表（Mono.Cecil 实测） | 高 |
| 是否自带注入器 | **否**。必须先自行安装 MelonLoader，EZapi 只是 `Mods/EZapi.dll` 一个 MelonMod | INSTALL 原文；DLL 入口 `EZapi.EZapiBootstrap : MelonLoader.MelonMod` | 高 |
| 开源/许可 | MIT（框架源码另行获取；发布仓库为文档/示例/索引；发布包含 `frameworkSourceIncluded: false`） | [GitHub repo](https://github.com/Commoner-ai/EZapi)（topics 含 `melonloader`）、`verification.json` | 高 |
| 包完整性 | game.zip SHA256 `e4f6dc7d4d5c7085aa6d78e6c5c8b4282e4f7ffd99120ceefee964d1b881ecf4`；`Mods/EZapi.dll` SHA256 `f77382f3505352417d2ab1f503ac0f43312d3b6d2675fc4c710f54ceb422e00e`（与包内 `files.sha256.json` 一致，已实测比对通过） | 本地实测 + [release assets](https://api.github.com/repos/Commoner-ai/EZapi/releases) | 高 |
| 实机验收状态 | **未完成**：`offlineVerified: true`，`nativeRuntimeVerified: false`，release 自述“当前 DLL 的完整游戏内验收仍待完成” | `verification.json`、release body | 高 |

### 2.1 Nexus 页面原始描述（要点摘录，来自 xmodhub 镜像的 Nexus 双语文案）

> “EZapi 是 Probably Stolen 的一个模组框架，提供 DLL API、JSON 内容包、原生 UI 工具和可选调试功能……玩家安装一个 EZapi DLL。开发者可以下载单独的开发者包。”
>
> 主要特色：物品注册（DLL 工厂或 JSON 声明，属性/类别/标签/描述/图标/本地化）、玩法 API（库存、容器、战利品表、物品交互、**机器、配方、进度**、对话、电话联系人、供应商、持久化 mod 数据）、原生 UI 辅助与预览、可扩展接口（服务浏览、阵营声望、自适应出发按钮）、本地化（双语声明或 CSV）、可选调试工具（查验物品/库存、生成物品、导出诊断、UI 预览、+10,000 信用点）、AI 友好文档。
>
> 安装：**为游戏的 IL2CPP 版本安装兼容的 MelonLoader 版本** → 关游戏 → 解压游戏包 → 把 `Mods/EZapi.dll` 复制到游戏 Mods 文件夹 → 按各 mod 说明安装依赖它的 mod。只保留一份 EZapi.dll；附带的安装脚本可校验 DLL 并备份旧版。
>
> 需求：**使用受支持 IL2CPP 运行时的 Probably Stolen**；适用 MelonLoader 的 **.NET 6** 运行时；离线校验器/开发检查需要 **.NET 8**。

来源：[xmodhub EZapi 页](https://www.xmodhub.cn/game-mods/probably-stolen-mods/ezapi/)（Nexus `mods/1111` 的中文镜像，含英文原文）。置信度：**中**（镜像而非 Nexus 原页；Nexus 直连 403 Cloudflare，本环境取不到原页）。

### 2.2 官方安装步骤（EZapi 自己的 game.zip 内文档）

- 先装“游戏适用的 **MelonLoader IL2CPP .NET6**”
- 游戏退出后把 `Mods/EZapi.dll` 放到游戏 `Mods`；或运行 `Install-EZapi.ps1 -GameDir '<游戏目录>'`（校验哈希、备份旧 DLL 到 `UserData/EZapi/Backups`）
- 开发工具：开发者包内运行 `Set-EZapiDeveloperTools.ps1`，或放 `UserData/EZapi/developer-tools.json` = `{"enabled": true, "regressionFixtures": false}`；重启后左上角出现“EZapi 调试”按钮，开发面板有“信用点 +10,000”
- 示例内容包：`examples/ContentPacks` 复制到 `Mods/EZapiPacks`（`Mods/EZapiPacks` 为其内容包目录）
- 诊断：`UserData/EZapi/diagnostics.json`，配 `MelonLoader/Latest.log`
- 卸载/更新：确认依赖它的 mod 与存档内容已按作者说明处理；不要直接删真实存档里的标签

来源：本地已下载并解包的 `EZapi-0.1.87-preview.1-game.zip`（`INSTALL.zh-CN.md` / `INSTALL.en.md` / `Install-EZapi.ps1`）。置信度：**高**。

---

## 3. EZapi 的真实 C# API 表面（反射实测）

> 这一节回答“EZapi 到底提供了什么 API”。**API 是真实存在的且相当完整**，但它绑定 IL2CPP/MelonLoader 运行时，不能用于本机 Mono 构建（§4）。
> 完整公开类型 + 方法签名 dump：`docs/recon/raw/ezapi-public-api.txt`（3,428 行；323 个公共顶层类型，由 Mono.Cecil 从 EZapi.dll 0.1.87 导出）。

### 3.1 程序集元数据

- `MelonInfoAttribute(EZapi.EZapiBootstrap, "EZapi", "0.1.87", "EZapi", "")`
- `MelonGameAttribute()`
- `MelonPriorityAttribute(-10000)`
- `TargetFrameworkAttribute(".NETCoreApp,Version=v6.0")`
- 入口类：`EZapi.EZapiBootstrap : MelonLoader.MelonMod`（方法 `OnInitializeMelon` / `OnDeinitializeMelon` / `OnUpdate` / `OnGUI` / `OnSceneWasLoaded` / `OnSceneWasInitialized` / `OnSceneWasUnloaded`）

### 3.2 关键 API 签名（节选，全部为实测元数据）

```csharp
// 物品 / 注册
class ItemRegistry {
  ItemRegistrationResult Register(ItemDefinition definition);
  IReadOnlyList<...> RegisterBatch(IReadOnlyList<ItemDefinition>);
  IReadOnlyList<...> RegisterPack(String folder);
  String GetStatus(String itemId);
}
class RegistrationApi {
  SubmitResult Register(String ownerId, String version, Action<...> declare);
  SubmitResult Register(RegistrationBatch batch);
  SubmitResult RegisterJson(Stream json);
  IReadOnlyList<...> Snapshot();
  Boolean IsResolved(String ownerId);
}
class ContentApi { IDisposable Subscribe(String ownerId, String callbackId, Action<...> callback); }
class ContentPacks { PackManifest ParseManifest(Stream json); PackValidationResult Check(String folder); PackDirectoryValidationResult CheckDirectory(String root); }

// 机器 / 配方 / 生产 / 电力（重点）
class MachineRegistrationApi {
  ContentSubmissionResult RegisterMachine(String ownerId, MachineDefinition definition);
  ContentSubmissionResult RegisterAdditionalRecipes(String ownerId, String machineId, IReadOnlyList<...> recipes);
  ContentSubmissionResult ConfigureManufacturingTerminalMarkup(String ownerId, Int32 markupPercent);
  IReadOnlyList<...> RegisteredRecipes(String machineId);
  IReadOnlyList<...> Recipes(String machineId);
  RecipeGuideSnapshot GuideSnapshot();
}
class MachineRecipeApi {
  ContentSubmissionResult RegisterRecipes(String ownerId, String machineId, IReadOnlyList<...> recipes, MachinePowerRule power, Int32 productionMarkupPercent);
  MachineRecipeSnapshot Snapshot();
  IDisposable InstallInputAdmission(String ownerId, String machineId);
  MachineBatchProcessor CreateBatchProcessor(String ownerId, String machineId, IReadOnlyList<...> recipes, MachinePowerRule power, Int32 productionMarkupPercent);
  MachineBatchResult ProcessBatch(GameItem machine);
}
class MachineAutomationApi {
  IReadOnlyList<...> Recipes(String machineId);
  IDisposable Subscribe(String ownerId, String machineId, MachineAutomationPhase phase, Action<MachineAutomationContext> callback, Int32 priority);
}
class MachineRuntimeApi {
  Boolean TryGetInventory(GameItem machine, out MachineInventory inventory);
  MachineBatchResult ProcessBatch(GameItem machine);
  MachineBatchProcessor CreateBatchProcessor(String ownerId, MachineDefinition definition);
}
class MachineLayoutApi {
  MachineInventory Create(GameItem machine, MachineLayoutDefinition definition);
  Boolean TryGetInventory(GameItem machine, out MachineInventory inventory);
  Boolean RefreshLocalization(GameItem machine);
}
class ExternalPowerApi {
  IDisposable Register(String ownerId, String itemId, Func<...> energy, Func<...> plan);
  Boolean IsConnector(GameItem item);
  Int32 GetEnergy(GameItem connector);
}
class ProductionValueApi { Decimal InputValue(...); Int64 Calculate(...); Void SetBasis(GameItem, Int64); Int64 ReadBasis(GameItem, Int64); }

// 机器定义里含“夜间批处理”概念（与我们要做的机制直接相关）
class MachineDefinition {
  String MachineId; MachineLayoutDefinition Template; IReadOnlyList<...> Recipes; MachinePowerRule Power;
  NativeItemOptions ItemOptions; Action<...> ConfigureItem; Func<GameItem> CreateItem;
  Int32 ProductionMarkupPercent; RecipeGuideOptions Guide;
  Func<...> ResolveNightlyBatchCount;   // ← 夜间批量产出数量
  Boolean EnableNightly;                // ← 启用夜间批处理
}
class MachineRecipe {
  String RecipeId; IReadOnlyList<...> ItemInputs; MachineItemOutput Output;
  MachineMaterialContentsPolicy MaterialContents; RecipeGuideOptions Guide;
  Func<...> MachineCondition; String RuleRevision; IReadOnlyList<...> LiquidInputs;
  IReadOnlyList<String> AuxiliaryItemIds; Func<...> Transaction; Action<...> AfterCommitted;
}

// 生命周期 / 钩子 / 进度
class LifecycleApi { IDisposable Subscribe(String ownerId, String callbackId, LifecyclePhase phase, Action<...> callback, Int32 order); NativeHookStatus GetRuntimeStatus(); }
class HookApi { Boolean TryValidateNativeTarget(MethodInfo method, out String reason); IReadOnlyList<...> GetRuntimeStatus(); }
class ProgressionApi { ProgressionReadResult<...> ReadUpgrade(String id); ProgressionReadResult<...> ReadService(String id); }

// 原生 UI 辅助
class NativeUiComponents {
  PixelElement Row(PixelElement[] children); PixelElement Column(PixelElement[] children);
  PixelElement Center(PixelElement child, Int32 width, Int32 height);
  PixelElement Frame(...); PixelElement Inset(...); PixelElement Section(String title, PixelElement content, Int32 gap);
  PixelElement Label(String text, ...); ButtonElement Button(String text, Int32 width, Int32 height, Action callback, ...);
}
class NativeUiDocument { Int32 SchemaVersion; LocalizedItemText Title; UiNode Root; }
```

**判断**：EZapi 确实提供了机器注册 / 配方 / 自动化 / 夜间批量 / 电力 / 生产估值 / 原生 UI 积木 / 内容包 等完整接口 —— 但它是在 IL2CPP demo 构建上通过 MelonMod + Harmony 实现的第三方框架，**不是本机游戏的原生接口**。

### 3.3 内容包（JSON）目录结构

- EZapi 内容包目录：`Mods/EZapiPacks`（官方安装文档）
- 内容包 manifest 由 `ContentPacks.ParseManifest(Stream json)` / `Check(folder)` 校验；schema 在开发者包内
- ⚠️ 本环境未取得内容包 JSON 的完整 schema 字段（见 §8）；**不要**照此臆造字段

---

## 4. 关键判定：为什么 0.46D 上不需要（也用不了）EZapi / MelonLoader

四条互相独立的硬证据：

1. **程序集引用层面**：EZapi.dll 引用 `Il2Cppmscorlib 4.0.0.0`、`Il2CppInterop.Runtime 1.5.1.0`、`Il2CppInterop.Common 1.5.1.0`、`MelonLoader 0.7.3.0`。Mono 运行时的 `mscorlib` 下这些程序集不存在也永远不会存在 → 即使强行加载也解析失败。
2. **入口层面**：EZapi 的入口是 `MelonLoader.MelonMod` 子类，带 `MelonInfoAttribute`。本机原生 ModLoader 只认 `Assembly-CSharp` 里的 `IMod` 实现（官方指南：模组 DLL 中必须有一个实现 `IMod` 的类；未在 `<Assemblies>` 列出的 DLL 永不加载）→ 把 EZapi.dll 丢进 `Mods\` 不会被初始化。
3. **时间线**：EZapi 最后发布 **2026-10-23**；游戏 **2026-10-28** 才 1.0 正式发售（[Steam 新闻 “Probably Stolen is OUT NOW!”](https://store.steampowered.com/news/app/4348910)，另可查 Steam News API，本地已抓取）。即 EZapi 的全部版本都早于正式版，未做过 1.0 / 0.46D 适配。
4. **EZapi 自述的适配基线**：其官方 API 地图写明——“当前适配基线为 **Demo050REV5-L**；**官方内置加载器的 IMod 入口** 与本项目 **MelonLoader 的 MelonMod 入口** 分别使用”。这句话同时确认了：游戏（demo 起）就有内置 `IMod` 加载器，而 EZapi 走的是另一条 MelonLoader 路 — [official-api-map.zh-CN.md](https://github.com/Commoner-ai/EZapi/blob/main/docs/official-api-map.zh-CN.md)（本地已下载仓库原文）。

**旁证：生态确实存在 IL2CPP 与 Mono 两套**
- demo 时代还有第二个框架 **PSApi**（作者 “Research”）：Nexus mod **373「机械制造机 / Machine Fabricator」** 明确写“为 Probably Stolen 安装梅隆加载器（IL2CPP 版）”“PSApi.Items v0.9.3、PSApi.Events v1.13.1”“框架：PSApi”“加载器：MelonLoader 0.7.x (IL2CPP)” — [xmodhub Machine Fabricator 页](https://www.xmodhub.cn/game-mods/probably-stolen-mods/machine-fabricator-1/)
- 3DM 整合包标题写明“**双版本 IL2CPP+Mono**｜一键安装…（加载器已带）” — [3DM 帖 6718674](https://bbs.3dmgame.com/forum.php?mod=viewthread&tid=6718674)（页面正文抓取被反爬拦截，仅标题来自搜索摘要，置信度中）
- 本机 Steam 安装是 Mono；16 个已启用创意工坊 mod 全是 Mono 侧（§1）

**结论（置信度 高）**：在本机 0.46D Mono 构建上，装 MelonLoader 和 EZapi **既不必要也不可行**；EZapi 若要复活，需要作者针对 Mono/原生 ModLoader 重写入口与运行时桥接——目前查不到此类版本（§8）。

---

## 5. 当前 0.46D 真正的框架：游戏内置 ModLoader（我们要用的）

来源：官方文档仓 [dragonpan2/probably-stolen-modding](https://github.com/dragonpan2/probably-stolen-modding)（94 stars，最近推送 2026-11-16；含 [ModdingGuide.zh-CN.md](https://github.com/dragonpan2/probably-stolen-modding/blob/main/ModdingGuide.zh-CN.md)、[APIChanges.zh-CN.md](https://github.com/dragonpan2/probably-stolen-modding/blob/main/APIChanges.zh-CN.md)、`create-mod.bat`、完整样例工程 `Modding/LearnerMod`）+ 本机 16 个创意工坊 mod 的实证。置信度：**高**。

### 5.1 入口与工程

```csharp
public class ModEntry : IMod {
    private ModLog log;
    public void Init(ModManifest manifest) { log = new ModLog(manifest); }
    public void OnEnable()  { /* 订阅 ModHook、注册内容 */ }
    public void OnDisable() { /* 退订 */ }
}
```

- 目标框架：**netstandard2.1**；引用 `Probably Stolen_Data\Managed\Assembly-CSharp.dll`、`UnityEngine.dll`、`UnityEngine.CoreModule.dll`、`0Harmony.dll`，全部 `Private=false`
- 构建产物 DLL + `manifest.xml` 一起放进 `<游戏根>\Mods\<ModName>\`
- 官方 `create-mod.bat` 可在游戏目录生成工程（含正确 manifest、IMod 入口、编译后自动装到 `Mods\` 的构建步骤）

### 5.2 manifest.xml（本地 16 个 mod 实测 + 官方说明）

```xml
<?xml version="1.0" encoding="utf-8"?>
<Manifest>
  <ID>my_mod_id</ID>                <!-- 必填；小写字母/数字/_/-/.，≤64 字符 -->
  <Name>My Mod</Name>
  <Author>YourName</Author>
  <ModVersion>1.0</ModVersion>
  <Description>...</Description>
  <GameVersions><Version>0.46D</Version></GameVersions>
  <Prerequisites />                  <!-- 依赖的前置 mod id，每个一条 <Mod> -->
  <Assemblies><Assembly>MyMod.dll</Assembly></Assemblies>  <!-- 必填，可带子目录 Assemblies/xx.dll -->
  <Capabilities />                   <!-- 必填；files/network/process/steam/steam-auth/window -->
</Manifest>
```

- 根元素实测有 `<Manifest>` / `<ModManifest>` / `<Mod>` 三种写法（16 个 mod 都存在），解析宽容；我们按官方样例用 `<Manifest>`
- `<GameVersions>`：当前 0.46D 阶段写 `0.46D` 或 `0.46`（本机 16 个 mod 实测：11 个写 `0.46D`、1 个写 `0.46`、4 个留空）；官方说明 100-Rev14（测试分支）后将接受 `1.0.0` 点分版本，且**版本不符只是警告、绝不阻止加载**
- `<Capabilities>` 必须存在；2026-12-10 起 `native` / `dynamic-code` / `reflection-external` / `threads` 会被拒绝，应避免

### 5.3 模组目录约定（加载器直接读，无需写加载代码）

```
Mods/MyMod/
├── manifest.xml
├── MyMod.dll
├── preview.png            (可选)
├── Textures/Items/*.png    (物品精灵图，键=文件名；非递归)
├── Textures/Paper/*.png    (纸质手册美术)
├── Textures/*.png          (通用贴图)
├── Sounds/*.wav|ogg|mp3
├── Localization/{en,zh,fr,de,ru,ja,es,ptBR,ko,it,pl}.csv
├── LootTables/*.json      (掉落表编辑)
├── Books/*.json           (纸质手册)
└── Assemblies/*.dll       (可选子目录，须在 manifest 列出)
```

### 5.4 与本任务最相关的原生 API（官方指南确认）

- **生命周期**：`IMod.Init/OnEnable/OnDisable` 在**主菜单阶段**运行（此时游戏系统尚未初始化）；存档相关操作必须在钩子中做
- **钩子** `ModHook`（C# 静态事件，带层级 `Early/Late`、`VeryEarly…VeryLate`）：`OnGameLoaded*`、`OnShutterOpened*/Closed*`、`OnGoingSleep*`、`OnWakingUp*`、**`OnHandlingNightlyServices*`（处理夜间维护 — 我们“夜间结算”最相关）**、`OnLeavingStore*`、`OnReturningStore*`、`OnModItemDirectoryInit`、`OnModAssetsLoaded`、`OnCreateTooltip*`、`OnLootRolled`、`OnAfterhourArrive*/Leave*`、`OnAfterhourEventStarted/Ended`、`OnPaperOpened`、`OnDifficultyApplied`、`OnNewGameStarted` 等
- **`ModHelper`**：`SpawnItem` / `MoveItemToInventory|FrontCounter|BackCounter|DisplayCase|Trash|Afterhours` / `SetItemOwnerShip` / 掉落表增删改 / `SetModData*`·`GetModData*`（按局持久化 KV）/ `AddGameOption*`（进游戏选项）/ `AddStartingPerk` / `AddStartingScenario` / `AddNetworkUpgrade` / `AddAfterhourLocation` / `AddDifficulty` / `AddDebugFunction|Panel` / `PlaySound` / `GetLocalized` / 模组间 `Expose/Lookup/SendMessage` / `StartCoroutine`·`Delay`·`RunInBackground`·`RunOnMainThread`
- **UI**：`CustomUIManager.Window(...)` 链式构建窗口（Label/Button/Toggle/Slider/Input/Dropdown/ProgressBar/Row/Column/Grid/Scroll/Tabs…）
- **机器相关原生类型**（`Assembly-CSharp` 内，样例与已发布 mod 均在使用）：`MachineHelper`（`CreateMachineryWindow`、`Panel`、`PowerPanel`、`SetupBatterySlot`、`OnMachineActioned`、`TryDrawCyclePower`）、`MachineProgressHelper`（`InitProgressTypeMachine`、`ContinueProgressTypeMachine`、`FinishProgressTypeMachine`、`IsProgressTypeMachineFinished`、`GetMachineState`、`MACHINE_STATE_TAG`、`MACHINE_PROGRESS_CURRENT_TAG`、`MACHINE_PROGRESS_TARGET_TAG`、`STATE_READY/WORKING`）、`MachineryHelper.InitMachinery/GetMachinePowerUsage/UpdatePowerUsageProcessTypeMachine`、`ModuleHelper`/`ModuleEffectHelper`、`PowerHelper.DrawPowerSource`、`HopperHelper.TryRouteOverflow`
- **官方明确“不支持”的**（需要 Harmony 或另辟蹊径）：改动现有 UI、改动商店布局/核心循环、大修型模组

### 5.5 编译环境缺口（需要主计划处理）

官方要求 **.NET SDK 6.0+** 编译 netstandard2.1；本机无 dotnet SDK（Lead 已确认）。**这是当前做 mod 的第一阻塞点**，不是 EZapi/MelonLoader 问题。

---

## 6. 现有 Mod 样例（可直接参考的工程/入口/行为）

### 样例 A（最佳范本）：官方 `LearnerMod` —— 含“进度型机器”完整实现

- 位置：官方文档仓 `Modding/LearnerMod/`：`LearnerMod.csproj`（netstandard2.1 + 4 个 Managed 引用）、`manifest.xml`、`ModEntry.cs`、`Item.cs`、`PurpleBloodSynthesizer.cs`、`Textures/Items/health_pack.png`，另附编译好的 `bin/Release/netstandard2.1/LearnerMod.dll`
- 入口：`class ModEntry : IMod`，在 `Init` 里 `ModHook.OnModItemDirectoryInit += dir => dir.Add("purple_blood", Items.CreatePurpleBloodBag)`；`OnPlaceInventorInventoryItemLate` 里 50% 概率让杰克逊博士进货
- **`PurpleBloodSynthesizer.cs` 就是一个“机器”**（我们要做的模式参考）：
  - `MachineHelper.CreateMachineryWindow(...)` 或手工 `PixelWindow + GridPixelElement` 搭机器 UI（电池槽 / 模块槽 / 输入 6×4 / 输出 6×3 / 便签）
  - `machine.SetGameItemType(TypeHelper.MACHINE)` + `EnableTag(ContainerHelper.CONTAINER_TAG)` + `EnableTag(MachineHelper.STANDARD_MACHINE_TAG)`
  - `MachineryHelper.InitMachinery(machine, BASE_POWER_USAGE)`；`MachineProgressHelper.InitProgressTypeMachine(machine, BASE_PROCESSING_SPEED, useDefaultTooltip:false)`
  - **进度语义**：`TARGET_PROGRESS = 300`、速度 `100` → **3 个周期（天）** 完成一次产出（即“跨天/持续工作”的原生表达方式）
  - `machine.onCycleEndSlotItemFunc = (item, parentInventory, slot) => { ... }`：每周期回调里读状态机 `MachineProgressHelper.GetMachineState(item)`，`STATE_READY` → 检查电池/输入/输出空位 → `PowerHelper.DrawPowerSource(batterySlot.childItem, energyUsage)` → 置 `STATE_WORKING` 并设进度 0/target → `ContinueProgressTypeMachine`；`STATE_WORKING` → 继续推进，完成时 `FinishProgressTypeMachine` + 产物入 outputGrid
  - 模块加成：`machine.ModifyTag(MachineHelper.MACHINE_PERFORMANCE_RATIO_INT, ...)`、模块槽 add/remove 回调里 `ModuleEffectHelper` + `ModuleHelper.ApplyBasicModuleEffect` + `MachineryHelper.UpdatePowerUsageProcessTypeMachine`
- 来源：本地下载的官方仓（[GitHub](https://github.com/dragonpan2/probably-stolen-modding)），原文见 `ModdingGuide.zh-CN.md`「机器窗口」章节。置信度：**高**（完整可编译源码）

### 样例 B：`VanillaMachineAnimations`（创意工坊 3839773708）—— 直接改机器行为

- 作者 Xxuebi，v1.0.8，manifest `GameVersions = 0.46D`，DLL `VanillaMachineAnimations.dll`
- `Player.log`：`Harmony: 14 method(s) patched`（已实机启用）
- 反射其 `[HarmonyPatch]` 目标（实测元数据）：
  - `MachineHelper.OnMachineActioned`（机器每次动作）
  - `MachineHelper.TryDrawCyclePower`（周期取电）
  - `MachineHeatingPlate.HandleHeating`（加热板）
  - 另有 `InputActionManager.Update`、`CustomUIManager.Update`、`KeyBindHelper.get_SuppressHotkeys`、`ModConfigWindow.*`、`GameItemElement.*`、`ModUIManager.ShowMod` 等 UI/配置补丁
- 引用的游戏类型：`MachineHelper/MachineProgressHelper/MachineryHelper/MachineryPanel/MachineryPanelRow/PowerHelper/MachineHeatingPlate/MachineHydroponic/MachineRAS`
- **意义**：证明“机器行为”可以被 Harmony 安全补丁（且已被社区 mod 实机使用）；我们的“持续工作/夜间产出”可复用同样的补丁点
- 来源：本地创意工坊文件（只读反射）+ `manifest.xml`。置信度：**高**（DLL 元数据）／功能描述“有料即播放动画”来自 manifest（高）

### 样例 C：`Pen_mod_QoL_Tweaks`（创意工坊 3829957165）—— 机器运行保障类

- 作者 Pen，v1.2.0，`GameVersions = 0.46D`，DLL `Pen_mod_QoL_Tweaks.dll`，`Player.log` 显示已启用（`Harmony: 0 method(s) patched` — 说明它主要走原生 API/运行时挂钩而非静态补丁，或补丁在运行时动态打）
- 描述要点：机器与工具**电池不足时自动换电**（优先同储藏区、保护固定电池）、水培自动补种、液体容器批量、紫光灯、垃圾箱自动处理、供给站信息；标签记忆与框选批量、快捷购买/出售/鉴定
- 引用游戏类型（实测）：`MachineHelper/MachineryHelper/MachineryPanel/MachineryButton/MachinerySlider/MachineryStack/MachineryTabs/MachineryText/PowerHelper/MachineHydroponic/MachineRAS/MachineRecharger/MachineChemFinisher/ChemFinisherRecipe`
- **意义**：证明机器+电池+配方类 mod 在 0.46D 已可发布；也说明“机器自动运行保障”已有轮子
- 来源：本地创意工坊文件 + `manifest.xml`。置信度：**高**（结构/元数据）／描述准确度中高（第三方文案）

### 样例 D（历史，不可用）：Nexus 373 `Machine Fabricator / 机械制造机`

- 作者 beatrice7777777，最后更新 2026-10-01，**33KB 纯数据内容包**
- 功能：博士夜间商店 100 金币买“工作台”，投材料+工具合成机器；内置 8 条配方（含电池打印机）；配方为 `events/01_data.pss` 数据表，追加无需改脚本
- 依赖：**PSApi**（PSApi.Items v0.9.3 / PSApi.Events v1.13.1）+ **MelonLoader 0.7.x (IL2CPP)**，安装到 `可能是偷来的 Demo/UserData/PSApi/packs/`
- **意义**：说明 demo 时代“机器/配方”类 mod 的存在形态（PSApi 数据包）；**不能用于本机 Mono 构建**
- 来源：[xmodhub Machine Fabricator 页](https://www.xmodhub.cn/game-mods/probably-stolen-mods/machine-fabricator-1/)（Nexus mod 373 镜像）；Nexus 原页 403。置信度：**中高**

---

## 7. 机器/生产/夜间 类既有 mod 清单（Q3）

> 检索词：machine / production / automation / progress / overnight / furnace / night / 机器 / 自动化 / 生产 / 夜间；渠道：本机 16 个创意工坊 mod（实机启用）、Nexus 搜索（原页 403，用镜像/搜索摘要）、xmodhub、3DM/游侠。

| # | 名称 | 作者 | 一句话功能 | 对 0.46D 可用？ | 对“持续/夜间生产”的价值 |
|---|---|---|---|---|---|
| 1 | **Vanilla Machine Animations**（创意工坊 `3839773708`，id `sfi.vanillamachineanimations`） | Xxuebi | 原版机器作业槽内有物品时自动播放运行动画（纯视觉），F7 逐台选播放方式 | ✅ 0.46D，已启用 | 只改动画，不改生产逻辑；**补丁点参考价值高**（`MachineHelper.OnMachineActioned`/`TryDrawCyclePower`） |
| 2 | **Pen 的便利性优化**（创意工坊 `3829957165`） | Pen | 机器/工具电池不足自动换电、水培自动补种、液体批量、紫光灯、垃圾箱自动处理 | ✅ 0.46D，已启用 | 机器“运行保障”类，不含跨天产出规则；**电池/模块交互参考价值高** |
| 3 | **模块升级 ModuleUpgrade**（xmodhub `moduleupgrade-1`） | xiaobai233 | 两个同款模块拖一起合成，性能/效率/品质/价格翻倍，最高 16 级 | ✅（0.46D 生态，Nexus 侧） | 模块/性能倍率玩法；可作为“机器性能提升”参考，但机制是模块不是机器 |
| 4 | **Machine Fabricator / 机械制造机**（Nexus `373`） | beatrice7777777 | 数据包：工作台 + 8 条配方合成原版机器；自带电池打印机 | ❌ demo/PSApi/IL2CPP 专用 | 概念参考；**不能装** |
| 5 | **未来科技 FutureTech**（xmodhub `futuretech-1`） | Raven8866 | 七件未来科技物品 + 开局特性送净水器/高密度电池 | ✅（0.46D 生态） | 新增物品/机器类物品，不含生产调度 |
| 6 | 3DM “正式版 15 款 / 82 款整合包”中提及的 **自动净水**、水培塔、仓库水塔等 | 多作者 | 自动净水、农业/水塔类设施 | ✅（正式版整合包） | 名称来自标题/搜索摘要，**未取得单条详情**（置信度低） |

**结论（置信度 中高）**：
- 0.46D（Mono/原生）生态里，**目前没有任何 mod 实现“机器持续跨天工作 / 离线产出 / 夜间批处理”**；最接近的只有“动画”和“自动换电/补种”两类。
- 该需求在 demo 时代由 EZapi 的 `MachineDefinition.EnableNightly` + `ResolveNightlyBatchCount` 覆盖（IL2CPP 侧），本机用不上。
- **因此：我们的核心机制不存在可直接安装的现成轮子，需要自建**；但原生 `MachineProgressHelper` 的 tag 状态机 + 官方 LearnerMod 的 `onCycleEndSlotItemFunc` 写法足以实现，不必从零发明。唯一要自己做的就是“非当前机器实例的持续调度”（例如玩家离线/夜间时推进机器进度）——这需要一个 Harmony 补丁或利用 `OnHandlingNightlyServices*` 钩子，属于**空白区**，也是本项目的差异化价值。

---

## 8. 查不到 / 不确定清单（供主计划标注）

| 项 | 状态 | 影响 |
|---|---|---|
| Nexus `mods/1111` 原始页面文本（描述、依赖列表、支持版本字段） | **未取得**（Cloudflare 403；直连、`r.jina.ai`、archive.org、allorigins 均失败） | 描述以 xmodhub 镜像为准（置信度中）；版本/更新时间已由 GitHub 独立证实 |
| Nexus `mod/373` 原始页面 | **未取得**（同上） | 功能来自 xmodhub 镜像（置信度中高） |
| EZapi 是否有适配 Mono / 原生 `IMod` 的版本 | **查不到**（GitHub 最后提交/发布 2026-10-23；0 issue/0 fork；无相关分支） | 判定为“无”；若作者后续发布需复核 |
| EZapi 内容包（JSON）完整 schema 字段 | **未取得**（开发者包内 schema；本只下载了 game.zip） | 不要臆造字段；如需可另行下载 developer.zip（2.78MB） |
| “双版本 IL2CPP+Mono” 的官方分发形态（Steam branch？第三方整合包？） | **未确认** | 本机 Steam 实测为 Mono；不影响“用原生 ModLoader”的结论 |
| 3DM 整合包 82 款具体名单/详情 | **未取得**（论坛反爬，正文为空） | 仅标题级信息（置信度低） |
| 0.46D 与 1.0.0.x 各 build 的精确对应 | **未逐 build 验证**（100-Rev14 为测试分支，主分支仍自报 0.46D） | manifest 先写 `0.46D` 安全 |
| VanillaMachineAnimations / Pen_mod 源码 | **未公开**（只有 DLL） | 补丁行为从 IL 元数据 + manifest 推断（置信度高但不等于源码语义） |
| MelonLoader 在本机是否可装（备选路线） | **未验证**（任务要求不执行游戏/未知程序；且官方原生方案已足够） | 若未来要兼容 IL2CPP 版本，才需要研究 |

---

## 9. 对主计划的建议

1. **技术路线定死**：原生 `IMod` + `ModHook` + `ModHelper` + Harmony（`0Harmony` 由游戏提供）。**不引入 MelonLoader、不引入 EZapi、不引入 PSApi**。
2. **先解决编译环境**：安装 .NET SDK 6+（官方要求），新建 `netstandard2.1` 工程，引用 `Managed\` 下 4 个 DLL，`Private=false`；用官方 `create-mod.bat` 或 LearnerMod 模板起步。
3. **manifest**：`<ID>` 用小写+下划线；`<GameVersions>` 写 `0.46D`；`<Capabilities />` 留空并确保不使用 `native/dynamic-code/reflection-external/threads`（2026-12-10 起拒绝）。
4. **机器/夜间机制**：以 LearnerMod 的 `PurpleBloodSynthesizer` 为母版（`MachineProgressHelper` + `onCycleEndSlotItemFunc` + `MachineryHelper` 电量 + 模块效果）；“玩家不在场时推进”用 `ModHook.OnHandlingNightlyServices*` 或 Harmony 补 `MachineHelper.OnMachineActioned`/`TryDrawCyclePower`（VanillaMachineAnimations 已证可行）。
5. **别重复造的部分**：机器 UI（`MachineHelper.CreateMachineryWindow`/`Panel` 系列）、机器电量与模块、纸质手册 UI、物品注册与精灵图、本地化 CSV、游戏选项/起始天赋/人脉升级、掉落表 —— 全部有原生 API 或现成参考。
6. **要造的部分（差异化价值）**：跨天/离线生产调度、夜间批量结算、机器“持续工作”状态机与存档兼容（注意：官方要求禁用 mod 不可损坏存档）。

---

## 附录 A：来源清单

- EZapi
  - GitHub 仓库（README、docs、官方安装文档、official-api-map、FORGE-PARITY）：https://github.com/Commoner-ai/EZapi
  - Releases（v0.1.87-preview.1，含 game.zip / developer.zip / 校验值）：https://github.com/Commoner-ai/EZapi/releases/tag/v0.1.87-preview.1
  - GitHub API（repo 元数据 / release 列表 / 文件树）：https://api.github.com/repos/Commoner-ai/EZapi
  - Nexus 页面（403，未取原文）：https://www.nexusmods.com/probablystolen/mods/1111
  - xmodhub 镜像（Nexus 描述中英双语）：https://www.xmodhub.cn/game-mods/probably-stolen-mods/ezapi/
- 官方 Modding 文档（社区维护，与开发者核对）
  - 仓库：https://github.com/dragonpan2/probably-stolen-modding
  - https://github.com/dragonpan2/probably-stolen-modding/blob/main/ModdingGuide.zh-CN.md
  - https://github.com/dragonpan2/probably-stolen-modding/blob/main/APIChanges.zh-CN.md
  - 样例工程：`Modding/LearnerMod/`（ModEntry.cs / Item.cs / PurpleBloodSynthesizer.cs / LearnerMod.csproj / manifest.xml）
- 机器类 mod
  - https://www.xmodhub.cn/game-mods/probably-stolen-mods/machine-fabricator-1/ （Nexus 373）
  - https://www.nexusmods.com/probablystolen/mods/373 （403）
  - https://www.xmodhub.cn/game-mods/probably-stolen-mods/moduleupgrade-1/
- 游戏版本/新闻
  - Steam News API：`https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid=4348910`（本地已抓；“Probably Stolen is OUT NOW!” = 2026-10-28）
- 本地只读证据
  - `D:\SteamLibrary\steamapps\common\Probably Stolen\Probably Stolen_Data\{globalgamemanagers, Managed\Assembly-CSharp.dll, Managed\0Harmony.dll}`
  - `%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen\Player.log`
  - `D:\SteamLibrary\steamapps\workshop\content\4348910\<16 个 id>\{manifest.xml, *.dll}`

## 附录 B：原始抓取物 / 反射 dump

- `docs/recon/raw/ezapi-public-api.txt` —— EZapi.dll 0.1.87 公共 API 全量反射（323 个公共顶层类型，type + 公共 method/property/field 签名，3,428 行）
- 本地临时目录（不随仓库提交）：`%TEMP%\ezapi-recon\` 内含 `game.zip`（EZapi 0.1.87 玩家包，已解包出 `game\Mods\EZapi.dll`）、`repo.zip`（EZapi 公开仓库：文档/示例/索引/schema，**不含框架实现源码**）、`guide.zip`（官方 modding 指南仓，含可编译的 `LearnerMod`）
