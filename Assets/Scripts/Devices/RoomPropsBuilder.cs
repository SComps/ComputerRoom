using UnityEngine;
using UnityEngine.Rendering;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Builds authentic 1970s raised-floor data-center working props (wall clock, Halon 1301
    /// warning & strobe, No Smoking sign, shift schedule board, temp/humidity chart recorder,
    /// raised-floor suction tile puller, rolling printout cart & greenbar cartons, IBM binder
    /// reference rack, rolling tape reel truck, tab-card file cabinet, under-floor bus-and-tag
    /// cable glimpse, and operator desk Green Card runbook + logbook + coffee mug).
    /// </summary>
    public static class RoomPropsBuilder
    {
        public const string PropsRootName = "WorkingRoomProps_v6";

        public static GameObject BuildAllWorkingRoomProps(
            Transform roomRoot,
            Transform console0009Transform,
            float roomWidth,
            float roomDepth,
            in DeviceMaterialPalette p)
        {
            if (roomRoot != null)
            {
                var existing = roomRoot.Find(PropsRootName);
                if (existing != null)
                    return existing.gameObject;

                // Clean up any older versioned WorkingRoomProps_v* saved in the scene to prevent duplicates
                for (int i = roomRoot.childCount - 1; i >= 0; i--)
                {
                    var child = roomRoot.GetChild(i);
                    if (child.name.StartsWith("WorkingRoomProps_v") && child.name != PropsRootName)
                    {
                        child.gameObject.SetActive(false);
                        SafeDestroy(child.gameObject);
                    }
                }
            }

            var root = new GameObject(PropsRootName).transform;
            if (roomRoot != null)
                root.SetParent(roomRoot, false);

            float halfW = roomWidth * 0.5f;
            float halfD = roomDepth * 0.5f;

            Material matRed = p.ButtonRed != null ? p.ButtonRed : p.Led;
            Material matYellow = MakeSimpleLit(new Color(0.92f, 0.74f, 0.12f), 0.08f, 0.42f);
            Material matKraft = MakeTexLit(ProceduralDeviceArt.GetGreenbarCartonTexture(), 0.02f, 0.18f);
            Material matHalon = MakeTexLit(ProceduralDeviceArt.GetHalonWarningSignTexture(), 0.05f, 0.35f);
            Material matNoSmoke = MakeTexLit(ProceduralDeviceArt.GetNoSmokingSignTexture(), 0.05f, 0.35f);
            Material matSched = MakeTexLit(ProceduralDeviceArt.GetShiftScheduleBoardTexture(), 0.04f, 0.45f);
            Material matHum = MakeTexLit(ProceduralDeviceArt.GetHumidityChartTexture(), 0.05f, 0.40f);
            Material matClock = MakeTexLit(ProceduralDeviceArt.GetClockFaceTexture(), 0.04f, 0.35f);
            Material matGreenCard = MakeTexLit(ProceduralDeviceArt.GetGreenCardCoverTexture(), 0.03f, 0.25f);
            Material matBrass = MakeSimpleLit(new Color(0.76f, 0.62f, 0.28f), 0.80f, 0.65f);
            Material matCoffee = MakeSimpleLit(new Color(0.24f, 0.14f, 0.08f), 0.05f, 0.75f);

            // 1. Live Circular Analog Wall Clock (high center of North wall, visible across the room)
            BuildAnalogWallClock(root, new Vector3(0f, 2.60f, halfD - 0.04f), 180f, p.Charcoal, p.Aluminum, matRed, matClock);

            // 2. Halon 1301 Warning Sign & Red Strobe/Horn (South wall right of Exit Door)
            BuildHalonStation(root, new Vector3(1.38f, 1.72f, -halfD + 0.05f), 0f, p.Charcoal, matRed, matHalon);

            // 3. "NO SMOKING / NO FOOD OR DRINK" Notice Sign (solid West wall between pin-up & schedule board)
            BuildWallSign("NoSmokingSign", root, new Vector3(-halfW + 0.04f, 1.68f, 2.75f), 90f, 0.48f, 0.32f, p.Charcoal, matNoSmoke);

            // 4. Wall-Mounted Shift 2 Batch Job Schedule Board (West wall north of 3279 terminals)
            BuildWallSign("ShiftScheduleBoard", root, new Vector3(-halfW + 0.04f, 1.68f, 4.45f), 90f, 1.25f, 0.82f, p.Aluminum, matSched);

            // 5. Circular Temp / Relative Humidity Chart Recorder (East wall beside CRAC unit)
            BuildHumidityRecorder(root, new Vector3(halfW - 0.05f, 1.58f, 4.35f), -90f, p.PebbleGrey, p.Charcoal, matHum);

            // 6. Raised-Floor Suction-Cup Tile Puller on Wall Bracket (East wall near CRAC)
            BuildTilePullerProp(root, new Vector3(halfW - 0.07f, 1.12f, 3.25f), -90f, p.Aluminum, p.Charcoal, matYellow);

            // 7. IBM Yellow/Blue Reference Manual Binder Rack (West wall near user terminals & 3287)
            BuildReferenceBinderRack(root, new Vector3(-halfW + 0.42f, 0f, -2.55f), 90f, p.Charcoal, p.Aluminum, p.IbmBlue, matYellow, p.OffWhite, matRed);

            // 8. Rolling Wire Printout Bursting Cart & Stacked Greenbar Paper Boxes (SW printer supply bay)
            BuildPrintoutCartAndCartons(root, new Vector3(-4.35f, 0f, -halfD + 1.55f), 25f, p.Aluminum, p.Charcoal, p.Greenbar, matKraft);

            // 9. Rolling Magnetic Tape Truck / Cart (East service bay behind 3420 tape bank)
            BuildRollingTapeTruck(root, new Vector3(7.45f, 0f, -1.65f), -90f, p.Aluminum, p.Charcoal, p.IbmBlue, matRed, matYellow, p.OffWhite);

            // 10. Tall Steel Punched-Card Tab File Cabinet (South wall right beside the IBM 029 Keypunch)
            BuildTabCardFileCabinet(root, new Vector3(4.05f, 0f, -halfD + 0.72f), 0f, p.PebbleGrey, p.Charcoal, matBrass, p.OffWhite);

            // 11. Under-Floor Bus-and-Tag Cable Glimpse (propped raised-floor inspection tile near S/370)
            BuildUnderFloorCableGlimpse(root, new Vector3(-2.45f, 0.006f, 2.85f), p.Charcoal, p.Aluminum, p.PebbleGrey, p.IbmBlue, matYellow);

            // 12. Operator Desk Clutter on 0009 Console: Interactive S/370 Green Card + Shift Logbook + Coffee Mug + Desk "No Food/Drink" Tent Sign
            if (console0009Transform != null)
                BuildOperatorDeskDetails(console0009Transform, p.OffWhite, p.IbmBlue, p.Charcoal, matGreenCard, matCoffee, matNoSmoke);

            // 13. Programmer-Corner Dartboard with taped "digital" logo on the bullseye and stuck darts (West wall)
            Material matDartboard = MakeTexLit(ProceduralDeviceArt.GetDartboardTexture(), 0.04f, 0.22f);
            BuildDartboardProp(root, new Vector3(-halfW + 0.03f, 1.66f, -4.35f), 90f, p.Desk, p.Charcoal, matBrass, matRed, p.IbmBlue, matDartboard);

            return root.gameObject;
        }

        private static void BuildAnalogWallClock(
            Transform parent, Vector3 pos, float yaw,
            Material matFrame, Material matTrim, Material matSecond, Material matFace)
        {
            var go = new GameObject("AnalogWallClock");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            CreateCylinder("ClockRim", go.transform, Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(0.46f, 0.030f, 0.46f), matFrame);
            CreateCylinder("ClockInnerRim", go.transform, new Vector3(0f, 0f, 0.020f), new Vector3(90f, 0f, 0f), new Vector3(0.42f, 0.014f, 0.42f), matTrim);
            // Circular disc mesh sits 4mm in front of ClockInnerRim (front cap at z=0.034) with no square corners or z-fighting
            CreateDisc("ClockFaceDisc", go.transform, new Vector3(0f, 0f, 0.038f), 0.198f, matFace);

            var hourPivot = new GameObject("HourHandPivot").transform;
            hourPivot.SetParent(go.transform, false);
            hourPivot.localPosition = new Vector3(0f, 0f, 0.044f);
            CreateBox("HourHand", hourPivot, new Vector3(0f, 0.055f, 0f), new Vector3(0.016f, 0.115f, 0.004f), matFrame);

            var minPivot = new GameObject("MinuteHandPivot").transform;
            minPivot.SetParent(go.transform, false);
            minPivot.localPosition = new Vector3(0f, 0f, 0.049f);
            CreateBox("MinuteHand", minPivot, new Vector3(0f, 0.080f, 0f), new Vector3(0.011f, 0.165f, 0.004f), matFrame);

            var secPivot = new GameObject("SecondHandPivot").transform;
            secPivot.SetParent(go.transform, false);
            secPivot.localPosition = new Vector3(0f, 0f, 0.054f);
            CreateBox("SecondHand", secPivot, new Vector3(0f, 0.082f, 0f), new Vector3(0.005f, 0.175f, 0.003f), matSecond);

            CreateCylinder("CenterPin", go.transform, new Vector3(0f, 0f, 0.056f), new Vector3(90f, 0f, 0f), new Vector3(0.020f, 0.006f, 0.020f), matSecond);

            var clk = go.AddComponent<AnalogWallClock>();
            clk.HourHand = hourPivot;
            clk.MinuteHand = minPivot;
            clk.SecondHand = secPivot;
        }

        private static void BuildHalonStation(Transform parent, Vector3 pos, float yaw, Material matDark, Material matRed, Material matSign)
        {
            var go = new GameObject("Halon1301_WarningStation").transform;
            go.SetParent(parent, false);
            go.position = pos;
            go.rotation = Quaternion.Euler(0f, yaw, 0f);

            BuildWallSign("HalonSign", go, Vector3.zero, 0f, 0.46f, 0.30f, matDark, matSign);
            // Red fire-alarm horn box + strobe dome above sign
            CreateBox("HalonHornBox", go, new Vector3(0f, 0.28f, 0.035f), new Vector3(0.15f, 0.15f, 0.065f), matRed);
            CreateBox("HalonHornGrille", go, new Vector3(0f, 0.28f, 0.070f), new Vector3(0.11f, 0.09f, 0.008f), matDark);
            CreateCylinder("HalonStrobeDome", go, new Vector3(0f, 0.39f, 0.045f), Vector3.zero, new Vector3(0.075f, 0.045f, 0.075f), matRed);
        }

        private static void BuildWallSign(string name, Transform parent, Vector3 localPos, float yaw, float w, float h, Material matFrame, Material matFace)
        {
            var go = new GameObject(name).transform;
            go.SetParent(parent, false);
            go.localPosition = localPos;
            go.localRotation = Quaternion.Euler(0f, yaw, 0f);

            CreateBox("SignFrame", go, new Vector3(0f, 0f, 0.010f), new Vector3(w + 0.03f, h + 0.03f, 0.020f), matFrame);
            CreateQuad("SignFace", go, new Vector3(0f, 0f, 0.022f), new Vector3(0f, 180f, 0f), new Vector3(w, h, 1f), matFace);
        }

        private static void BuildHumidityRecorder(Transform parent, Vector3 pos, float yaw, Material matBody, Material matDark, Material matChart)
        {
            var go = new GameObject("TempHumidityRecorder").transform;
            go.SetParent(parent, false);
            go.position = pos;
            go.rotation = Quaternion.Euler(0f, yaw, 0f);

            CreateBox("RecorderCase", go, new Vector3(0f, 0f, 0.055f), new Vector3(0.36f, 0.42f, 0.11f), matBody);
            CreateBox("RecorderBezel", go, new Vector3(0f, 0.01f, 0.112f), new Vector3(0.32f, 0.32f, 0.012f), matDark);
            CreateQuad("ChartDial", go, new Vector3(0f, 0.01f, 0.120f), new Vector3(0f, 180f, 0f), new Vector3(0.28f, 0.28f, 1f), matChart);
        }

        private static void BuildTilePullerProp(Transform parent, Vector3 pos, float yaw, Material matAlum, Material matRubber, Material matHandle)
        {
            var go = new GameObject("RaisedFloorTilePuller").transform;
            go.SetParent(parent, false);
            go.position = pos;
            go.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Wall mount hook + double suction-cup floor tile lifter
            CreateBox("WallBracket", go, new Vector3(0f, 0.12f, 0.015f), new Vector3(0.08f, 0.06f, 0.03f), matRubber);
            CreateCylinder("SuctionCupL", go, new Vector3(-0.09f, -0.04f, 0.04f), new Vector3(90f, 0f, 0f), new Vector3(0.115f, 0.020f, 0.115f), matRubber);
            CreateCylinder("SuctionCupR", go, new Vector3( 0.09f, -0.04f, 0.04f), new Vector3(90f, 0f, 0f), new Vector3(0.115f, 0.020f, 0.115f), matRubber);
            CreateBox("PullerBridge", go, new Vector3(0f, -0.04f, 0.075f), new Vector3(0.22f, 0.032f, 0.028f), matAlum);
            CreateCylinder("PullerGrip", go, new Vector3(0f, 0.08f, 0.085f), new Vector3(0f, 0f, 90f), new Vector3(0.026f, 0.09f, 0.026f), matHandle);
            CreateBox("PullerStemL", go, new Vector3(-0.07f, 0.02f, 0.080f), new Vector3(0.020f, 0.11f, 0.020f), matAlum);
            CreateBox("PullerStemR", go, new Vector3( 0.07f, 0.02f, 0.080f), new Vector3(0.020f, 0.11f, 0.020f), matAlum);
        }

        private static void BuildReferenceBinderRack(
            Transform parent, Vector3 pos, float yaw,
            Material matDark, Material matAlum, Material matBlue, Material matYellow, Material matCream, Material matRed)
        {
            var go = new GameObject("IBM_ReferenceManualRack").transform;
            go.SetParent(parent, false);
            go.position = pos;
            go.rotation = Quaternion.Euler(0f, yaw, 0f);

            var shelfUnit = go.gameObject.AddComponent<ManualsBookshelfUnit>();
            shelfUnit.UnitId = "MANUALS-RACK";
            shelfUnit.UnitDisplayName = "IBM Reference Manuals Bookshelf";
            shelfUnit.CuuAddress = "DOC";
            shelfUnit.DeviceModel = "LIBRARY";
            shelfUnit.VisualRoot = go;

            // Tall 3-tier steel reference manual rack
            CreateBox("RackPostL", go, new Vector3(-0.62f, 0.78f, 0f), new Vector3(0.04f, 1.56f, 0.36f), matDark, keepCollider: true);
            CreateBox("RackPostR", go, new Vector3( 0.62f, 0.78f, 0f), new Vector3(0.04f, 1.56f, 0.36f), matDark, keepCollider: true);
            CreateBox("RackBack",  go, new Vector3(0f, 0.78f, -0.17f), new Vector3(1.24f, 1.54f, 0.02f), matDark);

            Material[] binderColors = { matBlue, matYellow, matCream, matBlue, matYellow, matRed, matBlue };
            GameObject topShelf = null;
            for (int shelf = 0; shelf < 3; shelf++)
            {
                float sy = 0.34f + shelf * 0.44f;
                var shelfObj = CreateBox($"ManualShelf_{shelf}", go, new Vector3(0f, sy, 0f), new Vector3(1.22f, 0.025f, 0.34f), matAlum);
                if (shelf == 2) topShelf = shelfObj;
                for (int b = 0; b < 14; b++)
                {
                    float bx = -0.54f + b * 0.082f;
                    float bh = 0.28f + ((b + shelf) % 3) * 0.02f;
                    var mat = binderColors[(shelf * 5 + b) % binderColors.Length];
                    CreateBox($"ManualBinder_{shelf}_{b}", go, new Vector3(bx, sy + bh * 0.5f + 0.012f, 0.01f), new Vector3(0.058f, bh, 0.25f), mat);
                    CreateBox($"BinderLabel_{shelf}_{b}", go, new Vector3(bx, sy + bh * 0.72f, 0.138f), new Vector3(0.036f, 0.055f, 0.004f), matCream);
                }
            }

            if (topShelf != null)
                shelfUnit.HighlightIndicator = topShelf.GetComponent<Renderer>();

            var col = go.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.78f, 0f);
            col.size = new Vector3(1.30f, 1.58f, 0.42f);
        }

        private static void BuildPrintoutCartAndCartons(
            Transform parent, Vector3 pos, float yaw,
            Material matChrome, Material matDark, Material matGreenbar, Material matCarton)
        {
            var grp = new GameObject("PrintoutBurstingCartAndPaper").transform;
            grp.SetParent(parent, false);
            grp.position = pos;
            grp.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Rolling wire printout cart (0.86m x 0.54m)
            float[] cx = { -0.40f, 0.40f };
            float[] cz = { -0.24f, 0.24f };
            foreach (float x in cx)
            {
                foreach (float z in cz)
                {
                    CreateCylinder($"CartWheel_{x:F1}_{z:F1}", grp, new Vector3(x, 0.04f, z), new Vector3(0f, 0f, 90f), new Vector3(0.08f, 0.018f, 0.08f), matDark);
                    CreateCylinder($"CartPost_{x:F1}_{z:F1}", grp, new Vector3(x, 0.46f, z), Vector3.zero, new Vector3(0.022f, 0.42f, 0.022f), matChrome);
                }
            }
            CreateBox("CartBottomTray", grp, new Vector3(0f, 0.20f, 0f), new Vector3(0.84f, 0.025f, 0.52f), matChrome, keepCollider: true);
            CreateBox("CartTopTray", grp, new Vector3(0f, 0.76f, 0f), new Vector3(0.84f, 0.025f, 0.52f), matChrome, keepCollider: true);
            CreateCylinder("CartHandle", grp, new Vector3(-0.44f, 0.90f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.024f, 0.24f, 0.024f), matDark);

            // Finished greenbar job listings stacked on cart
            CreateBox("ListingStack1", grp, new Vector3(-0.18f, 0.85f, 0f), new Vector3(0.36f, 0.15f, 0.30f), matGreenbar);
            CreateBox("ListingStack2", grp, new Vector3( 0.20f, 0.83f, 0.02f), new Vector3(0.34f, 0.11f, 0.28f), matGreenbar);
            CreateBox("LowerPaperStack", grp, new Vector3(0f, 0.32f, 0f), new Vector3(0.42f, 0.20f, 0.32f), matGreenbar);

            // Stacked cardboard continuous-form greenbar paper cartons right beside the cart
            CreateBox("PaperCarton1", grp, new Vector3(-0.98f, 0.17f, -0.10f), new Vector3(0.44f, 0.34f, 0.34f), matCarton, keepCollider: true);
            CreateBox("PaperCarton2", grp, new Vector3(-0.96f, 0.51f, -0.08f), new Vector3(0.44f, 0.34f, 0.34f), matCarton, keepCollider: true);
            CreateBox("PaperCarton3", grp, new Vector3(-1.46f, 0.17f, -0.14f), new Vector3(0.44f, 0.34f, 0.34f), matCarton, keepCollider: true);
        }

        private static void BuildRollingTapeTruck(
            Transform parent, Vector3 pos, float yaw,
            Material matChrome, Material matDark, Material matBlue, Material matRed, Material matYellow, Material matCream)
        {
            var truck = new GameObject("RollingTapeReelTruck").transform;
            truck.SetParent(parent, false);
            truck.position = pos;
            truck.rotation = Quaternion.Euler(0f, yaw, 0f);

            float[] cx = { -0.46f, 0.46f };
            float[] cz = { -0.20f, 0.20f };
            foreach (float x in cx)
            {
                foreach (float z in cz)
                {
                    CreateCylinder($"TruckWheel_{x:F1}_{z:F1}", truck, new Vector3(x, 0.04f, z), new Vector3(0f, 0f, 90f), new Vector3(0.08f, 0.018f, 0.08f), matDark);
                    CreateCylinder($"TruckPost_{x:F1}_{z:F1}", truck, new Vector3(x, 0.48f, z), Vector3.zero, new Vector3(0.022f, 0.44f, 0.022f), matChrome);
                }
            }
            CreateBox("TruckShelfLow", truck, new Vector3(0f, 0.22f, 0f), new Vector3(0.96f, 0.025f, 0.42f), matDark, keepCollider: true);
            CreateBox("TruckShelfMid", truck, new Vector3(0f, 0.64f, 0f), new Vector3(0.96f, 0.025f, 0.42f), matDark, keepCollider: true);

            Material[] reelMats = { matBlue, matRed, matYellow, matCream, matBlue, matRed, matCream, matYellow };
            for (int r = 0; r < 8; r++)
            {
                float rx = -0.38f + r * 0.108f;
                CreateCylinder($"TruckReel_{r}", truck, new Vector3(rx, 0.80f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.28f, 0.022f, 0.28f), reelMats[r]);
            }
        }

        private static void BuildTabCardFileCabinet(
            Transform parent, Vector3 pos, float yaw,
            Material matBody, Material matDark, Material matBrass, Material matLabel)
        {
            var cab = new GameObject("TabCardFileCabinet").transform;
            cab.SetParent(parent, false);
            cab.position = pos;
            cab.rotation = Quaternion.Euler(0f, yaw, 0f);

            CreateBox("TabCabPlinth", cab, new Vector3(0f, 0.04f, 0f), new Vector3(0.58f, 0.08f, 0.68f), matDark, keepCollider: true);
            CreateBox("TabCabBody", cab, new Vector3(0f, 0.72f, 0f), new Vector3(0.60f, 1.28f, 0.70f), matBody, keepCollider: true);

            // 10 rows x 2 columns of classic 80-column tab-card drawers with brass pulls
            for (int row = 0; row < 10; row++)
            {
                float dy = 0.14f + row * 0.122f;
                for (int col = 0; col < 2; col++)
                {
                    float dx = col == 0 ? -0.145f : 0.145f;
                    CreateBox($"CardDrawer_{row}_{col}", cab, new Vector3(dx, dy, 0.354f), new Vector3(0.265f, 0.108f, 0.012f), matBody);
                    CreateBox($"DrawerPull_{row}_{col}", cab, new Vector3(dx, dy - 0.012f, 0.365f), new Vector3(0.068f, 0.016f, 0.014f), matBrass);
                    CreateBox($"DrawerLbl_{row}_{col}", cab, new Vector3(dx, dy + 0.022f, 0.362f), new Vector3(0.090f, 0.024f, 0.004f), matLabel);
                }
            }
        }

        private static void BuildUnderFloorCableGlimpse(
            Transform parent, Vector3 pos,
            Material matDark, Material matAlum, Material matCableGrey, Material matCableBlue, Material matYellow)
        {
            var pit = new GameObject("UnderFloorCableInspection").transform;
            pit.SetParent(parent, false);
            pit.position = pos;

            // Dark recessed plenum box + silver raised-floor aluminum stringer frame
            CreateBox("PlenumCavity", pit, new Vector3(0f, 0.002f, 0f), new Vector3(0.58f, 0.004f, 0.58f), matDark);
            CreateBox("FrameN", pit, new Vector3(0f, 0.006f,  0.30f), new Vector3(0.62f, 0.012f, 0.02f), matAlum);
            CreateBox("FrameS", pit, new Vector3(0f, 0.006f, -0.30f), new Vector3(0.62f, 0.012f, 0.02f), matAlum);
            CreateBox("FrameE", pit, new Vector3( 0.30f, 0.006f, 0f), new Vector3(0.02f, 0.012f, 0.60f), matAlum);
            CreateBox("FrameW", pit, new Vector3(-0.30f, 0.006f, 0f), new Vector3(0.02f, 0.012f, 0.60f), matAlum);

            // Thick grey & IBM-blue bus-and-tag channel cables snaking through the plenum!
            CreateCylinder("BusTagCable1", pit, new Vector3(-0.14f, 0.014f, 0f), new Vector3(90f, 12f, 0f), new Vector3(0.036f, 0.28f, 0.036f), matCableGrey);
            CreateCylinder("BusTagCable2", pit, new Vector3(-0.04f, 0.014f, 0f), new Vector3(90f,  6f, 0f), new Vector3(0.036f, 0.28f, 0.036f), matCableBlue);
            CreateCylinder("BusTagCable3", pit, new Vector3( 0.06f, 0.014f, 0f), new Vector3(90f, -8f, 0f), new Vector3(0.034f, 0.28f, 0.034f), matCableGrey);
            CreateCylinder("BusTagCable4", pit, new Vector3( 0.16f, 0.014f, 0f), new Vector3(90f, 18f, 0f), new Vector3(0.032f, 0.28f, 0.032f), matYellow);

            // Lifted floor tile resting angled beside the inspection opening
            var liftedTile = CreateBox("LiftedFloorTile", pit, new Vector3(-0.46f, 0.18f, 0.04f), new Vector3(0.58f, 0.032f, 0.58f), matAlum);
            liftedTile.transform.localRotation = Quaternion.Euler(0f, 14f, 22f);
        }

        private static void BuildOperatorDeskDetails(
            Transform console0009, Material matCream, Material matBlue, Material matDark,
            Material matGreenCard, Material matCoffee, Material matNoSmoke)
        {
            var existing = console0009.Find("OperatorDeskDetails");
            if (existing != null)
                SafeDestroy(existing.gameObject);

            var grp = new GameObject("OperatorDeskDetails").transform;
            grp.SetParent(console0009, false);
            grp.localPosition = Vector3.zero;

            // 1. Shift Operator Logbook (left side of 0009 desk)
            var logBook = CreateBox("ShiftLogbook", grp, new Vector3(-0.48f, 0.782f, 0.12f), new Vector3(0.22f, 0.020f, 0.28f), matBlue);
            logBook.transform.localRotation = Quaternion.Euler(0f, 11f, 0f);
            CreateBox("LogbookPages", logBook.transform, new Vector3(0.008f, 0f, 0f), new Vector3(0.95f, 0.72f, 0.96f), matCream);

            // 2. Classic Ceramic Coffee Mug (ironically right beside the No Food or Drink desk tent sign!)
            var mug = new GameObject("OperatorCoffeeMug").transform;
            mug.SetParent(grp, false);
            mug.localPosition = new Vector3(0.52f, 0.818f, 0.16f);
            CreateCylinder("MugBody", mug, Vector3.zero, Vector3.zero, new Vector3(0.078f, 0.048f, 0.078f), matCream);
            CreateCylinder("MugCoffee", mug, new Vector3(0f, 0.042f, 0f), Vector3.zero, new Vector3(0.068f, 0.008f, 0.068f), matCoffee);
            CreateBox("MugHandle", mug, new Vector3(0.046f, 0f, 0f), new Vector3(0.024f, 0.052f, 0.014f), matCream);

            // 2b. Small angled "NO SMOKING / NO FOOD OR DRINK" desk tent placard right behind the coffee mug (unit-scale pivot!)
            var tent = new GameObject("NoFoodDrinkDeskSign").transform;
            tent.SetParent(grp, false);
            tent.localPosition = new Vector3(0.50f, 0.822f, -0.24f);
            tent.localRotation = Quaternion.Euler(0f, -18f, 0f);
            var tentFrontPivot = new GameObject("TentFrontPivot").transform;
            tentFrontPivot.SetParent(tent, false);
            tentFrontPivot.localPosition = new Vector3(0f, 0f, 0.014f);
            tentFrontPivot.localRotation = Quaternion.Euler(-16f, 0f, 0f);
            CreateBox("TentFrontBacking", tentFrontPivot, Vector3.zero, new Vector3(0.18f, 0.115f, 0.006f), matDark);
            CreateQuad("TentFrontFace", tentFrontPivot, new Vector3(0f, 0f, 0.0055f), new Vector3(0f, 180f, 0f), new Vector3(0.172f, 0.108f, 1f), matNoSmoke);
            var tentBack = CreateBox("TentBackLeg", tent, new Vector3(0f, 0f, -0.014f), new Vector3(0.18f, 0.115f, 0.006f), matDark);
            tentBack.transform.localRotation = Quaternion.Euler(16f, 0f, 0f);

            // 3. Interactive IBM S/370 "Green Card" (GX20-1850) Reference Summary on right side of 0009 desk!
            var cardGo = new GameObject("OperatorRunbook_GreenCard");
            cardGo.transform.SetParent(grp, false);
            cardGo.transform.localPosition = new Vector3(0.46f, 0.778f, -0.06f);
            cardGo.transform.localRotation = Quaternion.Euler(0f, -14f, 0f);

            var runbook = cardGo.AddComponent<OperatorRunbookUnit>();
            runbook.UnitId = "RUNBOOK-GX20";
            runbook.UnitDisplayName = "IBM S/370 Green Card (GX20-1850)";
            runbook.CuuAddress = "REF";
            runbook.DeviceModel = "GX20-1850";
            runbook.VisualRoot = cardGo.transform;

            var cardMesh = CreateBox("GreenCardBody", cardGo.transform, Vector3.zero, new Vector3(0.14f, 0.008f, 0.21f), matGreenCard);
            CreateQuad("GreenCardCover", cardGo.transform, new Vector3(0f, 0.0068f, 0f), new Vector3(90f, 180f, 0f), new Vector3(0.138f, 0.208f, 1f), matGreenCard);
            runbook.HighlightIndicator = cardMesh.GetComponent<Renderer>();

            var col = cardGo.AddComponent<BoxCollider>();
            col.size = new Vector3(0.18f, 0.05f, 0.25f);
        }

        private static void BuildDartboardProp(
            Transform parent, Vector3 pos, float yaw,
            Material matBackboard, Material matRim, Material matBrass, Material matRedFlight, Material matBlueFlight, Material matFace)
        {
            var go = new GameObject("MainframeShopDartboard").transform;
            go.SetParent(parent, false);
            go.position = pos;
            go.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Cork/wood protective wall backboard + circular bristle dartboard (32-seg disc, zero square corners)
            CreateBox("DartBackboard", go, new Vector3(0f, 0f, 0.010f), new Vector3(0.58f, 0.58f, 0.020f), matBackboard);
            CreateCylinder("DartboardDrum", go, new Vector3(0f, 0f, 0.036f), new Vector3(90f, 0f, 0f), new Vector3(0.46f, 0.022f, 0.46f), matRim);
            CreateDisc("DartboardFace", go, new Vector3(0f, 0f, 0.062f), 0.224f, matFace);

            // Dart #1: Dead-center bullseye right through the taped "digital" logo!
            BuildStuckDart("BullseyeDart", go, new Vector3(0.005f, 0.004f, 0.064f), new Vector3(-6f, 8f, 0f), matBrass, matRim, matRedFlight);

            // Dart #2: Second dart stuck up in the triple-20 ring
            BuildStuckDart("Triple20Dart", go, new Vector3(0.018f, 0.105f, 0.064f), new Vector3(-11f, -5f, 0f), matBrass, matRim, matBlueFlight);
        }

        private static void BuildStuckDart(
            string name, Transform parent, Vector3 tipPos, Vector3 angleEuler,
            Material matBrass, Material matShaft, Material matFlight)
        {
            var dart = new GameObject(name).transform;
            dart.SetParent(parent, false);
            dart.localPosition = tipPos;
            dart.localRotation = Quaternion.Euler(angleEuler);

            // Steel tip, brass barrel, dark shaft, and crossed 4-vane flights pointing out along +Z
            CreateCylinder("DartTip", dart, new Vector3(0f, 0f, 0.010f), new Vector3(90f, 0f, 0f), new Vector3(0.003f, 0.012f, 0.003f), matShaft);
            CreateCylinder("DartBarrel", dart, new Vector3(0f, 0f, 0.042f), new Vector3(90f, 0f, 0f), new Vector3(0.010f, 0.024f, 0.010f), matBrass);
            CreateCylinder("DartShaft", dart, new Vector3(0f, 0f, 0.088f), new Vector3(90f, 0f, 0f), new Vector3(0.005f, 0.024f, 0.005f), matShaft);
            CreateBox("FlightH", dart, new Vector3(0f, 0f, 0.122f), new Vector3(0.036f, 0.002f, 0.042f), matFlight);
            CreateBox("FlightV", dart, new Vector3(0f, 0f, 0.122f), new Vector3(0.002f, 0.036f, 0.042f), matFlight);
        }

        private static Material MakeSimpleLit(Color col, float metallic, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private static Material MakeTexLit(Texture2D tex, float metallic, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            return m;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider) SafeDestroy(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject CreateCylinder(string name, Transform parent, Vector3 localPos, Vector3 localEuler, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            SafeDestroy(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject CreateDisc(string name, Transform parent, Vector3 localPos, float radius, Material mat, int segments = 32)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var mesh = new Mesh { name = name + "_Mesh" };
            var verts = new Vector3[segments + 1];
            var norms = new Vector3[segments + 1];
            var uvs = new Vector2[segments + 1];
            var tris = new int[segments * 3];

            verts[0] = Vector3.zero;
            norms[0] = Vector3.forward;
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i + 1] = new Vector3(c * radius, s * radius, 0f);
                norms[i + 1] = Vector3.forward;
                // Looking from +Z: local +X is left (u=0), local -X is right (u=1), local +Y is up (v=1)
                uvs[i + 1] = new Vector2(0.5f - 0.5f * c, 0.5f + 0.5f * s);

                int next = (i + 1) % segments;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = next + 1;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static GameObject CreateQuad(string name, Transform parent, Vector3 localPos, Vector3 localEuler, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = scale;
            if (mat != null)
            {
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            SafeDestroy(go.GetComponent<Collider>());
            return go;
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
