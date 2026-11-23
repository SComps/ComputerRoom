namespace ComputerRoom.Devices
{
    /// <summary>
    /// Computer Room Entry/Exit security door. Interacting with the door lets the user
    /// leave the computer room and cleanly exit the application (without shutting down Hercules).
    /// </summary>
    public class ExitDoorUnit : BaseDeviceUnit
    {
        protected override bool ShowDymoLabel => false;

        public override string DisplayName => "Computer Room Entry / Exit Door";

        public override string StatusSummary =>
            "Leave the Computer Room and exit the program (Hercules stays running)";
    }
}
