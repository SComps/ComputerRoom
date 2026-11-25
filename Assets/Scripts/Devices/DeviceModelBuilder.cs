using UnityEngine;
using UnityEngine.Rendering;

namespace ComputerRoom.Devices
{
    public struct DeviceMaterialPalette
    {
        public Material IbmBlue;
        public Material OffWhite;
        public Material PebbleGrey;
        public Material Charcoal;
        public Material Aluminum;
        public Material SteelFrame;
        public Material ClearAcrylic;
        public Material Desk;
        public Material Greenbar;
        public Material ManilaCard;
        public Material Led;
        public Material Screen3279;
        public Material KeyboardTop;

        public Material Ctrl1403;
        public Material Ctrl3505;
        public Material Ctrl3525;
        public Material Pod3287;
        public Material Chart3287;
        public Material Status3278;
        public Material S370Panel;
        public Material MatteBlack;
        public Material ButtonBlue;
        public Material ButtonRed;
        public Material ButtonGreen;
        public Material ButtonGrey;

        public Material Badge1403;
        public Material Badge3505;
        public Material Badge3525;
        public Material Badge3287;
        public Material BlinkenlichtenSign;
        public Material GreenbarPinupPoster;

        public static DeviceMaterialPalette CreateRuntimeFallback(
            Material existingScreen = null,
            Material existingKeyboard = null,
            Material existingDesk = null)
        {
            var p = new DeviceMaterialPalette
            {
                IbmBlue = MakeLit(new Color(0.095f, 0.34f, 0.58f), null, 0.28f, 0.58f),
                OffWhite = MakeLit(new Color(0.82f, 0.80f, 0.74f), null, 0.08f, 0.38f),
                PebbleGrey = MakeLit(new Color(0.46f, 0.48f, 0.50f), null, 0.18f, 0.40f),
                Charcoal = MakeLit(new Color(0.12f, 0.13f, 0.15f), null, 0.38f, 0.45f),
                MatteBlack = MakeLit(new Color(0.10f, 0.105f, 0.115f), null, 0.14f, 0.24f),
                Aluminum = MakeLit(new Color(0.72f, 0.74f, 0.77f), null, 0.85f, 0.72f),
                SteelFrame = MakeLit(new Color(0.53f, 0.52f, 0.49f), null, 0.72f, 0.56f),
                ClearAcrylic = MakeTransparent(new Color(0.72f, 0.78f, 0.82f, 0.30f)),
                Desk = existingDesk != null ? existingDesk : MakeLit(new Color(0.55f, 0.50f, 0.42f), null, 0.05f, 0.30f),
                Greenbar = MakeLit(Color.white, ProceduralDeviceArt.GetGreenbarFormTexture(), 0.0f, 0.16f),
                ManilaCard = MakeLit(new Color(0.88f, 0.82f, 0.66f), null, 0.02f, 0.20f),
                Led = MakeEmissive(new Color(0.95f, 0.65f, 0.10f), new Color(1.8f, 1.2f, 0.2f)),
                Screen3279 = existingScreen != null ? existingScreen : MakeLit(new Color(0.05f, 0.08f, 0.06f), null, 0.05f, 0.68f),
                KeyboardTop = MakeLit(Color.white, ProceduralDeviceArt.Get3278BeamSpringKeycapTexture(), 0.05f, 0.34f),

                Ctrl1403 = MakeLit(Color.white, ProceduralDeviceArt.Get1403ControlPanelTexture(), 0.12f, 0.46f, true, 0.15f),
                Ctrl3505 = MakeLit(Color.white, ProceduralDeviceArt.Get3505OperatorPanelTexture(), 0.15f, 0.48f, true, 0.28f),
                Ctrl3525 = MakeLit(Color.white, ProceduralDeviceArt.Get3525OperatorPanelTexture(), 0.15f, 0.48f, true, 0.28f),
                Pod3287 = MakeLit(Color.white, ProceduralDeviceArt.Get3287ControlPodTexture(), 0.12f, 0.44f, true, 0.24f),
                Chart3287 = MakeLit(Color.white, ProceduralDeviceArt.Get3287StatusChartTexture(), 0.04f, 0.32f),
                Status3278 = MakeLit(Color.white, ProceduralDeviceArt.Get3278StatusStripTexture(), 0.08f, 0.38f),
                S370Panel = MakeLit(Color.white, ProceduralDeviceArt.GetS370ControlPanelTexture(), 0.12f, 0.28f, true, 0.24f),

                ButtonBlue = MakeLit(new Color(0.18f, 0.62f, 0.88f), null, 0.05f, 0.45f),
                ButtonRed = MakeLit(new Color(0.84f, 0.22f, 0.18f), null, 0.05f, 0.45f),
                ButtonGreen = MakeLit(new Color(0.14f, 0.62f, 0.34f), null, 0.05f, 0.45f),
                ButtonGrey = MakeLit(new Color(0.68f, 0.70f, 0.72f), null, 0.05f, 0.40f),

                Badge1403 = MakeLit(Color.white, ProceduralDeviceArt.GetModelBadgeTexture("1403"), 0.65f, 0.68f),
                Badge3505 = MakeLit(Color.white, ProceduralDeviceArt.GetModelBadgeTexture("3505"), 0.65f, 0.68f),
                Badge3525 = MakeLit(Color.white, ProceduralDeviceArt.GetModelBadgeTexture("3525"), 0.65f, 0.68f),
                Badge3287 = MakeLit(Color.white, ProceduralDeviceArt.GetModelBadgeTexture("3287"), 0.65f, 0.68f),
                BlinkenlichtenSign = MakeLit(Color.white, ProceduralDeviceArt.GetBlinkenlichtenSignTexture(), 0.04f, 0.24f),
                GreenbarPinupPoster = MakeLit(Color.white, ProceduralDeviceArt.GetGreenbarPinupPosterTexture(), 0.02f, 0.14f)
            };
            return p;
        }

