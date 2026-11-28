using System;
using System.Collections.Generic;

namespace MachineRealtime
{
    /// <summary>
    /// 机器枚举 + 状态快照。M1 只读，绝不修改任何物品/标签。
    /// </summary>
    internal static class MachineScanner
    {
        public static List<MachineSnapshot> Scan(ModLog log)
        {
            var result = new List<MachineSnapshot>();
            PlayerStore store;
            try
            {
                store = PlayerStore.Instance;
            }
            catch (Exception e)
            {
                log.Warning(ModInfo.LogPrefix + "PlayerStore.Instance threw: " + e.Message);
                return result;
            }
            if (store == null)
            {
                return result;
            }

            List<GameItem> all;
            try
            {
                all = store.FindAllItem(true);
            }
            catch (Exception e)
            {
                log.Warning(ModInfo.LogPrefix + "FindAllItem(true) threw: " + e.Message);
                return result;
            }
            if (all == null)
            {
                return result;
            }

            foreach (GameItem item in all)
            {
                if (item == null)
                {
                    continue;
                }
                try
                {
                    if (!IsMachineLike(item))
                    {
                        continue;
                    }
                    result.Add(Capture(item));
                }
                catch (Exception e)
                {
                    log.Warning(ModInfo.LogPrefix + "failed to capture item '"
                                + Safe(() => item.identifier) + "': " + e.Message);
                }
            }

            result.Sort((a, b) =>
            {
                int c = string.Compare(a.Identifier, b.Identifier, StringComparison.Ordinal);
                return c != 0 ? c : a.UnitCount.CompareTo(b.UnitCount);
            });
            return result;
        }

        /// <summary>机器判定：machinery 标签，或两套进度体系的类型标签（防止漏掉不带 machinery 的进度机器）。</summary>
        private static bool IsMachineLike(GameItem item)
        {
            return item.IsTag(MachineryHelper.MACHINERY_TAG)
                || item.IsTag(MachineProgressHelper.PROGRESS_TYPE_MACHINE_TAG)
                || item.IsTag(MachineryHelper.IS_PROCESSING_TYPE_MACHINE);
        }

        private static MachineSnapshot Capture(GameItem item)
        {
            var s = new MachineSnapshot
            {
                Identifier = Safe(() => item.identifier),
                DisplayName = Safe(() => item.GetDisplayName(true)),
                UnitCount = Safe(() => item.unitCount),
                ItemTypes = JoinTypes(item),
                HasContentWindow = Safe(() => item.contentWindow != null),

                HasCycleEndEarly = Safe(() => item.onCycleEndEarlySlotItemFunc != null),
                HasCycleEndNormal = Safe(() => item.onCycleEndSlotItemFunc != null),
                HasCycleEndLate = Safe(() => item.onCycleEndLateSlotItemFunc != null),
                HasOneSecond = Safe(() => item.onOneSecondItemFunc != null),
                HasTurnEnd = Safe(() => item.onTurnEndSlotItemFunc != null),
                HasActivate = Safe(() => item.onActivateSlotItemFunc != null),
                HasToggle = Safe(() => item.onToggleSlotItemFunc != null),

                IsMachinery = Safe(() => item.IsTag(MachineryHelper.MACHINERY_TAG)),
            };

            // ---- 店内进度体系 ----
            s.IsProgressType = Safe(() => item.IsTag(MachineProgressHelper.PROGRESS_TYPE_MACHINE_TAG));
            if (s.IsProgressType)
            {
                s.MachineState = Safe(() => MachineProgressHelper.GetMachineState(item));
                try
                {
                    var p = MachineProgressHelper.GetProgress(item);
                    s.ProgressCurrent = p.Item1;
                    s.ProgressTarget = p.Item2;
                }
                catch (Exception) { /* 保持 0 */ }
                s.BaseSpeed = ReadInt(item, MachineProgressHelper.BASE_PROCESSING_SPEED_TAG);
                s.CurrentSpeed = ReadInt(item, MachineProgressHelper.CURRENT_PROCESSING_SPEED_TAG);
            }

            // ---- 飞船进度体系 ----
            s.IsProcessingType = Safe(() => item.IsTag(MachineryHelper.IS_PROCESSING_TYPE_MACHINE));
            if (s.IsProcessingType)
            {
                s.IsProcessingActive = Safe(() => MachineryHelper.IsProcessingActive(item));
                s.ProcessingCurrent = ReadInt(item, MachineryHelper.PROCESSING_CURRENT_PROGRESS_INT);
                s.ProcessingMax = ReadInt(item, MachineryHelper.PROCESSING_MAX_PROGRESS_INT);
                s.ProcessingSpeed = ReadInt(item, MachineryHelper.PROCESSING_PROGRESS_SPEED_INT);
            }

            // ---- 电力 ----
            if (s.IsMachinery)
            {
                try { s.DrawnPower = MachineryHelper.GetMachinePowerUsage(item); } catch (Exception) { }
                s.IsPoweredTag = ReadBool(item, MachineryHelper.IS_MACHINERY_POWERED);
                s.ReceivedPower = ReadBool(item, MachineryHelper.IS_MACHINERY_RECEIVED_POWER);
                try
                {
                    GameSlotInventory battery = MachineHelper.GetBatterySlot(item);
                    if (battery != null && battery.childItem != null)
                    {
                        s.BatteryItemId = battery.childItem.identifier;
                    }
                }
                catch (Exception) { }
            }

            CaptureTags(item, s);
            return s;
        }

