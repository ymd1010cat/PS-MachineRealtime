"""Append M2 delivery record to docs/IMPLEMENTATION_PLAN.md (idempotent)."""
from pathlib import Path

p = Path("docs/IMPLEMENTATION_PLAN.md")
t = p.read_text(encoding="utf-8")
marker = "### 16.6 M2"
if marker in t:
    print("already appended")
    raise SystemExit(0)

section = """
### 16.6 M2 交付记录（2026-11-28）

- **打印机 identifier 实测确认：`printer`**（从 `save_2.es3` 的 item JSON 提取：`itemTypes=["MACHINE"]`，
  标签含 `PROGRESS_TYPE_MACHINE_TAG / MACHINE_STATE_TAG / MACHINE_PROGRESS_CURRENT_TAG /
  BASE_PROCESSING_SPEED_TAG / CURRENT_PROCESSING_SPEED_TAG / PRINTER_TAG / machinery /
  machinery_drawn_power / MACHINE_RECHARGABLE_TAG`；未放料时没有 `MACHINE_PROGRESS_TARGET_TAG`，
  该标签由 `StartProgressTypeMachine` 在放料后写入）。
- M2 代码：`Config/Rules.cs`、`Machines/{RealtimeEngine,NightCycleGuard,PowerGate,VanillaCycle,
  MachineState,MachineFinder}.cs`、`UI/ProgressTooltip.cs`、`Debug/DebugCommands.cs`；
  `Content/machines.json` 默认开 `printer` + `furnace`，其它机器先关。
- 部署：DLL 43,008 B（版本 `0.2.0-m2`），已写入 `<游戏根>\\Mods\\machine_realtime\\`。
- 部署补充：游戏运行时 DLL 被映射无法覆盖 → `scripts/deploy_when_closed.ps1`（等进程退出后自动复制）。
- M2 的两个设计细化：
  1. 进度型机器空闲门控：`STATE_READY` 时不累积、把 `MR_ACC` 清零，避免"没放料也涨进度"；
  2. 打印机的原版 tooltip 在 `STATE_WORKING` 时自带进度条（`RichTextBuilder.AddProgressBar`），
     我们不重复画条，只补"百分比/剩余秒/暂停/空闲"文字；非进度型机器（熔炉）才额外画条。
- 待实机验收：§11 M2 行的 ①~⑤。
"""
p.write_text(t.rstrip() + "\n\n" + section, encoding="utf-8")
print("appended")
