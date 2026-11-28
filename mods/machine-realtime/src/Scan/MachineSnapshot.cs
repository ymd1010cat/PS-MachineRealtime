using System;
using System.Collections.Generic;
using System.Text;

namespace MachineRealtime
{
    /// <summary>单台机器的只读快照（M1 只用于 dump，不参与逻辑）。</summary>
    internal sealed class MachineSnapshot
    {
        public string Identifier;
        public string DisplayName;
        public int UnitCount;
        public string ItemTypes;
        public bool HasContentWindow;

        // 回复字段（delegate 是否注册）——即"工作模式"的真实表示
        public bool HasCycleEndEarly;
        public bool HasCycleEndNormal;
        public bool HasCycleEndLate;
        public bool HasOneSecond;
        public bool HasTurnEnd;
        public bool HasActivate;
        public bool HasToggle;

        // 进度（店内 MachineProgressHelper 体系）
        public bool IsProgressType;
        public string MachineState;
        public int ProgressCurrent;
        public int ProgressTarget;
        public int BaseSpeed;
        public int CurrentSpeed;

        // 进度（飞船 MachineryHelper 体系）
        public bool IsProcessingType;
        public bool IsProcessingActive;
        public int ProcessingCurrent;
        public int ProcessingMax;
        public int ProcessingSpeed;

        // 电力
        public bool IsMachinery;
        public int DrawnPower;
        public bool IsPoweredTag;
        public bool ReceivedPower;
        public string BatteryItemId;

        public readonly List<string> Tags = new List<string>();

        public string ModesDescription()
        {
            var list = new List<string>();
            if (HasCycleEndEarly) list.Add("cycleEarly");
            if (HasCycleEndNormal) list.Add("cycleNormal");
            if (HasCycleEndLate) list.Add("cycleLate");
            if (HasOneSecond) list.Add("oneSecond");
            if (HasTurnEnd) list.Add("turnEnd");
            if (HasActivate) list.Add("activate");
            if (HasToggle) list.Add("toggle");
            return list.Count == 0 ? "-" : string.Join(",", list);
        }

        public string ProgressDescription()
        {
            var sb = new StringBuilder();
            if (IsProgressType)
            {
                sb.Append("store ").Append(ProgressCurrent).Append('/').Append(ProgressTarget)
                  .Append(" state=").Append(string.IsNullOrEmpty(MachineState) ? "?" : MachineState)
                  .Append(" speed=").Append(CurrentSpeed).Append('/').Append(BaseSpeed);
            }
            if (IsProcessingType)
            {
                if (sb.Length > 0) sb.Append(" | ");
                sb.Append("ship ").Append(ProcessingCurrent).Append('/').Append(ProcessingMax)
                  .Append(" speed=").Append(ProcessingSpeed)
                  .Append(" active=").Append(IsProcessingActive);
            }
            return sb.Length == 0 ? "-" : sb.ToString();
        }

        public string PowerDescription()
        {
            if (!IsMachinery) return "-";
            return "drawn=" + DrawnPower + " poweredTag=" + IsPoweredTag + " received=" + ReceivedPower
                   + (string.IsNullOrEmpty(BatteryItemId) ? "" : " battery=" + BatteryItemId);
        }
    }
}
