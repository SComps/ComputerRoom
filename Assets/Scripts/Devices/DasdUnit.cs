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
            }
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
