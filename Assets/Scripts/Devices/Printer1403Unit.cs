using System.Collections.Generic;
using UnityEngine;

namespace ComputerRoom.Devices
{
    public class Printer1403Unit : BaseDeviceUnit
    {
        [Header("IBM 1403 Line Printer")]
        public Renderer ReadyLedRenderer;
        public List<Core.HerculesDeviceInfo> BoundPrinters = new List<Core.HerculesDeviceInfo>();

        public override string DisplayName => $"{UnitDisplayName} [{CuuAddress}]";

        public override string StatusSummary =>
            BoundPrinters.Count > 0
                ? $"Online • {BoundPrinters.Count} printer(s) configured (Primary: {CuuAddress} {DeviceModel})"
                : "IBM 1403 Line Printer — Click to inspect greenbar output & printer queues";
    }
}
