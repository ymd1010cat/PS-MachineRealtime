using System;
using HarmonyLib;

namespace MachineRealtime
{
    /// <summary>
    /// 【仅供 Debug 测试】测试模式：禁止生成普通顾客。
    /// 拦截 PlayerStore.OnShutterOpened 调用的 StoreClientManager.GenerateClient()
    /// （开店时的顾客生成入口），避免顾客买卖干扰库存结算测试。
    /// 只有 ModConfig 里的 TestMode_DisableCustomers = true 时才会拦截，默认关闭。
    /// </summary>
    [HarmonyPatch(typeof(StoreClientManager), "GenerateClient")]
    internal static class DisableCustomersTestPatch
    {
        private static int _skippedCount;

        [HarmonyPrefix]
        private static bool Prefix()
        {
            try
            {
                MachineRealtimeMod mod = MachineRealtimeMod.Instance;
                if (mod == null || mod.Settings == null) return true;
                if (!mod.Settings.GetTestDisableCustomers()) return true;

                _skippedCount++;
                if (_skippedCount <= 3 || _skippedCount % 50 == 0)
                {
                    mod.Log?.Log(ModInfo.LogPrefix + "TEST MODE: customer spawn skipped (#" + _skippedCount + ")");
                }
                return false;   // 跳过原方法：不生成顾客
            }
            catch (Exception)
            {
                // 测试补丁绝不能影响正常游戏：异常时按原版行为放行
                return true;
            }
        }
    }
}
