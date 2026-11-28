using System;

namespace MachineRealtime
{
    internal enum BatteryPolicy
    {
        Auto = 0,     // 电池槽里有电就按电池供电判定（多数机器如此），没有电池才退回店铺电网
        Always = 1,   // 强制要求电池槽有电
        Never = 2,    // 忽略电池槽，只看店铺电网
    }

    /// <summary>
    /// 电力门控（gateOnly：只判断能不能继续，不扣电）。检查顺序按用户要求：**先电力，后原料**。
    ///   ① 机器开关（is_machinery_powered）
    ///   ② 能源转换器：开着 → 无停电 → 转换器服务生效 → 店铺存在任一电力来源（反应堆/劫持/储电/电力服务，服务不存在则跳过）
    ///   ③ 否则：电池槽里有东西 → 用原版 MachineHelper.CanPower 判定（有电才通过，不要求店铺总闸）
    ///          电池槽空 → 看店铺总闸 isPowerOn；进度型机器此时按原版会拒绝（CannotPower）
    /// </summary>
    internal static class PowerGate
    {
        public static PauseReason Check(GameItem machine, BatteryPolicy policy)
        {
            if (machine == null) return PauseReason.NoRun;

            PlayerStore store;
            try { store = PlayerStore.Instance; }
            catch (Exception) { return PauseReason.NoRun; }
            if (store == null) return PauseReason.NoRun;

            // ① 机器开关
            bool machineOn = true;
            try
            {
                if (machine.IsTag(Tags.IsMachineryPowered))
                {
                    machineOn = machine.GetTagReadonly(Tags.IsMachineryPowered).GetBool();
                }
            }
            catch (Exception) { }
            if (!machineOn) return PauseReason.MachinePoweredOff;

            // ② 能源转换器优先
            GameItem converter = FindConverter(machine);
            if (converter != null)
            {
                try
                {
                    if (!CurrentConverterHelper.IsOn(converter)) return PauseReason.ConverterOff;
                    if (CurrentConverterHelper.IsBlackedOut()) return PauseReason.Blackout;
                    if (!CurrentConverterHelper.IsServiceActive()) return PauseReason.ConverterServiceInactive;
                    if (!HasAnyStorePowerSource()) return PauseReason.PowerServiceInactive;
                }
                catch (Exception) { }
                return PauseReason.None;
            }

            // ③ 电池槽优先（蒸发器/水分收集器/净水器/解序器/打印机的周期回调都以电池为电源）
            GameSlotInventory batterySlot = null;
            try { batterySlot = MachineHelper.GetBatterySlot(machine); } catch (Exception) { }
            bool hasBattery = batterySlot != null && batterySlot.childItem != null;

            if (policy != BatteryPolicy.Never && (hasBattery || policy == BatteryPolicy.Always))
            {
                bool canPower;
                try { canPower = MachineHelper.CanPower(machine, batterySlot); }
                catch (Exception) { canPower = hasBattery; }
                if (!canPower) return PauseReason.CannotPower;
                return PauseReason.None;
            }

            // ④ 店铺电网
            bool storePower;
            try { storePower = store.isPowerOn; }
            catch (Exception) { storePower = false; }
            if (!storePower) return PauseReason.StorePowerOff;

            // 进度型机器没有电池时，原版 CanPower 会拒绝启动
            if (machine.IsTag(Tags.ProgressTypeMachine)) return PauseReason.CannotPower;

            return PauseReason.None;
        }

        /// <summary>
        /// 店铺是否存在"某种"电力来源：
        ///   ① 自制反应堆（StartingPerk.IsMakeshiftReactor → ReactorHelper.IsStorePowered）
        ///   ② 电力劫持（NetworkUpgrade.IsPowerHijackUnlocked）
        ///   ③ 可用储电（PowerHelper.CheckAvailablePower，覆盖电池组/电源家具等）
        ///   ④ 电力服务订阅（POWER_SERVICE.isUsing）；服务列表里没有该服务时视为跳过（返回 true）
        /// </summary>
        private static bool HasAnyStorePowerSource()
        {
            try
            {
                if (StartingPerk.IsMakeshiftReactor()) return ReactorHelper.IsStorePowered();
            }
            catch (Exception) { }

            try
            {
                if (NetworkUpgrade.IsPowerHijackUnlocked()) return true;
            }
            catch (Exception) { }

            try
            {
                if (PowerHelper.CheckAvailablePower(false) > 0) return true;
            }
            catch (Exception) { }

            StoreService powerService = null;
            try { powerService = StoreService.GetPowerService(); }
            catch (Exception) { }
            if (powerService == null) return true;   // 服务列表里根本没有电力服务 → 跳过检查
            return powerService.isUsing;
        }

        public static GameItem FindConverter(GameItem machine)
        {
            if (machine == null) return null;
            try { return CurrentConverterHelper.FindConverter(machine); }
            catch (Exception) { return null; }
        }

        /// <summary>状态日志用：转换器 + 电源来源的诊断串。</summary>
        public static string DescribeConverter(GameItem machine)
        {
            GameItem converter = FindConverter(machine);
            if (converter == null) return "converter=none powerSources[" + DescribePowerSources() + "]";
            try
            {
                string id = converter.identifier;
                string on = CurrentConverterHelper.IsOn(converter) ? "true" : "false";
                string black = CurrentConverterHelper.IsBlackedOut() ? "true" : "false";
                string service = CurrentConverterHelper.IsServiceActive() ? "true" : "false";
                return "converter=" + id + " on=" + on + " blackout=" + black + " service=" + service
                       + " powerSources[" + DescribePowerSources() + "]";
            }
            catch (Exception e)
            {
                return "converter=? err=" + e.Message;
            }
        }

        private static string DescribePowerSources()
        {
            string reactor = "?";
            try
            {
                reactor = StartingPerk.IsMakeshiftReactor()
                    ? (ReactorHelper.IsStorePowered() ? "on" : "on-but-off")
                    : "no";
            }
            catch (Exception) { }

            string hijack = "?";
            try { hijack = NetworkUpgrade.IsPowerHijackUnlocked() ? "true" : "false"; } catch (Exception) { }

            string stored = "?";
            try { stored = PowerHelper.CheckAvailablePower(false).ToString(); } catch (Exception) { }

            string service = "?";
            try
            {
                StoreService ps = StoreService.GetPowerService();
                service = ps == null ? "none" : (ps.isUsing ? "true" : "false");
            }
            catch (Exception) { }

            return "reactor=" + reactor + " hijack=" + hijack + " stored=" + stored + " service=" + service;
        }
    }
}
