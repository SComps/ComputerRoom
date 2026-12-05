using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Interactive controller for the 1980s keypunch operator cutout seated at the IBM 029 prop.
    /// - Primary Interact (E / Left-Click / Gamepad A): toggle DATAC Ad Swimsuit <-> 1970s IBM Office Attire (or show if hidden).
    /// - Secondary Interact (R-Click / T / Gamepad Y): hide or show the operator cleanly.
    /// Preference is persisted in RoomConfig.KeypunchOperatorMode.
    /// </summary>
    public class KeypunchOperatorProp : MonoBehaviour, IInteractableDevice
    {
        private GameObject _operatorRoot;
        private Renderer _standeeRenderer;
        private Material _swimsuitMat;
        private Material _officeMat;

        private string _mode = "swimsuit"; // "swimsuit", "office", or "hidden"
        private string _lastVisibleAttire = "swimsuit";

        public string DeviceId => "IBM-029-OPERATOR";
        public string DisplayName => "IBM 029 Keypunch Operator";

        public string StatusSummary
        {
            get
            {
                if (_mode == "hidden")
                    return "Chair empty • [E / L-Click / A] or [R-Click / T / Y] Show Operator";
                if (_mode == "office")
                    return "1970s IBM Office Attire • [E / L-Click / A] DATAC Ad Mode  •  [R-Click / T / Y] Hide";
                return "1980s DATAC AC Ad Mode • [E / L-Click / A] Office Attire  •  [R-Click / T / Y] Hide";
            }
        }

        public void Initialize(GameObject operatorRoot, Renderer standeeRenderer, Material swimsuitMat, Material officeMat)
        {
            _operatorRoot = operatorRoot;
            _standeeRenderer = standeeRenderer;
            _swimsuitMat = swimsuitMat;
            _officeMat = officeMat;

            var cfg = RoomDeviceManager.Instance?.Config;
            string saved = (cfg?.KeypunchOperatorMode ?? "swimsuit").Trim().ToLowerInvariant();
            if (saved != "office" && saved != "hidden")
                saved = "swimsuit";
            if (saved != "hidden")
                _lastVisibleAttire = saved;
            ApplyMode(saved, saveConfig: false);
        }

        private void OnEnable()
        {
            ComputerRoomUiState.Focus3DRequested += HandleSecondaryInteract;
        }

        private void OnDisable()
        {
            ComputerRoomUiState.Focus3DRequested -= HandleSecondaryInteract;
        }

        public void SetHighlighted(bool highlighted) { }

        public void OnInteract()
        {
            if (_mode == "hidden")
                ApplyMode(_lastVisibleAttire, saveConfig: true);
            else
                ApplyMode(_mode == "swimsuit" ? "office" : "swimsuit", saveConfig: true);
        }

        private void HandleSecondaryInteract(IInteractableDevice device)
        {
            if (!ReferenceEquals(device, this))
                return;

            if (_mode == "hidden")
                ApplyMode(_lastVisibleAttire, saveConfig: true);
            else
                ApplyMode("hidden", saveConfig: true);
        }

        private void ApplyMode(string mode, bool saveConfig)
        {
            _mode = mode;
            if (mode != "hidden")
                _lastVisibleAttire = mode;

            bool visible = mode != "hidden";
            bool isOffice = mode == "office";

            if (_operatorRoot != null)
                _operatorRoot.SetActive(visible);

            if (visible && _standeeRenderer != null)
            {
                var mat = isOffice ? _officeMat : _swimsuitMat;
                if (mat != null)
                    _standeeRenderer.sharedMaterial = mat;
            }

            if (saveConfig)
            {
                var cfg = RoomDeviceManager.Instance?.Config;
                if (cfg != null)
                {
                    cfg.KeypunchOperatorMode = _mode;
                    RoomConfigService.Save(cfg);
                }
            }
        }
    }
}
