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
            FitColliderToVisualBounds();
        }

        /// <summary>
        /// Ensures the device's root BoxCollider encompasses its full visible silhouette
        /// (excluding chairs and nested sub-devices like the 0009 Green Card) so the reticule
        /// activates the device cleanly anywhere over its body.
        /// </summary>
        public void FitColliderToVisualBounds()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null)
                return;

            Transform searchRoot = VisualRoot != null ? VisualRoot : transform;
            var renderers = searchRoot.GetComponentsInChildren<Renderer>(false);
            if (renderers == null || renderers.Length == 0)
                return;

            bool hasBounds = false;
            Vector3 minLocal = Vector3.zero;
            Vector3 maxLocal = Vector3.zero;
            Matrix4x4 worldToLocal = transform.worldToLocalMatrix;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;

                // Skip nested interactable sub-devices (e.g. Green Card on 0009 desk) and chairs
                var owner = r.GetComponentInParent<BaseDeviceUnit>();
                if (owner != null && owner != this) continue;
                if (r.name.StartsWith("Chair") || r.name.StartsWith("Dymo") ||
                    r.name.StartsWith("S370Counter") || r.name.StartsWith("S370Peninsula") ||
                    (r.transform.parent != null && r.transform.parent.name.Contains("Chair")))
                    continue;

                Bounds wb = r.bounds;
                Vector3 c = wb.center;
                Vector3 e = wb.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 pt = worldToLocal.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                    if (!hasBounds)
                    {
                        minLocal = maxLocal = pt;
                        hasBounds = true;
                    }
                    else
                    {
                        minLocal = Vector3.Min(minLocal, pt);
                        maxLocal = Vector3.Max(maxLocal, pt);
                    }
                }
            }

            if (!hasBounds)
                return;

            // Union with existing collider bounds so we never shrink a deliberately padded collider (like Green Card)
            Vector3 curMin = box.center - box.size * 0.5f;
            Vector3 curMax = box.center + box.size * 0.5f;
            minLocal = Vector3.Min(minLocal, curMin);
            maxLocal = Vector3.Max(maxLocal, curMax);

            box.center = (minLocal + maxLocal) * 0.5f;
            box.size = maxLocal - minLocal;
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

        private static readonly int HighlightBaseColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock _highlightMpb;

        public virtual void SetHighlighted(bool highlighted)
        {
            if (IsHighlighted == highlighted && _cachedHighlightColor)
                return;

            IsHighlighted = highlighted;
            if (HighlightIndicator == null)
                return;

            var sharedMat = HighlightIndicator.sharedMaterial;
            if (sharedMat == null)
                return;

            if (!_cachedHighlightColor)
            {
                _originalHighlightColor = sharedMat.HasProperty(HighlightBaseColorId)
                    ? sharedMat.GetColor(HighlightBaseColorId)
                    : Color.white;
                _cachedHighlightColor = true;
            }

            if (_highlightMpb == null)
                _highlightMpb = new MaterialPropertyBlock();

            HighlightIndicator.GetPropertyBlock(_highlightMpb);
            _highlightMpb.SetColor(HighlightBaseColorId, highlighted
                ? new Color(0.25f, 0.85f, 1.0f, 1f)
                : _originalHighlightColor);
            HighlightIndicator.SetPropertyBlock(_highlightMpb);
        }
    }
}
