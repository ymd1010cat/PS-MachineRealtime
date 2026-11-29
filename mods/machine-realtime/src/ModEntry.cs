using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MachineRealtime
{
    /// <summary>Mod 常量。所有游戏内标识符集中在这里，方便版本升级时排查。</summary>
    internal static class ModInfo
    {
        public const string Id = "machine_realtime";
        public const string DisplayName = "机器实时运转 | Realtime Machines";
        public const string Version = "1.2.0";
        public const string LogPrefix = "[MachineRealtime] ";
    }

    /// <summary>
    /// IMod 入口。
    ///  M1：加载 + 机器清单 dump。
    ///  M2：打印机等"夜间机器"改为白天持续实时推进（按时重放原版 onCycleEndSlotItemFunc）、
    ///      过夜屏蔽原版派发、电力门控（gateOnly，不扣电）、tooltip 实时进度条。
    /// </summary>
    public sealed class MachineRealtimeMod : IMod
    {
        public static MachineRealtimeMod Instance { get; private set; }

        public ModManifest Manifest { get; private set; }
        public ModLog Log { get; private set; }
        internal ModSettings Settings { get; private set; }
        internal RuleSet Rules { get; private set; }
        internal NightCycleGuard Guard { get; private set; }
        internal RealtimeEngine Engine { get; private set; }
        internal ProgressTooltip Tooltip { get; private set; }

        private bool _subscribed;
        private Coroutine _engineCoroutine;

        public void Init(ModManifest manifest)
        {
            Instance = this;
            Manifest = manifest;
            Log = new ModLog(manifest);
            Settings = ModSettings.Create(manifest);

            Rules = new RuleSet(Log);
            Guard = new NightCycleGuard(Rules, Log);
            Engine = new RealtimeEngine(Rules, Guard, Log);
            Guard.Engine = Engine;
            try { Engine.Settings = Settings; } catch (Exception) { }
            Tooltip = new ProgressTooltip(Rules, Log);
            Settings.ApplyTo(Rules);
            Settings.ApplyTo(Engine);

            Log.Log(ModInfo.LogPrefix + "Init, version " + ModInfo.Version + ", manifest ID=" + manifest.ID
                    + ", secondsPerCycle=" + Rules.DefaultSeconds);
        }

        public void OnEnable()
        {
            Log.Log(ModInfo.LogPrefix + "OnEnable (M2)");

            if (!_subscribed)
            {
                ModHook.OnGameLoadedNormal += OnGameLoadedNormal;
                _subscribed = true;
            }

            Guard.Install();
            if (Settings.GetShowTooltip())
            {
                Tooltip.Install();
            }
            try { MachineWindowPausePatch.Install(new Harmony("mod.machine_realtime.window")); }
            catch (Exception) { }

            DebugCommands.Install(Log, Engine, Guard, Rules, StartDump);
            try
            {
                ModHelper.AddDebugFunction(ModInfo.Id, ModHelper.DEBUG_CATEGORY_MODDING,
                    "machine-realtime: start engine", () => StartEngine("debug-console"), false);
                ModHelper.AddDebugFunction(ModInfo.Id, ModHelper.DEBUG_CATEGORY_MODDING,
                    "machine-realtime: skip night", () =>
                    {
                        Log.Log(ModInfo.LogPrefix + "TEST: invoking PlayerStore.EndNight() ...");
                        try
                        {
                            PlayerStore store = PlayerStore.Instance;
                            if (store == null)
                            {
                                Log.Warning(ModInfo.LogPrefix + "TEST: skip night failed, no PlayerStore instance.");
                                return;
                            }
                            store.EndNight();
                            Log.Log(ModInfo.LogPrefix + "TEST: EndNight() returned OK (overnight settlement executed).");
                        }
                        catch (Exception e)
                        {
                            Log.Warning(ModInfo.LogPrefix + "TEST: EndNight() threw: " + e.GetType().Name + " " + e.Message);
                        }
                    }, false);
            }
            catch (Exception) { }

            StartEngine("enable");
        }

        /// <summary>
        /// 启动引擎协程。
        /// 注意：Init/OnEnable 时加载器可能还没把本 mod 注册进 LoadedMod，ModHelper.StartCoroutine
        /// 可能返回 null（不抛异常）——所以载入存档后要再尝试一次；另外 EmporiumTickPatch
        /// 作为 Harmony postfix 兜底（同帧去重），保证即使协程没起来也有驱动。
        /// </summary>
        internal void StartEngine(string why)
        {
            if (_engineCoroutine != null) return;
            try
            {
                _engineCoroutine = ModHelper.StartCoroutine(ModInfo.Id, Engine.Run());
                if (_engineCoroutine == null)
                {
                    Log.Warning(ModInfo.LogPrefix + "engine coroutine start returned null (" + why + "), will retry after load; Harmony tick still active.");
                }
                else
                {
                    Log.Log(ModInfo.LogPrefix + "engine coroutine started (" + why + ")");
                }
            }
            catch (Exception e)
            {
                Log.Warning(ModInfo.LogPrefix + "engine coroutine start failed (" + why + "): " + e.Message);
            }
        }

        public void OnDisable()
        {
            Log.Log(ModInfo.LogPrefix + "OnDisable");
            if (_subscribed)
            {
                ModHook.OnGameLoadedNormal -= OnGameLoadedNormal;
                _subscribed = false;
            }
            try { Guard.Uninstall(); } catch (Exception) { }
            try { Tooltip.Uninstall(); } catch (Exception) { }
            ModHelper.StopAllCoroutines(ModInfo.Id);
        }

        private void OnGameLoadedNormal()
        {
            try { Guard.RestoreAll("reload"); } catch (Exception) { }
            try { Engine.ResetCache(); } catch (Exception) { }
            StartEngine("game-loaded");
            StartDump("game-loaded");
        }

        // ---------------- M1 保留：机器清单 dump ----------------

        internal void StartDump(string reason)
        {
            Log.Log(ModInfo.LogPrefix + "dump requested: " + reason);
            ModHelper.StartCoroutine(ModInfo.Id, DumpRoutine(reason));
        }

        private IEnumerator DumpRoutine(string reason)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                yield return Wait(attempt == 0 ? 1.5f : 2f);
                if (PlayerStore.Instance == null)
                {
                    continue;
                }

                List<MachineSnapshot> machines = MachineScanner.Scan(Log);
                if (machines.Count == 0 && attempt < 5)
                {
                    continue;
                }

                string text = MachineDumpFormatter.Build(reason, machines);
                string path = null;
                try
                {
                    ModHelper.WriteModDataFileText(ModInfo.Id, "machine-dump.txt", text);
                    path = ModHelper.GetModDataFolder(ModInfo.Id) + "\\machine-dump.txt";
                }
                catch (Exception e)
                {
                    Log.Warning(ModInfo.LogPrefix + "failed to write dump file: " + e.Message);
                }

                MachineDumpFormatter.LogSummary(Log, machines, path);
                yield break;
            }

            Log.Warning(ModInfo.LogPrefix + "dump skipped: PlayerStore/machines never became available.");
        }

        private static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }
    }
}
