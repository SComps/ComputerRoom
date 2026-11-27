using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Interactive IBM Reference Manual Binder Rack on the computer room floor.
    /// Clicking it opens a document browser for local .pdf / .txt / .md manuals
    /// stored in the Manuals Directory configured on the F10 Settings screen.
    /// </summary>
    public class ManualsBookshelfUnit : BaseDeviceUnit
    {
        protected override bool ShowDymoLabel => false;

        public override string DisplayName => "IBM Reference Manuals Bookshelf";

        public override string StatusSummary =>
            "Browse & open local reference manuals (.pdf, .txt, .md) — Click to open";
    }
}
