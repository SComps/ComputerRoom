using System;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Drives a 3D wall clock's hour, minute, and second hand pivots to live local system time.
    /// </summary>
    public class AnalogWallClock : MonoBehaviour
    {
        public Transform HourHand;
        public Transform MinuteHand;
        public Transform SecondHand;

        private float _accum;

        private void Update()
        {
            _accum += Time.unscaledDeltaTime;
            if (_accum < 0.1f)
                return;
            _accum = 0f;

            var now = DateTime.Now;
            float sec = now.Second + now.Millisecond * 0.001f;
            float min = now.Minute + sec / 60f;
            float hr = (now.Hour % 12) + min / 60f;

            // Clock face points along local +Z, so clockwise rotation is positive around local +Z
            if (HourHand != null)
                HourHand.localRotation = Quaternion.Euler(0f, 0f, hr * 30f);
            if (MinuteHand != null)
                MinuteHand.localRotation = Quaternion.Euler(0f, 0f, min * 6f);
            if (SecondHand != null)
                SecondHand.localRotation = Quaternion.Euler(0f, 0f, sec * 6f);
        }
    }
}
