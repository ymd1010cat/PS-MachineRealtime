using System;
using System.Collections.Generic;

namespace MachineRealtime
{
    internal enum BatteryPolicy
    {
        Auto = 0,     // 电池槽里有东西就按电池供电判定
        Always = 1,   // 强制要求电池槽有电
        Never = 2,    // 忽略电池槽
    }

    /// <summary>
    /// 电力门控（gateOnly：只判断能不能继续，不扣电）。检查顺序：**先电力，后原料**。
    ///
    ///   ① 机器开关（is_machinery_powered）
    ///   ② 若装了能源转换器：转换器开着 → 无停电 → 转换器服务生效 → 店铺存在任一电力来源
    ///      （反应堆/劫持/储电/电力服务；服务不存在则跳过）
    ///   ③ **机器自身的电池门**（关键）：原版这些机器的周期回调内部会做
    ///      `MachineHelper.CanPower` / `CanDrawPowerSource(battery)`，所以**即使装了转换器也仍然要求电池槽有电**，
    ///      否则会出现"进度条在走、但原版回调直接 return 不产出"的不一致。
    ///   ④ 非电池驱动型机器（如熔炉）：转换器通过或店铺总闸通电即可。
    /// </summary>
    internal static class PowerGate
    {
        /// <summary>周期回调内部自己检查电池电量的机器（来自 IL：CanPower / CanDrawPowerSource(battery)）。</summary>
        private static readonly HashSet<string> BatteryDrivenIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "printer",        // MachinePrinter: CanPower(machine, batterySlot)
            "desequencer",    // MachineDesequencer: CanDrawPowerSource(powerInv.childItem, usage)
            "evaporator",     // MachineEvaporator: batterySlot.childItems>0 + DrawPowerSource
            "moisture_farm",  // MachineMoistureFarm: powerInv.childItem + CanDrawPowerSource
            "water_purifier", // MachinePurifier: powerInv.childItem + CanDrawPowerSource
            "furnace",        // 熔炉也有电池插槽（用户确认要求走电池门；原版回调内部不查电池，但统一门控更一致）
        };

        public static PauseReason Check(GameItem machine, BatteryPolicy policy, bool forceBatteryGate = false)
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

            // ② 能源转换器（如果装了）：这一路的服务/电源条件
            bool converterOk = false;
            GameItem converter = FindConverter(machine);
            if (converter != null)
            {
                try
                {
                    if (!CurrentConverterHelper.IsOn(converter)) return PauseReason.ConverterOff;
                    if (CurrentConverterHelper.IsBlackedOut()) return PauseReason.Blackout;
                    if (!CurrentConverterHelper.IsServiceActive()) return PauseReason.ConverterServiceInactive;
                    if (!HasAnyStorePowerSource()) return PauseReason.PowerServiceInactive;
                    converterOk = true;
                }
                catch (Exception) { }
            }

            // ③ 机器自身的电池门（原版周期回调会检查）
            GameSlotInventory batterySlot = null;
            try { batterySlot = MachineHelper.GetBatterySlot(machine); } catch (Exception) { }
            bool hasBattery = batterySlot != null && batterySlot.childItem != null;

            bool batteryRequired = IsBatteryDriven(machine);
            if (policy == BatteryPolicy.Always) batteryRequired = true;
            // 批量兼容的第三方机器：一般也吃电池（有电池槽却空着 → 没电），
            // 由配置 autoBatteryCheck 控制（默认 true）；没有电池槽的机器不受影响。
            if (forceBatteryGate && batterySlot != null) batteryRequired = true;

            if (policy != BatteryPolicy.Never && batteryRequired)
            {
                if (!hasBattery) return PauseReason.CannotPower;
                bool canPower;
                try { canPower = MachineHelper.CanPower(machine, batterySlot); }
                catch (Exception) { canPower = true; }
                if (!canPower) return PauseReason.CannotPower;
                return PauseReason.None;
            }

            // 电池槽里插了东西但机器不是"电池驱动型"：仍按电池判定（例如 SiphonHub 代理电池）
            if (policy == BatteryPolicy.Auto && hasBattery)
            {
                bool canPower;
                try { canPower = MachineHelper.CanPower(machine, batterySlot); }
                catch (Exception) { canPower = true; }
                if (!canPower) return PauseReason.CannotPower;
                return PauseReason.None;
            }

            // ④ 非电池驱动型：转换器已通过就直接放行；否则看店铺总闸
            if (converterOk) return PauseReason.None;

            bool storePower;
            try { storePower = store.isPowerOn; }
            catch (Exception) { storePower = false; }
            if (!storePower) return PauseReason.StorePowerOff;
            return PauseReason.None;
        }

        /// <summary>机器是否属于"周期回调内部自己检查电池"的类型。</summary>
        public static bool IsBatteryDriven(GameItem machine)
        {
            try
            {
                if (machine == null) return false;
                if (machine.IsTag(Tags.ProgressTypeMachine)) return true;   // 店内进度型都用 CanPower(battery)
                string id = machine.identifier;
                return !string.IsNullOrEmpty(id) && BatteryDrivenIds.Contains(id);
            }
            catch (Exception) { return false; }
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
