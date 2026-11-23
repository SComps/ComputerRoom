using System.Collections.Generic;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Represents a physical IBM 3350 / 3380 / 3390 / 2314 Direct Access Storage (DASD) cabinet.
    /// Each dual-spindle cabinet can host 1-2 Hercules DASD volumes.
    /// </summary>
    public class DasdUnit : BaseDeviceUnit
    {
        [Header("IBM DASD Visuals")]
        public Renderer ActivityLedRenderer;
        public Renderer FrontFacadeRenderer;
        public Material Mat3350;
        public Material Mat3380;
        public Material Mat3390;
        public Material Mat2314;
        public List<HerculesDeviceInfo> BoundVolumes = new List<HerculesDeviceInfo>();

        private float _ledTimer;

        public override string DisplayName
        {
            get
            {
                if (BoundVolumes == null || BoundVolumes.Count == 0)
                    return $"{UnitDisplayName} [{CuuAddress}]";
                if (BoundVolumes.Count == 1)
                    return $"IBM {BoundVolumes[0].DeviceType} DASD [{BoundVolumes[0].CuuAddress}]";
                return $"IBM {BoundVolumes[0].DeviceType} DASD [{BoundVolumes[0].CuuAddress}-{BoundVolumes[BoundVolumes.Count - 1].CuuAddress}]";
            }
        }

        public override string StatusSummary
        {
            get
            {
                if (BoundVolumes == null || BoundVolumes.Count == 0)
                    return "DASD Storage Unit — Online • Click to inspect disk volumes";

                var first = BoundVolumes[0];
                var volName = System.IO.Path.GetFileName(first.AttachedResource);
                return BoundVolumes.Count == 1
                    ? $"Online • {volName} • IO[{first.IoCount}]"
                    : $"Online • {BoundVolumes.Count} volumes ({volName}, ...) • Click to inspect";
            }
        }

        public void BindVolumes(List<HerculesDeviceInfo> volumes)
        {
            BoundVolumes = volumes ?? new List<HerculesDeviceInfo>();
            if (BoundVolumes.Count > 0)
            {
                BindHerculesDevice(BoundVolumes[0]);
                ApplyModelAppearance(BoundVolumes[0].DeviceType);
            }
        }

        public void ApplyModelAppearance(string model)
        {
            if (FrontFacadeRenderer == null && VisualRoot != null)
            {
                var f = VisualRoot.Find("FrontFacade");
                if (f != null) FrontFacadeRenderer = f.GetComponent<Renderer>();
            }

            string m = (model ?? "3350").ToUpperInvariant();
            Material targetMat = Mat3350;
            float heightScale = 1.0f;

            if (m.StartsWith("3380"))
            {
                targetMat = Mat3380 != null ? Mat3380 : Mat3350;
                heightScale = 1.28f;
            }
            else if (m.StartsWith("3390") || m.StartsWith("9345"))
            {
                targetMat = Mat3390 != null ? Mat3390 : Mat3350;
                heightScale = 1.32f;
            }
            else if (m.StartsWith("2314") || m.StartsWith("2311"))
            {
                targetMat = Mat2314 != null ? Mat2314 : Mat3350;
                heightScale = 0.84f;
            }

            if (FrontFacadeRenderer != null && targetMat != null)
                FrontFacadeRenderer.sharedMaterial = targetMat;

            if (VisualRoot != null)
                VisualRoot.localScale = new Vector3(1f, heightScale, 1f);
        }

        private void Update()
        {
            if (ActivityLedRenderer == null || BoundVolumes == null || BoundVolumes.Count == 0)
                return;

            _ledTimer += Time.deltaTime;
            if (_ledTimer < 0.25f)
                return;
            _ledTimer = 0f;

            bool pulse = Random.value > 0.45f;
            var c = pulse ? new Color(0.2f, 0.95f, 0.35f) : new Color(0.1f, 0.45f, 0.18f);
            var mat = ActivityLedRenderer.material;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", c * (pulse ? 2.0f : 0.6f));
        }
    }
}
