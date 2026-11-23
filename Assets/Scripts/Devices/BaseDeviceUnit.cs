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

        // Dymo embossed plastic labeler tape on the front bezel
        private DymoLabel _dymoLabel;

        protected virtual bool ShowDymoLabel => true;
        protected virtual Vector3 DymoLabelLocalPosition => new Vector3(0f, 1.25f, 0.46f);
        protected virtual Color DymoTapeColor => new Color(0.96f, 0.96f, 0.94f, 1f); // White vinyl labeler tape
        protected virtual string DymoLabelText =>
            string.IsNullOrWhiteSpace(CuuAddress)
                ? (DeviceModel ?? UnitId).ToUpperInvariant()
                : $"{CuuAddress.ToUpperInvariant()}  {(DeviceModel ?? "").ToUpperInvariant()}".Trim();

        protected virtual void Start()
        {
            RefreshDymoLabel();
        }

        public virtual void BindHerculesDevice(HerculesDeviceInfo info)
        {
            BoundDeviceInfo = info;
            if (info != null)
            {
                CuuAddress = info.CuuAddress;
                DeviceModel = info.DeviceType;
            }
            RefreshDymoLabel();
        }

        public void RefreshDymoLabel()
        {
            if (!ShowDymoLabel)
                return;

            if (_dymoLabel == null)
            {
                Transform parent = VisualRoot != null ? VisualRoot : transform;
                var existing = parent.Find("DymoDeviceLabel");
                _dymoLabel = existing != null ? existing.GetComponent<DymoLabel>() : null;
                if (_dymoLabel == null)
                    _dymoLabel = DymoLabel.Create(parent, "DymoDeviceLabel");
            }

            // Counter any non-uniform VisualRoot scaling (e.g. taller 3380/3390 DASD cabinets)
            var t = _dymoLabel.transform;
            Vector3 ps = t.parent != null ? t.parent.localScale : Vector3.one;
            t.localPosition = DymoLabelLocalPosition;
            t.localRotation = Quaternion.identity;
            t.localScale = new Vector3(
                1f / Mathf.Max(0.01f, ps.x),
                1f / Mathf.Max(0.01f, ps.y),
                1f / Mathf.Max(0.01f, ps.z));

            _dymoLabel.SetLabel(DymoLabelText, DymoTapeColor);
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
