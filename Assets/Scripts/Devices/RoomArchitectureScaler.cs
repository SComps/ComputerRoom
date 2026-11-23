using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Dynamically enlarges the raised-floor computer center (floor, ceiling, perimeter walls,
    /// blue accent stripes, and floor/ceiling UV tile scaling) to accommodate additional DASD
    /// or peripheral rows discovered from Hercules.
    /// </summary>
    public class RoomArchitectureScaler : MonoBehaviour
    {
        [Header("Current Dimensions (meters)")]
        public float CurrentWidth = 18f;
        public float CurrentDepth = 16f;
        public float RoomHeight = 3.4f;

        [Header("Architecture Transforms")]
        public Transform FloorDeck;
        public Transform CeilingDeck;
        public Transform WallNorth;
        public Transform WallEast;
        public Transform WallWest;
        public Transform StripeNorth;
        public Transform StripeEast;
        public Transform StripeWest;
        public Transform SouthWallRoot;
        public ReflectionProbe RoomProbe;

        public void EnsureMinimumSize(float requiredWidth, float requiredDepth)
        {
            float targetW = Mathf.Max(CurrentWidth, requiredWidth);
            float targetD = Mathf.Max(CurrentDepth, requiredDepth);

            if (Mathf.Approximately(targetW, CurrentWidth) && Mathf.Approximately(targetD, CurrentDepth))
                return;

            ApplyDimensions(targetW, targetD);
        }

        public void ApplyDimensions(float width, float depth)
        {
            CurrentWidth = width;
            CurrentDepth = depth;
            float halfW = width * 0.5f;
            float halfD = depth * 0.5f;

            if (FloorDeck != null)
            {
                FloorDeck.localScale = new Vector3(width, 0.3f, depth);
                var r = FloorDeck.GetComponent<Renderer>();
                if (r != null && r.material != null && r.material.HasProperty("_BaseMap"))
                    r.material.SetTextureScale("_BaseMap", new Vector2(width * 0.5f, depth * 0.5f));
            }

            if (CeilingDeck != null)
            {
                CeilingDeck.localScale = new Vector3(width, 0.2f, depth);
                var r = CeilingDeck.GetComponent<Renderer>();
                if (r != null && r.material != null && r.material.HasProperty("_BaseMap"))
                    r.material.SetTextureScale("_BaseMap", new Vector2(width, depth));
            }

            if (WallNorth != null)
            {
                WallNorth.position = new Vector3(0f, RoomHeight * 0.5f, halfD + 0.1f);
                WallNorth.localScale = new Vector3(width + 0.4f, RoomHeight, 0.2f);
            }
            if (WallEast != null)
            {
                WallEast.position = new Vector3(halfW + 0.1f, RoomHeight * 0.5f, 0f);
                WallEast.localScale = new Vector3(0.2f, RoomHeight, depth);
            }
            if (WallWest != null)
            {
                WallWest.position = new Vector3(-halfW - 0.1f, RoomHeight * 0.5f, 0f);
                WallWest.localScale = new Vector3(0.2f, RoomHeight, depth);
            }

            if (StripeNorth != null)
            {
                StripeNorth.position = new Vector3(0f, 1.05f, halfD - 0.01f);
                StripeNorth.localScale = new Vector3(width, 0.12f, 0.02f);
            }
            if (StripeEast != null)
            {
                StripeEast.position = new Vector3(halfW - 0.01f, 1.05f, 0f);
                StripeEast.localScale = new Vector3(0.02f, 0.12f, depth);
            }
            if (StripeWest != null)
            {
                StripeWest.position = new Vector3(-halfW + 0.01f, 1.05f, 0f);
                StripeWest.localScale = new Vector3(0.02f, 0.12f, depth);
            }

            if (SouthWallRoot != null)
            {
                SouthWallRoot.position = new Vector3(0f, 0f, -halfD);
                SouthWallRoot.localScale = new Vector3(width / 18f, 1f, 1f);
            }

            if (RoomProbe != null)
                RoomProbe.size = new Vector3(width, RoomHeight, depth);
        }
    }
}