        private static void CaptureTags(GameItem item, MachineSnapshot s)
        {
            bool includeAll = MachineRealtimeMod.Instance != null
                              && MachineRealtimeMod.Instance.Settings != null
                              && MachineRealtimeMod.Instance.Settings.GetIncludeAllTags();
            int max = MachineRealtimeMod.Instance != null && MachineRealtimeMod.Instance.Settings != null
                ? MachineRealtimeMod.Instance.Settings.GetMaxTagsPerMachine()
                : 120;

            TagSystem state;
            try { state = item.state; } catch (Exception) { return; }
            if (state == null || state.dict == null)
            {
                return;
            }

            var keys = new List<string>(state.dict.Keys);
            keys.Sort(StringComparer.Ordinal);
            foreach (string key in keys)
            {
                if (s.Tags.Count >= max)
                {
                    s.Tags.Add("... (" + (keys.Count - max) + " more)");
                    break;
                }
                if (!includeAll && !IsInterestingTag(key))
                {
                    continue;
                }
                TagState t;
                if (!state.dict.TryGetValue(key, out t) || t == null)
                {
                    continue;
                }
                string formatted = FormatTag(key, t);
                if (formatted != null)
                {
                    s.Tags.Add(formatted);
                }
            }
        }

        private static bool IsInterestingTag(string key)
        {
            string k = key.ToLowerInvariant();
            return k.Contains("machin") || k.Contains("progress") || k.Contains("power")
                   || k.Contains("battery") || k.Contains("process") || k.Contains("state");
        }

        private static string FormatTag(string key, TagState t)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(key);
            if (t.valueEnabled) sb.Append("(on)");
            if (t.valueInt != 0) sb.Append(" int=").Append(t.valueInt);
            if (t.valueLong != 0) sb.Append(" long=").Append(t.valueLong);
            if (Math.Abs(t.valueFloat) > 0.0001f) sb.Append(" float=").Append(t.valueFloat.ToString("0.###"));
            if (Math.Abs(t.valueDouble) > 0.000001) sb.Append(" double=").Append(t.valueDouble.ToString("0.###"));
            if (t.valueBool) sb.Append(" bool=true");
            string str = Safe(() => t.valueString);
            if (!string.IsNullOrEmpty(str)) sb.Append(" str=\"").Append(Truncate(str, 60)).Append('"');
            bool hasValue = t.valueEnabled || t.valueInt != 0 || t.valueLong != 0
                            || Math.Abs(t.valueFloat) > 0.0001f || Math.Abs(t.valueDouble) > 0.000001
                            || t.valueBool || !string.IsNullOrEmpty(str);
            return hasValue ? sb.ToString() : null;
        }

        private static string JoinTypes(GameItem item)
        {
            try
            {
                List<string> types = item.GetGameItemType();
                if (types == null || types.Count == 0) return "";
                return string.Join(",", types);
            }
            catch (Exception)
            {
                return "";
            }
        }

        private static int ReadInt(GameItem item, string tag)
        {
            try { return item.IsTag(tag) ? item.GetTagReadonly(tag).GetInt() : 0; } catch (Exception) { return 0; }
        }

        private static bool ReadBool(GameItem item, string tag)
        {
            try { return item.IsTag(tag) && item.GetTagReadonly(tag).GetBool(); } catch (Exception) { return false; }
        }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s ?? "";
            return s.Substring(0, max) + "…";
        }

        private static T Safe<T>(Func<T> f)
        {
            try { return f(); } catch (Exception) { return default(T); }
        }
    }
}
