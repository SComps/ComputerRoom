namespace ComputerRoom.Devices
{
    public class OperatorConsoleUnit : BaseDeviceUnit
    {
        public override string StatusSummary =>
            BoundDeviceInfo != null
                ? $"{BoundDeviceInfo.DeviceType} • {(BoundDeviceInfo.IsOpen ? "Active" : "Standby")} • IO[{BoundDeviceInfo.IoCount}]"
                : "System Operator Console — Click to open Hercules Syslog & Command Entry";
    }
}
