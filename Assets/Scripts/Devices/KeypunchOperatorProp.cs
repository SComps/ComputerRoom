using System;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Interactive controller for the seated 1980s keypunch operator at the IBM 029 prop.
    /// - Primary Interact (E / Left-Click / Gamepad A): toggle DATAC Ad Swimsuit <-> 1970s IBM Office Attire (or show if hidden).
    /// - Secondary Interact (R-Click / T / Gamepad Y): hide or show the operator cleanly.
    /// Preference is persisted in RoomConfig.KeypunchOperatorMode.
    /// </summary>
    public class KeypunchOperatorProp : MonoBehaviour, IInteractableDevice
    {
        private GameObject _operatorRoot;
        private Renderer[] _topRenderers;
        private Renderer[] _bottomRenderers;
        private Renderer[] _strapRenderers;
        private GameObject[] _officeOnlyParts;
        private Material _swimsuitMat;
        private Material _officeBlouseMat;
        private Material _officeSkirtMat;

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

        public void Initialize(
            GameObject operatorRoot,
            Renderer[] topRenderers,
            Renderer[] bottomRenderers,
            Renderer[] strapRenderers,
            GameObject[] officeOnlyParts,
            Material swimsuitMat,
            Material officeBlouseMat,
            Material officeSkirtMat)
        {
            _operatorRoot = operatorRoot;
            _topRenderers = topRenderers;
            _bottomRenderers = bottomRenderers;
            _strapRenderers = strapRenderers;
            _officeOnlyParts = officeOnlyParts;
            _swimsuitMat = swimsuitMat;
            _officeBlouseMat = officeBlouseMat;
            _officeSkirtMat = officeSkirtMat;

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

            if (visible)
            {
                if (_topRenderers != null)
                {
                    var mat = isOffice ? _officeBlouseMat : _swimsuitMat;
                    for (int i = 0; i < _topRenderers.Length; i++)
                        if (_topRenderers[i] != null && mat != null)
                            _topRenderers[i].sharedMaterial = mat;
                }
                if (_bottomRenderers != null)
                {
                    var mat = isOffice ? _officeSkirtMat : _swimsuitMat;
                    for (int i = 0; i < _bottomRenderers.Length; i++)
                        if (_bottomRenderers[i] != null && mat != null)
                            _bottomRenderers[i].sharedMaterial = mat;
                }
                if (_strapRenderers != null)
                {
                    for (int i = 0; i < _strapRenderers.Length; i++)
                        if (_strapRenderers[i] != null)
                            _strapRenderers[i].gameObject.SetActive(!isOffice);
                }
                if (_officeOnlyParts != null)
                {
                    for (int i = 0; i < _officeOnlyParts.Length; i++)
                        if (_officeOnlyParts[i] != null)
                            _officeOnlyParts[i].SetActive(isOffice);
                }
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
