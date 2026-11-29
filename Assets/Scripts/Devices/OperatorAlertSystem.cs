using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ComputerRoom.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ComputerRoom.Devices
{
    public enum OperatorAlertSeverity
    {
        Normal,
        Attention, // Amber rotating beacon + 3279 console beep
        Critical   // Red rotating beacon + critical chime
    }

    /// <summary>
    /// Authentic mainframe data-center Operator Alert System:
    ///   1. Twin overhead rotating dome beacons (Amber for Attention, Red for Critical) with sweeping SpotLights
    ///   2. Backlit 4-tile Wall Annunciator Panel (WTOR REPLY, TAPE MOUNT, PRINTER, CRITICAL) + live alert line
    ///   3. IBM 3278/3279 console audible alarm & critical chime
    /// Driven automatically by live Hercules syslog & CPU state; clicking the panel or opening the Master Console acknowledges alerts.
    /// </summary>
    public class OperatorAlertSystem : BaseDeviceUnit
    {
        public OperatorAlertSeverity ActiveSeverity { get; private set; } = OperatorAlertSeverity.Normal;
        public bool WtorActive { get; private set; }
        public bool TapeMountActive { get; private set; }
        public bool PrinterActive { get; private set; }
        public bool CriticalActive { get; private set; }
        public string LatestAlertMessage { get; private set; } = "ALL SYSTEMS NORMAL";
        public List<string> AlertHistory = new List<string>();

        private const int TexW = 512;
        private const int TexH = 144;

        private Texture2D _panelTex;
        private Color32[] _pixels;
        private Material _panelFaceMat;
        private Material _housingMat;
        private Material _trimMat;

        // Rotating beacon visuals, internal reflectors, camera glare flares & sweeping lights
        private Transform _amberRotor;
        private Transform _redRotor;
        private Light _amberSweepLight;
        private Light _redSweepLight;
        private Renderer _amberDomeRenderer;
        private Renderer _redDomeRenderer;
        private Renderer _amberBulbRenderer;
        private Renderer _redBulbRenderer;
        private Transform _amberGlareTransform;
        private Transform _redGlareTransform;
        private Material _amberGlareMat;
        private Material _redGlareMat;
        private Texture2D _glareTex;
        private Material _chromeMat;
        private Renderer _greenPilotRenderer;
        private MaterialPropertyBlock _mpb;

        private AudioSource _alarmSource;
        private float _syslogPollTimer;
        private bool _pollInFlight;
        private bool _baselineSeeded;
        private readonly HashSet<string> _seenLines = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static readonly Regex TapeMountRegex = new Regex(
            @"\b(IEF233[AD]|IEC501[AE])\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PrinterAlertRegex = new Regex(
            @"(\$HASP190|IEF238D|IOS000I.*(1403|3211|3203|000E))", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex WtorRegex = new Regex(
            @"(^\*\d{2,4}\s+[A-Z]{2,4}\d{3,4}[A-Z]|\*\d{2,4}\s+DSI802A|\*\d{2,4}\s+IEF|\*\d{2,4}\s+IEA)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CriticalRegex = new Regex(
            @"(\*IFB080E|\*IEA\d{3}[AE]|\*IRA\d{3}[AE]|DISABLED\s+WAIT|CHECK\s+STOP|HHC00809I)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        protected override Vector3 DymoLabelLocalPosition => new Vector3(0f, -0.27f, 0.045f);
        protected override string DymoLabelText => "OPS  ANNUNCIATOR";

        public bool AlertsEnabled => RoomDeviceManager.Instance?.Config == null || RoomDeviceManager.Instance.Config.EnableAlertBeacons;
        public bool AlertAudioEnabled => RoomDeviceManager.Instance?.Config == null || RoomDeviceManager.Instance.Config.EnableAlertAudio;

        public override string DisplayName => "Data Center Operator Alert Annunciator";

        public override string StatusSummary =>
            !AlertsEnabled
                ? "ALERTS DISABLED • Click to re-enable beacons or view log"
                : (ActiveSeverity == OperatorAlertSeverity.Normal
                    ? (AlertAudioEnabled
                        ? "ALL SYSTEMS NORMAL • Click to inspect alert log, silence, or test beacons"
                        : "ALL SYSTEMS NORMAL (AUDIO SILENCED) • Click to configure or test")
                    : $"{ActiveSeverity.ToString().ToUpperInvariant()} ALERT: {LatestAlertMessage} • Click to acknowledge");

        public static OperatorAlertSystem CreateOnNorthWall(Transform parent, Vector3 panelPos, float yawDegrees)
        {
            var go = new GameObject("OperatorAlertAnnunciator");
            go.transform.SetParent(parent, false);
            go.transform.position = panelPos;
            go.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            var sys = go.AddComponent<OperatorAlertSystem>();
            sys.UnitId = "OPS-ALERT";
            sys.CuuAddress = "ALRT";
            sys.DeviceModel = "ANNUNCIATOR";
            sys.BuildVisuals();
            return sys;
        }

        private void BuildVisuals()
        {
            _mpb = new MaterialPropertyBlock();
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            _housingMat = new Material(shader);
            _housingMat.SetColor(BaseColorId, new Color(0.09f, 0.095f, 0.105f));
            _housingMat.SetFloat("_Metallic", 0.35f);
            _housingMat.SetFloat("_Smoothness", 0.42f);

            _trimMat = new Material(shader);
            _trimMat.SetColor(BaseColorId, new Color(0.70f, 0.72f, 0.75f));
            _trimMat.SetFloat("_Metallic", 0.80f);
            _trimMat.SetFloat("_Smoothness", 0.65f);

            // 1. Backlit 4-tile Wall Annunciator Panel (1.64m W x 0.46m H x 0.08m D — mirrors IPL Uptime Sign!)
            MakeBox("Housing", transform, Vector3.zero, new Vector3(1.64f, 0.46f, 0.08f), _housingMat);
            MakeBox("TrimTop", transform, new Vector3(0f,  0.235f, 0.005f), new Vector3(1.66f, 0.016f, 0.09f), _trimMat);
            MakeBox("TrimBot", transform, new Vector3(0f, -0.235f, 0.005f), new Vector3(1.66f, 0.016f, 0.09f), _trimMat);

            _panelTex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false);
            _panelTex.filterMode = FilterMode.Bilinear;
            _panelTex.wrapMode = TextureWrapMode.Clamp;
            _pixels = new Color32[TexW * TexH];

            _panelFaceMat = new Material(shader);
            _panelFaceMat.SetColor(BaseColorId, Color.white);
            _panelFaceMat.SetTexture("_BaseMap", _panelTex);
            _panelFaceMat.mainTexture = _panelTex;
            _panelFaceMat.SetFloat("_Metallic", 0.05f);
            _panelFaceMat.SetFloat("_Smoothness", 0.55f);
            _panelFaceMat.EnableKeyword("_EMISSION");
            _panelFaceMat.SetTexture("_EmissionMap", _panelTex);
            _panelFaceMat.SetColor(EmissionColorId, new Color(1.25f, 1.25f, 1.25f));

            var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.name = "AnnunciatorFace";
            face.transform.SetParent(transform, false);
            face.transform.localPosition = new Vector3(0f, 0f, 0.043f);
            face.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            face.transform.localScale = new Vector3(1.56f, 0.40f, 1f);
            var fCol = face.GetComponent<Collider>();
            if (fCol != null) Destroy(fCol);
            var fr = face.GetComponent<Renderer>();
            if (fr != null)
            {
                fr.sharedMaterial = _panelFaceMat;
                fr.shadowCastingMode = ShadowCastingMode.Off;
                fr.receiveShadows = false;
            }

            // 2. Twin Overhead Rotating Dome Beacons mounted right on top of the Annunciator Panel!
            _chromeMat = new Material(shader);
            _chromeMat.SetColor(BaseColorId, new Color(0.92f, 0.94f, 0.97f));
            _chromeMat.SetFloat("_Metallic", 0.96f);
            _chromeMat.SetFloat("_Smoothness", 0.95f);
            _glareTex = CreateGlareTexture();

            BuildRotatingBeacon("AmberBeacon", new Vector3(-0.46f, 0.34f, 0.05f),
                new Color(1.0f, 0.68f, 0.08f),
                out _amberDomeRenderer, out _amberBulbRenderer, out _amberRotor, out _amberSweepLight, out _amberGlareTransform, out _amberGlareMat);
            BuildRotatingBeacon("RedBeacon", new Vector3(0.46f, 0.34f, 0.05f),
                new Color(1.0f, 0.14f, 0.10f),
                out _redDomeRenderer, out _redBulbRenderer, out _redRotor, out _redSweepLight, out _redGlareTransform, out _redGlareMat);

            // Center steady green "NORMAL" pilot jewel
            var pilotMat = new Material(shader);
            pilotMat.EnableKeyword("_EMISSION");
            pilotMat.SetColor(BaseColorId, new Color(0.15f, 0.92f, 0.35f));
            pilotMat.SetColor(EmissionColorId, new Color(0.25f, 1.8f, 0.5f));
            var pilot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pilot.name = "GreenNormalPilot";
            pilot.transform.SetParent(transform, false);
            pilot.transform.localPosition = new Vector3(0f, 0.275f, 0.05f);
            pilot.transform.localScale = new Vector3(0.055f, 0.055f, 0.055f);
            Destroy(pilot.GetComponent<Collider>());
            _greenPilotRenderer = pilot.GetComponent<Renderer>();
            _greenPilotRenderer.sharedMaterial = pilotMat;

            var boxCol = gameObject.AddComponent<BoxCollider>();
            boxCol.center = new Vector3(0f, 0.06f, 0.04f);
            boxCol.size = new Vector3(1.68f, 0.66f, 0.22f);

            _alarmSource = gameObject.AddComponent<AudioSource>();
            _alarmSource.spatialBlend = 0.25f; // Clearly audible anywhere on the raised floor
            _alarmSource.playOnAwake = false;
            _alarmSource.loop = false;

            RedrawAnnunciatorTexture();
            ApplyBeaconVisuals();
        }

        private void BuildRotatingBeacon(
            string name, Vector3 localPos, Color beaconColor,
            out Renderer domeRenderer, out Renderer bulbRenderer, out Transform rotor,
            out Light sweepLight, out Transform glareTransform, out Material glareMat)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var host = new GameObject(name);
            host.transform.SetParent(transform, false);
            host.transform.localPosition = localPos;

            // Industrial cylindrical base + chrome collar ring
            var baseGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseGo.name = "Base";
            baseGo.transform.SetParent(host.transform, false);
            baseGo.transform.localPosition = new Vector3(0f, -0.055f, 0f);
            baseGo.transform.localScale = new Vector3(0.175f, 0.045f, 0.175f);
            Destroy(baseGo.GetComponent<Collider>());
            baseGo.GetComponent<Renderer>().sharedMaterial = _housingMat;

            var collar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            collar.name = "ChromeCollar";
            collar.transform.SetParent(host.transform, false);
            collar.transform.localPosition = new Vector3(0f, -0.008f, 0f);
            collar.transform.localScale = new Vector3(0.168f, 0.008f, 0.168f);
            Destroy(collar.GetComponent<Collider>());
            collar.GetComponent<Renderer>().sharedMaterial = _chromeMat;

            // Rotating internal parabolic chrome reflector + halogen bulb inside the clear dome
            var rotorGo = new GameObject("Rotor");
            rotorGo.transform.SetParent(host.transform, false);
            rotorGo.transform.localPosition = new Vector3(0f, 0.062f, 0f);
            rotor = rotorGo.transform;

            // Center motor spindle
            var spindle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            spindle.name = "Spindle";
            spindle.transform.SetParent(rotor, false);
            spindle.transform.localPosition = new Vector3(0f, -0.028f, 0f);
            spindle.transform.localScale = new Vector3(0.022f, 0.032f, 0.022f);
            Destroy(spindle.GetComponent<Collider>());
            spindle.GetComponent<Renderer>().sharedMaterial = _chromeMat;

            // Curved 3-facet chrome parabolic reflector hood (open toward +Z so beam shoots forward)
            MakeBox("ReflectorBack",  rotor, new Vector3(0f, 0.004f, -0.030f), new Vector3(0.062f, 0.068f, 0.008f), _chromeMat);
            var wingL = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wingL.name = "ReflectorWingL";
            wingL.transform.SetParent(rotor, false);
            wingL.transform.localPosition = new Vector3(-0.034f, 0.004f, -0.008f);
            wingL.transform.localRotation = Quaternion.Euler(0f, -26f, 0f);
            wingL.transform.localScale = new Vector3(0.008f, 0.068f, 0.048f);
            Destroy(wingL.GetComponent<Collider>());
            wingL.GetComponent<Renderer>().sharedMaterial = _chromeMat;

            var wingR = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wingR.name = "ReflectorWingR";
            wingR.transform.SetParent(rotor, false);
            wingR.transform.localPosition = new Vector3(0.034f, 0.004f, -0.008f);
            wingR.transform.localRotation = Quaternion.Euler(0f, 26f, 0f);
            wingR.transform.localScale = new Vector3(0.008f, 0.068f, 0.048f);
            Destroy(wingR.GetComponent<Collider>());
            wingR.GetComponent<Renderer>().sharedMaterial = _chromeMat;

            // Bright incandescent halogen bulb mounted inside the reflector focal point
            var bulbMat = new Material(shader);
            bulbMat.EnableKeyword("_EMISSION");
            bulbMat.SetColor(BaseColorId, new Color(0.95f, 0.92f, 0.85f));
            bulbMat.SetColor(EmissionColorId, Color.black);
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name = "HalogenBulb";
            bulb.transform.SetParent(rotor, false);
            bulb.transform.localPosition = new Vector3(0f, 0.005f, 0.008f);
            bulb.transform.localScale = new Vector3(0.040f, 0.048f, 0.040f);
            Destroy(bulb.GetComponent<Collider>());
            bulbRenderer = bulb.GetComponent<Renderer>();
            bulbRenderer.sharedMaterial = bulbMat;
            bulbRenderer.shadowCastingMode = ShadowCastingMode.Off;

            // Shadowless URP SpotLight sweeping across the entire data center floor, cabinets, and walls
            var lightGo = new GameObject("SweepSpot");
            lightGo.transform.SetParent(rotor, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.005f, 0.065f);
            lightGo.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            sweepLight = lightGo.AddComponent<Light>();
            sweepLight.type = LightType.Spot;
            sweepLight.color = beaconColor;
            sweepLight.range = 16f;
            sweepLight.spotAngle = 72f;
            sweepLight.intensity = 0f;
            sweepLight.shadows = LightShadows.None; // Zero shadow-atlas cost!
            sweepLight.enabled = false;

            // Truly transparent glossy polycarbonate dome so the spinning reflector & bulb are clearly visible inside
            var domeMat = new Material(shader);
            domeMat.SetFloat("_Surface", 1f); // Transparent
            domeMat.SetFloat("_Blend", 0f);   // Alpha
            domeMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            domeMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            domeMat.SetInt("_ZWrite", 0);
            domeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            domeMat.EnableKeyword("_EMISSION");
            domeMat.renderQueue = (int)RenderQueue.Transparent;
            domeMat.SetColor(BaseColorId, new Color(beaconColor.r, beaconColor.g, beaconColor.b, 0.52f));
            domeMat.SetColor(EmissionColorId, Color.black);
            domeMat.SetFloat("_Metallic", 0.05f);
            domeMat.SetFloat("_Smoothness", 0.94f);

            var dome = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            dome.name = "Dome";
            dome.transform.SetParent(host.transform, false);
            dome.transform.localPosition = new Vector3(0f, 0.052f, 0f);
            dome.transform.localScale = new Vector3(0.156f, 0.106f, 0.156f);
            Destroy(dome.GetComponent<Collider>());
            domeRenderer = dome.GetComponent<Renderer>();
            domeRenderer.sharedMaterial = domeMat;
            domeRenderer.shadowCastingMode = ShadowCastingMode.Off;
            domeRenderer.receiveShadows = false;

            // Camera-facing additive glare / optical flare quad that flashes brightly whenever the reflector sweeps past the viewer.
            // Fall back to URP/Lit (guaranteed in player builds) if URP/Unlit was stripped by Unity's shader stripper.
            var glareShader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? shader;
            glareMat = new Material(glareShader);
            glareMat.SetFloat("_Surface", 1f);
            glareMat.SetFloat("_Blend", 2f); // Additive
            glareMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            glareMat.SetInt("_DstBlend", (int)BlendMode.One);
            glareMat.SetInt("_ZWrite", 0);
            glareMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glareMat.EnableKeyword("_EMISSION");
            glareMat.renderQueue = (int)RenderQueue.Transparent + 20;
            glareMat.SetTexture("_BaseMap", _glareTex);
            glareMat.SetTexture("_EmissionMap", _glareTex);
            glareMat.mainTexture = _glareTex;
            glareMat.SetColor(BaseColorId, Color.clear);
            glareMat.SetColor(EmissionColorId, Color.black);

            var glareGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glareGo.name = "OpticalGlare";
            glareGo.transform.SetParent(host.transform, false);
            glareGo.transform.localPosition = new Vector3(0f, 0.068f, 0.02f);
            glareGo.transform.localScale = Vector3.zero;
            Destroy(glareGo.GetComponent<Collider>());
            var gr = glareGo.GetComponent<Renderer>();
            gr.sharedMaterial = glareMat;
            gr.shadowCastingMode = ShadowCastingMode.Off;
            gr.receiveShadows = false;
            glareTransform = glareGo.transform;
        }

        private static Texture2D CreateGlareTexture()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var cols = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half + 0.5f) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half + 0.5f) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    // Hot core + soft radial halo + subtle horizontal lens-flare streak
                    float core = Mathf.Exp(-dist * dist * 16f);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - dist), 2.4f) * 0.65f;
                    float streak = Mathf.Exp(-dy * dy * 48f) * Mathf.Clamp01(1f - Mathf.Abs(dx)) * 0.55f;
                    float v = Mathf.Clamp01(core + halo + streak);
                    byte b = (byte)Mathf.RoundToInt(v * 255f);
                    cols[y * size + x] = new Color32(255, 255, 255, b);
                }
            }
            tex.SetPixels32(cols);
            tex.Apply(false);
            return tex;
        }

        private static void MakeBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        public void ApplyUserPreferences()
        {
            if (!AlertsEnabled)
            {
                ActiveSeverity = OperatorAlertSeverity.Normal;
                WtorActive = false;
                TapeMountActive = false;
                PrinterActive = false;
                CriticalActive = false;
                LatestAlertMessage = "ALERTS DISABLED";
                if (_alarmSource != null) _alarmSource.Stop();
            }
            else if (ActiveSeverity == OperatorAlertSeverity.Normal)
            {
                LatestAlertMessage = AlertAudioEnabled ? "ALL SYSTEMS NORMAL" : "NORMAL (AUDIO SILENCED)";
            }

            if (!AlertAudioEnabled && _alarmSource != null)
                _alarmSource.Stop();

            RedrawAnnunciatorTexture();
            ApplyBeaconVisuals();
        }

        public void TriggerAlert(OperatorAlertSeverity severity, bool wtor, bool tape, bool printer, bool critical, string message)
        {
            if (!AlertsEnabled)
                return;

            if (wtor) WtorActive = true;
            if (tape) TapeMountActive = true;
            if (printer) PrinterActive = true;
            if (critical) CriticalActive = true;

            if (severity > ActiveSeverity)
                ActiveSeverity = severity;

            LatestAlertMessage = string.IsNullOrWhiteSpace(message) ? severity.ToString().ToUpperInvariant() : message.Trim();
            AlertHistory.Add($"[{DateTime.Now:HH:mm:ss}] [{severity.ToString().ToUpperInvariant()}] {LatestAlertMessage}");
            if (AlertHistory.Count > 30) AlertHistory.RemoveAt(0);

            PlayAlertAudio(severity);
            RedrawAnnunciatorTexture();
            ApplyBeaconVisuals();
        }

        public void TriggerTestAlert(bool critical)
        {
            if (!AlertsEnabled)
                return;
            if (critical)
                TriggerAlert(OperatorAlertSeverity.Critical, false, false, false, true, "TEST: *IFB080E CRITICAL ALERT");
            else
                TriggerAlert(OperatorAlertSeverity.Attention, true, true, false, false, "TEST: *IEF233A TAPE / WTOR");
        }

        public void AcknowledgeAndClear()
        {
            if (ActiveSeverity == OperatorAlertSeverity.Normal && !WtorActive && !TapeMountActive && !PrinterActive && !CriticalActive)
                return;

            ActiveSeverity = OperatorAlertSeverity.Normal;
            WtorActive = false;
            TapeMountActive = false;
            PrinterActive = false;
            CriticalActive = false;
            LatestAlertMessage = !AlertsEnabled
                ? "ALERTS DISABLED"
                : (AlertAudioEnabled ? "ALL SYSTEMS NORMAL" : "NORMAL (AUDIO SILENCED)");
            RedrawAnnunciatorTexture();
            ApplyBeaconVisuals();
        }

        private void PlayAlertAudio(OperatorAlertSeverity severity)
        {
            if (_alarmSource == null || !AlertsEnabled || !AlertAudioEnabled || RoomAudioMix.Muted) return;
            var clip = severity == OperatorAlertSeverity.Critical
                ? MainframeAudioSynth.CriticalAlarmChime
                : MainframeAudioSynth.ConsoleBeep;
            if (clip != null)
                _alarmSource.PlayOneShot(clip, (severity == OperatorAlertSeverity.Critical ? 0.65f : 0.50f) * RoomAudioMix.MasterVolume);
        }

        private void ApplyBeaconVisuals()
        {
            bool enabled = AlertsEnabled;
            bool amberOn = enabled && (ActiveSeverity == OperatorAlertSeverity.Attention || WtorActive || TapeMountActive || PrinterActive);
            bool redOn = enabled && (ActiveSeverity == OperatorAlertSeverity.Critical || CriticalActive);

            if (_amberSweepLight != null)
            {
                _amberSweepLight.enabled = amberOn;
                _amberSweepLight.intensity = amberOn ? 34f : 0f;
            }
            if (_redSweepLight != null)
            {
                _redSweepLight.enabled = redOn;
                _redSweepLight.intensity = redOn ? 44f : 0f;
            }

            if (_amberDomeRenderer != null)
            {
                Color c = amberOn ? new Color(1.0f, 0.68f, 0.0f, 0.64f) : new Color(0.95f, 0.65f, 0.02f, 0.54f);
                _amberDomeRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(EmissionColorId, amberOn ? new Color(0.90f, 0.50f, 0.0f) : Color.black);
                _amberDomeRenderer.SetPropertyBlock(_mpb);
            }
            if (_amberBulbRenderer != null)
            {
                _amberBulbRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, amberOn ? new Color(1.0f, 0.90f, 0.35f) : new Color(0.75f, 0.72f, 0.65f));
                _mpb.SetColor(EmissionColorId, amberOn ? new Color(3.2f, 1.9f, 0.05f) : Color.black);
                _amberBulbRenderer.SetPropertyBlock(_mpb);
            }
            if (!amberOn && _amberGlareTransform != null)
            {
                _amberGlareTransform.localScale = Vector3.zero;
                if (_amberGlareMat != null)
                {
                    _amberGlareMat.SetColor(BaseColorId, Color.clear);
                    _amberGlareMat.SetColor(EmissionColorId, Color.black);
                }
            }

            if (_redDomeRenderer != null)
            {
                Color c = redOn ? new Color(0.98f, 0.04f, 0.02f, 0.64f) : new Color(0.90f, 0.08f, 0.04f, 0.54f);
                _redDomeRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(EmissionColorId, redOn ? new Color(0.95f, 0.04f, 0.01f) : Color.black);
                _redDomeRenderer.SetPropertyBlock(_mpb);
            }
            if (_redBulbRenderer != null)
            {
                _redBulbRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, redOn ? new Color(1.0f, 0.35f, 0.25f) : new Color(0.75f, 0.72f, 0.65f));
                _mpb.SetColor(EmissionColorId, redOn ? new Color(3.6f, 0.18f, 0.05f) : Color.black);
                _redBulbRenderer.SetPropertyBlock(_mpb);
            }
            if (!redOn && _redGlareTransform != null)
            {
                _redGlareTransform.localScale = Vector3.zero;
                if (_redGlareMat != null)
                {
                    _redGlareMat.SetColor(BaseColorId, Color.clear);
                    _redGlareMat.SetColor(EmissionColorId, Color.black);
                }
            }
            if (_greenPilotRenderer != null)
            {
                bool normal = enabled && !amberOn && !redOn;
                Color c = normal ? new Color(0.15f, 0.95f, 0.35f) : new Color(0.06f, 0.22f, 0.09f);
                _greenPilotRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(EmissionColorId, normal ? c * 1.8f : Color.black);
                _greenPilotRenderer.SetPropertyBlock(_mpb);
            }
        }

        private void Update()
        {
            var cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;

            // Spin active rotating beacon reflectors at authentic Federal Signal RPM (~60 RPM Amber, ~90 RPM Red)
            // and flash camera-facing optical glare whenever the parabolic reflector sweeps across the viewer's eyes
            if (_amberSweepLight != null && _amberSweepLight.enabled && _amberRotor != null)
            {
                _amberRotor.Rotate(Vector3.up, 360f * Time.deltaTime, Space.Self);
                UpdateBeaconGlare(_amberRotor, _amberGlareTransform, _amberGlareMat, _amberDomeRenderer,
                    new Color(1.0f, 0.64f, 0.0f), cam, camPos);
            }
            if (_redSweepLight != null && _redSweepLight.enabled && _redRotor != null)
            {
                _redRotor.Rotate(Vector3.up, 540f * Time.deltaTime, Space.Self);
                UpdateBeaconGlare(_redRotor, _redGlareTransform, _redGlareMat, _redDomeRenderer,
                    new Color(1.0f, 0.05f, 0.01f), cam, camPos);
            }

            if (!_pollInFlight)
            {
                _syslogPollTimer += Time.unscaledDeltaTime;
                if (_syslogPollTimer >= 3.5f)
                {
                    _syslogPollTimer = 0f;
                    _ = PollSyslogForAlertsAsync();
                }
            }
        }

        private void UpdateBeaconGlare(
            Transform rotor, Transform glareTransform, Material glareMat, Renderer domeRenderer,
            Color tint, Camera cam, Vector3 camPos)
        {
            if (glareTransform == null || glareMat == null || cam == null)
                return;

            Vector3 toCam = (camPos - rotor.position).normalized;
            // Peak glare when the spinning reflector aims straight toward the camera
            float align = Mathf.Clamp01(Vector3.Dot(rotor.forward, toCam));
            float flash = Mathf.Pow(align, 4.0f);
            float baseGlow = 0.16f + flash * 0.84f;

            // Billboard toward camera and scale dynamically with the sweep flash without washing out the dome tint
            glareTransform.rotation = Quaternion.LookRotation(glareTransform.position - camPos, cam.transform.up);
            float scale = 0.14f + flash * 0.54f;
            glareTransform.localScale = new Vector3(scale * 1.25f, scale, 1f);
            glareMat.SetColor(BaseColorId, new Color(tint.r, tint.g, tint.b, 0.10f + flash * 0.75f));
            glareMat.SetColor(EmissionColorId, tint * (0.25f + flash * 1.35f));

            if (domeRenderer != null)
            {
                domeRenderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, new Color(tint.r, tint.g, tint.b, 0.64f));
                _mpb.SetColor(EmissionColorId, tint * (0.45f + flash * 0.95f));
                domeRenderer.SetPropertyBlock(_mpb);
            }
        }

        private async Task PollSyslogForAlertsAsync()
        {
            if (!AlertsEnabled)
                return;
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || mgr.Client == null || mgr.Client.IsSimulated)
                return;

            _pollInFlight = true;
            try
            {
                string log = await mgr.Client.GetSyslogAsync(28);
                if (string.IsNullOrWhiteSpace(log))
                    return;

                var lines = log.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                if (!_baselineSeeded)
                {
                    // Silently absorb existing boot history on first connect so we don't fire stale alarms
                    foreach (var raw in lines)
                        _seenLines.Add(raw.Trim());
                    _baselineSeeded = true;
                    return;
                }

                foreach (var raw in lines)
                {
                    string line = raw.Trim();
                    if (string.IsNullOrEmpty(line) || !_seenLines.Add(line))
                        continue;

                    if (_seenLines.Count > 500)
                        _seenLines.Clear();

                    if (CriticalRegex.IsMatch(line))
                        TriggerAlert(OperatorAlertSeverity.Critical, false, false, false, true, ShortenLine(line));
                    else if (TapeMountRegex.IsMatch(line))
                        TriggerAlert(OperatorAlertSeverity.Attention, false, true, false, false, ShortenLine(line));
                    else if (PrinterAlertRegex.IsMatch(line))
                        TriggerAlert(OperatorAlertSeverity.Attention, false, false, true, false, ShortenLine(line));
                    else if (WtorRegex.IsMatch(line))
                        TriggerAlert(OperatorAlertSeverity.Attention, true, false, false, false, ShortenLine(line));
                }
            }
            catch { }
            finally
            {
                _pollInFlight = false;
            }
        }

        private static string ShortenLine(string line)
        {
            string s = Regex.Replace(line, @"^HHC\w+\s+", "").Trim();
            return s.Length > 42 ? s.Substring(0, 42) : s;
        }

        private void RedrawAnnunciatorTexture()
        {
            if (_panelTex == null) return;
            var bg = new Color32(12, 13, 16, 255);
            for (int i = 0; i < _pixels.Length; i++) _pixels[i] = bg;

            // 4 Backlit Engraved Tiles across top (each 118x74 px)
            DrawTile(10,  58, 118, 74, "WTOR",  "REPLY", WtorActive,      new Color32(255, 185, 32, 255), new Color32(42, 34, 16, 255));
            DrawTile(134, 58, 118, 74, "TAPE",  "MOUNT", TapeMountActive, new Color32(255, 185, 32, 255), new Color32(42, 34, 16, 255));
            DrawTile(258, 58, 118, 74, "PRINT", "ATTN",  PrinterActive,   new Color32(255, 185, 32, 255), new Color32(42, 34, 16, 255));
            DrawTile(382, 58, 120, 74, "CRIT",  "ALARM", CriticalActive,  new Color32(255, 48, 36, 255),  new Color32(46, 16, 16, 255));

            // Bottom live message status strip
            FillRect(10, 10, TexW - 20, 38, new Color32(18, 22, 28, 255));
            Color32 msgCol = !AlertsEnabled
                ? new Color32(130, 138, 150, 255)
                : (ActiveSeverity == OperatorAlertSeverity.Critical
                    ? new Color32(255, 85, 70, 255)
                    : (ActiveSeverity == OperatorAlertSeverity.Attention
                        ? new Color32(255, 208, 76, 255)
                        : new Color32(80, 235, 125, 255)));
            string fallbackLabel = !AlertsEnabled
                ? "ALERTS DISABLED BY OPERATOR"
                : (AlertAudioEnabled ? "ALL SYSTEMS NORMAL" : "NORMAL (AUDIO SILENCED)");
            string shortMsg = (string.IsNullOrWhiteSpace(LatestAlertMessage) ? fallbackLabel : LatestAlertMessage).ToUpperInvariant();
            if (!AlertsEnabled) shortMsg = "ALERTS DISABLED BY OPERATOR";
            if (shortMsg.Length > 38) shortMsg = shortMsg.Substring(0, 38);
            DrawText5x7(shortMsg, 18, 22, 2, msgCol);

            _panelTex.SetPixels32(_pixels);
            _panelTex.Apply(false);
        }

        private void DrawTile(int x, int y, int w, int h, string line1, string line2, bool lit, Color32 litBg, Color32 dimBg)
        {
            FillRect(x, y, w, h, lit ? litBg : dimBg);
            var txtCol = lit ? new Color32(14, 14, 16, 255) : new Color32(115, 115, 120, 255);
            DrawText5x7(line1, x + 14, y + 42, 3, txtCol);
            DrawText5x7(line2, x + 14, y + 14, 3, txtCol);
        }

        private void FillRect(int rx, int ry, int rw, int rh, Color32 col)
        {
            int x0 = Mathf.Clamp(rx, 0, TexW);
            int x1 = Mathf.Clamp(rx + rw, 0, TexW);
            int y0 = Mathf.Clamp(ry, 0, TexH);
            int y1 = Mathf.Clamp(ry + rh, 0, TexH);
            for (int y = y0; y < y1; y++)
            {
                int row = y * TexW;
                for (int x = x0; x < x1; x++)
                    _pixels[row + x] = col;
            }
        }

        private void DrawText5x7(string text, int startX, int startY, int scale, Color32 col)
        {
            int cx = startX;
            foreach (char ch in text)
            {
                string[] g = GetGlyph(ch);
                for (int row = 0; row < 7; row++)
                    for (int c = 0; c < 5; c++)
                        if (g[row][c] == '#')
                            FillRect(cx + c * scale, startY + (6 - row) * scale, scale, scale, col);
                cx += 6 * scale;
            }
        }

        private static string[] GetGlyph(char ch)
        {
            switch (char.ToUpperInvariant(ch))
            {
                case 'A': return new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
                case 'B': return new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." };
                case 'C': return new[] { ".####", "#....", "#....", "#....", "#....", "#....", ".####" };
                case 'D': return new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." };
                case 'E': return new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" };
                case 'F': return new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#...." };
                case 'G': return new[] { ".####", "#....", "#....", "#..##", "#...#", "#...#", ".####" };
                case 'H': return new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
                case 'I': return new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "#####" };
                case 'J': return new[] { "..###", "...#.", "...#.", "...#.", "#..#.", "#..#.", ".##.." };
                case 'K': return new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" };
                case 'L': return new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" };
                case 'M': return new[] { "#...#", "##.##", "#.#.#", "#...#", "#...#", "#...#", "#...#" };
                case 'N': return new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" };
                case 'O': return new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." };
                case 'P': return new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." };
                case 'Q': return new[] { ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" };
                case 'R': return new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" };
                case 'S': return new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." };
                case 'T': return new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." };
                case 'U': return new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." };
                case 'V': return new[] { "#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#.." };
                case 'W': return new[] { "#...#", "#...#", "#...#", "#...#", "#.#.#", "##.##", "#...#" };
                case 'X': return new[] { "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#" };
                case 'Y': return new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." };
                case 'Z': return new[] { "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####" };
                case '0': return new[] { ".###.", "#..##", "#.#.#", "#.#.#", "##..#", "#...#", ".###." };
                case '1': return new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." };
                case '2': return new[] { ".###.", "#...#", "....#", "..##.", ".#...", "#....", "#####" };
                case '3': return new[] { "####.", "....#", "....#", ".###.", "....#", "....#", "####." };
                case '4': return new[] { "#...#", "#...#", "#...#", "#####", "....#", "....#", "....#" };
                case '5': return new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." };
                case '6': return new[] { ".###.", "#....", "####.", "#...#", "#...#", "#...#", ".###." };
                case '7': return new[] { "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..." };
                case '8': return new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." };
                case '9': return new[] { ".###.", "#...#", "#...#", ".####", "....#", "...#.", ".##.." };
                case '*': return new[] { ".....", "#.#.#", ".###.", "#####", ".###.", "#.#.#", "....." };
                case ':': return new[] { ".....", "..#..", ".....", ".....", ".....", "..#..", "....." };
                case '-': return new[] { ".....", ".....", ".....", "#####", ".....", ".....", "....." };
                case '/': return new[] { "....#", "...#.", "...#.", "..#..", ".#...", ".#...", "#...." };
                default:  return new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." };
            }
        }

        private void OnDestroy()
        {
            if (_panelTex != null) Destroy(_panelTex);
            if (_glareTex != null) Destroy(_glareTex);
            if (_panelFaceMat != null) Destroy(_panelFaceMat);
            if (_housingMat != null) Destroy(_housingMat);
            if (_trimMat != null) Destroy(_trimMat);
            if (_chromeMat != null) Destroy(_chromeMat);
            if (_amberGlareMat != null) Destroy(_amberGlareMat);
            if (_redGlareMat != null) Destroy(_redGlareMat);
        }
    }
}
