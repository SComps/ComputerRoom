using System;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Base class for all interactive mainframe & peripheral cabinets in the computer room.
    /// Separates VisualRoot (replaceable with custom .fbx/.glb later) from Hercules device logic.
    /// </summary>
    public abstract class BaseDeviceUnit : MonoBehaviour, IInteractableDevice
    {
        public static event Action<BaseDeviceUnit> DeviceInteracted;

        [Header("Device Identity")]
        public string UnitId = "UNIT-01";
        public string UnitDisplayName = "IBM Device";
        public string CuuAddress = "0000";
        public string DeviceModel = "IBM";

        [Header("Visuals")]
        public Transform VisualRoot;
        public Renderer HighlightIndicator;

        public HerculesDeviceInfo BoundDeviceInfo { get; protected set; }

        public string DeviceId => UnitId;
        public virtual string DisplayName => string.IsNullOrEmpty(CuuAddress)
            ? UnitDisplayName
            : $"{UnitDisplayName} [{CuuAddress}]";

        public abstract string StatusSummary { get; }

        protected bool IsHighlighted { get; private set; }
        private Color _originalHighlightColor;
        private bool _cachedHighlightColor;

        public virtual void BindHerculesDevice(HerculesDeviceInfo info)
        {
            BoundDeviceInfo = info;
            if (info != null)
            {
                CuuAddress = info.CuuAddress;
                DeviceModel = info.DeviceType;
            }
        }

        public virtual void OnInteract()
        {
            DeviceInteracted?.Invoke(this);
        }

        public virtual void SetHighlighted(bool highlighted)
        {
            IsHighlighted = highlighted;
            if (HighlightIndicator == null)
                return;

            var mat = HighlightIndicator.material;
            if (mat == null)
                return;

            if (!_cachedHighlightColor && mat.HasProperty("_BaseColor"))
            {
                _originalHighlightColor = mat.GetColor("_BaseColor");
                _cachedHighlightColor = true;
            }

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", highlighted
                    ? new Color(0.25f, 0.85f, 1.0f, 1f)
                    : _originalHighlightColor);
            }
        }
    }
}
