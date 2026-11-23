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
        private GameObject _dymoRoot;
        private TextMesh _dymoText;
        private Renderer _dymoTapeRenderer;

        protected virtual bool ShowDymoLabel => true;
        protected virtual Vector3 DymoLabelLocalPosition => new Vector3(0f, 1.25f, 0.46f);
        protected virtual float DymoLabelWidth => 0.28f;
        protected virtual Color DymoTapeColor => new Color(0.07f, 0.07f, 0.08f, 1f);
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

            EnsureDymoLabel();
            if (_dymoRoot == null || _dymoText == null)
                return;

            string text = DymoLabelText;
            _dymoText.text = text;

            // Size tape cleanly to fit embossed label text
            float width = Mathf.Max(DymoLabelWidth, text.Length * 0.0175f + 0.045f);
            float parentScaleY = _dymoRoot.transform.parent != null ? Mathf.Max(0.25f, _dymoRoot.transform.parent.localScale.y) : 1f;
            _dymoRoot.transform.localPosition = DymoLabelLocalPosition;
            _dymoRoot.transform.localScale = new Vector3(1f, 1f / parentScaleY, 1f);

            var tape = _dymoRoot.transform.Find("DymoTapeStrip");
            if (tape != null)
                tape.localScale = new Vector3(width, 0.042f, 0.006f);

            if (_dymoTapeRenderer != null && _dymoTapeRenderer.material != null)
            {
                var mat = _dymoTapeRenderer.material;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", DymoTapeColor);
                else if (mat.HasProperty("_Color")) mat.SetColor("_Color", DymoTapeColor);
            }
        }

        private void EnsureDymoLabel()
        {
            if (_dymoRoot != null)
                return;

            Transform parent = VisualRoot != null ? VisualRoot : transform;
            _dymoRoot = new GameObject("DymoDeviceLabel");
            _dymoRoot.transform.SetParent(parent, false);
            _dymoRoot.transform.localPosition = DymoLabelLocalPosition;
            _dymoRoot.transform.localRotation = Quaternion.identity;

            // Glossy Dymo embossed vinyl tape backing
            var tapeGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tapeGo.name = "DymoTapeStrip";
            tapeGo.transform.SetParent(_dymoRoot.transform, false);
            tapeGo.transform.localPosition = Vector3.zero;
            tapeGo.transform.localScale = new Vector3(DymoLabelWidth, 0.042f, 0.006f);
            var col = tapeGo.GetComponent<Collider>();
            if (col != null) Destroy(col);

            _dymoTapeRenderer = tapeGo.GetComponent<Renderer>();
            if (_dymoTapeRenderer != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var mat = new Material(shader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", DymoTapeColor);
                else if (mat.HasProperty("_Color")) mat.SetColor("_Color", DymoTapeColor);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.65f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.05f);
                _dymoTapeRenderer.material = mat;
            }

            // Embossed white Dymo lettering facing +Z (outward toward operator)
            var textGo = new GameObject("DymoEmbossedText");
            textGo.transform.SetParent(_dymoRoot.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, 0.0045f);
            textGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            _dymoText = textGo.AddComponent<TextMesh>();
            _dymoText.anchor = TextAnchor.MiddleCenter;
            _dymoText.alignment = TextAlignment.Center;
            _dymoText.fontSize = 64;
            _dymoText.characterSize = 0.0042f;
            _dymoText.fontStyle = FontStyle.Bold;
            _dymoText.color = new Color(0.96f, 0.96f, 0.94f, 1f);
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
