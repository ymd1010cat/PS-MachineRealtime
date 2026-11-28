# M3：批量机器行为实测表（基于原生接口对接语义）

> 来源：`Assembly-CSharp.dll` 中各机器工厂注册的 `onCycleEndSlotItemFunc` lambda 的 IL
> （脚本 `scripts/dump_type_il.ps1`，原文：`docs/recon/raw/il-machine*.txt`、`il-vendingmachinehelper.txt`）。
> 这些是原版"过夜一次"时执行的逻辑；M3 把它们按 `secondsPerCycle` 压缩到实时执行。

## 总览

| 机器 | identifier | 类型 | 周期回调的电力门 | 周期回调的原料条件 | 产出/行为 |
|---|---|---|---|---|---|
| 3D 打印机 | `printer` | 店内进度型 | `MachineHelper.CanPower(battery)`（电池槽） | chip + `HasRequiredAdditionalItems` + `CanStart` | `Start/Continue/FinishProgressTypeMachine`，产出发到输出槽，消耗 chip |
| 密码解序器 | `desequencer` | 店内进度型 | `PowerHelper.CanDrawPowerSource(battery, usage)` | `DESEQUENCER_STATE_TAG == STATE_DESEQUENCING` 时推进；READY 分支由输入槽决定启动 | `ContinueProgressTypeMachine`；完成调 `FinishDesequencer` 产出并清空输入 |
| 蒸发器 | `evaporator` | 每周期产出 | 电池槽 `childItems.Count > 0` + `DrawPowerSource(usage)` | `CanEvaporateContainer(容器)`（容器里有可蒸发液体） | 蒸发液体（基础 300000 单位/周期 × 性能/质量加成） |
| 水分收集器 | `moisture_farm` | 每周期产出 | `powerInv.childItem` + `CanDrawPowerSource(usage)` | 瓶子有 `WaterHelper.GetFreeCapacity > 0`（空余容量） | 按输出体积/运行台数 `Fill` 水；品质由 `GetOutputQuality` 决定 |
| 净水器 | `water_purifier` | 每周期产出 | `powerInv.childItem` + `CanDrawPowerSource(usage)` | 瓶子里不是空水（`!WaterHelper.IsEmpty`） | `PurifyContainer`（去污染）；`TOTAL_CONTAMINANT_REMOVED_TAG` 累计 |
| 熔炉 | `furnace` | 每周期产出 | **回调内部不检查电池**（依赖夜间 `machinery_received_power` / 店铺电网） | 右侧输出网格能接受 `metal_ingot`（`GraphUtils.CanAccept`） | 冶炼产出金属锭；`mayInventoryAddItemFunc` 控制可加物 |
| 自动售货机 | `vending_machine` | 每周期结算销售 | 回调内部不检查电力 | `CheckEligibleItem` / `CheckSoldItem`：库存里"可售"的物品 | `HandleNight`：按售价结算 `VENDING_CASH`，销毁售出物品，记 `RunStats.OnVendingSale` |

## M3 电力门控策略（我们这一侧，gateOnly 不扣电）

按用户确认的顺序：**先电力，后原料**。

1. 机器开关 `is_machinery_powered`；
2. 装了能源转换器 → 转换器开着 + 无停电 + 转换器服务生效 + 店铺存在任一电源（反应堆/劫持/储电/电力服务；服务不存在则跳过）；
3. 否则电池槽里有东西 → `MachineHelper.CanPower`（有电才通过，不要求店铺总闸——因为上面这些机器的周期回调本身就是以电池为电源）；
4. 电池槽空 → 店铺总闸 `isPowerOn`；进度型机器此时按原版会拒绝（CannotPower）。

## 各机器"看起来不工作"时的排查点

| 机器 | 先看 | 说明 |
|---|---|---|
| `printer` | `status printer` 的 `diag[chip=… hasAdd=… canStart=…]` | 缺 chip / 材料数量不对 / CanStart 不过，回调直接 return |
| `desequencer` | `DESEQUENCER_STATE_TAG` 是否 `STATE_DESEQUENCING`；输入槽是否有芯片 | 未进入解序状态时回调只走 READY 分支（尝试启动） |
| `evaporator` | 容器槽是否有**含可蒸发液体**的容器；电池槽是否插了有电电池 | `CanEvaporateContainer` 为假 → 直接 return |
| `moisture_farm` | 瓶子槽是否有**有空余容量**的瓶子；电池槽有电 | 瓶子满或没瓶子 → return |
| `water_purifier` | 容器槽是否有**非空**水容器；电池槽有电 | 空容器 → return |
| `furnace` | 右侧输出网格是否放得下 `metal_ingot`；店铺是否供电 | 回调本身不查电池，靠店铺电力/夜间 received_power |
| `vending_machine` | 默认关闭；开之前先确认你希望"每 60 秒结算一次售卖" | `HandleNight` 会真实扣库存/加现金 |

## M3 验收建议

1. 在 Mods 面板把「实时进度一圈秒数」调到 10 便于观察；
2. 逐台放料，等 1~2 个周期，检查：产物是否出现、`status <id>` 的 `acc` 是否在涨、`paused` 是否为 False；
3. 想单独停某台机器：在 `Content/machines.json` 把对应 `enabled` 改 false 后重启；
4. 自动售货机默认 `enabled:false`（避免实时结算售卖影响经济），确认想要后再打开。
