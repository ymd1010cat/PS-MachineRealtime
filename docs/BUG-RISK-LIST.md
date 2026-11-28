# 恶性 Bug 潜在风险清单（M4 交付，供"破坏性测试"）

> ⚠️ 本文仅用于**开发/测试阶段的破坏性验证**，描述的是"如何发现与复现潜在问题"，
> 不构成玩法建议；正常游玩请勿利用其中提到的经济/存档边界情况。
> 目标：在集中测试前把"可能造成坏档 / 崩游戏 / 经济破坏 / 静默错误"的点列清楚，每条都标注
> **触发方式、现有防护、日志定位、建议测试动作**。
> 代码里对应的调试日志：`heartbeat`（每 30s）、`status <id>`（每 30s）、`cycle fired`、
> `kickstart`、`tooltip injected`、`tooltip render error #N`、`unknown tooltip state`。

## P0：会造成存档/经济不可逆损失

### 1. 双重产出（夜间派发未屏蔽干净）
- **风险**：白天实时推进已产出，`PlayerStore.EndNight()` 又派发一次 `onCycleEnd*` → 一夜双份产出。
- **现有防护**：`NightCycleGuard` 在 `ModHook.OnGoingSleepEarly` 摘除已接管机器的三段 `onCycleEnd*`，`OnGoingSleepLate` 还原；`RealtimeEngine` 每次 tick 检查 `CurrentConverterHelper.isNightCycle`，夜间若发现遮罩残留会兜底还原；`OnDisable` 也会还原。
- **日志**：`night guard: masked N machine(s)` / `night guard: restored N machine(s)`。
- **测试**：放好料 → 记录产物数量 → **过一夜** → 再记录。数量应与"只跑一个周期"一致，而不是双倍。
- **残余风险**：若 `EndNight` 在 Early/Late 之间抛异常（其它 Mod 冲突），还原可能被跳过；兜底只在下一次 tick 生效，期间不会产出（偏安全）。

### 2. 自动售货机被开启 → 实时结算售卖（刷钱/清库存）
- **风险**：`vending_machine` 的周期回调是 `VendingMachineHelper.HandleNight`，会真实结算 `VENDING_CASH`、销毁售出物品、记 `RunStats.OnVendingSale`。实时化后每 `secondsPerCycle` 结算一次。
- **现有防护**：`Content/machines.json` 里 `vending_machine.enabled=false`（默认关闭）。
- **测试**：只在确认想要"持续售卖"时手动开启；观察现金/库存/`runStats` 是否符合预期。

### 3. 解序器启动条件未实机验证
- **风险**：解序器用 `DESEQUENCER_STATE_TAG == STATE_DESEQUENCING` 驱动，而我们的"条件达成即时启动"（kickstart）按打印机的 `PROGRESS_ITEM_TAG + HasRequiredAdditionalItems + CanStart` 判定；两者可能不匹配 → 可能反复 kickstart（空转）或根本不启动。
- **现有防护**：kickstart 对同一台机器有 **10 秒冷却**；`MachineState.IsWorking` 已把 `STATE_DESEQUENCING` 视为工作中（UI 不会误报"等待原料"）。
- **日志**：`kickstart: desequencer ...` / `cycle fired: desequencer ... STATE_... -> STATE_...`。
- **测试**：放芯片/输入 → 看是否出现 `STATE_DESEQUENCING`；若长期 READY 且每 10s 一条 kickstart，说明启动条件判定不适用，需要给解序器单独逻辑。

## P1：经济/数值失衡（非崩溃）

### 4. gateOnly 不扣电 → 产能白嫖
- **风险**：白天实时推进不消耗电力（只门控），电费仍按原版"过夜一次性"结算 → 产能增加但耗电不变。
- **现有防护**：这是用户确认的 MVP 取舍；`batteryCheck`/`powerMode` 配置留了扩展位。
- **测试**：对比装/不装 Mod 的每日电费与产能，评估是否需要 M5 做 `drawPerCycle`。

### 5. 能源转换器：白天原版扣现金，我们只查服务
- **风险**：原版 `CurrentConverterHelper.CanSupply` 在**白天**是 `PlayerStore.CanPay(电费)`（扣现金），夜间才查 `IsServiceActive`。我们按用户要求统一用"转换器服务 + 店铺电源"门控，白天不扣现金。
- **现有防护**：`powerSources[...]` 日志可核对；不扣钱是设计选择。
- **测试**：装转换器跑一天，核对现金是否没被扣（预期不扣）。

## P1：崩溃/卡死类