        private static Material MakeLit(Color baseCol, Texture2D tex, float metallic, float smoothness, bool emissive = false, float emIntensity = 0f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.SetColor("_BaseColor", baseCol);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                if (emissive && emIntensity > 0f)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", tex);
                    mat.SetColor("_EmissionColor", Color.white * emIntensity);
                }
            }
            return mat;
        }

        private static Material MakeEmissive(Color baseCol, Color emission)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.SetColor("_BaseColor", baseCol);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            return mat;
        }

        private static Material MakeTransparent(Color tint)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3000;
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", 0.90f);
            return mat;
        }
    }

    /// <summary>
    /// Builds clean, original, multi-part 3D geometry for the computer room's peripherals
    /// (1403 Line Printer, 3505 Card Reader, 3525 Card Punch, 3278/3279 Display Station, and
    /// 3287 Tabletop Matrix Printer) shared identically between Editor prefab creation and runtime upgrade.
    /// </summary>
    public static class DeviceModelBuilder
    {
        public const string VersionMarkerName = "SculptedModel_v3";

        public static bool IsAlreadySculpted(Transform visualRoot)
        {
            return visualRoot != null && visualRoot.Find(VersionMarkerName) != null;
        }

        public static void ClearVisualRoot(Transform visualRoot)
        {
            if (visualRoot == null) return;
            for (int i = visualRoot.childCount - 1; i >= 0; i--)
                SafeDestroy(visualRoot.GetChild(i).gameObject);
        }

        private static void MarkSculpted(Transform vis)
        {
            var marker = new GameObject(VersionMarkerName);
            marker.transform.SetParent(vis, false);
        }

        // =====================================================================
        // 0. SYSTEM/370 CPU MAINFRAME (3-bay IBM Blue processor frame with
        //    authentic matte-black S/370 operator console tower: red Emergency
        //    Pull knob, toggle clusters, animated register lamp banks, 5 rotary
        //    selector knobs, slanted lower deck with 2x5 blue/grey pushbuttons
        //    and 8 brushed-aluminum hex rotary dials)
        // =====================================================================
        public static void PopulateS370MainframeVisuals(
            MainframeUnit unit,
            Transform vis,
            in DeviceMaterialPalette p)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            if (unit != null)
                unit.BlinkenLights.Clear();

            Material matBlk = p.MatteBlack != null ? p.MatteBlack : p.Charcoal;
            Material matBtnBlue = p.ButtonBlue != null ? p.ButtonBlue : p.IbmBlue;
            Material matBtnRed = p.ButtonRed != null ? p.ButtonRed : p.Led;
            Material matBtnGreen = p.ButtonGreen != null ? p.ButtonGreen : p.Led;
            Material matBtnGrey = p.ButtonGrey != null ? p.ButtonGrey : p.OffWhite;

            // Plinth base + Left & Right Classic IBM Blue processor/channel bays
            CreateBox("BasePlinth", vis, new Vector3(0f, 0.08f, 0f), new Vector3(3.60f, 0.16f, 1.05f), p.Charcoal, keepCollider: true);
            CreateBox("LeftBay", vis, new Vector3(-1.24f, 1.00f, 0f), new Vector3(1.10f, 1.72f, 1.00f), p.IbmBlue, keepCollider: true);
            CreateBox("RightBay", vis, new Vector3(1.24f, 1.00f, 0f), new Vector3(1.10f, 1.72f, 1.00f), p.IbmBlue, keepCollider: true);
            CreateBox("CenterLowerBay", vis, new Vector3(0f, 0.46f, 0f), new Vector3(1.36f, 0.64f, 1.00f), p.IbmBlue, keepCollider: true);
            CreateBox("CenterConsoleHousing", vis, new Vector3(0f, 1.32f, 0.01f), new Vector3(1.36f, 1.08f, 1.02f), matBlk, keepCollider: true);
            CreateBox("TopTrim", vis, new Vector3(0f, 1.89f, 0f), new Vector3(3.64f, 0.055f, 1.04f), p.Aluminum);

            // Matte-black S/370 procedural faceplate with System Status / Register strips / meter legends
            CreateQuad("S370Faceplate", vis, new Vector3(0f, 1.32f, 0.522f), new Vector3(0f, 180f, 0f), new Vector3(1.32f, 1.04f, 1f), p.S370Panel);

            // Iconic Red Circular EMERGENCY PULL Knob on upper-right fascia
            CreateCylinder("EmergencyPullStem", vis, new Vector3(0.51f, 1.69f, 0.532f), new Vector3(90f, 0f, 0f), new Vector3(0.032f, 0.015f, 0.032f), p.Aluminum);
            CreateCylinder("EmergencyPullCap", vis, new Vector3(0.51f, 1.69f, 0.548f), new Vector3(90f, 0f, 0f), new Vector3(0.068f, 0.014f, 0.068f), matBtnRed);

            // Upper-left & Mid-left physical toggle switch clusters
            CreateBox("ToggleGreen", vis, new Vector3(-0.55f, 1.56f, 0.532f), new Vector3(0.020f, 0.026f, 0.020f), matBtnGreen);
            CreateBox("ToggleWhite1", vis, new Vector3(-0.49f, 1.56f, 0.532f), new Vector3(0.018f, 0.026f, 0.020f), matBtnGrey);
            CreateBox("ToggleWhite2", vis, new Vector3(-0.44f, 1.56f, 0.532f), new Vector3(0.018f, 0.026f, 0.020f), matBtnGrey);
            CreateBox("ToggleRedLamp", vis, new Vector3(-0.39f, 1.56f, 0.530f), new Vector3(0.016f, 0.016f, 0.014f), matBtnRed);
            CreateBox("MidToggle1", vis, new Vector3(-0.44f, 1.44f, 0.532f), new Vector3(0.016f, 0.022f, 0.018f), matBtnGrey);
            CreateBox("MidToggle2", vis, new Vector3(-0.44f, 1.36f, 0.532f), new Vector3(0.016f, 0.022f, 0.018f), matBtnGrey);

            // 16 Live Animated 3D BlinkenLights seated directly inside the S/370 Status & Register lamp rows!
            float[] lampRowsY = { 1.575f, 1.530f, 1.398f, 1.338f };
            for (int row = 0; row < 4; row++)
            {
                for (int c = 0; c < 4; c++)
                {
                    float lx = -0.18f + c * 0.23f + (row % 2) * 0.05f;
                    var led = CreateBox($"BlinkenLight_{row}_{c}", vis, new Vector3(lx, lampRowsY[row], 0.526f), new Vector3(0.024f, 0.016f, 0.010f), p.Led);
                    if (unit != null) unit.BlinkenLights.Add(led.GetComponent<Renderer>());
                }
            }

            // 5 Brushed-Aluminum Rotary Selector Knobs across middle selector strip (y = 1.225)
            for (int d = 0; d < 5; d++)
            {
                float dx = -0.34f + d * 0.205f;
                CreateCylinder($"SelectorKnobOuter_{d}", vis, new Vector3(dx, 1.225f, 0.535f), new Vector3(90f, 0f, 0f), new Vector3(0.052f, 0.016f, 0.052f), p.Aluminum);
                CreateCylinder($"SelectorKnobHub_{d}", vis, new Vector3(dx, 1.225f, 0.548f), new Vector3(90f, 0f, 0f), new Vector3(0.032f, 0.008f, 0.032f), matBlk);
            }

            // Lower Protruding/Slanted Matte-Black Operator Control Deck (y = 0.80..1.16m)
            var lowerDeck = CreateBox("LowerOperatorDeck", vis, new Vector3(0f, 0.97f, 0.542f), new Vector3(1.34f, 0.34f, 0.045f), matBlk);
            lowerDeck.transform.localRotation = Quaternion.Euler(-8f, 0f, 0f);

            // 2-column x 5-row vertical grid of classic IBM square light-blue & light-grey pushbuttons on left
            bool[,] bluePattern =
            {
                { true,  false },
                { true,  false },
                { false, true  },
                { true,  false },
                { true,  true  }
            };
            for (int r = 0; r < 5; r++)
            {
                float by = 0.115f - r * 0.058f;
                for (int c = 0; c < 2; c++)
                {
                    float bx = -0.35f + c * 0.058f;
                    CreateBox($"DeckBtn_{r}_{c}", lowerDeck.transform, new Vector3(bx, by, 0.028f), new Vector3(0.042f, 0.036f, 0.018f), bluePattern[r, c] ? matBtnBlue : matBtnGrey);
                }
            }

            // Key-lock cylinder at bottom-left
            CreateCylinder("KeyLockCyl", lowerDeck.transform, new Vector3(-0.48f, -0.115f, 0.026f), new Vector3(90f, 0f, 0f), new Vector3(0.024f, 0.010f, 0.024f), p.Aluminum);

            // Row of 8 Large Brushed-Aluminum 16-Position Hexadecimal Rotary Dials (DATA + MAIN STORAGE ADDRESS)
            for (int h = 0; h < 8; h++)
            {
                float hx = -0.075f + h * 0.088f;
                CreateCylinder($"HexDialSkirt_{h}", lowerDeck.transform, new Vector3(hx, -0.015f, 0.032f), new Vector3(90f, 0f, 0f), new Vector3(0.074f, 0.014f, 0.074f), p.Aluminum);
                CreateCylinder($"HexDialHub_{h}", lowerDeck.transform, new Vector3(hx, -0.015f, 0.044f), new Vector3(90f, 0f, 0f), new Vector3(0.036f, 0.010f, 0.036f), matBlk);
            }

            // Bottom row of operator action pushbuttons (blue, red STOP, green START, red LOAD/RESET, blue)
            CreateBox("ActBtn_Blue1", lowerDeck.transform, new Vector3(-0.19f, -0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnBlue);
            CreateBox("ActBtn_Blue2", lowerDeck.transform, new Vector3(-0.10f, -0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnBlue);
            CreateBox("ActBtn_Stop",  lowerDeck.transform, new Vector3( 0.02f, -0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnRed);
            CreateBox("ActBtn_Start", lowerDeck.transform, new Vector3( 0.07f, -0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnGreen);
            CreateBox("ActBtn_Load",  lowerDeck.transform, new Vector3( 0.36f, -0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnRed);
            CreateBox("ActBtn_SysRst",lowerDeck.transform, new Vector3( 0.54f, -0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnBlue);

            // Top-right power-on/off buttons on lower deck
            CreateBox("DeckPowerWhite", lowerDeck.transform, new Vector3(0.35f, 0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnGrey);
            CreateBox("DeckPowerRed",   lowerDeck.transform, new Vector3(0.53f, 0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnRed);

            var hi = CreateBox("HighlightBar", vis, new Vector3(0f, 1.855f, 0.525f), new Vector3(3.52f, 0.032f, 0.018f), p.Aluminum);
            if (unit != null) unit.HighlightIndicator = hi.GetComponent<Renderer>();

            var col = vis.parent != null ? vis.parent.GetComponent<BoxCollider>() : null;
            if (col != null)
            {
                col.center = new Vector3(0f, 0.95f, 0f);
                col.size = new Vector3(3.65f, 1.92f, 1.15f);
            }
        }

        // =====================================================================
        // 1. IBM 1403 LINE PRINTER (Open caster frame, center paper chute,
        //    multi-panel enclosure, left turquoise control box, clear tractor window)
        // =====================================================================
        public static void Populate1403PrinterVisuals(
            Printer1403Unit unit,
            Transform vis,
            in DeviceMaterialPalette p)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            // Open lower tubular steel H-frame on 4 swivel caster wheels (y = 0..0.46m)
            float[] cx = { -0.58f, 0.58f };
            float[] cz = { -0.30f, 0.30f };
            foreach (float x in cx)
            {
                foreach (float z in cz)
                {
                    CreateCylinder($"CasterWheel_{x:F1}_{z:F1}", vis, new Vector3(x, 0.042f, z), new Vector3(0f, 0f, 90f), new Vector3(0.084f, 0.018f, 0.084f), p.Charcoal);
                    CreateBox($"CasterFork_{x:F1}_{z:F1}", vis, new Vector3(x, 0.085f, z), new Vector3(0.052f, 0.048f, 0.062f), p.SteelFrame);
                    CreateBox($"FrameLeg_{x:F1}_{z:F1}", vis, new Vector3(x, 0.28f, z), new Vector3(0.052f, 0.36f, 0.052f), p.SteelFrame);
                }
                CreateBox($"SideRail_{x:F1}", vis, new Vector3(x, 0.135f, 0f), new Vector3(0.046f, 0.046f, 0.64f), p.SteelFrame);
            }
            CreateBox("FrontCrossRail", vis, new Vector3(0f, 0.135f, 0.25f), new Vector3(1.18f, 0.044f, 0.044f), p.SteelFrame);
            CreateBox("RearCrossRail", vis, new Vector3(0f, 0.135f, -0.25f), new Vector3(1.18f, 0.044f, 0.044f), p.SteelFrame);

            // Dual front foot-brake lock pedals on lower crossbar
            CreateBox("BrakePedalL", vis, new Vector3(-0.34f, 0.115f, 0.31f), new Vector3(0.09f, 0.025f, 0.09f), p.SteelFrame);
            CreateBox("BrakePedalR", vis, new Vector3(0.24f, 0.115f, 0.31f), new Vector3(0.09f, 0.025f, 0.09f), p.SteelFrame);

            // Center lower sheet-metal paper chute & rear fanfold greenbar stack
            CreateBox("CenterPaperChute", vis, new Vector3(-0.04f, 0.29f, -0.02f), new Vector3(0.48f, 0.34f, 0.42f), p.OffWhite);
            CreateBox("RearPaperTray", vis, new Vector3(-0.04f, 0.16f, -0.44f), new Vector3(0.52f, 0.025f, 0.34f), p.SteelFrame);
            CreateBox("RearSupplyStack", vis, new Vector3(-0.04f, 0.24f, -0.44f), new Vector3(0.46f, 0.13f, 0.28f), p.Greenbar);

            // Middle Main Cabinet (y = 0.46..1.04m) — IBM Classic Blue matching room cabinets, split into left column + wide front door
            CreateBox("MainCabinetCore", vis, new Vector3(0f, 0.75f, 0f), new Vector3(1.38f, 0.58f, 0.76f), p.Charcoal);
            CreateBox("LeftColumnPanel", vis, new Vector3(-0.56f, 0.75f, 0.005f), new Vector3(0.26f, 0.575f, 0.775f), p.IbmBlue);
            CreateBox("MainFrontDoor", vis, new Vector3(0.135f, 0.75f, 0.005f), new Vector3(1.11f, 0.575f, 0.775f), p.IbmBlue);

            // Bottom recessed door-release latch handle + upper-right model badge
            CreateBox("DoorLatchPocket", vis, new Vector3(0.10f, 0.495f, 0.394f), new Vector3(0.14f, 0.048f, 0.015f), p.Charcoal);
            CreateBox("DoorLatchBar", vis, new Vector3(0.10f, 0.508f, 0.398f), new Vector3(0.12f, 0.016f, 0.014f), p.Aluminum);
            CreateQuad("ModelBadge1403", vis, new Vector3(0.52f, 0.985f, 0.396f), new Vector3(0f, 180f, 0f), new Vector3(0.16f, 0.030f, 1f), p.Badge1403);

            // Beltline overhanging ledge separating main cabinet from upper carriage (y = 1.055m)
            CreateBox("BeltlineLedge", vis, new Vector3(0f, 1.055f, 0.008f), new Vector3(1.42f, 0.032f, 0.80f), p.PebbleGrey);

            // Upper Carriage Section 1: Left Operator Control Box (y = 1.07..1.37m)
            CreateBox("LeftControlHousing", vis, new Vector3(-0.55f, 1.22f, 0.015f), new Vector3(0.25f, 0.295f, 0.75f), p.PebbleGrey);
            CreateQuad("ControlFace1403", vis, new Vector3(-0.55f, 1.215f, 0.394f), new Vector3(0f, 180f, 0f), new Vector3(0.22f, 0.25f, 1f), p.Ctrl1403);
            var readyLed = CreateBox("ReadyLed", vis, new Vector3(-0.47f, 1.325f, 0.396f), new Vector3(0.038f, 0.018f, 0.012f), p.Led);
            if (unit != null) unit.ReadyLedRenderer = readyLed.GetComponent<Renderer>();

            // Upper Carriage Section 2: Center Transparent Tractor/Chain Window (x = -0.42..+0.30)
            CreateBox("CarriageInteriorWell", vis, new Vector3(-0.06f, 1.19f, -0.02f), new Vector3(0.70f, 0.24f, 0.68f), p.Charcoal);
            CreateCylinder("UpperTractorShaft", vis, new Vector3(-0.06f, 1.28f, 0.16f), new Vector3(0f, 0f, 90f), new Vector3(0.022f, 0.33f, 0.022f), p.Aluminum);
            CreateCylinder("LowerTractorShaft", vis, new Vector3(-0.06f, 1.15f, 0.18f), new Vector3(0f, 0f, 90f), new Vector3(0.026f, 0.33f, 0.026f), p.Aluminum);
            CreateBox("PrintChainGate", vis, new Vector3(-0.06f, 1.215f, 0.21f), new Vector3(0.64f, 0.045f, 0.035f), p.SteelFrame);
            for (int r = 0; r < 11; r++)
            {
                float rx = -0.34f + r * 0.056f;
                CreateBox($"GateRib_{r}", vis, new Vector3(rx, 1.235f, 0.225f), new Vector3(0.008f, 0.14f, 0.015f), p.Aluminum);
            }

            // Live animated GreenbarStack visible right inside the transparent tractor hood!
            var greenbarSheet = CreateBox("GreenbarStack", vis, new Vector3(-0.06f, 1.22f, 0.12f), new Vector3(0.48f, 0.21f, 0.016f), p.Greenbar);
            greenbarSheet.transform.localRotation = Quaternion.Euler(-16f, 0f, 0f);

            // Brushed aluminum window mullions + hinged clear plexiglass cover
            CreateBox("WindowMullionL", vis, new Vector3(-0.415f, 1.22f, 0.01f), new Vector3(0.024f, 0.295f, 0.74f), p.Aluminum);
            CreateBox("WindowMullionR", vis, new Vector3(0.295f, 1.22f, 0.01f), new Vector3(0.024f, 0.295f, 0.74f), p.Aluminum);
            CreateBox("ClearWindowFront", vis, new Vector3(-0.06f, 1.22f, 0.372f), new Vector3(0.69f, 0.275f, 0.012f), p.ClearAcrylic);
            CreateBox("ClearWindowTop", vis, new Vector3(-0.06f, 1.362f, 0.01f), new Vector3(0.69f, 0.012f, 0.72f), p.ClearAcrylic);

            // Upper Carriage Section 3: Right Drive Cover (x = +0.31..+0.68)
            CreateBox("RightDriveCover", vis, new Vector3(0.495f, 1.22f, 0.01f), new Vector3(0.38f, 0.295f, 0.74f), p.PebbleGrey);

            var hi = CreateBox("HighlightBar", vis, new Vector3(0f, 1.372f, 0.385f), new Vector3(1.38f, 0.024f, 0.018f), p.Aluminum);
            if (unit != null) unit.HighlightIndicator = hi.GetComponent<Renderer>();

            var col = vis.parent != null ? vis.parent.GetComponent<BoxCollider>() : null;
            if (col != null)
            {
                col.center = new Vector3(0f, 0.70f, -0.04f);
                col.size = new Vector3(1.46f, 1.40f, 0.96f);
            }
        }

        // =====================================================================
        // 2. IBM 3505 PUNCHED CARD READER (IBM Blue 2-door lower cabinet, cream
        //    countertop, left dual output stackers, right 2-row button panel &
        //    tall vertical brushed-aluminum card input hopper)
        // =====================================================================
        public static void Populate3505ReaderVisuals(
            CardReaderPunchUnit unit,
            Transform vis,
            in DeviceMaterialPalette p)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            // Casters + recessed dark plinth
            CreateBox("Plinth3505", vis, new Vector3(0f, 0.055f, 0f), new Vector3(1.18f, 0.09f, 0.74f), p.Charcoal);
            CreateCylinder("CasterFL", vis, new Vector3(-0.50f, 0.032f, 0.30f), new Vector3(0f, 0f, 90f), new Vector3(0.064f, 0.018f, 0.064f), p.Aluminum);
            CreateCylinder("CasterFR", vis, new Vector3(0.50f, 0.032f, 0.30f), new Vector3(0f, 0f, 90f), new Vector3(0.064f, 0.018f, 0.064f), p.Aluminum);

            // Lower Cabinet (IBM Classic Blue doors matching the rest of the room cabinets + grey sides)
            CreateBox("LowerCabinetCore", vis, new Vector3(0f, 0.415f, 0f), new Vector3(1.24f, 0.65f, 0.78f), p.PebbleGrey);
            CreateBox("DoorLeft", vis, new Vector3(-0.308f, 0.415f, 0.388f), new Vector3(0.602f, 0.64f, 0.024f), p.IbmBlue);
            CreateBox("DoorRight", vis, new Vector3(0.308f, 0.415f, 0.388f), new Vector3(0.602f, 0.64f, 0.024f), p.IbmBlue);
            CreateBox("DoorFingerPull", vis, new Vector3(0.065f, 0.56f, 0.402f), new Vector3(0.022f, 0.09f, 0.010f), p.Charcoal);
            CreateQuad("ModelBadge3505", vis, new Vector3(0.49f, 0.675f, 0.403f), new Vector3(0f, 180f, 0f), new Vector3(0.14f, 0.028f, 1f), p.Badge3505);

            // Off-white / cream countertop deck (y = 0.76m)
            CreateBox("CounterTop3505", vis, new Vector3(0f, 0.76f, 0.01f), new Vector3(1.27f, 0.038f, 0.81f), p.OffWhite);

            // Left Half: Horizontal transport hood + dual angled output card stackers (x = -0.61..-0.02)
            CreateBox("TransportBridge", vis, new Vector3(-0.31f, 0.99f, -0.11f), new Vector3(0.60f, 0.15f, 0.52f), p.PebbleGrey);
            CreateBox("TransportOverhang", vis, new Vector3(-0.31f, 1.03f, 0.22f), new Vector3(0.60f, 0.09f, 0.18f), p.PebbleGrey);
            CreateBox("StackerBedBase", vis, new Vector3(-0.31f, 0.80f, 0.14f), new Vector3(0.58f, 0.045f, 0.46f), p.Charcoal);

            float[] railX = { -0.58f, -0.39f, -0.22f, -0.04f };
            foreach (float rx in railX)
                CreateBox($"StackerRail_{rx:F2}", vis, new Vector3(rx, 0.845f, 0.15f), new Vector3(0.026f, 0.055f, 0.44f), p.Aluminum);

            // Output punched card stacks resting in Stacker 1 & Stacker 2
            CreateBox("OutDeck1", vis, new Vector3(-0.485f, 0.845f, 0.08f), new Vector3(0.14f, 0.042f, 0.22f), p.ManilaCard);
            CreateBox("OutDeck2", vis, new Vector3(-0.130f, 0.845f, 0.10f), new Vector3(0.14f, 0.032f, 0.20f), p.ManilaCard);
            CreateBox("StackerPusher1", vis, new Vector3(-0.305f, 0.855f, 0.22f), new Vector3(0.13f, 0.05f, 0.04f), p.Charcoal);

            // Right Half: Operator Control Console (x = 0.00..+0.34)
            CreateBox("ControlTower3505", vis, new Vector3(0.17f, 0.985f, 0.02f), new Vector3(0.34f, 0.41f, 0.70f), p.PebbleGrey);
            CreateBox("ControlTopCap", vis, new Vector3(0.17f, 1.205f, 0.02f), new Vector3(0.345f, 0.035f, 0.705f), p.OffWhite);
            CreateQuad("OperatorPanel3505", vis, new Vector3(0.17f, 1.035f, 0.373f), new Vector3(0f, 180f, 0f), new Vector3(0.31f, 0.19f, 1f), p.Ctrl3505);
            CreateBox("ControlReadyLed", vis, new Vector3(0.06f, 1.10f, 0.376f), new Vector3(0.032f, 0.018f, 0.010f), p.Led);

            // Far-Right: Iconic Tall Vertical Aluminum Card Input Hopper Magazine (x = +0.45, rising to y = 1.56m!)
            CreateBox("HopperBaseThroat", vis, new Vector3(0.45f, 0.91f, 0.04f), new Vector3(0.20f, 0.26f, 0.66f), p.PebbleGrey);
            CreateBox("HopperTowerBack", vis, new Vector3(0.44f, 1.29f, -0.02f), new Vector3(0.17f, 0.54f, 0.025f), p.Aluminum);
            CreateBox("HopperTowerLeft", vis, new Vector3(0.365f, 1.29f, 0.07f), new Vector3(0.022f, 0.54f, 0.19f), p.Aluminum);
            CreateBox("HopperTowerRight", vis, new Vector3(0.515f, 1.29f, 0.07f), new Vector3(0.022f, 0.54f, 0.19f), p.Aluminum);
            CreateBox("HopperFrontShield", vis, new Vector3(0.44f, 1.31f, 0.155f), new Vector3(0.15f, 0.50f, 0.016f), p.Aluminum);
            CreateBox("HopperRibL", vis, new Vector3(0.405f, 1.31f, 0.166f), new Vector3(0.010f, 0.49f, 0.010f), p.SteelFrame);
            CreateBox("HopperRibR", vis, new Vector3(0.475f, 1.31f, 0.166f), new Vector3(0.010f, 0.49f, 0.010f), p.SteelFrame);
            CreateBox("HopperCardStack", vis, new Vector3(0.44f, 1.18f, 0.07f), new Vector3(0.125f, 0.28f, 0.14f), p.ManilaCard);
            CreateBox("RightCheekCover", vis, new Vector3(0.575f, 0.96f, 0.02f), new Vector3(0.07f, 0.36f, 0.66f), p.PebbleGrey);

            var hi = CreateBox("HighlightBar", vis, new Vector3(0f, 0.762f, 0.418f), new Vector3(1.24f, 0.024f, 0.016f), p.Led);
            if (unit != null) unit.HighlightIndicator = hi.GetComponent<Renderer>();

            var col = vis.parent != null ? vis.parent.GetComponent<BoxCollider>() : null;
            if (col != null)
            {
                col.center = new Vector3(0f, 0.74f, 0f);
                col.size = new Vector3(1.30f, 1.50f, 0.86f);
            }
        }

        // =====================================================================
        // 3. IBM 3525 CARD PUNCH (IBM Blue 2-door lower cabinet with grey side
        //    cheeks, cream countertop with center card notch, grey upper hood
        //    with louvered vent & angled operator pushbutton panel)
        // =====================================================================
        public static void Populate3525PunchVisuals(
            CardReaderPunchUnit unit,
            Transform vis,
            in DeviceMaterialPalette p)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            // Casters + recessed plinth
            CreateBox("Plinth3525", vis, new Vector3(0f, 0.055f, 0f), new Vector3(1.18f, 0.09f, 0.74f), p.Charcoal);
            CreateCylinder("CasterFL", vis, new Vector3(-0.50f, 0.032f, 0.30f), new Vector3(0f, 0f, 90f), new Vector3(0.064f, 0.018f, 0.064f), p.Aluminum);
            CreateCylinder("CasterFR", vis, new Vector3(0.50f, 0.032f, 0.30f), new Vector3(0f, 0f, 90f), new Vector3(0.064f, 0.018f, 0.064f), p.Aluminum);

            // Lower Cabinet (Charcoal/pebble side panels + IBM Classic Blue twin front doors)
            CreateBox("LowerCabinetCore", vis, new Vector3(0f, 0.415f, 0f), new Vector3(1.24f, 0.65f, 0.78f), p.Charcoal);
            CreateBox("DoorLeft", vis, new Vector3(-0.308f, 0.415f, 0.388f), new Vector3(0.602f, 0.64f, 0.024f), p.IbmBlue);
            CreateBox("DoorRight", vis, new Vector3(0.308f, 0.415f, 0.388f), new Vector3(0.602f, 0.64f, 0.024f), p.IbmBlue);
            CreateBox("DoorHandle3525", vis, new Vector3(0.11f, 0.52f, 0.404f), new Vector3(0.024f, 0.11f, 0.014f), p.Charcoal);
            CreateQuad("ModelBadge3525", vis, new Vector3(0.49f, 0.675f, 0.403f), new Vector3(0f, 180f, 0f), new Vector3(0.14f, 0.028f, 1f), p.Badge3525);

            // Off-white countertop with central recessed stainless-steel card throat notch
            CreateBox("CounterBack", vis, new Vector3(0f, 0.76f, -0.08f), new Vector3(1.27f, 0.038f, 0.64f), p.OffWhite);
            CreateBox("CounterFrontL", vis, new Vector3(-0.37f, 0.76f, 0.32f), new Vector3(0.53f, 0.038f, 0.18f), p.OffWhite);
            CreateBox("CounterFrontR", vis, new Vector3(0.37f, 0.76f, 0.32f), new Vector3(0.53f, 0.038f, 0.18f), p.OffWhite);
            CreateBox("CardNotchTray", vis, new Vector3(0f, 0.735f, 0.32f), new Vector3(0.20f, 0.028f, 0.19f), p.Aluminum);

            // Sleek Pebble-Grey Upper Superstructure (y = 0.78..1.20m)
            CreateBox("UpperRearHood", vis, new Vector3(0f, 0.99f, -0.10f), new Vector3(1.18f, 0.41f, 0.48f), p.PebbleGrey);
            CreateBox("UpperLeftBay", vis, new Vector3(-0.36f, 0.97f, 0.14f), new Vector3(0.46f, 0.37f, 0.34f), p.PebbleGrey);
            CreateBox("UpperTopCap", vis, new Vector3(0f, 1.20f, -0.02f), new Vector3(1.19f, 0.035f, 0.64f), p.PebbleGrey);

            // Left side louvered cooling slats
            for (int v = 0; v < 6; v++)
                CreateBox($"SideLouver_{v}", vis, new Vector3(-0.594f, 0.92f + v * 0.035f, 0.02f), new Vector3(0.012f, 0.014f, 0.24f), p.Charcoal);

            // Center recessed card punch throat + punched card deck
            CreateBox("PunchThroatWell", vis, new Vector3(-0.02f, 0.92f, 0.12f), new Vector3(0.22f, 0.26f, 0.28f), p.Charcoal);
            CreateBox("PunchedCardStack", vis, new Vector3(-0.02f, 0.81f, 0.22f), new Vector3(0.15f, 0.045f, 0.18f), p.ManilaCard);

            // Right-Center Angled Operator Pushbutton Console + Sloped Right Nose
            CreateBox("UpperRightBay", vis, new Vector3(0.34f, 0.96f, 0.12f), new Vector3(0.50f, 0.35f, 0.34f), p.PebbleGrey);
            var bezel = CreateBox("AngledControlBezel", vis, new Vector3(0.22f, 1.055f, 0.295f), new Vector3(0.32f, 0.17f, 0.035f), p.Charcoal);
            bezel.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            var panelQuad = CreateQuad("OperatorPanel3525", bezel.transform, new Vector3(0f, 0f, 0.019f), new Vector3(0f, 180f, 0f), new Vector3(0.295f, 0.15f, 1f), p.Ctrl3525);
            panelQuad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            CreateBox("PunchReadyLed", bezel.transform, new Vector3(-0.11f, 0.045f, 0.021f), new Vector3(0.032f, 0.018f, 0.008f), p.Led);

            var hi = CreateBox("HighlightBar", vis, new Vector3(0f, 0.762f, 0.418f), new Vector3(1.24f, 0.024f, 0.016f), p.Led);
            if (unit != null) unit.HighlightIndicator = hi.GetComponent<Renderer>();

            var col = vis.parent != null ? vis.parent.GetComponent<BoxCollider>() : null;
            if (col != null)
            {
                col.center = new Vector3(0f, 0.64f, 0f);
                col.size = new Vector3(1.30f, 1.28f, 0.86f);
            }
        }

        // =====================================================================
        // 4. IBM 3278 / 3279 DISPLAY STATION (Tall beige pedestal neck,
        //    rounded-corner off-white CRT cowling with cylindrical corner
        //    fillets, deeply recessed rounded dark-charcoal inner bezel,
        //    protruding lower-left white/red contrast knob, right status strip,
        //    thick beige 3-cluster dark/slate beam-spring keyboard + left cord)
        // =====================================================================
        public static void Populate3278TerminalVisuals(
            Terminal3279Unit unit,
            Transform vis,
            in DeviceMaterialPalette p)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            Material matKnobRed = p.ButtonRed != null ? p.ButtonRed : p.Led;

            // Workstation Desk & Steel Frame Legs
            CreateBox("DeskTop", vis, new Vector3(0f, 0.74f, 0f), new Vector3(1.25f, 0.048f, 0.76f), p.Desk, keepCollider: true);
            CreateBox("LegLeft", vis, new Vector3(-0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal, keepCollider: true);
            CreateBox("LegRight", vis, new Vector3(0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal, keepCollider: true);
            CreateBox("ModestyPanel", vis, new Vector3(0f, 0.54f, -0.30f), new Vector3(1.10f, 0.34f, 0.025f), p.Charcoal);

            // Tall, clean flat-fronted beige Pedestal Base (y = 0.764..0.915m) matching Terminal IBM 3278
            CreateBox("PedestalFoot", vis, new Vector3(0f, 0.774f, -0.09f), new Vector3(0.39f, 0.022f, 0.34f), p.Charcoal);
            CreateBox("PedestalBody", vis, new Vector3(0f, 0.848f, -0.09f), new Vector3(0.38f, 0.135f, 0.31f), p.OffWhite);
            CreateBox("PedestalCheekL", vis, new Vector3(-0.188f, 0.848f, 0.064f), new Vector3(0.016f, 0.132f, 0.020f), p.OffWhite);
            CreateBox("PedestalCheekR", vis, new Vector3( 0.188f, 0.848f, 0.064f), new Vector3(0.016f, 0.132f, 0.020f), p.OffWhite);
            CreateBox("PedestalRefCard", vis, new Vector3(0f, 0.842f, 0.068f), new Vector3(0.24f, 0.088f, 0.008f), p.PebbleGrey);

            // Tapered Rear CRT Neck + Smooth Rounded-Corner Outer Monitor Cowling (y = 0.905..1.335m)
            float crtCy = 1.120f;
            CreateRoundedExtrusion("CrtRearNeck", vis, new Vector3(0f, crtCy, -0.21f), 0.44f, 0.34f, 0.20f, 0.040f, p.OffWhite);
            CreateRoundedExtrusion("CrtOuterShell", vis, new Vector3(0f, crtCy, -0.02f), 0.57f, 0.43f, 0.30f, 0.048f, p.OffWhite);

            // Projecting rounded front cowling bezel lip framing the deeply recessed dark screen cavity
            CreateRoundedExtrusion("CrtFrontLip", vis, new Vector3(0f, crtCy, 0.140f), 0.57f, 0.43f, 0.055f, 0.048f, p.OffWhite);

            // Deeply Recessed Rounded Dark-Charcoal Inner CRT Bezel (slightly proud of front lip recess)
            CreateRoundedExtrusion("CrtInnerBezel", vis, new Vector3(0f, crtCy, 0.152f), 0.505f, 0.365f, 0.036f, 0.038f, p.Charcoal);
            CreateBox("BezelTopBadge", vis, new Vector3(0f, 1.282f, 0.172f), new Vector3(0.052f, 0.014f, 0.006f), p.Aluminum);

            // Live CrtScreen seated inside recessed dark bezel (exact child name expected by Terminal3279Unit!)
            var screenGo = CreateBox("CrtScreen", vis, new Vector3(-0.015f, crtCy - 0.004f, 0.170f), new Vector3(0.410f, 0.295f, 0.008f), p.Screen3279);
            if (unit != null) unit.ScreenRenderer = screenGo.GetComponent<Renderer>();

            // Right-side vertical status legend strip (SYSTEM AVAIL / INSERT MODE / INPUT INHIB)
            CreateQuad("StatusLegendStrip", vis, new Vector3(0.222f, crtCy - 0.010f, 0.172f), new Vector3(0f, 180f, 0f), new Vector3(0.044f, 0.165f, 1f), p.Status3278);

            // Iconic lower-left protruding cylindrical brightness/contrast knob (beige barrel + red ring + dark center)
            CreateCylinder("ContrastKnobBarrel", vis, new Vector3(-0.220f, 0.975f, 0.184f), new Vector3(90f, 0f, 0f), new Vector3(0.024f, 0.024f, 0.024f), p.OffWhite);
            CreateCylinder("ContrastKnobRedRing", vis, new Vector3(-0.220f, 0.975f, 0.205f), new Vector3(90f, 0f, 0f), new Vector3(0.021f, 0.004f, 0.021f), matKnobRed);
            CreateCylinder("ContrastKnobCore", vis, new Vector3(-0.220f, 0.975f, 0.209f), new Vector3(90f, 0f, 0f), new Vector3(0.014f, 0.002f, 0.014f), p.Charcoal);

            // Authentic Heavy Beige 3278 Beam-Spring Keyboard + Left Curved Beige Cord
            BuildBeamSpringKeyboard(vis, new Vector3(0f, 0.772f, 0.235f), p);

            // Operator Swivel Chair
            BuildOperatorChair(vis, new Vector3(0f, 0f, 0.66f), p.Charcoal, p.OffWhite);

            var powerLed = CreateBox("PowerLed", vis, new Vector3(0.222f, 1.215f, 0.173f), new Vector3(0.026f, 0.012f, 0.008f), p.Led);
            if (unit != null) unit.HighlightIndicator = powerLed.GetComponent<Renderer>();

            var col = vis.parent != null ? vis.parent.GetComponent<BoxCollider>() : null;
            if (col != null)
            {
                col.center = new Vector3(0f, 0.68f, 0f);
                col.size = new Vector3(1.30f, 1.38f, 0.84f);
            }
        }

        // =====================================================================
        // 5. IBM 3287 TABLETOP CLUSTER PRINTER (Proprinter-XL-inspired wide
        //    wedge dot-matrix chassis on a compact printer stand: protruding
        //    angled front-left control pod, dark bottom paper feed slot,
        //    ribbed smoked-acrylic platen cover, internal printhead & greenbar)
        // =====================================================================
        public static void Populate3287PrinterVisuals(
            Printer1403Unit unit,
            Transform vis,
            in DeviceMaterialPalette p)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            // Compact Printer Workstation Stand (0.94m wide x 0.68m deep, matching 3279 terminal desks)
            CreateBox("StandTop", vis, new Vector3(0f, 0.74f, 0f), new Vector3(0.94f, 0.045f, 0.68f), p.Desk, keepCollider: true);
            CreateBox("StandLegL", vis, new Vector3(-0.42f, 0.36f, 0f), new Vector3(0.05f, 0.72f, 0.60f), p.Charcoal, keepCollider: true);
            CreateBox("StandLegR", vis, new Vector3(0.42f, 0.36f, 0f), new Vector3(0.05f, 0.72f, 0.60f), p.Charcoal, keepCollider: true);
            CreateBox("LowerPaperShelf", vis, new Vector3(0f, 0.22f, -0.02f), new Vector3(0.80f, 0.028f, 0.46f), p.SteelFrame);
            CreateBox("FanfoldSupplyBox", vis, new Vector3(0f, 0.31f, -0.02f), new Vector3(0.44f, 0.14f, 0.32f), p.Greenbar);

            // Tabletop Wedge Dot-Matrix Chassis (y = 0.765..0.93m)
            CreateBox("ChassisLowerBase", vis, new Vector3(0f, 0.785f, 0.0f), new Vector3(0.66f, 0.045f, 0.42f), p.Charcoal);
            CreateBox("ChassisRearDeck", vis, new Vector3(0.06f, 0.855f, -0.10f), new Vector3(0.54f, 0.13f, 0.22f), p.OffWhite);
            CreateBox("ChassisFrontSlope", vis, new Vector3(0.075f, 0.835f, 0.11f), new Vector3(0.51f, 0.095f, 0.20f), p.OffWhite);
            CreateBox("ChassisLeftBay", vis, new Vector3(-0.255f, 0.848f, 0.0f), new Vector3(0.15f, 0.125f, 0.42f), p.OffWhite);
            CreateBox("ChassisRightCheek", vis, new Vector3(0.315f, 0.848f, 0.0f), new Vector3(0.04f, 0.125f, 0.42f), p.OffWhite);

            // Left deck model badge + pitch/font reference decal + side cooling louvers
            CreateQuad("ModelBadge3287", vis, new Vector3(-0.255f, 0.912f, 0.04f), new Vector3(90f, 180f, 0f), new Vector3(0.10f, 0.024f, 1f), p.Badge3287);
            CreateQuad("StatusChartDecal", vis, new Vector3(-0.255f, 0.912f, 0.135f), new Vector3(90f, 180f, 0f), new Vector3(0.115f, 0.095f, 1f), p.Chart3287);
            for (int s = 0; s < 7; s++)
                CreateBox($"VentSlot_{s}", vis, new Vector3(-0.332f, 0.855f, 0.04f + s * 0.022f), new Vector3(0.008f, 0.055f, 0.008f), p.PebbleGrey);

            // Protruding Angled Dark-Charcoal Front-Left Control Pod (overhanging front-left corner!)
            var pod = CreateBox("ControlPod3287", vis, new Vector3(-0.24f, 0.812f, 0.222f), new Vector3(0.135f, 0.085f, 0.055f), p.Charcoal);
            pod.transform.localRotation = Quaternion.Euler(-32f, 0f, 0f);
            CreateQuad("ControlPodFace", pod.transform, new Vector3(0f, 0f, 0.029f), new Vector3(0f, 180f, 0f), new Vector3(0.122f, 0.075f, 1f), p.Pod3287);
            var readyLed = CreateBox("ReadyLed", pod.transform, new Vector3(-0.032f, 0.024f, 0.030f), new Vector3(0.018f, 0.010f, 0.006f), p.Led);
            if (unit != null) unit.ReadyLedRenderer = readyLed.GetComponent<Renderer>();

            // Dark-Charcoal Lower-Front Sheet/Envelope Feed Apron across bottom right
            CreateBox("FrontPaperApron", vis, new Vector3(0.075f, 0.782f, 0.225f), new Vector3(0.49f, 0.026f, 0.065f), p.Charcoal);

            // Internal Platen Well: silver carriage rod, dot-matrix printhead, bail lever & GreenbarStack
            CreateBox("PlatenWell", vis, new Vector3(0.065f, 0.865f, 0.005f), new Vector3(0.46f, 0.055f, 0.14f), p.Charcoal);
            CreateCylinder("CarriageShaft", vis, new Vector3(0.065f, 0.875f, 0.015f), new Vector3(0f, 0f, 90f), new Vector3(0.016f, 0.22f, 0.016f), p.Aluminum);
            CreateBox("DotMatrixPrintHead", vis, new Vector3(-0.04f, 0.882f, 0.025f), new Vector3(0.058f, 0.036f, 0.048f), p.Charcoal);
            CreateBox("PaperBailLever", vis, new Vector3(-0.165f, 0.895f, 0.015f), new Vector3(0.014f, 0.052f, 0.08f), p.Charcoal);

            var greenbarSheet = CreateBox("GreenbarStack", vis, new Vector3(0.065f, 0.905f, -0.055f), new Vector3(0.38f, 0.14f, 0.010f), p.Greenbar);
            greenbarSheet.transform.localRotation = Quaternion.Euler(48f, 0f, 0f);

            // Hinged Smoked-Clear Ribbed Acrylic Acoustic Platen Cover
            var cover = CreateBox("SmokedPlatenCover", vis, new Vector3(0.065f, 0.912f, 0.012f), new Vector3(0.465f, 0.014f, 0.155f), p.ClearAcrylic);
            cover.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            for (int r = 0; r < 9; r++)
            {
                float rx = -0.18f + r * 0.045f;
                CreateBox($"AcrylicRib_{r}", cover.transform, new Vector3(rx, 0.55f, 0f), new Vector3(0.004f, 0.35f, 0.96f), p.Aluminum);
            }

            var hi = CreateBox("HighlightBar", vis, new Vector3(0.075f, 0.886f, 0.212f), new Vector3(0.49f, 0.016f, 0.014f), p.Aluminum);
            if (unit != null) unit.HighlightIndicator = hi.GetComponent<Renderer>();

            var col = vis.parent != null ? vis.parent.GetComponent<BoxCollider>() : null;
            if (col != null)
            {
                col.center = new Vector3(0f, 0.50f, 0f);
                col.size = new Vector3(0.98f, 1.02f, 0.74f);
            }
        }

        public static void BuildBeamSpringKeyboard(Transform parent, Vector3 localPos, in DeviceMaterialPalette p)
        {
            var kbRoot = new GameObject("Keyboard3270_Detailed");
            kbRoot.transform.SetParent(parent, false);
            kbRoot.transform.localPosition = localPos;
            kbRoot.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);

            // Heavy, chunky 3278 beam-spring beige wedge shell with generous front palm rest & wide shoulders
            CreateBox("KbdPlinth", kbRoot.transform, new Vector3(0f, 0.008f, 0f), new Vector3(0.56f, 0.016f, 0.265f), p.Charcoal);
            CreateBox("KbdBody", kbRoot.transform, new Vector3(0f, 0.032f, 0f), new Vector3(0.58f, 0.044f, 0.280f), p.OffWhite);

            // Raised rear brow + wide left/right beige bezels + generous flat front palm rest (matching Terminal IBM 3278)
            CreateBox("KbdForehead", kbRoot.transform, new Vector3(0f, 0.058f, -0.116f), new Vector3(0.58f, 0.018f, 0.048f), p.OffWhite);
            CreateBox("KbdLeftShoulder", kbRoot.transform, new Vector3(-0.266f, 0.054f, -0.004f), new Vector3(0.048f, 0.014f, 0.210f), p.OffWhite);
            CreateBox("KbdRightShoulder", kbRoot.transform, new Vector3(0.266f, 0.054f, -0.004f), new Vector3(0.048f, 0.014f, 0.210f), p.OffWhite);
            CreateBox("KbdPalmRest", kbRoot.transform, new Vector3(0f, 0.048f, 0.106f), new Vector3(0.58f, 0.016f, 0.068f), p.OffWhite);

            // Recessed dark keywell + 3-cluster dark-charcoal/slate-grey beam-spring keycap deck
            CreateBox("KbdKeywell", kbRoot.transform, new Vector3(0f, 0.053f, -0.012f), new Vector3(0.490f, 0.008f, 0.168f), p.Charcoal);
            CreateQuad("KbdKeycapDeck", kbRoot.transform, new Vector3(0f, 0.0585f, -0.012f), new Vector3(90f, 180f, 0f), new Vector3(0.484f, 0.162f, 1f), p.KeyboardTop);

            // Subtle 3D stepped keycap rows giving physical depth across the 3 beam-spring clusters
            for (int r = 0; r < 5; r++)
            {
                float rz = -0.072f + r * 0.030f;
                CreateBox($"KeyRowDepth_{r}", kbRoot.transform, new Vector3(-0.025f, 0.056f + (4 - r) * 0.0012f, rz), new Vector3(0.320f, 0.004f, 0.018f), p.Charcoal);
            }

            // Curved beige keyboard cord looping smoothly out the LEFT side back to the CRT pedestal
            Vector3[] cablePts =
            {
                new Vector3(-0.295f, 0.024f, -0.05f),
                new Vector3(-0.355f, 0.020f, -0.09f),
                new Vector3(-0.385f, 0.018f, -0.15f),
                new Vector3(-0.350f, 0.018f, -0.21f),
                new Vector3(-0.265f, 0.020f, -0.26f),
                new Vector3(-0.165f, 0.024f, -0.29f)
            };
            for (int c = 0; c < cablePts.Length; c++)
                CreateCylinder($"KbdCableSeg_{c}", kbRoot.transform, cablePts[c], new Vector3(0f, c * 28f, 90f), new Vector3(0.013f, 0.032f, 0.013f), p.OffWhite);
        }

        /// <summary>
        /// Builds a smooth rounded-corner rectangular prism extruded along Z using built-in
        /// Unity primitives (2 intersecting core cubes + 4 cylindrical corner fillets) so it
        /// serializes cleanly into Unity prefabs with zero custom-mesh asset dependencies.
        /// </summary>
        private static void CreateRoundedExtrusion(
            string name, Transform parent, Vector3 center,
            float width, float height, float depth, float radius, Material mat)
        {
            var grp = new GameObject(name).transform;
            grp.SetParent(parent, false);
            grp.localPosition = center;

            float r = Mathf.Min(radius, width * 0.45f, height * 0.45f);
            float innerW = Mathf.Max(0.01f, width - 2f * r);
            float innerH = Mathf.Max(0.01f, height - 2f * r);

            CreateBox("CoreH", grp, Vector3.zero, new Vector3(width, innerH, depth), mat);
            CreateBox("CoreV", grp, Vector3.zero, new Vector3(innerW, height, depth), mat);

            float hx = innerW * 0.5f;
            float hy = innerH * 0.5f;
            Vector3 cylScale = new Vector3(r * 2f, depth * 0.5f, r * 2f);
            CreateCylinder("CornerTL", grp, new Vector3(-hx,  hy, 0f), new Vector3(90f, 0f, 0f), cylScale, mat);
            CreateCylinder("CornerTR", grp, new Vector3( hx,  hy, 0f), new Vector3(90f, 0f, 0f), cylScale, mat);
            CreateCylinder("CornerBL", grp, new Vector3(-hx, -hy, 0f), new Vector3(90f, 0f, 0f), cylScale, mat);
            CreateCylinder("CornerBR", grp, new Vector3( hx, -hy, 0f), new Vector3(90f, 0f, 0f), cylScale, mat);
        }

        public static void BuildOperatorChair(Transform parent, Vector3 localPos, Material matVinyl, Material matFrame)
        {
            var chair = new GameObject("OperatorChair").transform;
            chair.SetParent(parent, false);
            chair.localPosition = localPos;
            CreateBox("ChairBaseX", chair, new Vector3(0f, 0.04f, 0f), new Vector3(0.48f, 0.04f, 0.06f), matFrame);
            CreateBox("ChairBaseZ", chair, new Vector3(0f, 0.04f, 0f), new Vector3(0.06f, 0.04f, 0.48f), matFrame);
            CreateBox("ChairPost", chair, new Vector3(0f, 0.24f, 0f), new Vector3(0.06f, 0.38f, 0.06f), matFrame);
            CreateBox("ChairSeat", chair, new Vector3(0f, 0.46f, 0f), new Vector3(0.46f, 0.07f, 0.44f), matVinyl);
            CreateBox("ChairBack", chair, new Vector3(0f, 0.72f, 0.20f), new Vector3(0.44f, 0.42f, 0.06f), matVinyl);
        }

        /// <summary>
        /// Builds a 1970s-era brushed-aluminum & walnut presentation tripod easel holding
        /// the classic "ACHTUNG! ... BLINKENLICHTEN" mainframe visitor placard.
        /// Front of sign faces +Z.
        /// </summary>
        public static GameObject BuildBlinkenlichtenEasel(Transform parent, Vector3 worldPos, float yawDegrees, in DeviceMaterialPalette p)
        {
            var root = new GameObject("BlinkenlichtenEasel");
            if (parent != null)
                root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

            // Brushed-aluminum tripod legs with black rubber floor ferrules (splayed A-frame)
            var legL = CreateCylinder("EaselLegL", root.transform, new Vector3(-0.22f, 0.84f, 0.06f), new Vector3(9f, 0f, -10f), new Vector3(0.024f, 0.86f, 0.024f), p.Aluminum);
            var legR = CreateCylinder("EaselLegR", root.transform, new Vector3( 0.22f, 0.84f, 0.06f), new Vector3(9f, 0f,  10f), new Vector3(0.024f, 0.86f, 0.024f), p.Aluminum);
            var legB = CreateCylinder("EaselLegRear", root.transform, new Vector3(0f, 0.82f, -0.24f), new Vector3(-16f, 0f, 0f), new Vector3(0.024f, 0.86f, 0.024f), p.Aluminum);

            // Rubber feet tips on raised floor
            CreateCylinder("FootTipL", root.transform, new Vector3(-0.37f, 0.018f, 0.19f), Vector3.zero, new Vector3(0.032f, 0.018f, 0.032f), p.Charcoal);
            CreateCylinder("FootTipR", root.transform, new Vector3( 0.37f, 0.018f, 0.19f), Vector3.zero, new Vector3(0.032f, 0.018f, 0.032f), p.Charcoal);
            CreateCylinder("FootTipRear", root.transform, new Vector3(0f, 0.018f, -0.47f), Vector3.zero, new Vector3(0.032f, 0.018f, 0.032f), p.Charcoal);

            // Top hinged aluminum apex head & lower folding spreader crossbar
            CreateBox("EaselApexClamp", root.transform, new Vector3(0f, 1.66f, -0.02f), new Vector3(0.16f, 0.055f, 0.075f), p.Charcoal);
            CreateBox("SpreaderBarFront", root.transform, new Vector3(0f, 0.56f, 0.09f), new Vector3(0.56f, 0.020f, 0.022f), p.Aluminum);
            CreateBox("SpreaderStrutRear", root.transform, new Vector3(0f, 0.56f, -0.10f), new Vector3(0.020f, 0.018f, 0.38f), p.Aluminum);

            // Tilted display shelf & framed placard assembly (-10 deg tilt back for comfortable reading)
            var boardPivot = new GameObject("SignBoardPivot").transform;
            boardPivot.SetParent(root.transform, false);
            boardPivot.localPosition = new Vector3(0f, 1.24f, 0.07f);
            boardPivot.localRotation = Quaternion.Euler(-10f, 0f, 0f);

            // Horizontal aluminum & charcoal display ledge under the sign
            CreateBox("EaselLedgeBase", boardPivot, new Vector3(0f, -0.39f, 0.030f), new Vector3(0.68f, 0.022f, 0.075f), p.Aluminum);
            CreateBox("EaselLedgeLip", boardPivot, new Vector3(0f, -0.372f, 0.064f), new Vector3(0.68f, 0.026f, 0.012f), p.Charcoal);

            // 1970s walnut/wood-toned backing board & slim matte-charcoal trim frame
            CreateBox("BoardBacking", boardPivot, new Vector3(0f, 0f, 0.008f), new Vector3(0.58f, 0.76f, 0.020f), p.Desk);
            CreateBox("FrameTop", boardPivot, new Vector3(0f, 0.385f, 0.014f), new Vector3(0.60f, 0.022f, 0.028f), p.Charcoal);
            CreateBox("FrameBottom", boardPivot, new Vector3(0f, -0.385f, 0.014f), new Vector3(0.60f, 0.022f, 0.028f), p.Charcoal);
            CreateBox("FrameLeft", boardPivot, new Vector3(-0.295f, 0f, 0.014f), new Vector3(0.022f, 0.77f, 0.028f), p.Charcoal);
            CreateBox("FrameRight", boardPivot, new Vector3( 0.295f, 0f, 0.014f), new Vector3(0.022f, 0.77f, 0.028f), p.Charcoal);

            // Top brushed-aluminum spring paper clip
            CreateBox("TopPaperClip", boardPivot, new Vector3(0f, 0.395f, 0.024f), new Vector3(0.11f, 0.032f, 0.018f), p.Aluminum);

            // High-resolution ACHTUNG! BLINKENLICHTEN placard face (facing +Z)
            CreateQuad("BlinkenlichtenFace", boardPivot, new Vector3(0f, 0f, 0.021f), new Vector3(0f, 180f, 0f), new Vector3(0.555f, 0.735f, 1f), p.BlinkenlichtenSign);

            // Subtle BoxCollider so player doesn't walk straight through the easel
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.85f, -0.05f);
            col.size = new Vector3(0.76f, 1.70f, 0.68f);

            // Keep references used so compiler never warns on unused locals
            if (legL == null || legR == null || legB == null) return root;
            return root;
        }

        /// <summary>
        /// Mounts a wide continuous-form greenbar line-printer ASCII art pin-up printout
        /// taped to the computer room wall with 4 angled masking-tape strips.
        /// Front face points along +Z.
        /// </summary>
        public static GameObject BuildGreenbarPinupPoster(Transform parent, Vector3 worldPos, float yawDegrees, in DeviceMaterialPalette p)
        {
            var root = new GameObject("GreenbarPinupPoster");
            if (parent != null)
                root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

            // Thin paper sheet backing + high-res greenbar overstrike poster quad (0.64m x 0.96m)
            CreateBox("PaperBacking", root.transform, new Vector3(0f, 0f, 0.002f), new Vector3(0.64f, 0.96f, 0.003f), p.OffWhite);
            CreateQuad("PinupPrintoutFace", root.transform, new Vector3(0f, 0f, 0.0045f), new Vector3(0f, 180f, 0f), new Vector3(0.64f, 0.96f, 1f), p.GreenbarPinupPoster);

            // Four angled beige masking-tape strips holding the corners to the wall
            Material tapeMat = p.ManilaCard != null ? p.ManilaCard : p.OffWhite;
            var tl = CreateBox("TapeTL", root.transform, new Vector3(-0.30f,  0.46f, 0.006f), new Vector3(0.11f, 0.026f, 0.002f), tapeMat);
            tl.transform.localRotation = Quaternion.Euler(0f, 0f, 38f);
            var tr = CreateBox("TapeTR", root.transform, new Vector3( 0.30f,  0.46f, 0.006f), new Vector3(0.11f, 0.026f, 0.002f), tapeMat);
            tr.transform.localRotation = Quaternion.Euler(0f, 0f, -36f);
            var bl = CreateBox("TapeBL", root.transform, new Vector3(-0.30f, -0.46f, 0.006f), new Vector3(0.11f, 0.026f, 0.002f), tapeMat);
            bl.transform.localRotation = Quaternion.Euler(0f, 0f, -42f);
            var br = CreateBox("TapeBR", root.transform, new Vector3( 0.30f, -0.46f, 0.006f), new Vector3(0.11f, 0.026f, 0.002f), tapeMat);
            br.transform.localRotation = Quaternion.Euler(0f, 0f, 40f);

            return root;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (mat != null)
                go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider)
                SafeDestroy(go.GetComponent<Collider>());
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
            if (mat != null)
                go.GetComponent<Renderer>().sharedMaterial = mat;
            SafeDestroy(go.GetComponent<Collider>());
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
            if (Application.isPlaying)
                Object.Destroy(obj);
            else
                Object.DestroyImmediate(obj);
        }
    }
}
