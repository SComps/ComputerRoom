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
        public float CurrentWidth = 22f;
        public float CurrentDepth = 19f;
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

        private bool _doorPiersEnsured;

        private void Awake()
        {
            EnsureDoorwayWallPiers();
        }

        /// <summary>
        /// Ensures solid architectural wall piers flank both sides of the South Exit Door
        /// so the EPO switch, Room Lighting Switch, Badge Reader, and Halon 1301 sign are
        /// mounted on solid wall panels rather than floating on the observation glass.
        /// </summary>
        public void EnsureDoorwayWallPiers()
        {
            if (_doorPiersEnsured || SouthWallRoot == null)
                return;
            _doorPiersEnsured = true;

            if (SouthWallRoot.Find("South_DoorPierRight") != null)
                return;

            var lowerWall = SouthWallRoot.Find("South_LowerWall");
            var sill = SouthWallRoot.Find("South_WindowSill");
            Material matWall = lowerWall != null ? lowerWall.GetComponent<Renderer>()?.sharedMaterial : null;
            Material matTrim = sill != null ? sill.GetComponent<Renderer>()?.sharedMaterial : matWall;

            CreatePierPart("South_DoorPierRight", new Vector3(-1.11f, 1.95f, -0.06f), new Vector3(0.90f, 1.90f, 0.22f), matWall);
            CreatePierPart("South_DoorPierRightTrim", new Vector3(-1.56f, 1.95f, -0.04f), new Vector3(0.05f, 1.92f, 0.24f), matTrim);
            CreatePierPart("South_DoorPierLeft", new Vector3(1.21f, 1.95f, -0.06f), new Vector3(1.10f, 1.90f, 0.22f), matWall);
            CreatePierPart("South_DoorPierLeftTrim", new Vector3(1.76f, 1.95f, -0.04f), new Vector3(0.05f, 1.92f, 0.24f), matTrim);
        }

        private void CreatePierPart(string partName, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = partName;
            go.transform.SetParent(SouthWallRoot, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (mat != null)
                go.GetComponent<Renderer>().sharedMaterial = mat;
        }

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
                EnsureDoorwayWallPiers();
                SouthWallRoot.position = new Vector3(0f, 0f, -halfD);
                SouthWallRoot.localScale = new Vector3(width / 22f, 1f, 1f);
            }

            if (RoomProbe != null)
                RoomProbe.size = new Vector3(width, RoomHeight, depth);

            RepositionWallFixtures(width, depth, halfW, halfD);
        }

        private void RepositionWallFixtures(float width, float depth, float halfW, float halfD)
        {
            // Keep baseboards flush with scaled walls so none remain stranded on the floor
            var bbN = transform.Find("Baseboard_North");
            if (bbN != null)
            {
                bbN.position = new Vector3(0f, 0.07f, halfD - 0.01f);
                bbN.localScale = new Vector3(width, 0.14f, 0.03f);
            }
            var bbE = transform.Find("Baseboard_East");
            if (bbE != null)
            {
                bbE.position = new Vector3(halfW - 0.01f, 0.07f, 0f);
                bbE.localScale = new Vector3(0.03f, 0.14f, depth);
            }
            var bbW = transform.Find("Baseboard_West");
            if (bbW != null)
            {
                bbW.position = new Vector3(-halfW + 0.01f, 0.07f, 0f);
                bbW.localScale = new Vector3(0.03f, 0.14f, depth);
            }

            // Stretch the suspended ceiling T-bar grid cleanly edge-to-edge with the expanded ceiling
            var ceilingGrid = transform.Find("CeilingTBarGrid");
            if (ceilingGrid != null)
                ceilingGrid.localScale = new Vector3(width / 22f, 1f, depth / 19f);

            // Keep perimeter wall-mounted props flush against walls whenever room expands dynamically
            float southScaleX = width / 22f;
            MoveIfFound("RoomLightingSwitch", new Vector3(-0.85f * southScaleX, 1.32f, -halfD + 0.065f));
            MoveIfFound("AnalogWallClock", new Vector3(0f, 2.60f, halfD - 0.04f));
            MoveIfFound("IplUptimeDigitalSign", new Vector3(-2.35f, 2.60f, halfD - 0.06f));
            MoveIfFound("OperatorAlertAnnunciator", new Vector3(2.35f, 2.60f, halfD - 0.06f));
            MoveIfFound("S370ArchitectureWallChart", new Vector3(5.6f, 2.02f, halfD - 0.025f));
            MoveIfFound("Halon1301_WarningStation", new Vector3(1.38f * southScaleX, 1.72f, -halfD + 0.065f));
            MoveIfFound("NoSmokingSign", new Vector3(-halfW + 0.04f, 1.68f, 2.75f));
            MoveIfFound("IBM_029_Keypunch_Prop", new Vector3(2.65f, 0f, -halfD + 0.95f));
            MoveIfFound("TabCardFileCabinet", new Vector3(4.05f, 0f, -halfD + 0.72f));
            MoveIfFound("PrintoutBurstingCartAndPaper", new Vector3(-4.35f, 0f, -halfD + 1.55f));
            MoveIfFound("GreenbarPinupPoster", new Vector3(-halfW + 0.015f, 1.72f, 1.15f));
            MoveIfFound("ShiftScheduleBoard", new Vector3(-halfW + 0.04f, 1.68f, 4.45f));
            MoveIfFound("IBM_ReferenceManualRack", new Vector3(-halfW + 0.42f, 0f, -2.55f));
            MoveIfFound("MainframeShopDartboard", new Vector3(-halfW + 0.03f, 1.66f, -4.35f));
            MoveIfFound("TempHumidityRecorder", new Vector3(halfW - 0.05f, 1.58f, 4.35f));
            MoveIfFound("RaisedFloorTilePuller", new Vector3(halfW - 0.07f, 1.12f, 3.25f));
            MoveIfFound("CRAC_AirConditioner", new Vector3(halfW - 1.6f, 0f, 6.2f));
            MoveIfFound("MagneticTapeStorageRack", new Vector3(halfW - 1.1f, 0f, -5.6f));
        }

        private static void MoveIfFound(string objName, Vector3 worldPos)
        {
            var go = GameObject.Find(objName);
            if (go != null)
                go.transform.position = worldPos;
        }
    }
}
