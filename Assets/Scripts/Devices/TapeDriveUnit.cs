using UnityEngine;

namespace ComputerRoom.Devices
{
    public class TapeDriveUnit : BaseDeviceUnit
    {
        [Header("3420 Tape Drive Visuals")]
        public Transform UpperReel;
        public Transform LowerReel;
        public Renderer ReadyLedRenderer;
        public float ReelSpinSpeed = 140f;

        public string MountedFilePath { get; private set; } = "";
        public bool HasTapeMounted => !string.IsNullOrEmpty(MountedFilePath) && MountedFilePath != "*";
        public bool IsSpinning { get; set; }

        public override string StatusSummary => HasTapeMounted
            ? $"Ready • Mounted: {System.IO.Path.GetFileName(MountedFilePath)}"
            : "Empty • Ready to mount .aws / .het tape";

        public override void BindHerculesDevice(Core.HerculesDeviceInfo info)
        {
            base.BindHerculesDevice(info);
            if (info != null)
            {
                SetMountedTape(info.HasMediaMounted ? info.AttachedResource : "");
            }
        }

        public void SetMountedTape(string path)
        {
            MountedFilePath = path ?? "";
            IsSpinning = HasTapeMounted;
            UpdateLed();
        }

        private void Update()
        {
            if (!IsSpinning)
                return;

            float delta = ReelSpinSpeed * Time.deltaTime;
            if (UpperReel != null) UpperReel.Rotate(Vector3.forward, delta, Space.Self);
            if (LowerReel != null) LowerReel.Rotate(Vector3.forward, -delta * 0.85f, Space.Self);
        }

        private void UpdateLed()
        {
            if (ReadyLedRenderer == null)
                return;

            var c = HasTapeMounted ? new Color(0.15f, 0.95f, 0.35f) : new Color(0.95f, 0.65f, 0.1f);
            var mat = ReadyLedRenderer.material;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", c * 2.0f);
        }
    }
}
