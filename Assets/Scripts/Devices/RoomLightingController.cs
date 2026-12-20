using System.Collections.Generic;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Industrial wall-mounted Room Lighting Switch ("Lights-Out / Night Shift" Data Center Mode).
    /// Click the physical wall switch beside the Exit Door (E / A / Left-Click) or press L while walking
    /// to toggle overhead fluorescent troffers off so glowing CRTs, zEnterprise/DS8000 LEDs, switch ports,
    /// the IPL Uptime Sign, and rotating alert beacons shine dramatically in the dark room.
    /// </summary>
    public class RoomLightingController : BaseDeviceUnit
    {
        public static RoomLightingController Instance { get; private set; }
        public bool IsLightsOut { get; private set; }

        private Transform _toggleLever;
        private Renderer _locatorLedRenderer;
        private AudioSource _clickSource;
        private MaterialPropertyBlock _mpb;

        private readonly List<Light> _ceilingLights = new List<Light>();
        private readonly List<float> _dayIntensities = new List<float>();
        private readonly List<Renderer> _trofferRenderers = new List<Renderer>();

        private Color _dayAmbientSky;
        private Color _dayAmbientEquator;
        private Color _dayAmbientGround;
        private float _blend = 0f; // 0 = Day Shift (bright), 1 = Lights-Out (night shift)
        private bool _capturedSceneLights;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static readonly Color NightAmbientSky = new Color(0.055f, 0.068f, 0.098f);
        private static readonly Color NightAmbientEquator = new Color(0.028f, 0.036f, 0.054f);
        private static readonly Color NightAmbientGround = new Color(0.014f, 0.018f, 0.026f);

        protected override Vector3 DymoLabelLocalPosition => new Vector3(0f, -0.125f, 0.018f);
        protected override string DymoLabelText => "ROOM  LIGHTS";

        public override string DisplayName => "Data Center Room Lighting Switch";
        public override string StatusSummary => IsLightsOut
            ? "LIGHTS-OUT (NIGHT SHIFT) • Click or press [L] to turn overhead fluorescents ON"
            : "OVERHEAD LIGHTS ON (DAY SHIFT) • Click or press [L] for Lights-Out Mode";

        public static RoomLightingController CreateBesideExitDoor(Transform parent, float roomDepth, float roomWidth = 22f)
        {
            var go = new GameObject("RoomLightingSwitch");
            go.transform.SetParent(parent, false);
            float southScaleX = Mathf.Max(1f, roomWidth / 22f);
            go.transform.position = new Vector3(-0.85f * southScaleX, 1.32f, -roomDepth * 0.5f + 0.065f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            var ctrl = go.AddComponent<RoomLightingController>();
            ctrl.UnitId = "ROOM-LIGHTS";
            ctrl.CuuAddress = "LGHT";
            ctrl.DeviceModel = "SWITCH";
            ctrl.BuildVisuals();
            return ctrl;
        }

        private void Awake()
        {
            Instance = this;
        }

        private bool _lightingDirty = true;

        private void OnEnable()
        {
            ComputerRoomUiState.LightsToggleRequested += ToggleLightsOut;
            RoomGraphicsSettings.OverheadLightingChanged += OnOverheadLightingChanged;
            _lightingDirty = true;
        }

        private void OnDisable()
        {
            ComputerRoomUiState.LightsToggleRequested -= ToggleLightsOut;
            RoomGraphicsSettings.OverheadLightingChanged -= OnOverheadLightingChanged;
        }

        private void OnOverheadLightingChanged()
        {
            _lightingDirty = true;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void BuildVisuals()
        {
            _mpb = new MaterialPropertyBlock();
            var shader = SafeShaderCache.LitShader;

            var plateMat = new Material(shader);
            plateMat.SetColor(BaseColorId, new Color(0.76f, 0.78f, 0.80f));
            plateMat.SetFloat("_Metallic", 0.72f);
            plateMat.SetFloat("_Smoothness", 0.58f);

            var bodyMat = new Material(shader);
            bodyMat.SetColor(BaseColorId, new Color(0.14f, 0.15f, 0.17f));
            bodyMat.SetFloat("_Metallic", 0.25f);
            bodyMat.SetFloat("_Smoothness", 0.40f);

            var ivoryMat = new Material(shader);
            ivoryMat.SetColor(BaseColorId, new Color(0.92f, 0.90f, 0.82f));
            ivoryMat.SetFloat("_Smoothness", 0.50f);

            // Brushed stainless-steel industrial switch plate mounted flush on the solid doorway wall pier
            MakePart("WallPlate", transform, Vector3.zero, new Vector3(0.13f, 0.19f, 0.016f), plateMat);
            MakePart("SwitchRecess", transform, new Vector3(0f, 0.012f, 0.010f), new Vector3(0.044f, 0.072f, 0.012f), bodyMat);

            // Pivoting ivory toggle lever
            var pivot = new GameObject("TogglePivot").transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = new Vector3(0f, 0.012f, 0.016f);
            pivot.localRotation = Quaternion.Euler(-24f, 0f, 0f); // UP = Lights ON
            MakePart("ToggleBat", pivot, new Vector3(0f, 0f, 0.018f), new Vector3(0.018f, 0.014f, 0.036f), ivoryMat);
            _toggleLever = pivot;

            // Illuminated night-locator jewel above the switch
            var ledMat = new Material(shader);
            ledMat.EnableKeyword("_EMISSION");
            ledMat.SetColor(BaseColorId, new Color(0.2f, 0.9f, 0.35f));
            ledMat.SetColor(EmissionColorId, new Color(0.2f, 1.4f, 0.4f));
            var led = GameObject.CreatePrimitive(PrimitiveType.Cube);
            led.name = "LocatorJewel";
            led.transform.SetParent(transform, false);
            led.transform.localPosition = new Vector3(0f, 0.068f, 0.012f);
            led.transform.localScale = new Vector3(0.022f, 0.012f, 0.008f);
            Destroy(led.GetComponent<Collider>());
            _locatorLedRenderer = led.GetComponent<Renderer>();
            _locatorLedRenderer.sharedMaterial = ledMat;

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0f, 0.02f);
            col.size = new Vector3(0.24f, 0.30f, 0.12f);

            _clickSource = gameObject.AddComponent<AudioSource>();
            _clickSource.spatialBlend = 0.2f;
            _clickSource.playOnAwake = false;
            _clickSource.loop = false;
        }

        private static void MakePart(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void CaptureCeilingLightsIfNeeded()
        {
            if (_capturedSceneLights)
                return;

            _dayAmbientSky = RenderSettings.ambientSkyColor;
            _dayAmbientEquator = RenderSettings.ambientEquatorColor;
            _dayAmbientGround = RenderSettings.ambientGroundColor;

            var ceilingRoot = GameObject.Find("CeilingLighting");
            if (ceilingRoot != null)
            {
                foreach (var l in ceilingRoot.GetComponentsInChildren<Light>(true))
                {
                    _ceilingLights.Add(l);
                    _dayIntensities.Add(l.intensity);
                }
                foreach (var r in ceilingRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.StartsWith("Troffer_"))
                        _trofferRenderers.Add(r);
                }
                _capturedSceneLights = true;
            }
        }

        public override void OnInteract()
        {
            // Direct physical toggle — no modal window needed!
            ToggleLightsOut();
        }

        public void ToggleLightsOut()
        {
            CaptureCeilingLightsIfNeeded();
            IsLightsOut = !IsLightsOut;

            if (_toggleLever != null)
                _toggleLever.localRotation = Quaternion.Euler(IsLightsOut ? 24f : -24f, 0f, 0f);

            if (_clickSource != null && !RoomAudioMix.Muted && MainframeAudioSynth.LightSwitchClick != null)
                _clickSource.PlayOneShot(MainframeAudioSynth.LightSwitchClick, 0.65f * RoomAudioMix.MasterVolume);

            UpdateLocatorJewel();
        }

        private void UpdateLocatorJewel()
        {
            if (_locatorLedRenderer == null) return;
            Color c = IsLightsOut ? new Color(1.0f, 0.65f, 0.12f) : new Color(0.18f, 0.92f, 0.35f);
            _locatorLedRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(EmissionColorId, c * (IsLightsOut ? 2.4f : 1.2f));
            _locatorLedRenderer.SetPropertyBlock(_mpb);
        }

        private static Color ComputeWarmthTint(float warmth)
        {
            // -0.5 = Crisp Cool 6500K Daylight, 0.0 = Neutral 4500K Fluorescent, +1.0 = Cozy Warm 2800K
            if (warmth < 0f)
                return Color.Lerp(new Color(0.86f, 0.94f, 1.00f), Color.white, Mathf.Clamp01((warmth + 0.5f) * 2f));
            return Color.Lerp(Color.white, new Color(1.00f, 0.82f, 0.60f), Mathf.Clamp01(warmth));
        }

        private void Update()
        {
            float target = IsLightsOut ? 1f : 0f;
            if (!_lightingDirty && Mathf.Approximately(_blend, target))
                return;

            CaptureCeilingLightsIfNeeded();
            _lightingDirty = false;
            _blend = Mathf.MoveTowards(_blend, target, Time.unscaledDeltaTime * 5.5f);

            float brightness = Mathf.Clamp(RoomGraphicsSettings.OverheadBrightness, 0.50f, 2.00f);
            Color warmTint = ComputeWarmthTint(RoomGraphicsSettings.OverheadWarmth);

            float lightMult = (1f - _blend) * brightness;
            for (int i = 0; i < _ceilingLights.Count; i++)
            {
                var l = _ceilingLights[i];
                if (l == null) continue;
                float val = _dayIntensities[i] * lightMult;
                l.intensity = val;
                l.color = warmTint;
                l.enabled = val > 0.02f;
            }

            Color dayTrofBase = new Color(0.95f * warmTint.r, 0.97f * warmTint.g, 1.0f * warmTint.b);
            float emitScale = Mathf.Lerp(0.75f, 1.55f, (brightness - 0.5f) / 1.5f);
            Color dayTrofEmit = new Color(1.6f * warmTint.r * emitScale, 1.7f * warmTint.g * emitScale, 1.8f * warmTint.b * emitScale);
            Color trofBase = Color.Lerp(dayTrofBase, new Color(0.14f, 0.15f, 0.17f), _blend);
            Color trofEmit = Color.Lerp(dayTrofEmit, Color.black, _blend);
            for (int i = 0; i < _trofferRenderers.Count; i++)
            {
                var r = _trofferRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, trofBase);
                _mpb.SetColor(EmissionColorId, trofEmit);
                r.SetPropertyBlock(_mpb);
            }

            float ambScale = Mathf.Lerp(0.70f, 1.45f, (brightness - 0.5f) / 1.5f);
            Color adjDaySky = new Color(_dayAmbientSky.r * warmTint.r * ambScale, _dayAmbientSky.g * warmTint.g * ambScale, _dayAmbientSky.b * warmTint.b * ambScale);
            Color adjDayEq  = new Color(_dayAmbientEquator.r * warmTint.r * ambScale, _dayAmbientEquator.g * warmTint.g * ambScale, _dayAmbientEquator.b * warmTint.b * ambScale);
            Color adjDayGnd = new Color(_dayAmbientGround.r * warmTint.r * ambScale, _dayAmbientGround.g * warmTint.g * ambScale, _dayAmbientGround.b * warmTint.b * ambScale);

            RenderSettings.ambientSkyColor = Color.Lerp(adjDaySky, NightAmbientSky, _blend);
            RenderSettings.ambientEquatorColor = Color.Lerp(adjDayEq, NightAmbientEquator, _blend);
            RenderSettings.ambientGroundColor = Color.Lerp(adjDayGnd, NightAmbientGround, _blend);
        }
    }
}
