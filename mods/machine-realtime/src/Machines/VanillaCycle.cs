using System;

namespace MachineRealtime
{
    /// <summary>
    /// 调用原版"一夜一次"的生产回调，参数与 PlayerStore.EndNight 的三段派发完全一致：
    ///   d(item, item.parentInventory, item.GetIncompleteSlotInInventory())
    /// 可选：模拟结算上下文（isNightCycle=true）和赃物刷新（StolenHelper.UpdateStolenItem）。
    /// </summary>
    internal static class VanillaCycle
    {
        public static void Invoke(GameItem machine, bool simulateNightContext, bool updateStolen)
        {
            if (machine == null) return;

            bool previousNight = false;
            try { previousNight = CurrentConverterHelper.isNightCycle; } catch (Exception) { }

            if (simulateNightContext)
            {
                try { CurrentConverterHelper.isNightCycle = true; } catch (Exception) { }
            }

            try
            {
                if (updateStolen)
                {
                    UpdateStolen(machine);
                }

                // 原版 EndNight 对每台机器按 Early → Normal → Late 顺序各派发一次；
                // 一次实时周期等价于"过一夜"，所以这里也按同样顺序重放三段（存在的才调）。
                // 单段机器（大多数店内机器只有 Normal）行为与之前一致；
                // 只挂 Early/Late 的第三方机器也能被批量兼容接管。
                CallPhase(machine, machine.onCycleEndEarlySlotItemFunc);
                CallPhase(machine, machine.onCycleEndSlotItemFunc);
                CallPhase(machine, machine.onCycleEndLateSlotItemFunc);
            }
            finally
            {
                if (simulateNightContext)
                {
                    try { CurrentConverterHelper.isNightCycle = previousNight; } catch (Exception) { }
                }
            }
        }

        private static void CallPhase(GameItem machine, Action<GameItem, GameInventory, SlotMarker> handler)
        {
            if (machine == null || handler == null) return;
            try
            {
                handler(machine, machine.parentInventory, machine.GetIncompleteSlotInInventory());
            }
            catch (Exception) { }
        }

        /// <summary>单独执行赃物状态刷新（原版 EndNight 在派发机器回调前会做）。
        /// 非进度型机器的"空闲检测"需要在它之后再取签名，否则会把这层刷新误判成"机器在干活"。</summary>
        public static void UpdateStolen(GameItem machine)
        {
            if (machine == null) return;
            try { StolenHelper.UpdateStolenItem(machine); }
            catch (Exception) { }
        }
    }
}
