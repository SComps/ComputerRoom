using System.Collections.Generic;

namespace ComputerRoom.Devices
{
    public class OperatorConsoleUnit : BaseDeviceUnit
    {
        public List<Core.HerculesDeviceInfo> BoundConsoles = new List<Core.HerculesDeviceInfo>();

        public override string StatusSummary =>
            BoundDeviceInfo != null
                ? $"{BoundDeviceInfo.DeviceType} ({BoundDeviceInfo.CuuAddress}) • {(BoundDeviceInfo.IsOpen ? "Active" : "Standby")} • Click for live Hercules console & commands"
                : "System Operator Console (3215 / 3270) — Click for live Hercules console & commands";
    }
}
