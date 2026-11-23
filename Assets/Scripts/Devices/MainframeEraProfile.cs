using UnityEngine;

namespace ComputerRoom.Devices
{
    [CreateAssetMenu(fileName = "MainframeEraProfile", menuName = "ComputerRoom/Mainframe Era Profile")]
    public class MainframeEraProfile : ScriptableObject
    {
        public string EraId = "System370";
        public string DisplayName = "IBM System/370 Model 158";
        public string DefaultArchMode = "S/370";
        public Color PrimaryCabinetColor = new Color(0.106f, 0.369f, 0.620f); // Classic IBM Blue #1B5E9E
        public Color SecondaryPanelColor = new Color(0.91f, 0.90f, 0.87f);   // Off-white enamel
        public Color AccentTrimColor = new Color(0.14f, 0.15f, 0.17f);       // Charcoal trim
        [TextArea] public string Description = "Classic 1970s IBM System/370 raised-floor mainframe processor.";
    }
}
