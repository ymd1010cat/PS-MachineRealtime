using System;
using System.Collections.Generic;

namespace MachineRealtime
{
    /// <summary>
    /// 过夜屏蔽：EndNight 会对全店物品派发 onCycleEnd{Early,,Late}。
    /// 我们在 OnGoingSleepEarly（早于 cycle Early 派发）把已接管机器的回调临时摘掉，
    /// OnGoingSleepLate（晚于 cycle Normal/Late）再还原 —— 避免"白天已产出 + 夜里再产出一次"。
    /// </summary>
    internal sealed class NightCycleGuard
    {
        private sealed class Saved
        {
            public Action<GameItem, GameInventory, SlotMarker> Early;
            public Action<GameItem, GameInventory, SlotMarker> Normal;
            public Action<GameItem, GameInventory, SlotMarker> Late;
        }

        private readonly Dictionary<GameItem, Saved> _saved = new Dictionary<GameItem, Saved>();
        private readonly RuleSet _rules;
        private readonly ModLog _log;
        private bool _installed;

        /// <summary>引擎引用：引擎被关闭（ModConfig「启用实时运转」= false / 调试命令 toggle engine）时，
        /// 不再屏蔽原版夜间派发，保证"关掉 Mod 实时驱动"能真正回到原版过夜结算。</summary>
        public RealtimeEngine Engine;

        public NightCycleGuard(RuleSet rules, ModLog log)
        {
            _rules = rules;
            _log = log;
        }

        public bool IsMasked { get { return _saved.Count > 0; } }

        public void Install()
        {
            if (_installed) return;
            ModHook.OnGoingSleepEarly += OnSleepEarly;
            ModHook.OnGoingSleepLate += OnSleepLate;
            _installed = true;
        }

        public void Uninstall()
        {
            if (!_installed) return;
            ModHook.OnGoingSleepEarly -= OnSleepEarly;
            ModHook.OnGoingSleepLate -= OnSleepLate;
            _installed = false;
            RestoreAll("uninstall");
        }

        private void OnSleepEarly()
        {
            try { MaskAll(); }
            catch (Exception e) { _log?.Warning(ModInfo.LogPrefix + "mask failed: " + e.Message); }
        }

        private void OnSleepLate()
        {
            try { RestoreAll("night-end"); }
            catch (Exception e) { _log?.Warning(ModInfo.LogPrefix + "restore failed: " + e.Message); }
        }

        /// <summary>把规则命中的机器的三段夜间回调摘掉；原回调存起来。</summary>
        public void MaskAll()
        {
            if (_rules != null) _rules.EnsureLoaded();

            // 引擎被关闭时：不屏蔽原版夜间派发，让原版结算照常工作（A/B 对照必须如此）
            if (Engine != null && !Engine.Enabled)
            {
                if (IsMasked) RestoreAll("engine-disabled");
                _log?.Log(ModInfo.LogPrefix + "night guard: engine disabled, skip masking (vanilla settlement stays intact)");
                return;
            }

            RestoreAll("mask-reset");   // 幂等：先还原上一次残留

            List<GameItem> machines = MachineFinder.FindAll(_rules, _log);
            foreach (GameItem item in machines)
            {
                try
                {
                    var saved = new Saved
                    {
                        Early = item.onCycleEndEarlySlotItemFunc,
                        Normal = item.onCycleEndSlotItemFunc,
                        Late = item.onCycleEndLateSlotItemFunc,
                    };
                    if (saved.Early == null && saved.Normal == null && saved.Late == null) continue;
                    _saved[item] = saved;
                    if (saved.Early != null) item.onCycleEndEarlySlotItemFunc = null;
                    if (saved.Normal != null) item.onCycleEndSlotItemFunc = null;
                    if (saved.Late != null) item.onCycleEndLateSlotItemFunc = null;
                }
                catch (Exception e)
                {
                    _log?.Warning(ModInfo.LogPrefix + "mask item failed: " + e.Message);
                }
            }
            _log?.Log(ModInfo.LogPrefix + "night guard: masked " + _saved.Count + " machine(s)");
        }

        /// <summary>还原被摘掉的原版回调。</summary>
        public void RestoreAll(string reason)
        {
            if (_saved.Count == 0) return;
            int n = 0;
            foreach (KeyValuePair<GameItem, Saved> kv in _saved)
            {
                GameItem item = kv.Key;
                try
                {
                    if (item == null) continue;
                    if (kv.Value.Early != null) item.onCycleEndEarlySlotItemFunc = kv.Value.Early;
                    if (kv.Value.Normal != null) item.onCycleEndSlotItemFunc = kv.Value.Normal;
                    if (kv.Value.Late != null) item.onCycleEndLateSlotItemFunc = kv.Value.Late;
                    n++;
                }
                catch (Exception) { }
            }
            _saved.Clear();
            _log?.Log(ModInfo.LogPrefix + "night guard: restored " + n + " machine(s) (" + reason + ")");
        }
    }
}
