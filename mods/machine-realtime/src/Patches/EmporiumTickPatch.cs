using System;
using HarmonyLib;
using UnityEngine;

namespace MachineRealtime
{
    /// <summary>
    /// 每帧兜底驱动：EmporiumEntry.Update 是店里唯一的常驻 MonoBehaviour Update。
    /// 即使 ModHelper 协程因加载时序没跑起来，这个 postfix 也会驱动引擎（同帧去重）。
    /// （VanillaMachineAnimations 也用同样的方式给自己拿每帧回调，属于已验证模式。）
    /// </summary>
    [HarmonyPatch(typeof(EmporiumEntry), "Update")]
    internal static class EmporiumTickPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                MachineRealtimeMod mod = MachineRealtimeMod.Instance;
                if (mod == null || mod.Engine == null) return;
                mod.Engine.TickFrame(Time.deltaTime);
            }
            catch (Exception)
            {
                // 每帧路径，绝不能让异常冒泡进游戏 Update
            }
        }
    }
}
