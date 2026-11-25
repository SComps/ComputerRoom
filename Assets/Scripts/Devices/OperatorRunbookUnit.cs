using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Interactive IBM System/370 "Green Card" (GX20-1850) & Shift Operator Runbook resting on the
    /// 0009 console desk. Clicking it opens a quick-reference cheat sheet of MVS, TK5, Hercules,
    /// 3270, and IND$FILE commands.
    /// </summary>
    public class OperatorRunbookUnit : BaseDeviceUnit
    {
        protected override bool ShowDymoLabel => false;

        public override string DisplayName => "IBM S/370 Green Card (GX20-1850) & Operator Runbook";

        public override string StatusSummary =>
            "MVS 3.8j / TK5 / Hercules / IND$FILE Quick-Reference — Click to open";
    }
}
