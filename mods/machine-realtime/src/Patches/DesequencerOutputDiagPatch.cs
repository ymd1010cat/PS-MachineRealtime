using System;
using HarmonyLib;

namespace MachineRealtime
{
    /// <summary>
    /// 【诊断用】记录密码解序器完成时的输出去向：
    /// FinishDesequencer 内部走 GraphUtils.EmporiumTryAdd(outputSlot, item)，
    /// 如果 outputSlot 拒绝该物品，会回退到店铺库存（背包/展示柜等）。
    /// 这个 postfix 只打日志，不改变任何行为，用于判断"产物直接进库存"是原版回退还是别的 Mod 搬走。
    /// </summary>
    [HarmonyPatch(typeof(MachineDesequencer), "FinishDesequencer")]
    internal static class DesequencerOutputDiagPatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameItem item, GameSlotInventory inputSlot, GameSlotInventory outputSlot)
        {
            try
            {
                MachineRealtimeMod mod = MachineRealtimeMod.Instance;
                if (mod == null || mod.Log == null) return;

                string target = "?";
                try { target = item.GetTagReadonly("DESEQUENCER_TARGET_ID_TAG").GetString(); }
                catch (Exception) { }

                string outputChild = "null";
                string outputType = "null";
                try
                {
                    if (outputSlot != null)
                    {
                        outputType = outputSlot.GetType().Name;
                        if (outputSlot.childItem != null) outputChild = outputSlot.childItem.identifier;
                    }
                }
                catch (Exception) { }

                string inputChild = "null";
                try { if (inputSlot != null && inputSlot.childItem != null) inputChild = inputSlot.childItem.identifier; }
                catch (Exception) { }

                mod.Log.Log(ModInfo.LogPrefix + "diag desequencer finish: target=" + target
                            + " input=" + inputChild
                            + " outputSlot=" + outputType + " outputChild=" + outputChild
                            + (outputChild == "null" ? "  <-- 输出槽没收到，产物被 EmporiumTryAdd 回退到库存" : ""));
            }
            catch (Exception) { }
        }
    }
}
