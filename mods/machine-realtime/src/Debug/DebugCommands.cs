using System;
using System.Collections.Generic;

namespace MachineRealtime
{
    /// <summary>调试控制台命令（Quantum Console）。M2 加：状态、立即执行一个周期、开关引擎。</summary>
    internal static class DebugCommands
    {
        public static void Install(ModLog log, RealtimeEngine engine, NightCycleGuard guard, RuleSet rules, Action<string> dump)
        {
            try
            {
                ModHelper.AddDebugFunction(ModInfo.Id, ModHelper.DEBUG_CATEGORY_MODDING,
                    "machine-realtime: dump machines", () => dump("debug-console"), false);
                ModHelper.AddDebugFunction(ModInfo.Id, ModHelper.DEBUG_CATEGORY_MODDING,
                    "machine-realtime: status", () => LogStatus(log, engine, guard, rules), true);
                ModHelper.AddDebugFunction(ModInfo.Id, ModHelper.DEBUG_CATEGORY_MODDING,
                    "machine-realtime: force one cycle", () => ForceCycle(log, rules), false);
                ModHelper.AddDebugFunction(ModInfo.Id, ModHelper.DEBUG_CATEGORY_MODDING,
                    "machine-realtime: toggle engine", () =>
                    {
                        engine.Enabled = !engine.Enabled;
                        if (!engine.Enabled)
                        {
                            try { guard.RestoreAll("toggle-engine-off"); } catch (Exception) { }
                        }
                        log.Log(ModInfo.LogPrefix + "engine enabled = " + engine.Enabled
                                + (engine.Enabled ? "" : " (vanilla overnight settlement restored)"));
                    }, false);
                ModHelper.AddDebugFunction(ModInfo.Id, ModHelper.DEBUG_CATEGORY_MODDING,
                    "machine-realtime: reload rules", () =>
                    {
                        rules.Reload();
                        log.Log(ModInfo.LogPrefix + "reload requested");
                    }, false);
                ModHelper.AddDebugFunction(ModInfo.Id, ModHelper.DEBUG_CATEGORY_MODDING,
                    "machine-realtime: restore night delegates", () =>
                    {
                        guard.RestoreAll("debug");
                        log.Log(ModInfo.LogPrefix + "night delegates restored");
                    }, false);
            }
            catch (Exception e)
            {
                log.Warning(ModInfo.LogPrefix + "debug commands install failed: " + e.Message);
            }
        }

        private static void LogStatus(ModLog log, RealtimeEngine engine, NightCycleGuard guard, RuleSet rules)
        {
            rules.EnsureLoaded();
            log.Log("==== machine-realtime status ====");
            log.Log("engine=" + engine.Enabled + " cycles=" + engine.CyclesInvoked
                    + " masked=" + (guard != null && guard.IsMasked)
                    + " secondsPerCycle=" + rules.DefaultSeconds
                    + " speed=" + rules.GlobalSpeed
                    + " simNight=" + rules.SimulateNightContext
                    + " updateStolen=" + rules.UpdateStolenOnCycle);
            log.Log("rules: " + DescribeRules(rules));

            List<GameItem> machines = MachineFinder.FindAll(rules, log);
            log.Log("matched machines: " + machines.Count);
            foreach (GameItem item in machines)
            {
                try
                {
                    MachineRule rule = rules.Match(item.identifier);
                    MachineStatus st = MachineState.Describe(item, rule, rules);
                    log.Log("  " + item.identifier + " acc=" + st.Acc.ToString("0.0")
                            + "/" + st.Seconds + "s ratio=" + (st.Ratio * 100f).ToString("0")
                            + "% paused=" + st.Paused + "(" + st.Reason + ")"
                            + " cycles=" + (item.IsTag(Tags.CycleCount) ? item.GetTagReadonly(Tags.CycleCount).GetInt() : 0));
                }
                catch (Exception e)
                {
                    log.Warning("  machine status failed: " + e.Message);
                }
            }

            List<string> unmatched = MachineFinder.FindUnmatched(rules, log);
            if (unmatched.Count > 0)
            {
                log.Log("unmatched machinery (add to Content/machines.json if you want them): " + string.Join(", ", unmatched.ToArray()));
            }
        }

        private static void ForceCycle(ModLog log, RuleSet rules)
        {
            rules.EnsureLoaded();
            List<GameItem> machines = MachineFinder.FindAll(rules, log);
            int n = 0;
            foreach (GameItem item in machines)
            {
                try
                {
                    PauseReason reason = PowerGate.Check(item, rules.BatteryCheck);
                    if (reason != PauseReason.None)
                    {
                        log.Log("  skip " + item.identifier + " (paused: " + reason + ")");
                        continue;
                    }
                    VanillaCycle.Invoke(item, rules.SimulateNightContext, rules.UpdateStolenOnCycle);
                    MachineState.BumpCycle(item);
                    MachineState.WriteLastDay(item);
                    n++;
                }
                catch (Exception e)
                {
                    log.Warning("  force cycle '" + item.identifier + "' failed: " + e.Message);
                }
            }
            log.Log(ModInfo.LogPrefix + "forced one cycle on " + n + " machine(s)");
        }

        private static string DescribeRules(RuleSet rules)
        {
            var parts = new List<string>();
            foreach (MachineRule r in rules.Rules)
            {
                if (r == null) continue;
                parts.Add(r.id + "=" + (r.enabled ? "on" : "off")
                          + (r.secondsPerCycle > 0.1f ? "(" + r.secondsPerCycle + "s)" : ""));
            }
            return parts.Count == 0 ? "(none)" : string.Join(", ", parts.ToArray());
        }
    }
}
