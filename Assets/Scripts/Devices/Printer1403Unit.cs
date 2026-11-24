using System;
using System.Collections.Generic;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    public class Printer1403Unit : BaseDeviceUnit
    {
        [Header("IBM 1403 Line Printer / 3287 Cluster Printer")]
        public bool IsClusterPrinter3287 = false;
        public Renderer ReadyLedRenderer;
        public List<HerculesDeviceInfo> BoundPrinters = new List<HerculesDeviceInfo>();

        private Transform _greenbarStack;
        private Vector3 _greenbarBasePos;
        private int _lastTotalIo = -1;
        private float _printActivityTimer;
        private AudioSource _printSource;

        protected override Vector3 DymoLabelLocalPosition => IsClusterPrinter3287
            ? new Vector3(0.22f, 0.885f, 0.214f)
            : new Vector3(-0.55f, 0.985f, 0.398f);

        protected override string DymoLabelText => $"{CuuAddress}  {DeviceModel}";

        public bool IsPrinting => _printActivityTimer > 0f;
        public override string DisplayName => $"{UnitDisplayName} [{CuuAddress}]";

        public static bool IsClusterDeviceType(string deviceType) =>
            HerculesDevlistParser.IsClusterPrinterDeviceType(deviceType);

        public override string StatusSummary
        {
            get
            {
                if (BoundDeviceInfo != null)
                {
                    string target = !string.IsNullOrWhiteSpace(BoundDeviceInfo.AttachedResource) && BoundDeviceInfo.AttachedResource != "*"
                        ? System.IO.Path.GetFileName(BoundDeviceInfo.AttachedResource)
                        : "Spool / Cluster";
                    return $"{(IsPrinting ? "PRINTING" : "Online")} • IBM {DeviceModel} ({target}) • Click to inspect output";
                }
                return IsClusterPrinter3287
                    ? "IBM 3287 Tabletop Cluster Printer — Click to inspect terminal printouts"
                    : "IBM 1403 Line Printer — Click to inspect greenbar output & printer queues";
            }
        }

        public override void BindHerculesDevice(HerculesDeviceInfo info)
        {
            if (info != null)
            {
                string model = (info.DeviceType ?? (IsClusterPrinter3287 ? "3287" : "1403")).ToUpperInvariant();
                if (model.StartsWith("1403"))
                    UnitDisplayName = "IBM 1403 Line Printer";
                else if (model.StartsWith("3211"))
                    UnitDisplayName = "IBM 3211 Line Printer";
                else if (model.StartsWith("3203"))
                    UnitDisplayName = "IBM 3203 Line Printer";
                else if (IsClusterDeviceType(model))
                    UnitDisplayName = $"IBM {model} Cluster Printer";
                else
                    UnitDisplayName = $"IBM {model} Printer";
            }
            base.BindHerculesDevice(info);
        }

        private void Awake()
        {
            RebindVisualReferences();
            _printSource = MainframeAudioSynth.CreateSpatialLoop(gameObject, MainframeAudioSynth.Printer1403, 0.34f, 11f);
        }

        public void RebindVisualReferences()
        {
            if (VisualRoot != null)
            {
                _greenbarStack = VisualRoot.Find("GreenbarStack");
                if (_greenbarStack != null)
                    _greenbarBasePos = _greenbarStack.localPosition;
            }
        }

        public void UpdateLiveTelemetry(List<HerculesDeviceInfo> printers)
        {
            if (printers == null) return;
            BoundPrinters = printers;
            int totalIo = 0;
            for (int i = 0; i < printers.Count; i++) totalIo += printers[i].IoCount;

            if (_lastTotalIo >= 0 && totalIo > _lastTotalIo)
                _printActivityTimer = 2.6f;
            _lastTotalIo = totalIo;
        }

        public void TriggerPrintActivity(float durationSeconds = 2.4f)
        {
            _printActivityTimer = Mathf.Max(_printActivityTimer, durationSeconds);
            if (!IsClusterPrinter3287)
                ComputerRoomCat.StartleIfNappingOn("PRINTER_1403");
        }

        private void Update()
        {
            if (_printActivityTimer > 0f)
                _printActivityTimer -= Time.deltaTime;

            if (_printSource != null)
            {
                float targetVol = _printActivityTimer > 0f ? 0.34f : 0f;
                if (targetVol > 0f && !_printSource.isPlaying) _printSource.Play();
                _printSource.volume = Mathf.MoveTowards(_printSource.volume, targetVol, Time.deltaTime * 2.5f);
                if (_printSource.volume <= 0.001f && _printSource.isPlaying) _printSource.Stop();
            }

            if (_greenbarStack != null)
            {
                if (_printActivityTimer > 0f)
                {
                    float feedJitter = Mathf.Sin(Time.time * 42f) * 0.008f;
                    _greenbarStack.localPosition = _greenbarBasePos + new Vector3(0f, feedJitter, 0f);
                }
                else
                {
                    _greenbarStack.localPosition = _greenbarBasePos;
                }
            }

            if (ReadyLedRenderer != null)
            {
                Color c;
                float intensity;
                if (_printActivityTimer > 0f)
                {
                    bool flash = (Time.time * 12f) % 1f < 0.55f;
                    c = flash ? new Color(0.25f, 1.0f, 0.45f) : new Color(1.0f, 0.78f, 0.20f);
                    intensity = flash ? 2.6f : 1.2f;
                }
                else
                {
                    c = new Color(0.15f, 0.75f, 0.30f);
                    intensity = 1.0f;
                }

                var mat = ReadyLedRenderer.material;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", c * intensity);
            }
        }
    }
}
