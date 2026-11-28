using System;
using System.Collections.Generic;
using System.Text;

namespace MachineRealtime
{
    /// <summary>把机器快照排成人类可读的 dump（写入 ModData/machine-dump.txt，同时打一份摘要到日志）。</summary>
    internal static class MachineDumpFormatter
    {
        public static string Build(string reason, List<MachineSnapshot> machines)
        {
            var sb = new StringBuilder();
            sb.AppendLine("==== machine-realtime / Machine Dump (M1) ====");
            sb.AppendLine("generated : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("reason    : " + reason);
            sb.AppendLine("mod       : " + ModInfo.Version + " (ID=" + ModInfo.Id + ")");
            sb.AppendLine("game      : Probably Stolen 0.46D / Mono");
            sb.AppendLine("store day : " + SafeDay());
            sb.AppendLine("power on  : " + Safe(() => PlayerStore.Instance.isPowerOn));
            sb.AppendLine("machines  : " + machines.Count);
            sb.AppendLine();

            AppendIdentifierList(sb, machines);
            AppendCandidates(sb, machines);
            AppendDetails(sb, machines);
            return sb.ToString();
        }

        /// <summary>§A 唯一 identifier 清单（用户要的"机器 identifier 清单"）。</summary>
        private static void AppendIdentifierList(StringBuilder sb, List<MachineSnapshot> machines)
        {
            sb.AppendLine("---- A. unique machine identifiers (" + CountUnique(machines) + ") ----");
            sb.AppendLine("identifier\tcount\tdisplayName\tmodes\tprogressType\twindow");

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (MachineSnapshot m in machines)
            {
                if (!seen.Add(m.Identifier ?? ""))
                {
                    continue;
                }
                int count = 0;
                foreach (MachineSnapshot x in machines)
                {
                    if (string.Equals(x.Identifier, m.Identifier, StringComparison.Ordinal)) count++;
                }
                sb.Append(m.Identifier).Append('\t')
                  .Append(count).Append('\t')
                  .Append(m.DisplayName ?? "").Append('\t')
                  .Append(m.ModesDescription()).Append('\t')
                  .Append(m.IsProgressType ? "yes" : "no").Append('\t')
                  .Append(m.HasContentWindow ? "yes" : "no")
                  .AppendLine();
            }
            sb.AppendLine();
        }

        /// <summary>§B 可改造候选：有夜间派发、但还没有每秒派发的机器（M2 白名单就从这里挑）。</summary>
        private static void AppendCandidates(StringBuilder sb, List<MachineSnapshot> machines)
        {
            var candidates = new List<MachineSnapshot>();
            foreach (MachineSnapshot m in machines)
            {
                if (m.HasOneSecond) continue;
                if (m.HasCycleEndEarly || m.HasCycleEndNormal || m.HasCycleEndLate)
                {
                    candidates.Add(m);
                }
            }
            sb.AppendLine("---- B. night-cycle machines with no realtime tick (" + candidates.Count + ") ----");
            foreach (MachineSnapshot m in candidates)
            {
                sb.Append("  ").Append(m.Identifier)
                  .Append("\tmodes=").Append(m.ModesDescription())
                  .Append("\tprogress=").Append(m.ProgressDescription())
                  .Append("\tpower=").Append(m.PowerDescription())
                  .AppendLine();
            }
            sb.AppendLine();
        }

        /// <summary>§C 每台机器详情（含标签原文，供 M2 设计门控用）。</summary>
        private static void AppendDetails(StringBuilder sb, List<MachineSnapshot> machines)
        {
            sb.AppendLine("---- C. per-machine detail ----");
            foreach (MachineSnapshot m in machines)
            {
                sb.AppendLine("[" + (m.Identifier ?? "?") + "] " + (m.DisplayName ?? "")
                              + "  x" + m.UnitCount
                              + (string.IsNullOrEmpty(m.ItemTypes) ? "" : "  types=" + m.ItemTypes));
                sb.Append("  modes=").Append(m.ModesDescription())
                  .Append("  progress=").Append(m.ProgressDescription())
                  .Append("  power=").Append(m.PowerDescription())
                  .AppendLine();
                if (m.Tags.Count > 0)
                {
                    sb.Append("  tags: ").AppendLine(string.Join(" | ", m.Tags));
                }
                sb.AppendLine();
            }
        }

        public static void LogSummary(ModLog log, List<MachineSnapshot> machines, string path)
        {
            log.Log(ModInfo.LogPrefix + "dump complete: " + machines.Count + " machine(s), "
                    + CountUnique(machines) + " unique identifier(s)"
                    + (path == null ? " (file write failed)" : ", file=" + path));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var sample = new List<string>();
            foreach (MachineSnapshot m in machines)
            {
                if (seen.Add(m.Identifier ?? ""))
                {
                    sample.Add(m.Identifier + "[" + m.ModesDescription() + "]");
                }
                if (sample.Count >= 20) break;
            }
            log.Log(ModInfo.LogPrefix + "e.g. " + string.Join(", ", sample));
        }

        private static int CountUnique(List<MachineSnapshot> machines)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (MachineSnapshot m in machines) set.Add(m.Identifier ?? "");
            return set.Count;
        }

        private static string SafeDay()
        {
            try { return StoreStation.Instance == null ? "?" : StoreStation.Instance.dayCounter.ToString(); }
            catch (Exception) { return "?"; }
        }

        private static string Safe(Func<object> f)
        {
            try { return (f() ?? "").ToString(); } catch (Exception) { return "?"; }
        }
    }
}
