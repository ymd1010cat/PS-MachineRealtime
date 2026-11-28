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

                Action<GameItem, GameInventory, SlotMarker> handler = machine.onCycleEndSlotItemFunc;
                if (handler != null)
                {
                    handler(machine, machine.parentInventory, machine.GetIncompleteSlotInInventory());
                }
            }
            finally
            {
                if (simulateNightContext)
                {
                    try { CurrentConverterHelper.isNightCycle = previousNight; } catch (Exception) { }
                }
            }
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
