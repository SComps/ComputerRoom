namespace ComputerRoom.Devices
{
    public class Terminal3279Unit : BaseDeviceUnit
    {
        public string TerminalGroup = "TSO / VTAM";

        public override string StatusSummary =>
            BoundDeviceInfo != null
                ? $"3279 Color Display • {BoundDeviceInfo.CuuAddress} ({BoundDeviceInfo.DeviceType}) • {(BoundDeviceInfo.IsOpen ? "Connected" : "Idle")}"
                : $"IBM 3279 Color Display Terminal ({TerminalGroup})";
    }
}
