using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MachineRealtime
{
    /// <summary>
    /// 在机器窗口里注入"暂停实时"按钮（1.2 起）。
    /// 识别方式：PixelWindow 由机器创建时带 machineryHeader，且 parentItems 里是带 machinery 标签的机器。
    /// 全程 try/catch：注入失败只会少一个按钮，绝不影响游戏窗口。
    /// </summary>
    internal static class MachineWindowPausePatch
    {
        private static readonly HashSet<int> Injected = new HashSet<int>();
        private static bool _installed;
        private static readonly System.Reflection.FieldInfo MachineryHeaderField =
            AccessTools.Field(typeof(PixelWindow), "machineryHeader");

        public static void Install(Harmony harmony)
        {
            if (_installed || harmony == null) return;
            _installed = true;
            try
            {
                var showNoArgs = AccessTools.Method(typeof(PixelWindow), "Show", Type.EmptyTypes);
                if (showNoArgs != null)
                {
                    harmony.Patch(showNoArgs, null, new HarmonyMethod(typeof(MachineWindowPausePatch), nameof(Postfix)));
                }
                var show1 = AccessTools.Method(typeof(PixelWindow), "Show", new[] { typeof(Vector2), typeof(bool) });
                if (show1 != null)
                {
                    harmony.Patch(show1, null, new HarmonyMethod(typeof(MachineWindowPausePatch), nameof(Postfix)));
                }
                var show3 = AccessTools.Method(typeof(PixelWindow), "Show", new[] { typeof(Vector2), typeof(Vector2), typeof(bool) });
                if (show3 != null)
                {
                    harmony.Patch(show3, null, new HarmonyMethod(typeof(MachineWindowPausePatch), nameof(Postfix)));
                }
            }
            catch (Exception) { }
        }

        private static void Postfix(PixelWindow __instance)
        {
            try { Inject(__instance); } catch (Exception) { }
        }

        private static void Inject(PixelWindow window)
        {
            if (window == null) return;
            try
            {
                if (MachineryHeaderField == null) return;
                object header = MachineryHeaderField.GetValue(window);
                if (header == null) return;   // 不是机器窗口
            }
            catch (Exception) { return; }

            GameItem machine = null;
            try
            {
                var parents = window.parentItems;
                if (parents != null)
                {
                    for (int i = 0; i < parents.Count; i++)
                    {
                        GameItem it = parents[i];
                        if (it != null && it.IsTag(Tags.Machinery)) { machine = it; break; }
                    }
                }
            }
            catch (Exception) { }
            if (machine == null) return;

            MachineRealtimeMod mod = MachineRealtimeMod.Instance;
            if (mod == null || mod.Engine == null) return;
            if (mod.Settings != null && !mod.Settings.GetMachinePauseButton()) return;

            int id = 0;
            try { id = window.rectTransform != null ? window.rectTransform.GetInstanceID() : window.GetHashCode(); } catch (Exception) { }
            if (id == 0 || Injected.Contains(id)) return;

            try
            {
                CustomUIBuilder builder = CustomUIManager.Instance.BuildInto(window.rectTransform, false, "mr_win_" + id);
                if (builder == null) return;
                bool paused = mod.Engine.IsMachinePaused(machine);
                string label = ModHelper.GetLocalized(ModInfo.Id, "rt_btn_pause", new object[0]);
                string tip = ModHelper.GetLocalized(ModInfo.Id, "rt_btn_pause_tip", new object[0]);
                builder.AddToggle(label + (paused ? "（已暂停）" : ""), paused, v =>
                {
                    try
                    {
                        mod.Engine.SetMachinePaused(machine, v);
                        mod.Log?.Log(ModInfo.LogPrefix + "machine pause " + (v ? "ON" : "OFF")
                                     + " via window button: " + (machine.identifier ?? "?"));
                    }
                    catch (Exception) { }
                }, "mr_pause_" + id);
                Injected.Add(id);
            }
            catch (Exception) { }
        }
    }
}