### 6. 每帧 Harmony 补丁与其它 Mod 冲突
- **风险**：`EmporiumTickPatch` 给 `EmporiumEntry.Update` 加 postfix；与 `VanillaMachineAnimations` 等同样 patch 该方法的 Mod 叠加时可能顺序/异常问题。
- **现有防护**：postfix 内部整体 try/catch，异常绝不冒泡；引擎 `Tick` 也有 try/catch + 心跳日志。
- **日志**：`heartbeat` 是否持续出现；`tick error:` / `step '<id>' failed:`。
- **测试**：全量 Mod 开启，长时间挂机看 `heartbeat: frames` 是否递增、有无 `tick error`。

### 7. Tooltip 渲染异常
- **风险**：`RichTextBuilder.AddProgressBar` 在异常状态（target=0、current>target、builder 已被其它 Mod 改坏）可能抛异常，若冒泡会打断 tooltip 构建。
- **现有防护**：三层 try-catch（handler → render → 每段渲染），异常时只追加一行灰字"未知状态"；`Clamp01` 处理 NaN/Infinity；错误日志限流（前 5 次 + 每 50 次）。
- **日志**：`tooltip render error #N`、`unknown tooltip state for machine '<id>'`。
- **测试**：对所有机器（含空槽、断电、不同状态机）反复悬浮；观察日志与游戏是否卡顿。

### 8. 夜间 delegate 未还原（异常中断）
- **风险**：`OnGoingSleepEarly` 摘除后，若 `OnGoingSleepLate` 因异常没触发，机器夜间回调会一直缺失。
- **现有防护**：引擎检测 `isNightCycle == false` 且遮罩仍在时自动 `RestoreAll("night-fallback")`；读档时也 `RestoreAll("reload")`；调试命令 `machine-realtime: restore night delegates` 可手动还原。
- **测试**：制造其它 Mod 报错（或直接 kill 相关 Mod）后过夜，检查日志是否出现 `night-fallback` 还原。

## P2：静默错误 / 体验问题

### 9. 机器消失（卖出/被偷）后的缓存引用
- **风险**：`_acc` / `_lastKick` 字典持有 GameItem 引用；机器被移除后可能残留。
- **现有防护**：每 2 秒刷新机器列表，超过 `数量+4` 时按"当前存活集合"清理；所有访问都判 null + try/catch。
- **测试**：运行中卖掉一台已接管的机器，观察 `heartbeat matched` 数量下降且无报错。

### 10. 极端 `secondsPerCycle` 与掉帧
- **风险**：掉帧后 dt 变大，可能一帧跨多个周期。
- **现有防护**：单帧最多补 8 个周期（`guard < 8`），避免长卡顿后瞬间刷出大量产物；累积值按真实 dt 计算，不重复。
- **测试**：把秒数调 5，制造卡顿（切窗口/大量物品），观察是否出现连续 `cycle fired` 爆发（预期最多 8 次/帧）。

### 11. 标签写入与存档兼容
- **风险**：自定义标签 `MR_ACC / MR_CYCLE / MR_PAUSED / MR_PAUSE_REASON / MR_LAST_DAY` 写入物品 `TagSystem`。
- **现有防护**：全部 `skipValidate=true`，避免打断拖拽/UI（已实测修复）；原版不认识的标签会被忽略；卸载 Mod 后存档仍可读。
- **测试**：保存→卸载 Mod→读档→再装回 Mod 读档，确认机器状态正常、无报错。

### 12. 机器状态标签常量漂移（游戏更新）
- **风险**：`MACHINE_STATE_TAG` / `DESEQUENCER_STATE_TAG` / `PROGRESS_ITEM_TAG` 等为字符串常量，版本更新可能改名。
- **现有防护**：所有读取都 try/catch；读不到时 UI 显示"未知状态"、引擎该机器空转，不影响其它机器。

### 13. 跨存档串进度
- **风险**：`_acc` 内存缓存跨存档残留。
- **现有防护**：`OnGameLoadedNormal` 调 `Engine.ResetCache()`；标签本身按物品存，天然隔离。

### 14. Kickstart 冷却字典增长
- **风险**：`_lastKick` 随机器数量增长（同 9 的清理逻辑处理）。

## 测试时最值得先做的 6 个动作

1. 打印机：放 chip+材料 → 立刻 kickstart → 2 个周期产出 → 再放 chip 再来一次；
2. 打印机：拔电池 → tooltip 变红"已暂停（供电不足）" → 装回 → 立刻恢复；
3. 打印机：**过一夜** → 产物数量只算一次（重点验双重产出）；
4. 蒸发器/水分收集器/净水器：分别放"可蒸发液体容器 / 空瓶 / 脏水容器" → 看各自是否按 60s（或你设的秒数）出效果；
5. 解序器：放输入 → 观察是否进入 `STATE_DESEQUENCING`、有无 kickstart 空转；
6. 全 Mod 全开挂机 10 分钟：`heartbeat` 持续、无 `tick error`、tooltip 悬浮各机器无卡顿。
