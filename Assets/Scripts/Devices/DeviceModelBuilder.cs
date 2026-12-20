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
        public Material Badge029;
        public Material BlinkenlichtenSign;
        public Material SysprogSign;
        public Material GreenbarPinupPoster;
        public Material Switch029;
        public Material PunchCardFaceManila;
        public Material PunchCardFaceBlue;
        public Material SelectricMemo;
        public Material Terracotta;
        public Material PlantLeafDark;
        public Material PlantLeafLight;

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
                Screen3279 = existingScreen != null ? existingScreen : MakeLit(new Color(0.05f, 0.08f, 0.06f), null, 0.0f, 0.05f),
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
                Badge029 = MakeLit(Color.white, ProceduralDeviceArt.GetModelBadgeTexture("029"), 0.65f, 0.68f),
                BlinkenlichtenSign = MakeLit(Color.white, ProceduralDeviceArt.GetBlinkenlichtenSignTexture(), 0.04f, 0.24f),
                SysprogSign = MakeLit(Color.white, ProceduralDeviceArt.GetSysprogSignTexture(), 0.02f, 0.16f),
                GreenbarPinupPoster = MakeLit(Color.white, ProceduralDeviceArt.GetGreenbarPinupPosterTexture(), 0.02f, 0.14f),
                Switch029 = MakeLit(Color.white, ProceduralDeviceArt.Get029SwitchPanelTexture(), 0.55f, 0.62f),
                PunchCardFaceManila = MakeLit(Color.white, ProceduralDeviceArt.GetPunchCardTexture(false), 0.02f, 0.20f),
                PunchCardFaceBlue = MakeLit(Color.white, ProceduralDeviceArt.GetPunchCardTexture(true), 0.02f, 0.20f),
                SelectricMemo = MakeLit(Color.white, ProceduralDeviceArt.GetSelectricMemoTexture(), 0.02f, 0.16f),
                Terracotta = MakeLit(new Color(0.68f, 0.34f, 0.22f), null, 0.04f, 0.28f),
                PlantLeafDark = MakeLit(new Color(0.14f, 0.36f, 0.18f), null, 0.02f, 0.34f),
                PlantLeafLight = MakeLit(new Color(0.28f, 0.52f, 0.26f), null, 0.02f, 0.36f)
            };
            return p;
        }

        internal static Material MakeLit(Color baseCol, Texture2D tex, float metallic, float smoothness, bool emissive = false, float emIntensity = 0f)
        {
            var shader = ComputerRoom.Core.SafeShaderCache.LitShader;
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
            var shader = ComputerRoom.Core.SafeShaderCache.LitShader;
            var mat = new Material(shader);
            mat.SetColor("_BaseColor", baseCol);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            return mat;
        }

        private static Material MakeTransparent(Color tint)
        {
            var shader = ComputerRoom.Core.SafeShaderCache.LitShader;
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
        public const string VersionMarkerName = "SculptedModel_v11";

        public static bool IsAlreadySculpted(Transform visualRoot)
        {
            return visualRoot != null && visualRoot.Find(VersionMarkerName) != null;
        }

        public static void ClearVisualRoot(Transform visualRoot)
        {
            if (visualRoot == null) return;
            for (int i = visualRoot.childCount - 1; i >= 0; i--)
            {
                var child = visualRoot.GetChild(i);
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                SafeDestroy(child.gameObject);
            }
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

            var counterMarker = new GameObject("S370_FormicaCounter_v4");
            counterMarker.transform.SetParent(vis, false);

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

            // Handwritten 1970s paper note taped at a jaunty angle onto the right-side (viewer's right) IBM Blue bay
            var notePivot = new GameObject("SysprogHandwrittenSign").transform;
            notePivot.SetParent(vis, false);
            notePivot.localPosition = new Vector3(-1.24f, 1.40f, 0.504f);
            notePivot.localRotation = Quaternion.Euler(0f, 0f, 6.5f);
            Material noteMat = p.SysprogSign != null ? p.SysprogSign : p.OffWhite;
            CreateBox("SysprogNotePaper", notePivot, Vector3.zero, new Vector3(0.56f, 0.37f, 0.003f), p.OffWhite);
            CreateQuad("SysprogNoteFace", notePivot, new Vector3(0f, 0f, 0.0040f), new Vector3(0f, 180f, 0f), new Vector3(0.555f, 0.365f, 1f), noteMat);
            Material tapeMat = p.ManilaCard != null ? p.ManilaCard : p.OffWhite;
            var t1 = CreateBox("NoteTapeTL", notePivot, new Vector3(-0.26f,  0.17f, 0.006f), new Vector3(0.085f, 0.022f, 0.002f), tapeMat);
            t1.transform.localRotation = Quaternion.Euler(0f, 0f, 36f);
            var t2 = CreateBox("NoteTapeTR", notePivot, new Vector3( 0.26f,  0.17f, 0.006f), new Vector3(0.085f, 0.022f, 0.002f), tapeMat);
            t2.transform.localRotation = Quaternion.Euler(0f, 0f, -34f);
            var t3 = CreateBox("NoteTapeBL", notePivot, new Vector3(-0.26f, -0.17f, 0.006f), new Vector3(0.085f, 0.022f, 0.002f), tapeMat);
            t3.transform.localRotation = Quaternion.Euler(0f, 0f, -38f);
            var t4 = CreateBox("NoteTapeBR", notePivot, new Vector3( 0.26f, -0.17f, 0.006f), new Vector3(0.085f, 0.022f, 0.002f), tapeMat);
            t4.transform.localRotation = Quaternion.Euler(0f, 0f, 35f);

            // Authentic IBM System/370 Twin L-Shaped Cream Formica Operator Counters (matching s370-console-counter.jpg)
            // Left L-counter (+X local = world West): holds 0009 Hercules Console.
            // Right L-counter (-X local = world East): holds 0010 MVS Master Console (operator sits facing the East tape drives).
            // Top surface at y = 0.770m; keepCollider is false so MainframeUnit never steals raycasts from docked consoles.
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side > 0 ? "L" : "R";
                float s = side;
                // 1) Front Formica return flush along CPU bay (|x| = 0.62..1.88, z = 0.50..1.12)
                CreateBox($"S370CounterReturnTop_{tag}", vis, new Vector3(s * 1.25f, 0.742f, 0.81f), new Vector3(1.26f, 0.056f, 0.62f), p.OffWhite);
                CreateBox($"S370CounterReturnEdgeInner_{tag}", vis, new Vector3(s * 0.615f, 0.742f, 0.81f), new Vector3(0.012f, 0.058f, 0.625f), p.Charcoal);
                CreateBox($"S370CounterReturnEdgeFront_{tag}", vis, new Vector3(s * 0.85f, 0.742f, 1.125f), new Vector3(0.47f, 0.058f, 0.012f), p.Charcoal);
                CreateBox($"S370CounterReturnCpuBracket_{tag}", vis, new Vector3(s * 1.25f, 0.695f, 0.515f), new Vector3(1.20f, 0.065f, 0.030f), p.Aluminum);
                CreateBox($"S370CounterReturnModesty_{tag}", vis, new Vector3(s * 1.25f, 0.44f, 0.545f), new Vector3(1.18f, 0.52f, 0.025f), p.Charcoal);
                // Outer off-white slab end-panel supporting the return corner
                CreateBox($"S370CounterOuterSlabLeg_{tag}", vis, new Vector3(s * 1.855f, 0.357f, 0.81f), new Vector3(0.055f, 0.714f, 0.60f), p.OffWhite);

                // 2) Perpendicular Cream Formica Peninsula jutting into the room (|x| = 1.08..1.88, z = 1.12..2.52)
                CreateBox($"S370CounterPeninsulaTop_{tag}", vis, new Vector3(s * 1.48f, 0.742f, 1.82f), new Vector3(0.80f, 0.056f, 1.40f), p.OffWhite);
                CreateBox($"S370PeninsulaEdgeOuter_{tag}", vis, new Vector3(s * 1.885f, 0.742f, 1.51f), new Vector3(0.012f, 0.058f, 2.03f), p.Charcoal);
                CreateBox($"S370PeninsulaEdgeInner_{tag}", vis, new Vector3(s * 1.075f, 0.742f, 1.82f), new Vector3(0.012f, 0.058f, 1.40f), p.Charcoal);
                CreateBox($"S370PeninsulaEdgeSouth_{tag}", vis, new Vector3(s * 1.48f, 0.742f, 2.525f), new Vector3(0.812f, 0.058f, 0.012f), p.Charcoal);
                CreateBox($"S370PeninsulaApron_{tag}", vis, new Vector3(s * 1.48f, 0.692f, 1.80f), new Vector3(0.70f, 0.044f, 1.32f), p.Charcoal);
                CreateBox($"S370PeninsulaSlabEndLeg_{tag}", vis, new Vector3(s * 1.48f, 0.357f, 2.49f), new Vector3(0.78f, 0.714f, 0.055f), p.Charcoal);
                CreateBox($"S370PeninsulaOuterModesty_{tag}", vis, new Vector3(s * 1.84f, 0.52f, 1.82f), new Vector3(0.025f, 0.36f, 1.32f), p.Charcoal);
                CreateBox($"S370PeninsulaSlabFoot_{tag}", vis, new Vector3(s * 1.48f, 0.012f, 2.49f), new Vector3(0.76f, 0.024f, 0.062f), p.Aluminum);
            }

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

            // 64 Crisp Recessed Circular Incandescent Jewel Lamps (4 rows x 16 lamps: 8 Left + 8 Right, nibble-grouped)
            // Aligned pixel-perfectly with the S370Faceplate (1.32m x 1.04m centered at y=1.32, z=0.522)
            float[] lampRowsPy = { 764f, 722f, 590f, 530f };
            for (int row = 0; row < 4; row++)
            {
                float ly = 0.80f + (lampRowsPy[row] / 1024f) * 1.04f;
                for (int c = 0; c < 16; c++)
                {
                    float px = c < 8
                        ? 318f + c * 32f + (c >= 4 ? 14f : 0f)
                        : 636f + (c - 8) * 40f + (c >= 12 ? 18f : 0f);
                    float lx = 0.66f - (px / 1024f) * 1.32f;

                    // Dark circular recessed bezel ring + crisp domed circular incandescent lens
                    CreateCylinder($"LampBezel_{row}_{c}", vis, new Vector3(lx, ly, 0.5235f), new Vector3(90f, 0f, 0f), new Vector3(0.019f, 0.0025f, 0.019f), p.Charcoal);
                    var lens = CreateCylinder($"BlinkenLight_{row}_{c}", vis, new Vector3(lx, ly, 0.5262f), new Vector3(90f, 0f, 0f), new Vector3(0.0135f, 0.0040f, 0.0135f), p.Led);
                    if (unit != null) unit.BlinkenLights.Add(lens.GetComponent<Renderer>());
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
            // Use a unit-scale pivot so child dials & pushbuttons are never distorted by non-uniform cube scale!
            var lowerDeck = new GameObject("LowerOperatorDeckPivot").transform;
            lowerDeck.SetParent(vis, false);
            lowerDeck.localPosition = new Vector3(0f, 0.97f, 0.542f);
            lowerDeck.localRotation = Quaternion.Euler(-8f, 0f, 0f);
            CreateBox("LowerOperatorDeck", lowerDeck, Vector3.zero, new Vector3(1.34f, 0.34f, 0.045f), matBlk);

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
                    CreateBox($"DeckBtn_{r}_{c}", lowerDeck, new Vector3(bx, by, 0.028f), new Vector3(0.042f, 0.036f, 0.018f), bluePattern[r, c] ? matBtnBlue : matBtnGrey);
                }
            }

            // Key-lock cylinder at bottom-left
            CreateCylinder("KeyLockCyl", lowerDeck, new Vector3(-0.48f, -0.115f, 0.026f), new Vector3(90f, 0f, 0f), new Vector3(0.024f, 0.010f, 0.024f), p.Aluminum);

            // Row of 8 Large Brushed-Aluminum 16-Position Hexadecimal Rotary Dials (DATA + MAIN STORAGE ADDRESS)
            for (int h = 0; h < 8; h++)
            {
                float hx = -0.075f + h * 0.088f;
                CreateCylinder($"HexDialSkirt_{h}", lowerDeck, new Vector3(hx, -0.015f, 0.032f), new Vector3(90f, 0f, 0f), new Vector3(0.074f, 0.014f, 0.074f), p.Aluminum);
                CreateCylinder($"HexDialHub_{h}", lowerDeck, new Vector3(hx, -0.015f, 0.044f), new Vector3(90f, 0f, 0f), new Vector3(0.036f, 0.010f, 0.036f), matBlk);
            }

            // Bottom row of operator action pushbuttons (blue, red STOP, green START, red LOAD/RESET, blue)
            CreateBox("ActBtn_Blue1", lowerDeck, new Vector3(-0.19f, -0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnBlue);
            CreateBox("ActBtn_Blue2", lowerDeck, new Vector3(-0.10f, -0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnBlue);
            CreateBox("ActBtn_Stop",  lowerDeck, new Vector3( 0.02f, -0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnRed);
            CreateBox("ActBtn_Start", lowerDeck, new Vector3( 0.07f, -0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnGreen);
            CreateBox("ActBtn_Load",  lowerDeck, new Vector3( 0.36f, -0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnRed);
            CreateBox("ActBtn_SysRst",lowerDeck, new Vector3( 0.54f, -0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnBlue);

            // Top-right power-on/off buttons on lower deck
            CreateBox("DeckPowerWhite", lowerDeck, new Vector3(0.35f, 0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnGrey);
            CreateBox("DeckPowerRed",   lowerDeck, new Vector3(0.53f, 0.115f, 0.028f), new Vector3(0.042f, 0.034f, 0.018f), matBtnRed);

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
        // 1. IBM 1403 MODEL N1 LINE PRINTER (Authentic Model N1: recessed black
        //    plinth, slate-grey lower body w/ IBM Blue end panels, center
        //    aluminum-framed paper-box alcove w/ rising greenbar web, full-width
        //    off-white motorized acoustic canopy, center viewing window, and
        //    upper-left 4x4 backlit operator indicator & pushbutton console)
        // =====================================================================
        public static void Populate1403PrinterVisuals(
            Printer1403Unit unit,
            Transform vis,
            in DeviceMaterialPalette p)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            var n1Marker = new GameObject("IBM1403_ModelN1_v2");
            n1Marker.transform.SetParent(vis, false);

            Material matBody = p.Charcoal;
            Material matBlueEnd = p.IbmBlue;
            Material matCanopy = p.OffWhite;
            Material matBtnBlue = p.ButtonBlue != null ? p.ButtonBlue : p.IbmBlue;
            Material matBtnGreen = p.ButtonGreen != null ? p.ButtonGreen : p.Led;
            Material matBtnRed = p.ButtonRed != null ? p.ButtonRed : p.Led;
            Material matLensDim = p.ManilaCard != null ? p.ManilaCard : p.OffWhite;
            Material matCarton = p.Desk != null ? p.Desk : p.PebbleGrey;

            // 1. Recessed Matte-Black Floor Plinth (y = 0..0.08m)
            CreateBox("Plinth1403", vis, new Vector3(0f, 0.042f, 0f), new Vector3(1.36f, 0.084f, 0.72f), p.MatteBlack);

            // 2. Main Slate-Grey Lower Cabinet Body (y = 0.08..1.05m) with IBM Classic Blue side end panels (1403-detail.jpg)
            CreateBox("MainCabinetCore", vis, new Vector3(0f, 0.565f, -0.04f), new Vector3(1.36f, 0.96f, 0.68f), matBody);
            // IBM Classic Blue left & right end-cap panels
            CreateBox("EndPanelLeft",  vis, new Vector3(-0.705f, 0.565f, 0f), new Vector3(0.032f, 0.965f, 0.765f), matBlueEnd);
            CreateBox("EndPanelRight", vis, new Vector3( 0.705f, 0.565f, 0f), new Vector3(0.032f, 0.965f, 0.765f), matBlueEnd);

            // Front Split Fascia (matching 1403-detail.jpg):
            //   - Left vertical column bay
            //   - Wide upper print-train access door (y = 0.56..1.04m)
            //   - Lower left & right doors flanking the center recessed Paper Input Alcove
            CreateBox("FrontLeftColumn",  vis, new Vector3(-0.545f, 0.565f, 0.365f), new Vector3(0.285f, 0.960f, 0.045f), matBody);
            CreateBox("FrontUpperDoor",   vis, new Vector3( 0.145f, 0.805f, 0.365f), new Vector3(1.080f, 0.475f, 0.045f), matBody);
            CreateBox("FrontLowerLeft",   vis, new Vector3(-0.270f, 0.320f, 0.365f), new Vector3(0.250f, 0.475f, 0.045f), matBody);
            CreateBox("FrontLowerRight",  vis, new Vector3( 0.520f, 0.320f, 0.365f), new Vector3(0.330f, 0.475f, 0.045f), matBody);

            // Crisp dark panel seam lines + upper-right brushed-silver "IBM 1403" badge
            CreateBox("SeamHorizontal", vis, new Vector3(0.145f, 0.562f, 0.389f), new Vector3(1.080f, 0.006f, 0.004f), p.MatteBlack);
            CreateBox("SeamVerticalL",  vis, new Vector3(-0.398f, 0.565f, 0.389f), new Vector3(0.006f, 0.960f, 0.004f), p.MatteBlack);
            CreateQuad("ModelBadge1403", vis, new Vector3(0.56f, 0.985f, 0.390f), new Vector3(0f, 180f, 0f), new Vector3(0.14f, 0.028f, 1f), p.Badge1403);

            // 3. Center Recessed Lower Paper Input Alcove framed in Brushed Aluminum (1403-detail.jpg!)
            //    Holds the kraft cardboard fanfold box + continuous greenbar paper feeding up into the print throat!
            CreateBox("AlcoveBackWall", vis, new Vector3(0.105f, 0.315f, 0.10f), new Vector3(0.49f, 0.46f, 0.02f), p.MatteBlack);
            CreateBox("AlcoveFloor",    vis, new Vector3(0.105f, 0.095f, 0.24f), new Vector3(0.49f, 0.02f, 0.28f), p.MatteBlack);
            CreateBox("AlcoveFrameTop", vis, new Vector3(0.105f, 0.550f, 0.378f), new Vector3(0.51f, 0.022f, 0.032f), p.Aluminum);
            CreateBox("AlcoveFrameBot", vis, new Vector3(0.105f, 0.095f, 0.378f), new Vector3(0.51f, 0.022f, 0.032f), p.Aluminum);
            CreateBox("AlcoveFrameL",   vis, new Vector3(-0.140f, 0.322f, 0.378f), new Vector3(0.022f, 0.470f, 0.032f), p.Aluminum);
            CreateBox("AlcoveFrameR",   vis, new Vector3( 0.350f, 0.322f, 0.378f), new Vector3(0.022f, 0.470f, 0.032f), p.Aluminum);

            // Cardboard fanfold supply carton sitting inside alcove + continuous greenbar sheet rising into throat
            CreateBox("PaperCartonBox", vis, new Vector3(0.105f, 0.175f, 0.25f), new Vector3(0.41f, 0.14f, 0.26f), matCarton);
            var feedWeb = CreateBox("AlcovePaperWeb", vis, new Vector3(0.105f, 0.385f, 0.22f), new Vector3(0.36f, 0.32f, 0.008f), p.Greenbar);
            feedWeb.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);

            // Thin brushed-aluminum beltline trim between charcoal lower body and white acoustic canopy
            CreateBox("BeltlineTrim", vis, new Vector3(0f, 1.055f, 0f), new Vector3(1.44f, 0.014f, 0.78f), p.Aluminum);

            // 4. Full-Width Off-White Motorized Acoustic Hood Canopy (y = 1.06..1.35m, matching 1403-detail2.jpg)
            CreateBox("CanopyLeftSection",  vis, new Vector3(-0.495f, 1.205f, 0f),     new Vector3(0.44f, 0.285f, 0.76f), matCanopy);
            CreateBox("CanopyRightSection", vis, new Vector3( 0.495f, 1.205f, 0f),     new Vector3(0.44f, 0.285f, 0.76f), matCanopy);
            CreateBox("CanopyRearBridge",   vis, new Vector3( 0.000f, 1.205f, -0.22f), new Vector3(0.56f, 0.285f, 0.32f), matCanopy);
            CreateBox("CanopyTopRoof",      vis, new Vector3( 0.000f, 1.345f, -0.02f), new Vector3(1.43f, 0.018f, 0.74f), matCanopy);

            // 5. Center Brushed-Aluminum Framed Acoustic Viewing Window + Internal 1416 Print-Train & Live GreenbarStack
            CreateBox("CarriageInteriorWell", vis, new Vector3(0f, 1.195f, 0.06f), new Vector3(0.56f, 0.25f, 0.44f), p.MatteBlack);
            CreateCylinder("UpperTractorShaft", vis, new Vector3(0f, 1.275f, 0.14f), new Vector3(0f, 0f, 90f), new Vector3(0.022f, 0.26f, 0.022f), p.Aluminum);
            CreateCylinder("LowerTractorShaft", vis, new Vector3(0f, 1.145f, 0.18f), new Vector3(0f, 0f, 90f), new Vector3(0.026f, 0.26f, 0.026f), p.Aluminum);
            CreateBox("PrintTrainCartridge1416", vis, new Vector3(0f, 1.195f, 0.22f), new Vector3(0.50f, 0.044f, 0.036f), p.SteelFrame);

            // Live animated GreenbarStack curving cleanly behind the viewing window
            var greenbarSheet = CreateBox("GreenbarStack", vis, new Vector3(0f, 1.220f, 0.12f), new Vector3(0.44f, 0.22f, 0.014f), p.Greenbar);
            greenbarSheet.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);

            // Aluminum window frame + clear smoked acrylic acoustic glass
            CreateBox("WinFrameL", vis, new Vector3(-0.275f, 1.205f, 0.376f), new Vector3(0.018f, 0.275f, 0.020f), p.Aluminum);
            CreateBox("WinFrameR", vis, new Vector3( 0.275f, 1.205f, 0.376f), new Vector3(0.018f, 0.275f, 0.020f), p.Aluminum);
            CreateBox("WinFrameTop", vis, new Vector3(0f, 1.338f, 0.376f), new Vector3(0.568f, 0.018f, 0.020f), p.Aluminum);
            CreateBox("WinFrameBot", vis, new Vector3(0f, 1.072f, 0.376f), new Vector3(0.568f, 0.018f, 0.020f), p.Aluminum);
            CreateBox("ClearWindowFront", vis, new Vector3(0f, 1.205f, 0.368f), new Vector3(0.54f, 0.255f, 0.010f), p.ClearAcrylic);

            // 6. Recessed 4x4 Backlit Operator Control Panel in Upper-Left of White Acoustic Canopy (1403-detail.jpg!)
            //    Left 2 cols: Status & Error Indicator Lenses (Ready/Not Ready, Print/Sync Check, Form/End-of-Forms, Cover Open)
            //    Right 2 cols: Pushbuttons (Check Reset, Space, Carriage Restore, Cover Open/Close, Green START, Red STOP)
            var panelPivot = new GameObject("OperatorPanel1403N1").transform;
            panelPivot.SetParent(vis, false);
            panelPivot.localPosition = new Vector3(-0.525f, 1.210f, 0.378f);
            panelPivot.localRotation = Quaternion.Euler(-8f, 0f, 0f);

            CreateBox("PanelBezel1403", panelPivot, Vector3.zero, new Vector3(0.285f, 0.235f, 0.014f), p.PebbleGrey);
            CreateBox("PanelPlate1403", panelPivot, new Vector3(0f, 0f, 0.008f), new Vector3(0.268f, 0.218f, 0.006f), p.Aluminum);

            // 4x4 Grid of Large Square Backlit Lenses & Pushbuttons (cols 0..3 left-to-right, rows 0..3 top-to-bottom)
            for (int row = 0; row < 4; row++)
            {
                float py = 0.070f - row * 0.048f;
                for (int k = 0; k < 4; k++)
                {
                    float px = -0.090f + k * 0.060f;
                    Material lensMat;
                    string lensName = $"N1Key_{row}_{k}";

                    if (k <= 1)
                    {
                        // Left 2 columns: Backlit Status & Fault Indicator Lenses
                        if (row == 0 && k == 0)
                        {
                            lensName = "ReadyLed";    // Top-left READY lens — driven live by Printer1403Unit
                            lensMat = p.Led;
                        }
                        else if (row == 0 && k == 1)
                        {
                            lensName = "NotReadyLed"; // Top-right NOT READY lens — driven live by Printer1403Unit
                            lensMat = p.Led;
                        }
                        else
                        {
                            lensMat = matLensDim;
                        }
                    }
                    else
                    {
                        // Right 2 columns: Operator Manual Control Pushbuttons
                        if (row == 3 && k == 2)
                        {
                            lensName = "StartButton1403"; // Green START (emissive-capable backlit pushbutton)
                            lensMat = p.Led;
                        }
                        else if (row == 3 && k == 3)
                        {
                            lensName = "StopButton1403";  // Red STOP (emissive-capable backlit pushbutton)
                            lensMat = p.Led;
                        }
                        else if (row == 2 && k == 3)
                        {
                            lensName = "CoverButton1403"; // Red/Amber Motorized Cover Switch
                            lensMat = matBtnRed;
                        }
                        else
                        {
                            lensMat = matBtnBlue;         // Blue CHECK RESET / SPACE / CARRIAGE RESTORE / NPRO
                        }
                    }

                    var keyGo = CreateBox(lensName, panelPivot, new Vector3(px, py, 0.015f), new Vector3(0.048f, 0.038f, 0.012f), lensMat);
                    if (lensName == "ReadyLed" && unit != null)
                        unit.ReadyLedRenderer = keyGo.GetComponent<Renderer>();
                }
            }

            var hi = CreateBox("HighlightBar", vis, new Vector3(0f, 1.358f, 0.375f), new Vector3(1.40f, 0.018f, 0.016f), p.Aluminum);
            if (unit != null) unit.HighlightIndicator = hi.GetComponent<Renderer>();

            var col = vis.parent != null ? vis.parent.GetComponent<BoxCollider>() : null;
            if (col != null)
            {
                col.center = new Vector3(0f, 0.68f, 0f);
                col.size = new Vector3(1.48f, 1.38f, 0.86f);
            }
        }

        // =====================================================================
        // 1b. IBM 3211 HIGH-SPEED LINE PRINTER + ATTACHED IBM 3811 CONTROL UNIT
        //     (2,000 LPM S/370 era: IBM Classic Blue front doors, off-white side
        //     panels & motorized acoustic top hood, black-bezel 4x4 backlit
        //     operator panel, center viewing window, aluminum-framed lower paper
        //     alcove with cascading greenbar web, and flush-mounted 3811 control
        //     unit on the right)
        // =====================================================================
        public static void Populate3211PrinterVisuals(
            Printer1403Unit unit,
            Transform vis,
            in DeviceMaterialPalette p)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            var marker = new GameObject("IBM3211_3811_v1");
            marker.transform.SetParent(vis, false);

            Material matPlinth = p.MatteBlack != null ? p.MatteBlack : p.Charcoal;
            Material matBodyBlue = p.IbmBlue;
            Material matSideWhite = p.OffWhite;
            Material matHood = p.OffWhite;
            Material matBtnBlue = p.ButtonBlue != null ? p.ButtonBlue : p.IbmBlue;
            Material matBtnRed = p.ButtonRed != null ? p.ButtonRed : p.Charcoal;
            Material matLensDim = p.PebbleGrey;

            // 1. Continuous Recessed Matte-Black Plinth beneath both 3211 & 3811 (total width = 1.88m)
            CreateBox("Plinth3211_3811", vis, new Vector3(0f, 0.042f, -0.01f), new Vector3(1.82f, 0.084f, 0.68f), matPlinth);

            // 2. IBM 3211 Printer Lower Cabinet (Left section: x = -0.94..+0.38, center = -0.28, y = 0.08..1.04m)
            CreateBox("Body3211Rear", vis, new Vector3(-0.28f, 0.56f, -0.14f), new Vector3(1.30f, 0.96f, 0.48f), p.PebbleGrey);
            CreateBox("Body3211LeftWhite", vis, new Vector3(-0.935f, 0.56f, 0.0f), new Vector3(0.022f, 0.96f, 0.74f), matSideWhite);
            CreateBox("Body3211LeftTrim", vis, new Vector3(-0.922f, 0.56f, 0.365f), new Vector3(0.014f, 0.96f, 0.024f), matPlinth);

            // Upper full-width IBM Blue front door (y = 0.64..1.04m) + horizontal seam
            CreateBox("Door3211UpperFront", vis, new Vector3(-0.28f, 0.84f, 0.368f), new Vector3(1.30f, 0.40f, 0.024f), matBodyBlue);
            CreateBox("Door3211HorizSeam", vis, new Vector3(-0.28f, 0.638f, 0.376f), new Vector3(1.30f, 0.008f, 0.012f), matPlinth);
            CreateBox("Badge3211Plate", vis, new Vector3(-0.78f, 0.985f, 0.382f), new Vector3(0.11f, 0.024f, 0.008f), p.Aluminum);

            // Lower IBM Blue doors flanking the center paper alcove (y = 0.08..0.634m)
            CreateBox("Door3211LowerLeft", vis, new Vector3(-0.73f, 0.357f, 0.368f), new Vector3(0.38f, 0.554f, 0.024f), matBodyBlue);
            CreateBox("Door3211LowerRight", vis, new Vector3(0.17f, 0.357f, 0.368f), new Vector3(0.38f, 0.554f, 0.024f), matBodyBlue);
            CreateBox("Deck3211Top", vis, new Vector3(-0.28f, 1.045f, 0.0f), new Vector3(1.32f, 0.020f, 0.76f), matPlinth);

            // 3. Center Recessed Aluminum-Framed Paper Stacker Alcove (x = -0.54..-0.02, center = -0.28, y = 0.08..0.63m)
            CreateBox("AlcoveBack3211", vis, new Vector3(-0.28f, 0.355f, 0.14f), new Vector3(0.50f, 0.53f, 0.02f), matPlinth);
            CreateBox("AlcoveSideL3211", vis, new Vector3(-0.53f, 0.355f, 0.25f), new Vector3(0.02f, 0.53f, 0.24f), matPlinth);
            CreateBox("AlcoveSideR3211", vis, new Vector3(-0.03f, 0.355f, 0.25f), new Vector3(0.02f, 0.53f, 0.24f), matPlinth);
            CreateBox("AlcoveFloor3211", vis, new Vector3(-0.28f, 0.095f, 0.25f), new Vector3(0.50f, 0.024f, 0.24f), p.Charcoal);
            CreateBox("AlcoveFrameTop3211", vis, new Vector3(-0.28f, 0.625f, 0.376f), new Vector3(0.54f, 0.020f, 0.018f), p.Aluminum);
            CreateBox("AlcoveFrameBot3211", vis, new Vector3(-0.28f, 0.090f, 0.376f), new Vector3(0.54f, 0.020f, 0.018f), p.Aluminum);
            CreateBox("AlcoveFrameL3211", vis, new Vector3(-0.54f, 0.357f, 0.376f), new Vector3(0.020f, 0.554f, 0.018f), p.Aluminum);
            CreateBox("AlcoveFrameR3211", vis, new Vector3(-0.02f, 0.357f, 0.376f), new Vector3(0.020f, 0.554f, 0.018f), p.Aluminum);

            // Cascading Greenbar Continuous Fanfold Paper inside Alcove
            CreateBox("GreenbarStack", vis, new Vector3(-0.32f, 0.140f, 0.26f), new Vector3(0.32f, 0.075f, 0.20f), p.Greenbar);
            var webCascade = CreateBox("GreenbarCascade3211", vis, new Vector3(-0.32f, 0.385f, 0.24f), new Vector3(0.31f, 0.44f, 0.008f), p.Greenbar);
            webCascade.transform.localRotation = Quaternion.Euler(-8f, 0f, 0f);

            // 4. Off-White Motorized Acoustic Top Hood on 3211 (y = 1.055..1.295m, x = -0.92..+0.36)
            CreateBox("Hood3211Rear", vis, new Vector3(-0.28f, 1.175f, -0.06f), new Vector3(1.28f, 0.235f, 0.60f), matHood);
            CreateBox("Hood3211LeftFront", vis, new Vector3(-0.74f, 1.175f, 0.28f), new Vector3(0.36f, 0.235f, 0.16f), matHood);
            CreateBox("Hood3211RightFront", vis, new Vector3(0.16f, 1.175f, 0.28f), new Vector3(0.40f, 0.235f, 0.16f), matHood);
            CreateBox("Hood3211TopCap", vis, new Vector3(-0.28f, 1.292f, 0.02f), new Vector3(1.28f, 0.020f, 0.69f), matHood);
            CreateBox("Hood3211IbmLogo", vis, new Vector3(0.285f, 1.255f, 0.364f), new Vector3(0.068f, 0.024f, 0.008f), matPlinth);

            // 5. Center Brushed-Aluminum-Framed Viewing Window in Acoustic Hood (x = -0.26)
            CreateBox("WindowWell3211", vis, new Vector3(-0.26f, 1.175f, 0.23f), new Vector3(0.50f, 0.20f, 0.22f), matPlinth);
            CreateBox("TractorBar3211", vis, new Vector3(-0.26f, 1.205f, 0.24f), new Vector3(0.44f, 0.028f, 0.028f), p.Aluminum);
            var hoodPaper = CreateBox("HoodGreenbar3211", vis, new Vector3(-0.30f, 1.160f, 0.26f), new Vector3(0.34f, 0.165f, 0.008f), p.Greenbar);
            hoodPaper.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
            CreateBox("WinFrameTop3211", vis, new Vector3(-0.26f, 1.278f, 0.358f), new Vector3(0.54f, 0.016f, 0.016f), p.Aluminum);
            CreateBox("WinFrameBot3211", vis, new Vector3(-0.26f, 1.070f, 0.358f), new Vector3(0.54f, 0.016f, 0.016f), p.Aluminum);
            CreateBox("WinFrameL3211", vis, new Vector3(-0.522f, 1.174f, 0.358f), new Vector3(0.016f, 0.220f, 0.016f), p.Aluminum);
            CreateBox("WinFrameR3211", vis, new Vector3(0.002f, 1.174f, 0.358f), new Vector3(0.016f, 0.220f, 0.016f), p.Aluminum);
            CreateBox("ClearWindow3211", vis, new Vector3(-0.26f, 1.174f, 0.356f), new Vector3(0.50f, 0.195f, 0.010f), p.ClearAcrylic);

            // 6. Recessed Matte-Black 4x4 Backlit Operator Panel on Left of Acoustic Hood (matches 3211-black-white.png)
            var panelPivot = new GameObject("OperatorPanel1403N1").transform;
            panelPivot.SetParent(vis, false);
            panelPivot.localPosition = new Vector3(-0.74f, 1.178f, 0.365f);
            panelPivot.localRotation = Quaternion.Euler(-8f, 0f, 0f);

            CreateBox("PanelBezel3211", panelPivot, Vector3.zero, new Vector3(0.245f, 0.210f, 0.014f), p.Aluminum);
            CreateBox("PanelPlate3211", panelPivot, new Vector3(0f, 0f, 0.008f), new Vector3(0.230f, 0.195f, 0.006f), matPlinth);

            for (int row = 0; row < 4; row++)
            {
                float py = 0.064f - row * 0.043f;
                for (int k = 0; k < 4; k++)
                {
                    float px = -0.078f + k * 0.052f;
                    Material lensMat;
                    string lensName = $"N1Key_{row}_{k}";

                    if (k <= 1)
                    {
                        if (row == 0 && k == 0) { lensName = "ReadyLed"; lensMat = p.Led; }
                        else if (row == 0 && k == 1) { lensName = "NotReadyLed"; lensMat = p.Led; }
                        else { lensMat = matLensDim; }
                    }
                    else
                    {
                        if (row == 3 && k == 2) { lensName = "StartButton1403"; lensMat = p.Led; }
                        else if (row == 3 && k == 3) { lensName = "StopButton1403"; lensMat = p.Led; }
                        else if (row == 2 && k == 3) { lensName = "CoverButton1403"; lensMat = matBtnRed; }
                        else { lensMat = matBtnBlue; }
                    }

                    var keyGo = CreateBox(lensName, panelPivot, new Vector3(px, py, 0.015f), new Vector3(0.040f, 0.032f, 0.012f), lensMat);
                    if (lensName == "ReadyLed" && unit != null)
                        unit.ReadyLedRenderer = keyGo.GetComponent<Renderer>();
                }
            }

            // 7. Attached IBM 3811 Printer Control Unit (Flush on Right: x = +0.38..+0.94, center = +0.66, y = 0.08..1.045m)
            CreateBox("Seam3211_3811", vis, new Vector3(0.376f, 0.56f, 0.0f), new Vector3(0.014f, 0.96f, 0.76f), matPlinth);
            CreateBox("Body3811Core", vis, new Vector3(0.66f, 0.56f, -0.01f), new Vector3(0.55f, 0.96f, 0.72f), p.PebbleGrey);
            CreateBox("Door3811Front", vis, new Vector3(0.66f, 0.56f, 0.368f), new Vector3(0.55f, 0.96f, 0.024f), matBodyBlue);
            CreateBox("Badge3811Plate", vis, new Vector3(0.47f, 0.985f, 0.382f), new Vector3(0.11f, 0.024f, 0.008f), p.Aluminum);
            CreateBox("Top3811Deck", vis, new Vector3(0.66f, 1.048f, 0.0f), new Vector3(0.56f, 0.024f, 0.76f), matSideWhite);
            CreateBox("Right3811White", vis, new Vector3(0.935f, 0.56f, 0.0f), new Vector3(0.022f, 0.96f, 0.74f), matSideWhite);

            var hi = CreateBox("HighlightBar", vis, new Vector3(-0.28f, 1.304f, 0.362f), new Vector3(1.26f, 0.018f, 0.016f), p.Aluminum);
            if (unit != null) unit.HighlightIndicator = hi.GetComponent<Renderer>();

            var col = vis.parent != null ? vis.parent.GetComponent<BoxCollider>() : null;
            if (col != null)
            {
                col.center = new Vector3(0f, 0.66f, 0f);
                col.size = new Vector3(1.92f, 1.34f, 0.84f);
            }
        }

        private static Material CreateCustomLit(Color color, float metallic, float smoothness, Color? emission = null)
        {
            var mat = new Material(ComputerRoom.Core.SafeShaderCache.LitShader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            }
            return mat;
        }

        // =====================================================================
        // 1c. IBM 3800 PRINTING SUBSYSTEM (Continuous-Form Laser Printer)
        //     Authentic 5-bay horizontal pearl-cream monolith with IBM Slate-Blue
        //     end panels, tilted left output stacker chute + fanfold paper stack,
        //     Bay 2 upper observation window & dual vertical lower viewing slits
        //     flanking the auxiliary mini-pod, Bay 4 large matte-black operator
        //     control panel, Bay 5 IBM 3800 badge, and right-end vertical power panel.
        // =====================================================================
        public static void Populate3800PrinterVisuals(
            Printer1403Unit unit,
            Transform vis,
            in DeviceMaterialPalette p)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            var marker = new GameObject("IBM3800_Laser_v1");
            marker.transform.SetParent(vis, false);

            Material matPlinth = p.MatteBlack != null ? p.MatteBlack : p.Charcoal;
            Material matCream = CreateCustomLit(new Color(0.91f, 0.90f, 0.86f), 0.05f, 0.42f);
            Material matCreamTrim = CreateCustomLit(new Color(0.84f, 0.83f, 0.79f), 0.05f, 0.36f);
            Material matEndBlue = CreateCustomLit(new Color(0.22f, 0.33f, 0.44f), 0.08f, 0.44f);
            Material matSmokedGlass = CreateCustomLit(new Color(0.06f, 0.08f, 0.11f), 0.12f, 0.85f);
            Material matBtnWhite = CreateCustomLit(new Color(0.92f, 0.92f, 0.90f), 0.02f, 0.35f);
            Material matBtnBlue = p.ButtonBlue != null ? p.ButtonBlue : p.IbmBlue;
            Material matBtnRed = p.ButtonRed != null ? p.ButtonRed : p.Charcoal;
            Material matAmberGlow = CreateCustomLit(new Color(0.98f, 0.68f, 0.16f), 0.05f, 0.5f, new Color(0.95f, 0.55f, 0.10f) * 1.4f);
            Material matGreenGlow = CreateCustomLit(new Color(0.18f, 0.88f, 0.36f), 0.05f, 0.5f, new Color(0.14f, 0.80f, 0.28f) * 1.3f);
            Material matBadge3800 = CreateCustomLit(Color.white, 0.65f, 0.68f);
            matBadge3800.mainTexture = ProceduralDeviceArt.GetModelBadgeTexture("3800");
            if (matBadge3800.HasProperty("_BaseMap")) matBadge3800.SetTexture("_BaseMap", matBadge3800.mainTexture);

            // 1. Continuous Recessed Matte-Black Plinth + Leveling Feet (width 3.06m, y = 0..0.075m)
            CreateBox("Plinth3800", vis, new Vector3(0f, 0.038f, 0f), new Vector3(3.04f, 0.076f, 0.76f), matPlinth);

            // 2. Main Internal Chassis Core + Top Cap + Rear Pearl-Cream Panels (width 3.10m, y = 0.075..1.38m, depth 0.86m)
            CreateBox("Core3800", vis, new Vector3(0f, 0.725f, -0.02f), new Vector3(3.08f, 1.30f, 0.80f), matCream);
            CreateBox("TopCap3800", vis, new Vector3(0f, 1.385f, 0f), new Vector3(3.10f, 0.032f, 0.86f), matCreamTrim);
            CreateBox("TopBevelFront3800", vis, new Vector3(0f, 1.375f, 0.422f), new Vector3(3.10f, 0.024f, 0.024f), matCream);
            CreateBox("RearPanel3800", vis, new Vector3(0f, 0.725f, -0.425f), new Vector3(3.08f, 1.29f, 0.020f), matCreamTrim);

            // 3. Signature IBM Slate-Blue End Panels (Left & Right, matching 3800 color.jpg)
            CreateBox("LeftEndBlue3800", vis, new Vector3(-1.552f, 0.725f, 0f), new Vector3(0.026f, 1.30f, 0.84f), matEndBlue);
            CreateBox("RightEndBlue3800", vis, new Vector3(1.552f, 0.725f, 0f), new Vector3(0.026f, 1.30f, 0.84f), matEndBlue);
            // Crisp dark trim frame around right blue end panel + recessed vertical power/breaker panel
            CreateBox("RightPowerWell3800", vis, new Vector3(1.564f, 1.03f, 0.02f), new Vector3(0.016f, 0.40f, 0.17f), matPlinth);
            CreateBox("RightPowerLedAmber", vis, new Vector3(1.574f, 0.90f, 0.05f), new Vector3(0.008f, 0.042f, 0.042f), matAmberGlow);
            CreateBox("RightPowerLedWhite", vis, new Vector3(1.574f, 0.90f, -0.01f), new Vector3(0.008f, 0.042f, 0.042f), matBtnWhite);
            CreateBox("RightPowerSwitch1", vis, new Vector3(1.574f, 1.12f, 0.02f), new Vector3(0.008f, 0.032f, 0.075f), p.Charcoal);
            CreateBox("RightPowerSwitch2", vis, new Vector3(1.574f, 1.04f, 0.02f), new Vector3(0.008f, 0.032f, 0.075f), p.Charcoal);

            // 4. Five Front Modular Bays (z = +0.422) with crisp dark vertical seam channels
            // Bay boundaries: -1.54 | -1.00 | -0.24 | +0.34 | +0.94 | +1.54
            float[] seamXs = { -1.00f, -0.24f, 0.34f, 0.94f };
            for (int i = 0; i < seamXs.Length; i++)
            {
                CreateBox($"FrontSeam3800_{i}", vis, new Vector3(seamXs[i], 0.725f, 0.426f), new Vector3(0.012f, 1.30f, 0.016f), matPlinth);
                CreateBox($"TopSeam3800_{i}", vis, new Vector3(seamXs[i], 1.402f, 0f), new Vector3(0.012f, 0.006f, 0.86f), matPlinth);
            }

            // --- BAY 1 (x = -1.54..-1.00, center -1.27): Output Stacker Cabinet ---
            CreateBox("Bay1Upper3800", vis, new Vector3(-1.27f, 1.075f, 0.418f), new Vector3(0.525f, 0.58f, 0.024f), matCream);
            CreateBox("Bay1Lower3800", vis, new Vector3(-1.27f, 0.425f, 0.418f), new Vector3(0.525f, 0.68f, 0.024f), matCream);
            CreateBox("Bay1WaistSeam", vis, new Vector3(-1.27f, 0.775f, 0.426f), new Vector3(0.530f, 0.012f, 0.014f), matPlinth);
            CreateBox("Bay1Latch", vis, new Vector3(-1.04f, 0.72f, 0.432f), new Vector3(0.022f, 0.022f, 0.008f), p.Aluminum);

            // Left-End Tilted Continuous-Form Output Stacker Tray + Animated Paper Stack (matches IBM_3800.jpg)
            var trayPivot = new GameObject("OutputStackerTray3800").transform;
            trayPivot.SetParent(vis, false);
            trayPivot.localPosition = new Vector3(-1.56f, 0.48f, 0.02f);
            trayPivot.localRotation = Quaternion.Euler(0f, 0f, 22f);
            CreateBox("TrayDeck3800", trayPivot, new Vector3(-0.22f, 0f, 0f), new Vector3(0.46f, 0.036f, 0.46f), matPlinth);
            CreateBox("TraySideF3800", trayPivot, new Vector3(-0.22f, 0.045f, 0.225f), new Vector3(0.46f, 0.075f, 0.016f), matPlinth);
            CreateBox("TraySideB3800", trayPivot, new Vector3(-0.22f, 0.045f, -0.225f), new Vector3(0.46f, 0.075f, 0.016f), matPlinth);
            CreateBox("TrayEndStop3800", trayPivot, new Vector3(-0.44f, 0.055f, 0f), new Vector3(0.018f, 0.095f, 0.46f), matPlinth);
            // Continuous fanfold white laser bond paper stack resting on tilted tray (animated by Printer1403Unit)
            Material matLaserPaper = CreateCustomLit(new Color(0.95f, 0.95f, 0.94f), 0.02f, 0.18f);
            CreateBox("GreenbarStack", trayPivot, new Vector3(-0.14f, 0.088f, 0f), new Vector3(0.24f, 0.135f, 0.36f), matLaserPaper);

            // --- BAY 2 (x = -1.00..-0.24, center -0.62): Print Engine Hood + Dual Vertical Glass Slits ---
            // Upper Clamshell Hood with recessed dark observation window
            CreateBox("Bay2Hood3800", vis, new Vector3(-0.62f, 1.075f, 0.418f), new Vector3(0.745f, 0.58f, 0.024f), matCream);
            CreateBox("Bay2UpperWinFrame", vis, new Vector3(-0.76f, 1.11f, 0.425f), new Vector3(0.165f, 0.275f, 0.016f), matCreamTrim);
            CreateBox("Bay2UpperWinGlass", vis, new Vector3(-0.76f, 1.11f, 0.431f), new Vector3(0.140f, 0.250f, 0.010f), matSmokedGlass);
            CreateBox("Bay2WaistSeam", vis, new Vector3(-0.62f, 0.775f, 0.426f), new Vector3(0.750f, 0.012f, 0.014f), matPlinth);

            // Lower Split Doors with two tall narrow vertical viewing slits + center auxiliary control strip
            CreateBox("Bay2LowerLeft", vis, new Vector3(-0.82f, 0.425f, 0.418f), new Vector3(0.32f, 0.68f, 0.024f), matCream);
            CreateBox("Bay2LowerRight", vis, new Vector3(-0.42f, 0.425f, 0.418f), new Vector3(0.32f, 0.68f, 0.024f), matCream);
            CreateBox("Bay2LowerCenter", vis, new Vector3(-0.62f, 0.425f, 0.418f), new Vector3(0.095f, 0.68f, 0.024f), matCream);
            CreateBox("Bay2CenterSeamL", vis, new Vector3(-0.672f, 0.425f, 0.425f), new Vector3(0.008f, 0.68f, 0.014f), matPlinth);
            CreateBox("Bay2CenterSeamR", vis, new Vector3(-0.568f, 0.425f, 0.425f), new Vector3(0.008f, 0.68f, 0.014f), matPlinth);
            // Two tall vertical smoked-glass viewing slits
            CreateBox("Bay2SlitGlassL", vis, new Vector3(-0.80f, 0.43f, 0.430f), new Vector3(0.105f, 0.56f, 0.012f), matSmokedGlass);
            CreateBox("Bay2SlitGlassR", vis, new Vector3(-0.44f, 0.43f, 0.430f), new Vector3(0.105f, 0.56f, 0.012f), matSmokedGlass);
            // Small recessed black auxiliary control pod between the two slits (matches IBM_3800.jpg)
            CreateBox("Bay2MiniPod", vis, new Vector3(-0.62f, 0.675f, 0.429f), new Vector3(0.072f, 0.135f, 0.012f), matPlinth);
            CreateBox("Bay2MiniPodRed", vis, new Vector3(-0.605f, 0.635f, 0.437f), new Vector3(0.022f, 0.022f, 0.008f), matBtnRed);
            CreateBox("Bay2MiniPodLed", vis, new Vector3(-0.635f, 0.705f, 0.437f), new Vector3(0.018f, 0.018f, 0.008f), matGreenGlow);

            // --- BAY 3 (x = -0.24..+0.34, center +0.05): Fuser / Paper-Path Bay ---
            CreateBox("Bay3Upper3800", vis, new Vector3(0.05f, 1.075f, 0.418f), new Vector3(0.565f, 0.58f, 0.024f), matCream);
            CreateBox("Bay3Lower3800", vis, new Vector3(0.05f, 0.425f, 0.418f), new Vector3(0.565f, 0.68f, 0.024f), matCream);
            CreateBox("Bay3WaistSeam", vis, new Vector3(0.05f, 0.775f, 0.426f), new Vector3(0.570f, 0.012f, 0.014f), matPlinth);

            // --- BAY 4 (x = +0.34..+0.94, center +0.64): Full-Height Operator Control Panel Bay ---
            CreateBox("Bay4Door3800", vis, new Vector3(0.64f, 0.725f, 0.418f), new Vector3(0.585f, 1.29f, 0.024f), matCream);
            CreateBox("Bay4Latch", vis, new Vector3(0.39f, 0.72f, 0.432f), new Vector3(0.022f, 0.022f, 0.008f), p.Aluminum);

            // Iconic Large Recessed Matte-Black IBM 3800 Operator Control Panel
            var panelPivot = new GameObject("OperatorPanel1403N1").transform;
            panelPivot.SetParent(vis, false);
            panelPivot.localPosition = new Vector3(0.58f, 1.085f, 0.431f);
            panelPivot.localRotation = Quaternion.identity;

            CreateBox("PanelFrame3800", panelPivot, Vector3.zero, new Vector3(0.365f, 0.325f, 0.012f), matPlinth);
            // Upper status annunciator strips + numeric readout bar
            CreateBox("PanelDisplayStrip3800", panelPivot, new Vector3(0f, 0.105f, 0.008f), new Vector3(0.31f, 0.055f, 0.006f), p.Charcoal);
            CreateBox("PanelReadoutAmber3800", panelPivot, new Vector3(0.08f, 0.105f, 0.012f), new Vector3(0.095f, 0.026f, 0.004f), matAmberGlow);

            // 3x4 backlit status & pushbutton matrix (wired to ReadyLed, NotReadyLed, StartButton1403, StopButton1403)
            for (int row = 0; row < 3; row++)
            {
                float py = 0.025f - row * 0.056f;
                for (int colIdx = 0; colIdx < 4; colIdx++)
                {
                    float px = -0.110f + colIdx * 0.072f;
                    string keyName = $"Key3800_{row}_{colIdx}";
                    Material keyMat = matBtnWhite;

                    if (row == 0 && colIdx == 0) { keyName = "ReadyLed"; keyMat = p.Led; }
                    else if (row == 0 && colIdx == 1) { keyName = "NotReadyLed"; keyMat = p.Led; }
                    else if (row == 2 && colIdx == 0) { keyName = "StartButton1403"; keyMat = p.Led; }
                    else if (row == 2 && colIdx == 1) { keyName = "StopButton1403"; keyMat = p.Led; }
                    else if (row == 2 && colIdx == 3) { keyMat = matBtnRed; }
                    else if (colIdx >= 2) { keyMat = matBtnBlue; }

                    var keyGo = CreateBox(keyName, panelPivot, new Vector3(px, py, 0.010f), new Vector3(0.048f, 0.036f, 0.010f), keyMat);
                    if (keyName == "ReadyLed" && unit != null)
                        unit.ReadyLedRenderer = keyGo.GetComponent<Renderer>();
                }
            }

            // --- BAY 5 (x = +0.94..+1.54, center +1.24): Full-Height Logic/Power Bay + IBM 3800 Badge ---
            CreateBox("Bay5Door3800", vis, new Vector3(1.24f, 0.725f, 0.418f), new Vector3(0.585f, 1.29f, 0.024f), matCream);
            CreateBox("Bay5Latch", vis, new Vector3(0.99f, 0.72f, 0.432f), new Vector3(0.022f, 0.022f, 0.008f), p.Aluminum);
            CreateQuad("ModelBadge3800", vis, new Vector3(1.37f, 1.30f, 0.433f), new Vector3(0f, 180f, 0f), new Vector3(0.16f, 0.034f, 1f), matBadge3800);

            var hi = CreateBox("HighlightBar", vis, new Vector3(0f, 1.406f, 0.420f), new Vector3(3.04f, 0.016f, 0.018f), p.Aluminum);
            if (unit != null) unit.HighlightIndicator = hi.GetComponent<Renderer>();

            var col = vis.parent != null ? vis.parent.GetComponent<BoxCollider>() : null;
            if (col != null)
            {
                col.center = new Vector3(-0.14f, 0.70f, 0f);
                col.size = new Vector3(3.52f, 1.42f, 0.92f);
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

            // Right-Center Angled Operator Pushbutton Console + Sloped Right Nose (unit-scale pivot!)
            CreateBox("UpperRightBay", vis, new Vector3(0.34f, 0.96f, 0.12f), new Vector3(0.50f, 0.35f, 0.34f), p.PebbleGrey);
            var bezel = new GameObject("AngledControlBezelPivot").transform;
            bezel.SetParent(vis, false);
            bezel.localPosition = new Vector3(0.22f, 1.055f, 0.295f);
            bezel.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            CreateBox("AngledControlBezel", bezel, Vector3.zero, new Vector3(0.32f, 0.17f, 0.035f), p.Charcoal);
            CreateQuad("OperatorPanel3525", bezel, new Vector3(0f, 0f, 0.019f), new Vector3(0f, 180f, 0f), new Vector3(0.295f, 0.15f, 1f), p.Ctrl3525);
            CreateBox("PunchReadyLed", bezel, new Vector3(-0.11f, 0.045f, 0.021f), new Vector3(0.032f, 0.018f, 0.008f), p.Led);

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
        // 3b. IBM 3540 DISKETTE INPUT/OUTPUT UNIT (Classic IBM S/370 Blue lower
        //     cabinet with upper-right IBM 3540 badge, flat pearl-white right
        //     work counter with 8-inch floppy sleeves, and raised left drive
        //     housing with recessed input hopper, 2x4 colorful IBM key matrix,
        //     diskette orientation diagram, and right recessed output stacker)
        // =====================================================================
        public static void Populate3540DisketteVisuals(
            Diskette3540Unit unit,
            Transform vis,
            in DeviceMaterialPalette p)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            var marker = new GameObject("IBM3540_Diskette_v1");
            marker.transform.SetParent(vis, false);

            Material matCream   = CreateCustomLit(new Color(0.90f, 0.89f, 0.85f), 0.04f, 0.34f);
            Material matWell    = CreateCustomLit(new Color(0.64f, 0.66f, 0.67f), 0.25f, 0.40f);
            Material matPlinth  = p.MatteBlack != null ? p.MatteBlack : p.Charcoal;
            Material matFloppy  = CreateCustomLit(new Color(0.10f, 0.10f, 0.11f), 0.08f, 0.28f);
            Material matSleeve  = CreateCustomLit(new Color(0.92f, 0.90f, 0.84f), 0.02f, 0.22f);

            Material matKeyYel  = CreateCustomLit(new Color(0.88f, 0.82f, 0.24f), 0.05f, 0.45f);
            Material matKeyWht  = CreateCustomLit(new Color(0.84f, 0.85f, 0.86f), 0.05f, 0.42f);
            Material matKeyBlu  = p.ButtonBlue != null ? p.ButtonBlue : CreateCustomLit(new Color(0.18f, 0.50f, 0.82f), 0.05f, 0.45f);
            Material matKeyRed  = p.ButtonRed != null ? p.ButtonRed : CreateCustomLit(new Color(0.76f, 0.18f, 0.18f), 0.05f, 0.45f);
            Material matKeyGrn  = p.ButtonGreen != null ? p.ButtonGreen : CreateCustomLit(new Color(0.18f, 0.62f, 0.36f), 0.05f, 0.45f);

            var badgeTex = ProceduralDeviceArt.GetModelBadgeTexture("3540");
            Material matBadge3540 = CreateCustomLit(Color.white, 0.15f, 0.40f);
            if (badgeTex != null)
            {
                if (matBadge3540.HasProperty("_BaseMap")) matBadge3540.SetTexture("_BaseMap", badgeTex);
                matBadge3540.mainTexture = badgeTex;
            }

            var diagTex = ProceduralDeviceArt.Get3540DisketteDiagramTexture();
            Material matDiagram = CreateCustomLit(Color.white, 0.05f, 0.25f);
            if (diagTex != null)
            {
                if (matDiagram.HasProperty("_BaseMap")) matDiagram.SetTexture("_BaseMap", diagTex);
                matDiagram.mainTexture = diagTex;
            }

            // Recessed matte-black plinth + 4 leveling casters
            CreateBox("Plinth3540", vis, new Vector3(0f, 0.045f, 0f), new Vector3(1.14f, 0.09f, 0.68f), matPlinth);
            CreateCylinder("CasterFL", vis, new Vector3(-0.48f, 0.030f,  0.28f), new Vector3(0f, 0f, 90f), new Vector3(0.060f, 0.018f, 0.060f), p.Aluminum);
            CreateCylinder("CasterFR", vis, new Vector3( 0.48f, 0.030f,  0.28f), new Vector3(0f, 0f, 90f), new Vector3(0.060f, 0.018f, 0.060f), p.Aluminum);
            CreateCylinder("CasterBL", vis, new Vector3(-0.48f, 0.030f, -0.28f), new Vector3(0f, 0f, 90f), new Vector3(0.060f, 0.018f, 0.060f), p.Aluminum);
            CreateCylinder("CasterBR", vis, new Vector3( 0.48f, 0.030f, -0.28f), new Vector3(0f, 0f, 90f), new Vector3(0.060f, 0.018f, 0.060f), p.Aluminum);

            // Lower IBM S/370 Blue Cabinet (1.22m wide x 0.65m tall x 0.76m deep)
            CreateBox("LowerCabinet3540", vis, new Vector3(0f, 0.415f, 0f), new Vector3(1.22f, 0.65f, 0.76f), p.IbmBlue);
            CreateBox("TopTrimGap3540", vis, new Vector3(0f, 0.742f, 0f), new Vector3(1.21f, 0.012f, 0.75f), matPlinth);
            CreateQuad("ModelBadge3540", vis, new Vector3(0.47f, 0.675f, 0.383f), new Vector3(0f, 180f, 0f), new Vector3(0.145f, 0.030f, 1f), matBadge3540);

            // Right Half: Flat Pearl-White Countertop Work Surface (y = 0.748..0.780m) + 8-inch diskette stack
            CreateBox("RightCounter3540", vis, new Vector3(0.312f, 0.764f, 0.005f), new Vector3(0.595f, 0.032f, 0.765f), matCream);
            for (int d = 0; d < 3; d++)
            {
                float dy = 0.784f + d * 0.007f;
                float yaw = (d == 1) ? 4f : (d == 2 ? -3f : 0f);
                var sleeve = CreateBox($"CounterFloppySleeve_{d}", vis, new Vector3(0.38f, dy, 0.08f), new Vector3(0.21f, 0.005f, 0.21f), matSleeve);
                sleeve.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                var jacket = CreateBox($"CounterFloppyJacket_{d}", vis, new Vector3(0.38f, dy + 0.001f, 0.095f), new Vector3(0.195f, 0.004f, 0.195f), matFloppy);
                jacket.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }

            // Left Half: Raised Pearl-White Drive Housing (x = -0.615..-0.01, y = 0.748..1.045m)
            // Solid lower sub-deck forms the base below both recessed wells
            CreateBox("LeftBaseDeck3540", vis, new Vector3(-0.312f, 0.805f, 0f), new Vector3(0.605f, 0.115f, 0.755f), matCream);
            // Perimeter & divider walls forming the recessed Input Hopper (left) & Output Stacker (right)
            CreateBox("LeftWallFront3540", vis, new Vector3(-0.312f, 0.952f,  0.278f), new Vector3(0.605f, 0.185f, 0.198f), matCream);
            CreateBox("LeftWallRear3540",  vis, new Vector3(-0.312f, 0.952f, -0.305f), new Vector3(0.605f, 0.185f, 0.145f), matCream);
            CreateBox("LeftWallOuter3540", vis, new Vector3(-0.578f, 0.952f, -0.025f), new Vector3(0.074f, 0.185f, 0.415f), matCream);
            CreateBox("LeftWallMid3540",   vis, new Vector3(-0.272f, 0.952f, -0.025f), new Vector3(0.068f, 0.185f, 0.415f), matCream);
            CreateBox("LeftWallInner3540", vis, new Vector3(-0.038f, 0.952f, -0.025f), new Vector3(0.056f, 0.185f, 0.415f), matCream);
            // Front filler deck in front of the shorter Output Stacker pocket
            CreateBox("StackerFrontDeck3540", vis, new Vector3(-0.152f, 0.952f, 0.100f), new Vector3(0.175f, 0.185f, 0.165f), matCream);

            // --- Left Recessed Input Hopper Well (x = -0.54..-0.305, z = -0.23..+0.18) ---
            CreateBox("HopperFloor3540", vis, new Vector3(-0.422f, 0.866f, -0.025f), new Vector3(0.235f, 0.014f, 0.405f), matWell);
            CreateBox("HopperBackWall3540", vis, new Vector3(-0.422f, 0.940f, -0.108f), new Vector3(0.232f, 0.145f, 0.014f), matWell);
            CreateCylinder("HopperGuideBar3540", vis, new Vector3(-0.422f, 0.895f, 0.135f), new Vector3(0f, 0f, 90f), new Vector3(0.012f, 0.115f, 0.012f), p.Aluminum);

            // 8-inch diskette orientation diagram placard on inner back wall
            CreateQuad("DisketteDiagram3540", vis, new Vector3(-0.422f, 0.948f, -0.098f), new Vector3(0f, 180f, 0f), new Vector3(0.082f, 0.092f, 1f), matDiagram);

            // Matte-black operator pushbutton strip at back-top of the hopper well (2 rows x 4 IBM backlit keys)
            var panelPivot = new GameObject("OperatorPanel3540").transform;
            panelPivot.SetParent(vis, false);
            panelPivot.localPosition = new Vector3(-0.422f, 1.032f, -0.168f);
            panelPivot.localRotation = Quaternion.identity;
            CreateBox("PanelBezel3540", panelPivot, Vector3.zero, new Vector3(0.232f, 0.020f, 0.125f), matPlinth);

            // Row 0 (back): Yellow, White, Green (ReadyLed), Blue
            // Row 1 (front): Grey, Blue, Green (BusyLed), Red (StopLed)
            Material[,] keyMats =
            {
                { matKeyYel, matKeyWht, p.Led, matKeyBlu },
                { p.PebbleGrey, matKeyBlu, p.Led, matKeyRed }
            };
            for (int r = 0; r < 2; r++)
            {
                float kz = (r == 0) ? -0.026f : 0.024f;
                for (int c = 0; c < 4; c++)
                {
                    float kx = -0.068f + c * 0.045f;
                    string kName = $"Key3540_{r}_{c}";
                    if (r == 0 && c == 2) kName = "ReadyLed";
                    else if (r == 1 && c == 2) kName = "BusyLed";
                    else if (r == 1 && c == 3) kName = "StopLed";

                    var kGo = CreateBox(kName, panelPivot, new Vector3(kx, 0.014f, kz), new Vector3(0.034f, 0.012f, 0.032f), keyMats[r, c]);
                    if (kName == "ReadyLed" && unit != null)
                        unit.ReadyLedRenderer = kGo.GetComponent<Renderer>();
                }
            }

            // Mounted 8-inch black floppy diskette seated in the input hopper (toggled/animated by Diskette3540Unit)
            var mountedDisk = new GameObject("MountedDiskette3540").transform;
            mountedDisk.SetParent(vis, false);
            mountedDisk.localPosition = new Vector3(-0.422f, 0.905f, 0.035f);
            mountedDisk.localRotation = Quaternion.Euler(14f, 0f, 0f);
            CreateBox("FloppyJacket3540", mountedDisk, Vector3.zero, new Vector3(0.203f, 0.006f, 0.203f), matFloppy);
            CreateBox("FloppyLabel3540", mountedDisk, new Vector3(0f, 0.004f, 0.062f), new Vector3(0.140f, 0.002f, 0.045f), matSleeve);
            CreateCylinder("FloppyHub3540", mountedDisk, new Vector3(0f, 0.004f, 0f), Vector3.zero, new Vector3(0.042f, 0.002f, 0.042f), p.Aluminum);

            // --- Right Recessed Output Stacker Pocket (x = -0.238..-0.066, z = -0.232..+0.018) ---
            CreateBox("StackerFloor3540", vis, new Vector3(-0.152f, 0.935f, -0.107f), new Vector3(0.175f, 0.016f, 0.245f), matWell);
            for (int rib = 0; rib < 3; rib++)
                CreateBox($"StackerRib3540_{rib}", vis, new Vector3(-0.152f, 0.946f, -0.175f + rib * 0.068f), new Vector3(0.168f, 0.006f, 0.010f), p.Aluminum);

            var hi = CreateBox("HighlightBar", vis, new Vector3(0f, 0.748f, 0.386f), new Vector3(1.20f, 0.018f, 0.014f), p.Led);
            if (unit != null) unit.HighlightIndicator = hi.GetComponent<Renderer>();

            var col = vis.parent != null ? vis.parent.GetComponent<BoxCollider>() : null;
            if (col != null)
            {
                col.center = new Vector3(0f, 0.54f, 0f);
                col.size = new Vector3(1.28f, 1.08f, 0.82f);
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

            // Workstation Desk & Steel Frame Legs (omitted when docked onto an attached S/370 Formica counter)
            if (unit == null || !unit.DockedOnS370Counter)
            {
                CreateBox("DeskTop", vis, new Vector3(0f, 0.74f, 0f), new Vector3(1.25f, 0.048f, 0.76f), p.Desk, keepCollider: true);
                CreateBox("LegLeft", vis, new Vector3(-0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal, keepCollider: true);
                CreateBox("LegRight", vis, new Vector3(0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal, keepCollider: true);
                CreateBox("ModestyPanel", vis, new Vector3(0f, 0.54f, -0.30f), new Vector3(1.10f, 0.34f, 0.025f), p.Charcoal);
            }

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
        // 4b. IBM 3279 COLOR DISPLAY STATION (Authentic 1979 3279: full-width
        //     matte-black front faceplate on chunky off-white cabinet, left
        //     red power rocker + 3 red LEDs, right 3 IBM-blue switches + twin
        //     rotary knobs, sloped white 3279 beam-spring keyboard w/ dark
        //     header bar and green/red side keys)
        // =====================================================================
        public static void Populate3279TerminalVisuals(
            Terminal3279Unit unit,
            Transform vis,
            in DeviceMaterialPalette p)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            var marker = new GameObject("IBM3279_Authentic_v1");
            marker.transform.SetParent(vis, false);

            if (unit == null || !unit.DockedOnS370Counter)
            {
                CreateBox("DeskTop", vis, new Vector3(0f, 0.74f, 0f), new Vector3(1.25f, 0.048f, 0.76f), p.Desk, keepCollider: true);
                CreateBox("LegLeft", vis, new Vector3(-0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal, keepCollider: true);
                CreateBox("LegRight", vis, new Vector3(0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal, keepCollider: true);
                CreateBox("ModestyPanel", vis, new Vector3(0f, 0.54f, -0.30f), new Vector3(1.10f, 0.34f, 0.025f), p.Charcoal);
            }

            Build3279MonitorAndKeyboard(vis, p, "CrtScreen", out var screenRenderer, out var highlightRenderer);
            if (unit != null)
            {
                unit.ScreenRenderer = screenRenderer;
                unit.HighlightIndicator = highlightRenderer;
            }

            BuildOperatorChair(vis, new Vector3(0f, 0f, 0.66f), p.Charcoal, p.OffWhite);

            var col = vis.parent != null ? vis.parent.GetComponent<BoxCollider>() : null;
            if (col != null)
            {
                col.center = new Vector3(0f, 0.68f, 0f);
                col.size = new Vector3(1.30f, 1.38f, 0.84f);
            }
        }

        // =====================================================================
        // 4c. IBM 3472 INFOWINDOW DISPLAY STATION (Sleek tapered off-white CRT
        //     with taupe-grey inner bezel, circular tilt-swivel pedestal on the
        //     slim grey 3472 logic base w/ side louvers & rear BNC/DB-25 ports,
        //     and iconic IBM Model M 122-key battleship keyboard)
        // =====================================================================
        public static void Populate3472InfoWindowVisuals(
            Terminal3279Unit unit,
            Transform vis,
            in DeviceMaterialPalette p)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            var marker = new GameObject("IBM3472_InfoWindow_v1");
            marker.transform.SetParent(vis, false);

            if (unit == null || !unit.DockedOnS370Counter)
            {
                CreateBox("DeskTop", vis, new Vector3(0f, 0.74f, 0f), new Vector3(1.25f, 0.048f, 0.76f), p.Desk, keepCollider: true);
                CreateBox("LegLeft", vis, new Vector3(-0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal, keepCollider: true);
                CreateBox("LegRight", vis, new Vector3(0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal, keepCollider: true);
                CreateBox("ModestyPanel", vis, new Vector3(0f, 0.54f, -0.30f), new Vector3(1.10f, 0.34f, 0.025f), p.Charcoal);
            }

            Build3472MonitorAndKeyboard(vis, p, "CrtScreen", out var screenRenderer, out var highlightRenderer);
            if (unit != null)
            {
                unit.ScreenRenderer = screenRenderer;
                unit.HighlightIndicator = highlightRenderer;
            }

            BuildOperatorChair(vis, new Vector3(0f, 0f, 0.66f), p.Charcoal, p.OffWhite);

            var col = vis.parent != null ? vis.parent.GetComponent<BoxCollider>() : null;
            if (col != null)
            {
                col.center = new Vector3(0f, 0.68f, 0f);
                col.size = new Vector3(1.30f, 1.38f, 0.84f);
            }
        }

        private static void Build3279MonitorAndKeyboard(
            Transform vis, in DeviceMaterialPalette p, string screenObjectName,
            out Renderer screenRenderer, out Renderer highlightRenderer)
        {
            Material matRedSwitch = p.ButtonRed != null ? p.ButtonRed : p.Led;
            Material matBlueKey = p.ButtonBlue != null ? p.ButtonBlue : p.IbmBlue;
            Material matGreenKey = p.ButtonGreen != null ? p.ButtonGreen : p.Led;

            // Low flat off-white pedestal base with center front recessed notch (matching ibm3279-side.jpg)
            CreateBox("Base3279Body", vis, new Vector3(0f, 0.806f, -0.08f), new Vector3(0.42f, 0.082f, 0.38f), p.OffWhite);
            CreateBox("Base3279Notch", vis, new Vector3(0f, 0.806f, 0.112f), new Vector3(0.085f, 0.044f, 0.012f), p.MatteBlack);

            // Chunky off-white CRT cabinet with side service seam & upper-rear louver vents
            float crtCy = 1.075f;
            CreateRoundedExtrusion("Crt3279RearBody", vis, new Vector3(0f, crtCy, -0.10f), 0.575f, 0.435f, 0.38f, 0.036f, p.OffWhite);
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBox($"SideSeam_{side}", vis, new Vector3(side * 0.289f, crtCy - 0.04f, -0.09f), new Vector3(0.005f, 0.005f, 0.36f), p.Charcoal);
                for (int v = 0; v < 8; v++)
                    CreateBox($"SideVent_{side}_{v}", vis, new Vector3(side * 0.289f, crtCy + 0.155f, -0.23f + v * 0.018f), new Vector3(0.005f, 0.048f, 0.006f), p.PebbleGrey);
            }

            // Iconic Full-Width Matte-Black Front Faceplate (matching ibm3279-front.jpg)
            CreateRoundedExtrusion("Faceplate3279Black", vis, new Vector3(0f, crtCy, 0.105f), 0.570f, 0.425f, 0.052f, 0.034f, p.MatteBlack);
            CreateBox("IbmTopBadge3279", vis, new Vector3(0f, crtCy + 0.178f, 0.133f), new Vector3(0.056f, 0.018f, 0.005f), p.Aluminum);
            CreateBox("ModelPlate3279Bot", vis, new Vector3(0f, crtCy - 0.176f, 0.133f), new Vector3(0.044f, 0.022f, 0.005f), p.Aluminum);

            // Far-left glowing red power rocker switch + 3 red status/convergence LEDs
            CreateBox("PowerRocker3279Bezel", vis, new Vector3(-0.235f, crtCy - 0.115f, 0.133f), new Vector3(0.022f, 0.046f, 0.008f), p.Charcoal);
            CreateBox("PowerRocker3279Red",   vis, new Vector3(-0.235f, crtCy - 0.115f, 0.138f), new Vector3(0.016f, 0.036f, 0.010f), matRedSwitch);
            for (int i = 0; i < 3; i++)
                CreateBox($"StatusRedLed_{i}", vis, new Vector3(-0.242f, crtCy + 0.145f - i * 0.018f, 0.133f), new Vector3(0.010f, 0.008f, 0.006f), matRedSwitch);

            // Far-right column of 3 IBM-blue switches + twin lower-right rotary brightness/contrast knobs
            for (int i = 0; i < 3; i++)
                CreateBox($"BlueSwitch3279_{i}", vis, new Vector3(0.238f, crtCy + 0.135f - i * 0.032f, 0.134f), new Vector3(0.018f, 0.016f, 0.010f), matBlueKey);
            CreateCylinder("BrightnessKnob3279", vis, new Vector3(0.236f, crtCy - 0.088f, 0.140f), new Vector3(90f, 0f, 0f), new Vector3(0.022f, 0.014f, 0.022f), p.Charcoal);
            CreateCylinder("ContrastKnob3279",   vis, new Vector3(0.236f, crtCy - 0.136f, 0.140f), new Vector3(90f, 0f, 0f), new Vector3(0.022f, 0.014f, 0.022f), p.Charcoal);

            // Live CrtScreen / ConsoleScreen centered inside the matte-black faceplate
            var screenGo = CreateBox(screenObjectName, vis, new Vector3(0f, crtCy + 0.004f, 0.134f), new Vector3(0.390f, 0.282f, 0.008f), p.Screen3279);
            screenRenderer = screenGo.GetComponent<Renderer>();

            var hi = CreateBox("PowerLed", vis, new Vector3(-0.242f, crtCy + 0.145f, 0.136f), new Vector3(0.012f, 0.010f, 0.006f), p.Led);
            highlightRenderer = hi.GetComponent<Renderer>();

            // Heavy sloped off-white 3279 beam-spring keyboard with dark upper header, detailed keycap deck & green/red side keys
            var kbRoot = new GameObject("Keyboard3279_Detailed").transform;
            kbRoot.SetParent(vis, false);
            kbRoot.localPosition = new Vector3(0f, 0.774f, 0.235f);
            kbRoot.localRotation = Quaternion.Euler(9f, 0f, 0f);

            CreateBox("KbBase3279", kbRoot, new Vector3(0f, 0.014f, 0f), new Vector3(0.54f, 0.036f, 0.23f), p.OffWhite);
            CreateBox("KbHeaderBar", kbRoot, new Vector3(0f, 0.038f, -0.082f), new Vector3(0.48f, 0.016f, 0.044f), p.MatteBlack);
            CreateBox("KbIbmBadge", kbRoot, new Vector3(-0.195f, 0.047f, -0.082f), new Vector3(0.046f, 0.004f, 0.018f), p.Aluminum);
            CreateBox("KbTopBlue1", kbRoot, new Vector3(0.155f, 0.048f, -0.082f), new Vector3(0.022f, 0.008f, 0.020f), matBlueKey);
            CreateBox("KbTopBlue2", kbRoot, new Vector3(0.190f, 0.048f, -0.082f), new Vector3(0.022f, 0.008f, 0.020f), matBlueKey);
            CreateBox("KbKeyWell",  kbRoot, new Vector3(0f, 0.032f, 0.004f), new Vector3(0.46f, 0.008f, 0.118f), p.MatteBlack);

            // High-res textured QWERTY keycap deck + sculpted 3D individual side key clusters
            var alphaDeck = CreateBox("KbdKeycapDeck", kbRoot, new Vector3(-0.012f, 0.039f, 0.004f), new Vector3(0.305f, 0.010f, 0.104f), p.KeyboardTop);
            _ = alphaDeck;
            for (int r = 0; r < 4; r++)
            {
                float kz = -0.034f + r * 0.023f;
                CreateBox($"KbLeftKeyA_{r}", kbRoot, new Vector3(-0.206f, 0.041f, kz), new Vector3(0.018f, 0.011f, 0.018f), p.Charcoal);
                CreateBox($"KbLeftKeyB_{r}", kbRoot, new Vector3(-0.184f, 0.041f, kz), new Vector3(0.018f, 0.011f, 0.018f), p.Charcoal);
                CreateBox($"KbRightKeyA_{r}", kbRoot, new Vector3(0.174f, 0.041f, kz), new Vector3(0.018f, 0.011f, 0.018f), r == 0 ? matGreenKey : p.Charcoal);
                CreateBox($"KbRightKeyB_{r}", kbRoot, new Vector3(0.196f, 0.041f, kz), new Vector3(0.018f, 0.011f, 0.018f), r == 0 ? matRedSwitch : p.Charcoal);
                CreateBox($"KbRightKeyC_{r}", kbRoot, new Vector3(0.218f, 0.041f, kz), new Vector3(0.018f, 0.011f, 0.018f), p.Charcoal);
            }
        }

        private static void Build3472MonitorAndKeyboard(
            Transform vis, in DeviceMaterialPalette p, string screenObjectName,
            out Renderer screenRenderer, out Renderer highlightRenderer)
        {
            // Use compiled scene palette assets directly (never unsaved in-memory materials)
            Material matTaupe = p.PebbleGrey;
            Material matLogicBase = p.PebbleGrey;
            Material matBlueBtn = p.ButtonBlue != null ? p.ButtonBlue : p.IbmBlue;

            // Slim flat taupe-grey IBM 3472 logic base on the desk (with side louvers + rear BNC coax & DB-25 port)
            CreateBox("LogicBase3472", vis, new Vector3(0f, 0.790f, -0.10f), new Vector3(0.38f, 0.052f, 0.35f), matLogicBase);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int v = 0; v < 10; v++)
                    CreateBox($"BaseVent_{side}_{v}", vis, new Vector3(side * 0.191f, 0.790f, -0.23f + v * 0.020f), new Vector3(0.004f, 0.032f, 0.006f), p.Charcoal);
            }
            // Rear BNC coax connector & DB-25 port (matching 3472-base-from-rear.jpg)
            CreateCylinder("RearBncCoax", vis, new Vector3(-0.075f, 0.790f, -0.285f), new Vector3(90f, 0f, 0f), new Vector3(0.018f, 0.022f, 0.018f), p.Aluminum);
            CreateBox("RearDb25Port", vis, new Vector3(0.020f, 0.790f, -0.278f), new Vector3(0.068f, 0.020f, 0.010f), p.Charcoal);

            // Circular taupe tilt-swivel pedestal sitting atop the logic base (matching 3472-monitor.jpg)
            CreateCylinder("SwivelDisc3472", vis, new Vector3(0f, 0.828f, -0.09f), Vector3.zero, new Vector3(0.30f, 0.014f, 0.30f), matTaupe);
            CreateBox("SwivelNeck3472", vis, new Vector3(0f, 0.862f, -0.09f), new Vector3(0.22f, 0.056f, 0.20f), p.OffWhite);
            // Iconic small blue power button on lower-right lip
            CreateBox("PowerBtn3472Blue", vis, new Vector3(0.125f, 0.858f, 0.062f), new Vector3(0.016f, 0.012f, 0.016f), matBlueBtn);

            // Sleek tapered off-white InfoWindow CRT housing with rear louver strips & recessed taupe bezel
            float crtCy = 1.078f;
            CreateRoundedExtrusion("Crt3472RearTaper", vis, new Vector3(0f, crtCy, -0.20f), 0.37f, 0.29f, 0.18f, 0.026f, p.OffWhite);
            CreateRoundedExtrusion("Crt3472MainShell", vis, new Vector3(0f, crtCy, -0.03f), 0.49f, 0.39f, 0.24f, 0.030f, p.OffWhite);
            // Taupe-grey recessed front bezel frame (matching 3472-front.jpg & 3472-monitor.jpg)
            CreateRoundedExtrusion("Bezel3472Taupe", vis, new Vector3(0f, crtCy, 0.095f), 0.455f, 0.355f, 0.036f, 0.024f, matTaupe);
            CreateBox("InfoWindowBadge", vis, new Vector3(-0.155f, crtCy + 0.152f, 0.115f), new Vector3(0.072f, 0.018f, 0.005f), matBlueBtn);

            // Live CrtScreen / ConsoleScreen seated cleanly proud of the taupe bezel
            var screenGo = CreateBox(screenObjectName, vis, new Vector3(0f, crtCy - 0.004f, 0.118f), new Vector3(0.375f, 0.272f, 0.008f), p.Screen3279);
            screenRenderer = screenGo.GetComponent<Renderer>();

            var hi = CreateBox("PowerLed", vis, new Vector3(0.185f, crtCy - 0.156f, 0.116f), new Vector3(0.018f, 0.008f, 0.006f), p.Led);
            highlightRenderer = hi.GetComponent<Renderer>();

            // Iconic IBM Model M 122-key "Battleship" Keyboard with high-res photorealistic top plate (matching infowindow-kb-close.jpg)
            var kbRoot = new GameObject("KeyboardModelM122").transform;
            kbRoot.SetParent(vis, false);
            kbRoot.localPosition = new Vector3(0f, 0.774f, 0.228f);
            kbRoot.localRotation = Quaternion.Euler(9f, 0f, 0f);

            // Sculpted wedge body (slightly thicker at the rear for authentic Model M profile) + dark bottom bezel
            CreateBox("ModelMBaseFoot", kbRoot, new Vector3(0f, 0.004f, -0.004f), new Vector3(0.545f, 0.008f, 0.220f), p.Charcoal);
            CreateBox("ModelMCase",     kbRoot, new Vector3(0f, 0.018f,  0f),     new Vector3(0.560f, 0.026f, 0.236f), p.OffWhite);
            CreateBox("ModelMRearStep", kbRoot, new Vector3(0f, 0.026f, -0.088f), new Vector3(0.556f, 0.014f, 0.056f), p.OffWhite);

            // Razor-sharp photorealistic 122-key Model M top deck (PF1-24, left 10-key, QWERTY, cross arrows, numpad & oval IBM badge)
            Material matModelM = GetModelM122KeyboardMaterial(p);
            CreateQuad("KbdKeycapDeck", kbRoot, new Vector3(0f, 0.0335f, 0.002f), new Vector3(90f, 180f, 0f), new Vector3(0.548f, 0.228f, 1f), matModelM);

            // Coiled dark-grey cable exiting rear-right of keyboard toward logic base
            CreateCylinder("ModelMCable", kbRoot, new Vector3(0.18f, 0.016f, -0.145f), new Vector3(90f, 22f, 0f), new Vector3(0.012f, 0.055f, 0.012f), p.Charcoal);
        }

        /// <summary>
        /// Sculpted IBM System Operator Console (0009): uses the classy authentic IBM 3279
        /// (in System/370 mode) or IBM 3472 InfoWindow (in Modern IBM Z mode) on the wider
        /// 0009 operator desk (preserving space for coffee mug, Green Card, and logbook).
        /// </summary>
        public static void PopulateOperatorConsoleVisuals(
            OperatorConsoleUnit unit,
            Transform vis,
            in DeviceMaterialPalette p,
            bool useModern3472 = false)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            var marker = new GameObject(useModern3472 ? "Console0009_3472_v2" : "Console0009_3279_S370Counter_v3");
            marker.transform.SetParent(vis, false);

            // In IBM Z mode, 0009 sits on its own standalone operator desk.
            // In System/370 mode, 0009 sits directly on the cream Formica counter attached to the S/370 CPU.
            if (useModern3472)
            {
                CreateBox("DeskTop", vis, new Vector3(0f, 0.74f, 0f), new Vector3(1.35f, 0.06f, 0.80f), p.Desk, keepCollider: true);
                CreateBox("LegLeft", vis, new Vector3(-0.60f, 0.36f, 0f), new Vector3(0.08f, 0.72f, 0.72f), p.Charcoal, keepCollider: true);
                CreateBox("LegRight", vis, new Vector3(0.60f, 0.36f, 0f), new Vector3(0.08f, 0.72f, 0.72f), p.Charcoal, keepCollider: true);
                CreateBox("ModestyPanel", vis, new Vector3(0f, 0.54f, -0.32f), new Vector3(1.16f, 0.34f, 0.025f), p.Charcoal);
            }

            Renderer screenRenderer;
            Renderer highlightRenderer;
            if (useModern3472)
                Build3472MonitorAndKeyboard(vis, p, "ConsoleScreen", out screenRenderer, out highlightRenderer);
            else
                Build3279MonitorAndKeyboard(vis, p, "ConsoleScreen", out screenRenderer, out highlightRenderer);

            if (unit != null)
            {
                unit.ScreenRenderer = screenRenderer;
                unit.HighlightIndicator = highlightRenderer;
            }

            BuildOperatorChair(vis, new Vector3(0f, 0f, 0.68f), p.Charcoal, p.OffWhite);

            var col = vis.parent != null ? vis.parent.GetComponent<BoxCollider>() : null;
            if (col != null)
            {
                col.center = new Vector3(0f, 0.68f, 0f);
                col.size = new Vector3(1.38f, 1.38f, 0.85f);
            }
        }

        // =====================================================================
        // 5. IBM 3287 TABLETOP CLUSTER PRINTER (Authentic IBM 3287 Model 1/2:
        //    blocky off-white chassis, recessed sloped black front control panel
        //    with orange power rocker, dark-red LED status window, twin rows of
        //    IBM blue square pushbuttons & thumbwheels, right ribbed platen knob,
        //    ivory tractor arms, chrome rods, sprockets, anti-static tinsel bar,
        //    chrome wire paper-catcher basket & continuous perforated fanfold)
        // =====================================================================
        public static void Populate3287PrinterVisuals(
            Printer1403Unit unit,
            Transform vis,
            in DeviceMaterialPalette p)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            // Version marker so runtime auto-upgrade replaces any older 3287 prefab geometry
            var v3Marker = new GameObject("IBM3287_Authentic_v3");
            v3Marker.transform.SetParent(vis, false);

            // Use 100% compiled palette asset materials (never unsaved in-memory Materials -> zero magenta in prefabs or builds!)
            Material matIvoryArm = p.ManilaCard != null ? p.ManilaCard : p.OffWhite;
            Material matOrangeSwitch = p.ButtonRed != null ? p.ButtonRed : p.Led;
            Material matRedWindow = p.MatteBlack != null ? p.MatteBlack : p.Charcoal;
            Material matPaper = p.Greenbar != null ? p.Greenbar : p.OffWhite;
            Material matTinsel = p.Aluminum != null ? p.Aluminum : p.SteelFrame;

            // Compact Printer Workstation Stand (0.94m wide x 0.68m deep, matching 3279 terminal desks)
            CreateBox("StandTop", vis, new Vector3(0f, 0.74f, 0f), new Vector3(0.94f, 0.045f, 0.68f), p.Desk, keepCollider: true);
            CreateBox("StandLegL", vis, new Vector3(-0.42f, 0.36f, 0f), new Vector3(0.05f, 0.72f, 0.60f), p.Charcoal, keepCollider: true);
            CreateBox("StandLegR", vis, new Vector3(0.42f, 0.36f, 0f), new Vector3(0.05f, 0.72f, 0.60f), p.Charcoal, keepCollider: true);
            CreateBox("LowerPaperShelf", vis, new Vector3(0f, 0.22f, -0.02f), new Vector3(0.80f, 0.028f, 0.46f), p.SteelFrame);
            CreateBox("FanfoldSupplyBox", vis, new Vector3(0f, 0.31f, -0.02f), new Vector3(0.44f, 0.14f, 0.32f), matPaper);

            // Rubber feet & dark lower sub-frame plinth (y = 0.763..0.782m)
            CreateBox("ChassisSubFrame", vis, new Vector3(0f, 0.774f, 0.0f), new Vector3(0.64f, 0.022f, 0.46f), p.Charcoal);

            // Main Blocky Off-White IBM 3287 Enclosure (0.68m W x 0.22m H x 0.50m D, y = 0.78..1.00m)
            // Lower full-width front skirt below recessed control panel
            CreateBox("ChassisFrontSkirt", vis, new Vector3(0f, 0.818f, 0.195f), new Vector3(0.68f, 0.072f, 0.11f), p.OffWhite);
            // Thick squared left & right front cheek pillars flanking the recessed black control panel
            CreateBox("ChassisLeftPillar",  vis, new Vector3(-0.295f, 0.892f, 0.0f), new Vector3(0.090f, 0.215f, 0.50f), p.OffWhite);
            CreateBox("ChassisRightPillar", vis, new Vector3( 0.295f, 0.892f, 0.0f), new Vector3(0.090f, 0.215f, 0.50f), p.OffWhite);
            // Upper front bridge above control panel & rear chassis body behind platen well
            CreateBox("ChassisFrontBridge", vis, new Vector3(0f, 0.968f, 0.190f), new Vector3(0.50f, 0.062f, 0.12f), p.OffWhite);
            CreateBox("ChassisRearBody",    vis, new Vector3(0f, 0.892f, -0.145f), new Vector3(0.50f, 0.215f, 0.21f), p.OffWhite);
            CreateBox("ChassisMidFloor",    vis, new Vector3(0f, 0.825f, 0.045f), new Vector3(0.50f, 0.080f, 0.22f), p.Charcoal);

            // Rear side cooling louver slots (both left & right sides near the back, matching ibm3287.jpg)
            for (int side = -1; side <= 1; side += 2)
            {
                for (int s = 0; s < 9; s++)
                {
                    float lz = -0.22f + s * 0.017f;
                    CreateBox($"SideLouver_{side}_{s}", vis, new Vector3(side * 0.342f, 0.935f, lz), new Vector3(0.006f, 0.088f, 0.007f), p.Charcoal);
                }
            }

            // Right-side large ribbed charcoal platen hand-knob + recessed cover release slot
            CreateCylinder("PlatenKnobAxle", vis, new Vector3(0.354f, 0.925f, -0.025f), new Vector3(0f, 0f, 90f), new Vector3(0.022f, 0.024f, 0.022f), p.Aluminum);
            CreateCylinder("PlatenKnobCore", vis, new Vector3(0.376f, 0.925f, -0.025f), new Vector3(0f, 0f, 90f), new Vector3(0.072f, 0.026f, 0.072f), p.Charcoal);
            for (int r = 0; r < 10; r++)
            {
                float ang = r * 36f * Mathf.Deg2Rad;
                float ry = Mathf.Sin(ang) * 0.036f;
                float rz = Mathf.Cos(ang) * 0.036f;
                CreateBox($"KnobRib_{r}", vis, new Vector3(0.376f, 0.925f + ry, -0.025f + rz), new Vector3(0.046f, 0.006f, 0.006f), p.MatteBlack);
            }
            CreateBox("RightSideLatchSlot", vis, new Vector3(0.342f, 0.865f, 0.115f), new Vector3(0.008f, 0.016f, 0.034f), p.Charcoal);

            // Square brushed-silver "IBM 3287" badge on the front-right shoulder top
            CreateQuad("ModelBadge3287", vis, new Vector3(0.285f, 1.002f, 0.165f), new Vector3(90f, 180f, 0f), new Vector3(0.056f, 0.044f, 1f), p.Badge3287);

            // Recessed Sloped Matte-Black Front Operator Control Panel (angled cleanly toward operator)
            var panelPivot = new GameObject("ControlPanel3287Pivot").transform;
            panelPivot.SetParent(vis, false);
            panelPivot.localPosition = new Vector3(0f, 0.896f, 0.214f);
            panelPivot.localRotation = Quaternion.Euler(-16f, 0f, 0f);

            CreateBox("ControlPanelBacking", panelPivot, Vector3.zero, new Vector3(0.50f, 0.094f, 0.014f), p.MatteBlack);

            // Far-left orange power rocker switch
            CreateBox("PowerRockerBezel",  panelPivot, new Vector3(-0.228f, 0.006f, 0.009f), new Vector3(0.020f, 0.032f, 0.008f), p.Charcoal);
            CreateBox("PowerRockerSwitch", panelPivot, new Vector3(-0.228f, 0.006f, 0.014f), new Vector3(0.013f, 0.024f, 0.010f), matOrangeSwitch);

            // Dark ruby-red translucent status window with prominent live ONLINE/READY LED indicator
            CreateBox("StatusLedWindow", panelPivot, new Vector3(-0.148f, 0.006f, 0.009f), new Vector3(0.118f, 0.068f, 0.006f), matRedWindow);
            var readyLed = CreateBox("ReadyLed", panelPivot, new Vector3(-0.184f, 0.024f, 0.015f), new Vector3(0.028f, 0.014f, 0.006f), p.Led);
            if (unit != null) unit.ReadyLedRenderer = readyLed.GetComponent<Renderer>();
            CreateBox("StatusLed2", panelPivot, new Vector3(-0.144f, 0.024f, 0.014f), new Vector3(0.016f, 0.010f, 0.004f), matOrangeSwitch);

            // Two crisp rows of sculpted 3D IBM-blue square pushbuttons (6 upper + 6 lower + 3 right function keys)
            for (int k = 0; k < 6; k++)
            {
                float bx = -0.056f + k * 0.026f;
                CreateBox($"BlueKeyTop_{k}", panelPivot, new Vector3(bx,  0.010f, 0.013f), new Vector3(0.018f, 0.016f, 0.012f), p.ButtonBlue);
                CreateBox($"BlueKeyBot_{k}", panelPivot, new Vector3(bx, -0.016f, 0.013f), new Vector3(0.018f, 0.016f, 0.012f), p.ButtonBlue);
            }
            // Right-side function keys (Form Feed, Line Space, Test)
            CreateBox("BlueKeyFn1", panelPivot, new Vector3(0.118f,  0.006f, 0.013f), new Vector3(0.019f, 0.016f, 0.012f), p.ButtonBlue);
            CreateBox("BlueKeyFn2", panelPivot, new Vector3(0.118f, -0.018f, 0.013f), new Vector3(0.019f, 0.016f, 0.012f), p.ButtonBlue);
            CreateBox("BlueKeyFn3", panelPivot, new Vector3(0.156f,  0.004f, 0.013f), new Vector3(0.019f, 0.016f, 0.012f), p.ButtonBlue);

            // Two recessed rotary thumbwheel switches on far right of control panel
            for (int w = 0; w < 2; w++)
            {
                float wx = 0.204f + w * 0.022f;
                CreateBox($"ThumbwheelFrame_{w}", panelPivot, new Vector3(wx, -0.014f, 0.010f), new Vector3(0.018f, 0.032f, 0.008f), p.Charcoal);
                CreateBox($"ThumbwheelDigit_{w}", panelPivot, new Vector3(wx, -0.014f, 0.015f), new Vector3(0.009f, 0.014f, 0.004f), p.OffWhite);
            }

            // Internal Platen Well: rubber platen roller, polished chrome carriage shaft & industrial 7-wire dot-matrix printhead
            CreateBox("PlatenWell", vis, new Vector3(0f, 0.915f, 0.045f), new Vector3(0.49f, 0.095f, 0.19f), p.MatteBlack);
            CreateCylinder("PlatenRoller", vis, new Vector3(0f, 0.940f, -0.005f), new Vector3(0f, 0f, 90f), new Vector3(0.044f, 0.235f, 0.044f), p.Charcoal);
            CreateCylinder("CarriageShaft", vis, new Vector3(0f, 0.952f, 0.068f), new Vector3(0f, 0f, 90f), new Vector3(0.018f, 0.24f, 0.018f), p.Aluminum);

            // Sculpted industrial IBM 3287 ballistic 7-wire printhead (animated bidirectionally by Printer1403Unit!)
            var headRoot = new GameObject("DotMatrixPrintHead").transform;
            headRoot.SetParent(vis, false);
            headRoot.localPosition = new Vector3(0f, 0.962f, 0.056f);
            CreateBox("HeadChassis", headRoot, Vector3.zero, new Vector3(0.064f, 0.044f, 0.058f), p.Charcoal);
            CreateBox("HeadFinTop",  headRoot, new Vector3(0f, 0.024f, 0.004f), new Vector3(0.054f, 0.010f, 0.048f), p.Aluminum);
            CreateBox("HeadNose",    headRoot, new Vector3(0f, -0.004f, -0.034f), new Vector3(0.024f, 0.026f, 0.016f), p.SteelFrame);

            // Clear low acrylic tear-bar / acoustic shield across front of platen well
            CreateBox("PlatenAcousticShield", vis, new Vector3(0f, 0.978f, 0.088f), new Vector3(0.485f, 0.012f, 0.072f), p.ClearAcrylic);

            // Twin Cream/Ivory Tractor-Feed Side Arms rising from left & right of platen well
            for (int side = -1; side <= 1; side += 2)
            {
                float ax = side * 0.250f;
                CreateBox($"TractorArmBase_{side}", vis, new Vector3(ax, 1.032f, 0.005f), new Vector3(0.054f, 0.082f, 0.21f), matIvoryArm);
                CreateBox($"TractorArmCap_{side}",  vis, new Vector3(ax, 1.078f, -0.010f), new Vector3(0.048f, 0.026f, 0.18f), matIvoryArm);
            }

            // Dual Horizontal Chrome Tractor Guide Rods + Rear Pinch Roller Shaft with 4 Rubber Wheels
            CreateCylinder("TractorRodFront", vis, new Vector3(0f, 1.045f,  0.045f), new Vector3(0f, 0f, 90f), new Vector3(0.013f, 0.24f, 0.013f), p.Aluminum);
            CreateCylinder("TractorRodRear",  vis, new Vector3(0f, 1.072f, -0.015f), new Vector3(0f, 0f, 90f), new Vector3(0.012f, 0.24f, 0.012f), p.Aluminum);
            CreateCylinder("PinchRollerRod",  vis, new Vector3(0f, 1.105f, -0.095f), new Vector3(0f, 0f, 90f), new Vector3(0.010f, 0.24f, 0.010f), p.Aluminum);
            for (int w = 0; w < 4; w++)
            {
                float wx = -0.15f + w * 0.10f;
                CreateCylinder($"PinchWheel_{w}", vis, new Vector3(wx, 1.105f, -0.095f), new Vector3(0f, 0f, 90f), new Vector3(0.032f, 0.008f, 0.032f), p.MatteBlack);
            }

            // Left & Right Adjustable Tractor-Feed Sprocket Clamps gripping the paper edges
            for (int side = -1; side <= 1; side += 2)
            {
                float tx = side * 0.145f;
                CreateBox($"TractorClamp_{side}", vis, new Vector3(tx, 1.056f, 0.028f), new Vector3(0.030f, 0.078f, 0.076f), p.Charcoal);
                CreateBox($"TractorLatch_{side}", vis, new Vector3(tx + side * 0.014f, 1.072f, 0.056f), new Vector3(0.012f, 0.044f, 0.022f), p.Aluminum);
            }

            // Shimmery Anti-Static Tinsel Bar stretched across the tractor paper exit (iconic 3287 detail!)
            CreateCylinder("AntiStaticTinselBar", vis, new Vector3(0f, 1.148f, -0.068f), new Vector3(0f, 0f, 90f), new Vector3(0.018f, 0.235f, 0.018f), matTinsel);

            // Arching Chrome-Wire Paper-Catcher Basket over the top rear of the 3287
            for (int wire = 0; wire < 7; wire++)
            {
                float wx = -0.21f + wire * 0.070f;
                var rail = CreateCylinder($"WireRackRail_{wire}", vis, new Vector3(wx, 1.192f, -0.115f), new Vector3(72f, 0f, 0f), new Vector3(0.0045f, 0.165f, 0.0045f), p.Aluminum);
                var leg  = CreateCylinder($"WireRackLeg_{wire}",  vis, new Vector3(wx, 1.115f, -0.245f), new Vector3(-16f, 0f, 0f), new Vector3(0.0045f, 0.095f, 0.0045f), p.Aluminum);
                _ = rail;
                _ = leg;
            }
            CreateCylinder("WireRackCrossFront", vis, new Vector3(0f, 1.238f,  0.032f), new Vector3(0f, 0f, 90f), new Vector3(0.0055f, 0.22f, 0.0055f), p.Aluminum);
            CreateCylinder("WireRackCrossMid",   vis, new Vector3(0f, 1.202f, -0.095f), new Vector3(0f, 0f, 90f), new Vector3(0.0055f, 0.22f, 0.0055f), p.Aluminum);
            CreateCylinder("WireRackCrossRear",  vis, new Vector3(0f, 1.160f, -0.235f), new Vector3(0f, 0f, 90f), new Vector3(0.0055f, 0.22f, 0.0055f), p.Aluminum);

            // Continuous Tractor-Feed White Paper Sheet ("GreenbarStack" — animated by Printer1403Unit!)
            var paperRoot = new GameObject("GreenbarStack").transform;
            paperRoot.SetParent(vis, false);
            paperRoot.localPosition = new Vector3(0f, 1.075f, 0.005f);

            // Vertical greenbar paper sheet rising from platen through the tractor sprockets
            var sheetRise = CreateBox("PaperRise", paperRoot, new Vector3(0f, 0.025f, 0.015f), new Vector3(0.285f, 0.22f, 0.004f), matPaper);
            sheetRise.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            // Draped top greenbar paper arching over the chrome wire basket toward the back
            var sheetDrape = CreateBox("PaperDrape", paperRoot, new Vector3(0f, 0.140f, -0.105f), new Vector3(0.285f, 0.004f, 0.26f), matPaper);
            sheetDrape.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
            // Subtle tractor pin-feed sprocket holes along left & right paper margins
            for (int h = 0; h < 6; h++)
            {
                float hy = -0.045f + h * 0.030f;
                CreateBox($"PerfL_{h}", sheetRise.transform, new Vector3(-0.465f, hy / 0.22f, 0.65f), new Vector3(0.018f, 0.028f, 0.5f), p.Charcoal);
                CreateBox($"PerfR_{h}", sheetRise.transform, new Vector3( 0.465f, hy / 0.22f, 0.65f), new Vector3(0.018f, 0.028f, 0.5f), p.Charcoal);
            }

            var hi = CreateBox("HighlightBar", vis, new Vector3(0f, 0.996f, 0.246f), new Vector3(0.66f, 0.014f, 0.012f), p.Aluminum);
            if (unit != null) unit.HighlightIndicator = hi.GetComponent<Renderer>();

            var col = vis.parent != null ? vis.parent.GetComponent<BoxCollider>() : null;
            if (col != null)
            {
                col.center = new Vector3(0f, 0.60f, 0f);
                col.size = new Vector3(0.98f, 1.24f, 0.74f);
            }
        }

        private static Material _cachedModelM122Mat;

        private static Material GetModelM122KeyboardMaterial(in DeviceMaterialPalette p)
        {
            if (_cachedModelM122Mat != null)
                return _cachedModelM122Mat;

            var tex = Resources.Load<Texture2D>("Textures/ModernZ/model_m_122_top");
            if (tex == null)
                return p.KeyboardTop;

            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            tex.wrapMode = TextureWrapMode.Clamp;

            // Clone compiled KeyboardTop or OffWhite scene material so URP shader variants are guaranteed valid in builds
            Material baseMat = p.KeyboardTop != null ? p.KeyboardTop : p.OffWhite;
            var mat = new Material(baseMat);
            mat.SetColor("_BaseColor", Color.white);
            mat.color = Color.white;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.28f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.04f);
            _cachedModelM122Mat = mat;
            return _cachedModelM122Mat;
        }

        private static Material CloneTinted(Material source, Color tint)
        {
            var mat = source != null ? new Material(source) : new Material(ComputerRoom.Core.SafeShaderCache.LitShader);
            mat.SetColor("_BaseColor", tint);
            mat.color = tint;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", null);
            mat.mainTexture = null;
            return mat;
        }

        // =====================================================================
        // 5b. IBM PROPRINTER XL (1985 wide-carriage 9-pin dot-matrix on its own
        //     compact tabletop printer stand: wedge chassis, angled front-left
        //     control pod, front sheet/envelope apron, ribbed smoked-acrylic
        //     platen cover, moving printhead & greenbar tractor feed)
        // =====================================================================
        public static void PopulateProprinterXlVisuals(
            Printer1403Unit unit,
            Transform vis,
            in DeviceMaterialPalette p)
        {
            ClearVisualRoot(vis);
            MarkSculpted(vis);

            var marker = new GameObject("IBMProprinterXL_v1");
            marker.transform.SetParent(vis, false);

            // Compact Printer Workstation Stand (0.94m wide x 0.68m deep)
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

            // Left deck badge + status/pitch chart decal + side cooling louvers
            CreateQuad("ModelBadgeProprinter", vis, new Vector3(-0.255f, 0.912f, 0.04f), new Vector3(90f, 180f, 0f), new Vector3(0.10f, 0.024f, 1f), p.Badge3287);
            CreateQuad("StatusChartDecal", vis, new Vector3(-0.255f, 0.912f, 0.135f), new Vector3(90f, 180f, 0f), new Vector3(0.115f, 0.095f, 1f), p.Chart3287);
            for (int s = 0; s < 7; s++)
                CreateBox($"VentSlot_{s}", vis, new Vector3(-0.332f, 0.855f, 0.04f + s * 0.022f), new Vector3(0.008f, 0.055f, 0.008f), p.PebbleGrey);

            // Protruding Angled Dark-Charcoal Front-Left Control Pod
            var podPivot = new GameObject("ControlPodProprinterPivot").transform;
            podPivot.SetParent(vis, false);
            podPivot.localPosition = new Vector3(-0.24f, 0.812f, 0.222f);
            podPivot.localRotation = Quaternion.Euler(-32f, 0f, 0f);
            CreateBox("ControlPodProprinter", podPivot, Vector3.zero, new Vector3(0.135f, 0.085f, 0.055f), p.Charcoal);
            CreateQuad("ControlPodFace", podPivot, new Vector3(0f, 0f, 0.030f), new Vector3(0f, 180f, 0f), new Vector3(0.122f, 0.075f, 1f), p.Pod3287);
            var readyLed = CreateBox("ReadyLed", podPivot, new Vector3(-0.032f, 0.024f, 0.032f), new Vector3(0.018f, 0.010f, 0.006f), p.Led);
            if (unit != null) unit.ReadyLedRenderer = readyLed.GetComponent<Renderer>();

            // Dark-Charcoal Lower-Front Sheet/Envelope Feed Apron
            CreateBox("FrontPaperApron", vis, new Vector3(0.075f, 0.782f, 0.225f), new Vector3(0.49f, 0.026f, 0.065f), p.Charcoal);

            // Internal Platen Well: carriage shaft, moving 9-pin DotMatrixPrintHead, bail lever & GreenbarStack
            CreateBox("PlatenWell", vis, new Vector3(0.065f, 0.865f, 0.005f), new Vector3(0.46f, 0.055f, 0.14f), p.Charcoal);
            CreateCylinder("CarriageShaft", vis, new Vector3(0.065f, 0.875f, 0.015f), new Vector3(0f, 0f, 90f), new Vector3(0.016f, 0.22f, 0.016f), p.Aluminum);
            CreateBox("DotMatrixPrintHead", vis, new Vector3(0.065f, 0.882f, 0.025f), new Vector3(0.058f, 0.036f, 0.048f), p.Charcoal);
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
            // (Keep KbdKeycapDeck cleanly above KbdKeywell with no overlapping charcoal bars across the keys)
            CreateBox("KbdKeywell", kbRoot.transform, new Vector3(0f, 0.053f, -0.012f), new Vector3(0.490f, 0.008f, 0.168f), p.Charcoal);
            CreateQuad("KbdKeycapDeck", kbRoot.transform, new Vector3(0f, 0.059f, -0.012f), new Vector3(90f, 180f, 0f), new Vector3(0.484f, 0.162f, 1f), p.KeyboardTop);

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
        /// <summary>
        /// Builds a classic 1970s data-center lobby weighted chrome pedestal pole sign holding
        /// the "ACHTUNG! ... BLINKENLICHTEN" mainframe visitor placard. Front faces +Z.
        /// </summary>
        public static GameObject BuildBlinkenlichtenEasel(Transform parent, Vector3 worldPos, float yawDegrees, in DeviceMaterialPalette p)
        {
            var root = new GameObject("BlinkenlichtenEasel");
            if (parent != null)
                root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

            // Version marker so runtime auto-upgrade replaces any older saved scene easel
            var marker = new GameObject("PoleSign_v2");
            marker.transform.SetParent(root.transform, false);

            // Heavy 1970s weighted circular pedestal base + rubber floor ring + chrome collar
            CreateCylinder("PedestalRubberRing", root.transform, new Vector3(0f, 0.010f, 0f), Vector3.zero, new Vector3(0.42f, 0.010f, 0.42f), p.Charcoal);
            CreateCylinder("PedestalBase", root.transform, new Vector3(0f, 0.032f, 0f), Vector3.zero, new Vector3(0.38f, 0.020f, 0.38f), p.Aluminum);
            CreateCylinder("PedestalCollar", root.transform, new Vector3(0f, 0.068f, 0f), Vector3.zero, new Vector3(0.11f, 0.022f, 0.11f), p.Charcoal);

            // Single clean vertical chrome stanchion pole (y = 0.07..0.90m) terminating cleanly into bottom of sign frame
            CreateCylinder("StanchionPole", root.transform, new Vector3(0f, 0.485f, 0f), Vector3.zero, new Vector3(0.038f, 0.42f, 0.038f), p.Aluminum);
            CreateBox("FrameMountBracket", root.transform, new Vector3(0f, 0.90f, 0f), new Vector3(0.14f, 0.035f, 0.055f), p.Charcoal);

            // Framed ACHTUNG! BLINKENLICHTEN placard mounted cleanly atop the pole (y = 0.92..1.68m)
            var boardPivot = new GameObject("SignBoardPivot").transform;
            boardPivot.SetParent(root.transform, false);
            boardPivot.localPosition = new Vector3(0f, 1.30f, 0f);

            CreateBox("BoardBacking", boardPivot, Vector3.zero, new Vector3(0.58f, 0.76f, 0.024f), p.Desk);
            CreateBox("FrameTop", boardPivot, new Vector3(0f, 0.385f, 0f), new Vector3(0.61f, 0.026f, 0.034f), p.Charcoal);
            CreateBox("FrameBottom", boardPivot, new Vector3(0f, -0.385f, 0f), new Vector3(0.61f, 0.026f, 0.034f), p.Charcoal);
            CreateBox("FrameLeft", boardPivot, new Vector3(-0.295f, 0f, 0f), new Vector3(0.026f, 0.78f, 0.034f), p.Charcoal);
            CreateBox("FrameRight", boardPivot, new Vector3( 0.295f, 0f, 0f), new Vector3(0.026f, 0.78f, 0.034f), p.Charcoal);

            // High-resolution ACHTUNG! BLINKENLICHTEN placard face on front (+Z) and back (-Z)
            CreateQuad("BlinkenlichtenFace", boardPivot, new Vector3(0f, 0f, 0.015f), new Vector3(0f, 180f, 0f), new Vector3(0.555f, 0.735f, 1f), p.BlinkenlichtenSign);
            CreateQuad("BlinkenlichtenBackFace", boardPivot, new Vector3(0f, 0f, -0.015f), Vector3.zero, new Vector3(0.555f, 0.735f, 1f), p.BlinkenlichtenSign);

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.85f, 0f);
            col.size = new Vector3(0.62f, 1.70f, 0.44f);

            return root;
        }

        private static GameObject CreateStrut(string name, Transform parent, Vector3 a, Vector3 b, float radius, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            Vector3 delta = b - a;
            go.transform.localPosition = (a + b) * 0.5f;
            if (delta.sqrMagnitude > 1e-6f)
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
            go.transform.localScale = new Vector3(radius * 2f, delta.magnitude * 0.5f, radius * 2f);
            if (mat != null)
                go.GetComponent<Renderer>().sharedMaterial = mat;
            SafeDestroy(go.GetComponent<Collider>());
            return go;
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

        /// <summary>
        /// Builds a high-detail non-functional IBM 029 Card Punch (Keypunch) prop:
        /// steel tubular desk frame, under-desk dark electronics/chip-box cabinet with red power
        /// switch and floor cord, sloped pebble-grey punch/read/program-drum/hopper mechanism,
        /// movable cream/aluminum/black keyboard with 6 physical toggle switches and 3D sky-blue
        /// & grey keycaps, plus stacked & fanned 80-column punch cards on the left desk surface.
        /// Front faces +Z.
        /// </summary>
        public static GameObject BuildIbm029KeypunchProp(Transform parent, Vector3 worldPos, float yawDegrees, in DeviceMaterialPalette p)
        {
            var root = new GameObject("IBM_029_Keypunch_Prop");
            if (parent != null)
                root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

            var marker029 = new GameObject("IBM029_BullpenSculpt_v2");
            marker029.transform.SetParent(root.transform, false);

            Material matBlk = p.MatteBlack != null ? p.MatteBlack : p.Charcoal;
            Material matSky = p.ButtonBlue != null ? p.ButtonBlue : p.IbmBlue;
            Material matRed = p.ButtonRed != null ? p.ButtonRed : p.Led;
            Material matKeyGrey = p.ButtonGrey != null ? p.ButtonGrey : p.OffWhite;
            Material matCardManila = p.PunchCardFaceManila != null ? p.PunchCardFaceManila : p.ManilaCard;
            Material matCardBlue = p.PunchCardFaceBlue != null ? p.PunchCardFaceBlue : matSky;

            // 1. Brushed-Steel Tubular Desk Frame & Side H-Bars (y = 0..0.72m)
            float[] lx = { -0.56f, 0.56f };
            float[] lz = { -0.34f, 0.34f };
            foreach (float x in lx)
            {
                foreach (float z in lz)
                    CreateBox($"Leg_{x:F2}_{z:F2}", root.transform, new Vector3(x, 0.36f, z), new Vector3(0.034f, 0.72f, 0.034f), p.Aluminum, keepCollider: true);
                CreateBox($"SideBar_{x:F2}", root.transform, new Vector3(x, 0.18f, 0f), new Vector3(0.028f, 0.028f, 0.68f), p.Aluminum);
            }

            // 2. Under-Desk Dark Slate/Charcoal Electronics & Chip-Box Cabinet + Red Breaker Switch
            CreateBox("UnderDeskCabinet", root.transform, new Vector3(0f, 0.45f, -0.02f), new Vector3(1.06f, 0.50f, 0.62f), matBlk, keepCollider: true);
            CreateBox("ChipBoxDoor", root.transform, new Vector3(0.10f, 0.40f, 0.294f), new Vector3(0.32f, 0.22f, 0.012f), p.Charcoal);
            CreateBox("ChipBoxHandle", root.transform, new Vector3(0.10f, 0.47f, 0.302f), new Vector3(0.11f, 0.020f, 0.010f), matBlk);
            CreateBox("MainPowerSwitchPlate", root.transform, new Vector3(0.42f, 0.55f, 0.295f), new Vector3(0.044f, 0.054f, 0.012f), matRed);
            CreateBox("MainPowerToggle", root.transform, new Vector3(0.42f, 0.555f, 0.306f), new Vector3(0.022f, 0.024f, 0.018f), p.OffWhite);

            // Coiled grey power cord resting on floor underneath
            for (int c = 0; c < 8; c++)
            {
                float ang = c * 45f * Mathf.Deg2Rad;
                CreateCylinder($"PowerCordCoil_{c}", root.transform,
                    new Vector3(0.12f + Mathf.Cos(ang) * 0.14f, 0.012f, 0.08f + Mathf.Sin(ang) * 0.10f),
                    new Vector3(0f, -c * 45f, 90f), new Vector3(0.015f, 0.055f, 0.015f), p.PebbleGrey);
            }

            // 3. Wide Off-White / Light-Grey Laminate Tabletop (y = 0.725m)
            CreateBox("DeskTop029", root.transform, new Vector3(0f, 0.725f, 0f), new Vector3(1.26f, 0.038f, 0.80f), p.OffWhite, keepCollider: true);
            CreateBox("DeskEdgeTrim", root.transform, new Vector3(0f, 0.725f, 0.402f), new Vector3(1.26f, 0.036f, 0.008f), p.PebbleGrey);

            // 4. Sloped Pebble-Grey Upper Punch/Read/Program-Drum/Hopper Mechanism (z = -0.36..+0.05)
            var mech = new GameObject("Mechanism029").transform;
            mech.SetParent(root.transform, false);
            mech.localPosition = new Vector3(0f, 0.744f, -0.15f);

            // Main base pan + sloped side cheeks + full-width front stainless-steel card transport sill
            CreateBox("MechBasePlinth", mech, new Vector3(0f, 0.028f, 0f), new Vector3(1.06f, 0.056f, 0.40f), p.PebbleGrey);
            CreateBox("MechRearWall", mech, new Vector3(0f, 0.165f, -0.165f), new Vector3(1.06f, 0.31f, 0.08f), p.PebbleGrey);
            CreateBox("MechLeftCheek", mech, new Vector3(-0.50f, 0.155f, -0.02f), new Vector3(0.07f, 0.29f, 0.35f), p.PebbleGrey);
            CreateBox("MechRightCheek", mech, new Vector3(0.50f, 0.155f, -0.02f), new Vector3(0.07f, 0.29f, 0.35f), p.PebbleGrey);
            CreateBox("FrontStainlessSill", mech, new Vector3(0f, 0.052f, 0.175f), new Vector3(0.94f, 0.022f, 0.055f), p.Aluminum);
            CreateBox("BackSpaceTab", mech, new Vector3(-0.08f, 0.066f, 0.185f), new Vector3(0.034f, 0.012f, 0.024f), p.OffWhite);

            // Left Third: Angled Brushed-Aluminum Output Card Stacker (x = -0.46..-0.14)
            var stackerBed = CreateBox("OutputStackerBed", mech, new Vector3(-0.30f, 0.185f, -0.02f), new Vector3(0.28f, 0.018f, 0.26f), p.Aluminum);
            stackerBed.transform.localRotation = Quaternion.Euler(52f, 0f, 0f);
            CreateBox("StackerScaleStrip", stackerBed.transform, new Vector3(0.02f, 0.65f, 0f), new Vector3(0.16f, 0.35f, 0.88f), p.OffWhite);
            CreateBox("OutputStackerApron", mech, new Vector3(-0.30f, 0.088f, 0.085f), new Vector3(0.28f, 0.035f, 0.14f), p.Aluminum);
            CreateBox("OutputStackerDeck", mech, new Vector3(-0.30f, 0.125f, 0.055f), new Vector3(0.22f, 0.048f, 0.10f), p.ManilaCard);

            // Middle Third: Program Drum Hood + Vertical Program Drum Window + Read Station (x = -0.14..+0.12)
            CreateBox("ProgramDrumHood", mech, new Vector3(-0.01f, 0.235f, -0.03f), new Vector3(0.24f, 0.165f, 0.28f), p.PebbleGrey);
            CreateBox("ProgramDrumWindowRecess", mech, new Vector3(0.02f, 0.235f, 0.112f), new Vector3(0.058f, 0.135f, 0.016f), matBlk);
            CreateCylinder("ProgramDrumCyl", mech, new Vector3(0.02f, 0.235f, 0.095f), Vector3.zero, new Vector3(0.046f, 0.060f, 0.046f), p.ManilaCard);
            CreateBox("ColumnIndicatorRed", mech, new Vector3(0.02f, 0.195f, 0.118f), new Vector3(0.016f, 0.008f, 0.010f), matRed);
            CreateBox("ReadStationTrack", mech, new Vector3(-0.01f, 0.092f, 0.06f), new Vector3(0.26f, 0.078f, 0.18f), matBlk);
            CreateCylinder("ReadGuideRod", mech, new Vector3(0.10f, 0.105f, 0.11f), new Vector3(14f, 0f, 0f), new Vector3(0.016f, 0.062f, 0.016f), p.Aluminum);

            // Right Third: Card Input Hopper with Twin Grey Pusher Ears + Punch Station (x = +0.12..+0.46)
            CreateBox("PunchStationBlock", mech, new Vector3(0.14f, 0.215f, 0.04f), new Vector3(0.11f, 0.145f, 0.22f), p.PebbleGrey);
            CreateBox("InputHopperHood", mech, new Vector3(0.32f, 0.245f, 0.04f), new Vector3(0.28f, 0.120f, 0.20f), p.PebbleGrey);
            CreateBox("HopperWell", mech, new Vector3(0.32f, 0.295f, -0.05f), new Vector3(0.22f, 0.060f, 0.14f), matBlk);
            CreateBox("HopperCardDeck", mech, new Vector3(0.32f, 0.315f, -0.05f), new Vector3(0.19f, 0.075f, 0.09f), p.ManilaCard);
            // Iconic twin grey card-pusher ears rising above the input hopper!
            CreateBox("HopperEarL", mech, new Vector3(0.265f, 0.345f, -0.02f), new Vector3(0.048f, 0.055f, 0.040f), p.PebbleGrey);
            CreateBox("HopperEarR", mech, new Vector3(0.375f, 0.345f, -0.02f), new Vector3(0.048f, 0.055f, 0.040f), p.PebbleGrey);
            CreateQuad("ModelBadge029", mech, new Vector3(0.34f, 0.255f, 0.142f), new Vector3(0f, 180f, 0f), new Vector3(0.13f, 0.026f, 1f), p.Badge029 != null ? p.Badge029 : p.Aluminum);

            // Open Punch Station Bed + card in punch track
            CreateBox("PunchStationBed", mech, new Vector3(0.30f, 0.088f, 0.07f), new Vector3(0.26f, 0.045f, 0.16f), p.Aluminum);
            CreateBox("CardInPunchTrack", mech, new Vector3(0.29f, 0.116f, 0.08f), new Vector3(0.185f, 0.004f, 0.082f), p.ManilaCard);

            // 5. Movable Off-White 029 Keypunch Keyboard Unit on Right Side of Desk (Bullpen sculpted wedge + batched 3D keycaps)
            var kbd = new GameObject("KeypunchKeyboard029").transform;
            kbd.SetParent(root.transform, false);
            kbd.localPosition = new Vector3(0.20f, 0.744f, 0.18f);
            kbd.localRotation = Quaternion.Euler(0f, -4f, 0f);

            // Sculpted off-white trapezoid wedge housing matching ibm_029-2.jpg
            var kbd029Prof = new[]
            {
                new Vector2(-0.125f, 0.000f),
                new Vector2( 0.145f, 0.000f),
                new Vector2( 0.145f, 0.016f),
                new Vector2( 0.006f, 0.056f),   // top of sloped keywell
                new Vector2(-0.012f, 0.132f),   // top front edge of switch panel hood
                new Vector2(-0.112f, 0.132f),   // flat top of rear hood
                new Vector2(-0.125f, 0.118f)    // rear bevel
            };
            CreateProfileExtrusionX("Kbd029Shell", kbd, Vector3.zero, kbd029Prof, 0.402f, p.OffWhite);
            var swBezel = CreateQuad("SwitchPanel029", kbd, new Vector3(0f, 0.094f, -0.001f), new Vector3(-13.5f, 180f, 0f), new Vector3(0.368f, 0.074f, 1f), p.Switch029 != null ? p.Switch029 : p.Aluminum);

            // 6 physical 3D toggle switches across the brushed-aluminum bezel (1 left, 4 center, 1 right)
            float[] swX = { -0.135f, -0.058f, -0.022f, 0.014f, 0.050f, 0.138f };
            for (int s = 0; s < swX.Length; s++)
            {
                CreateCylinder($"ToggleNut_{s}", kbd, new Vector3(swX[s], 0.096f, 0.002f), new Vector3(76f, 0f, 0f), new Vector3(0.011f, 0.007f, 0.011f), p.Aluminum);
                CreateCylinder($"ToggleBat_{s}", kbd, new Vector3(swX[s], 0.100f, 0.011f), new Vector3(56f, 0f, 0f), new Vector3(0.005f, 0.014f, 0.005f), matBlk);
            }

            // Matte-black sloped keywell + authentic sculpted IBM 029 sky-blue & light-grey keycaps (batched into 2 draw calls!)
            var keyWell = new GameObject("Kbd029KeywellPivot").transform;
            keyWell.SetParent(kbd, false);
            keyWell.localPosition = new Vector3(0f, 0.036f, 0.072f);
            keyWell.localRotation = Quaternion.Euler(16.0f, 0f, 0f);
            CreateBox("Kbd029Keywell", keyWell, Vector3.zero, new Vector3(0.376f, 0.008f, 0.138f), matBlk);

            Material mat029Blue    = CreateCustomLit(new Color(0.24f, 0.56f, 0.88f), 0.04f, 0.36f);
            Material mat029BlueTop = CreateCustomLit(new Color(0.34f, 0.66f, 0.96f), 0.03f, 0.42f);
            Material mat029Grey    = CreateCustomLit(new Color(0.76f, 0.77f, 0.75f), 0.04f, 0.34f);
            Material mat029GreyTop = CreateCustomLit(new Color(0.84f, 0.85f, 0.83f), 0.03f, 0.40f);

            var blueKeys = new KeycapMeshBatch();
            var greyKeys = new KeycapMeshBatch();
            const float u29  = 0.0242f;
            const float kw29 = 0.0216f;
            const float kd29 = 0.0212f;
            const float kh29 = 0.0135f;
            const float ky29 = 0.004f;

            // Row 0 (top): MULT PCH (blue) + 4 grey + 2 blue (DUP) + 2 grey + 3 blue (PROG/REL/FEED)
            float r0 = -0.048f;
            blueKeys.AddKey(new Vector3(-0.132f, ky29, r0), kw29, kd29, kh29);
            for (int c = 0; c < 4; c++)
                greyKeys.AddKey(new Vector3(-0.106f + c * u29, ky29, r0), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.106f + 4.1f * u29, ky29, r0), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.106f + 5.1f * u29, ky29, r0), kw29, kd29, kh29);
            greyKeys.AddKey(new Vector3(-0.106f + 6.2f * u29, ky29, r0), kw29, kd29, kh29);
            greyKeys.AddKey(new Vector3(-0.106f + 7.2f * u29, ky29, r0), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.106f + 8.3f * u29, ky29, r0), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.106f + 9.3f * u29, ky29, r0), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.106f + 10.3f * u29, ky29, r0), kw29, kd29, kh29);

            // Row 1: ERROR RESET (wide blue) + Q..P (10 grey) + FEED (blue)
            float r1 = -0.024f;
            blueKeys.AddKey(new Vector3(-0.148f, ky29, r1), kw29 * 1.45f, kd29, kh29);
            for (int c = 0; c < 10; c++)
                greyKeys.AddKey(new Vector3(-0.114f + c * u29, ky29, r1), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.114f + 10.1f * u29, ky29, r1), kw29, kd29, kh29);

            // Row 2: NUMERIC (wide blue) + A..L (9 grey) + REG + AUX DUP (blue) + tall LEFT ZERO (blue spanning r1-r2)
            float r2 = 0.000f;
            blueKeys.AddKey(new Vector3(-0.152f, ky29, r2), kw29 * 1.75f, kd29, kh29);
            for (int c = 0; c < 9; c++)
                greyKeys.AddKey(new Vector3(-0.108f + c * u29, ky29, r2), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.108f + 9.1f * u29, ky29, r2), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(-0.108f + 10.1f * u29, ky29, r2), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3( 0.158f, ky29, (r1 + r2) * 0.5f), kw29 * 1.15f, u29 * 1.95f, kh29);

            // Row 3: Z../ (9 grey) + ALPHA (wide blue on right)
            float r3 = 0.024f;
            for (int c = 0; c < 9; c++)
                greyKeys.AddKey(new Vector3(-0.102f + c * u29, ky29, r3), kw29, kd29, kh29);
            blueKeys.AddKey(new Vector3(0.136f, ky29, r3), kw29 * 1.85f, kd29, kh29);

            // Row 4: Iconic wide sky-blue Spacebar
            blueKeys.AddKey(new Vector3(-0.015f, ky29, 0.048f), 0.228f, kd29 * 0.95f, kh29 * 0.92f);

            blueKeys.Commit("Kbd029BlueKeys", keyWell, mat029Blue, mat029BlueTop);
            greyKeys.Commit("Kbd029GreyKeys", keyWell, mat029Grey, mat029GreyTop);

            // 6. 80-Column Punch Cards on the Left Side of the Desk (neat JCL deck + fanned cards!)
            // Neat ~100-card deck stack with classic diagonal black marker stripe along the side
            CreateBox("DeskCardDeckStack", root.transform, new Vector3(-0.44f, 0.785f, 0.18f), new Vector3(0.090f, 0.082f, 0.195f), p.ManilaCard);
            CreateQuad("DeskCardDeckTop", root.transform, new Vector3(-0.44f, 0.827f, 0.18f), new Vector3(90f, 90f, 0f), new Vector3(0.195f, 0.090f, 1f), matCardManila);
            var stripe = CreateBox("DeckMarkerStripe", root.transform, new Vector3(-0.394f, 0.785f, 0.18f), new Vector3(0.003f, 0.095f, 0.014f), matBlk);
            stripe.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);

            // 4 fanned-out 80-column punch cards on the white tabletop (including 1 pale-blue JCL header card!)
            CreateDeskPunchCard("FannedCard_Blue",    root.transform, new Vector3(-0.22f, 0.746f, 0.21f),  8f, matCardBlue);
            CreateDeskPunchCard("FannedCard_Manila1", root.transform, new Vector3(-0.20f, 0.748f, 0.18f), -5f, matCardManila);
            CreateDeskPunchCard("FannedCard_Manila2", root.transform, new Vector3(-0.24f, 0.750f, 0.15f), 24f, matCardManila);
            CreateDeskPunchCard("FannedCard_Manila3", root.transform, new Vector3(-0.18f, 0.752f, 0.14f), -19f, matCardManila);

            // 7. Operator Swivel Chair tucked in front of the 029 keypunch
            BuildOperatorChair(root.transform, new Vector3(0.12f, 0f, 0.64f), p.Charcoal, p.Aluminum);

            if (swBezel == null) return root;
            return root;
        }

        private static void CreateDeskPunchCard(string name, Transform parent, Vector3 localPos, float yawDeg, Material faceMat)
        {
            var card = CreateQuad(name, parent, localPos, new Vector3(90f, yawDeg, 0f), new Vector3(0.187f, 0.083f, 1f), faceMat);
            card.transform.localPosition = localPos;
        }

        /// <summary>
        /// Extrudes a closed 2D (z, y) polygon along X in [-width/2, +width/2] into a single clean Unity Mesh.
        /// Ported from Bullpen's CreateProfileExtrusionX for sculpted IBM 029 wedge housings.
        /// </summary>
        private static GameObject CreateProfileExtrusionX(string name, Transform parent, Vector3 localPos, Vector2[] zyPts, float widthX, Material mat)
        {
            int n = zyPts.Length;
            float hx = widthX * 0.5f;
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();

            // Side ribbon quads around perimeter
            for (int i = 0; i < n; i++)
            {
                Vector2 a = zyPts[i];
                Vector2 b = zyPts[(i + 1) % n];
                int baseIdx = verts.Count;
                verts.Add(new Vector3(-hx, a.y, a.x));
                verts.Add(new Vector3( hx, a.y, a.x));
                verts.Add(new Vector3( hx, b.y, b.x));
                verts.Add(new Vector3(-hx, b.y, b.x));
                tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                tris.Add(baseIdx); tris.Add(baseIdx + 3); tris.Add(baseIdx + 2);
            }

            // Left (-hx) and Right (+hx) end caps (fan from centroid)
            Vector2 c2 = Vector2.zero;
            for (int i = 0; i < n; i++) c2 += zyPts[i];
            c2 /= n;

            int leftC = verts.Count;
            verts.Add(new Vector3(-hx, c2.y, c2.x));
            for (int i = 0; i < n; i++)
                verts.Add(new Vector3(-hx, zyPts[i].y, zyPts[i].x));
            for (int i = 0; i < n; i++)
            {
                tris.Add(leftC);
                tris.Add(leftC + 1 + i);
                tris.Add(leftC + 1 + ((i + 1) % n));
            }

            int rightC = verts.Count;
            verts.Add(new Vector3(hx, c2.y, c2.x));
            for (int i = 0; i < n; i++)
                verts.Add(new Vector3(hx, zyPts[i].y, zyPts[i].x));
            for (int i = 0; i < n; i++)
            {
                tris.Add(rightC);
                tris.Add(rightC + 1 + ((i + 1) % n));
                tris.Add(rightC + 1 + i);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>
        /// Batches dozens of tapered 3D keycaps into a single 2-submesh Unity Mesh (sides + brighter beveled tops),
        /// eliminating 45+ per-key GameObjects & draw calls. Ported from Bullpen's KeycapBatch.
        /// </summary>
        private sealed class KeycapMeshBatch
        {
            private readonly System.Collections.Generic.List<Vector3> _verts = new System.Collections.Generic.List<Vector3>();
            private readonly System.Collections.Generic.List<int> _sideTris = new System.Collections.Generic.List<int>();
            private readonly System.Collections.Generic.List<int> _topTris = new System.Collections.Generic.List<int>();

            public void AddKey(Vector3 baseCenter, float w, float d, float h)
            {
                float bw = w * 0.5f, bd = d * 0.5f;
                float tw = w * 0.38f, td = d * 0.38f;
                float y0 = baseCenter.y;
                float y1 = baseCenter.y + h;
                float cx = baseCenter.x, cz = baseCenter.z;

                Vector3 b0 = new Vector3(cx - bw, y0, cz - bd);
                Vector3 b1 = new Vector3(cx + bw, y0, cz - bd);
                Vector3 b2 = new Vector3(cx + bw, y0, cz + bd);
                Vector3 b3 = new Vector3(cx - bw, y0, cz + bd);

                Vector3 t0 = new Vector3(cx - tw, y1, cz - td);
                Vector3 t1 = new Vector3(cx + tw, y1, cz - td);
                Vector3 t2 = new Vector3(cx + tw, y1, cz + td);
                Vector3 t3 = new Vector3(cx - tw, y1, cz + td);

                AddQuad(_sideTris, b0, b1, t1, t0);
                AddQuad(_sideTris, b1, b2, t2, t1);
                AddQuad(_sideTris, b2, b3, t3, t2);
                AddQuad(_sideTris, b3, b0, t0, t3);
                AddQuad(_topTris,  t0, t1, t2, t3);
            }

            private void AddQuad(System.Collections.Generic.List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = _verts.Count;
                _verts.Add(a); _verts.Add(b); _verts.Add(c); _verts.Add(d);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
            }

            public void Commit(string name, Transform parent, Material sideMat, Material topMat)
            {
                var mesh = new Mesh { name = name, subMeshCount = 2 };
                mesh.SetVertices(_verts);
                mesh.SetTriangles(_sideTris, 0);
                mesh.SetTriangles(_topTris, 1);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();

                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = new[] { sideMat, topMat };
            }
        }

        /// <summary>
        /// Builds the fallback operator desk used in place of the 0010 MVS Master Console
        /// whenever 0010 is not defined in Hercules: matching workstation desk + swivel chair
        /// topped with a vintage IBM Selectric typewriter (golf-ball element & typed memo)
        /// and a 1970s terracotta potted snake plant.
        /// </summary>
        public static GameObject BuildSelectricFallbackDesk(Transform parent, Vector3 worldPos, Quaternion worldRot, in DeviceMaterialPalette p)
        {
            var root = new GameObject("MvsConsole_SelectricFallbackDesk");
            if (parent != null)
                root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = worldRot;

            Material matBlk = p.MatteBlack != null ? p.MatteBlack : p.Charcoal;
            Material matTerra = p.Terracotta != null ? p.Terracotta : p.Desk;
            Material matLeafD = p.PlantLeafDark != null ? p.PlantLeafDark : p.ButtonGreen;
            Material matLeafL = p.PlantLeafLight != null ? p.PlantLeafLight : p.ButtonGreen;

            // Matching Operator Desk & Swivel Chair
            CreateBox("DeskTop", root.transform, new Vector3(0f, 0.74f, 0f), new Vector3(1.25f, 0.048f, 0.76f), p.Desk, keepCollider: true);
            CreateBox("LegLeft", root.transform, new Vector3(-0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal, keepCollider: true);
            CreateBox("LegRight", root.transform, new Vector3(0.56f, 0.36f, 0f), new Vector3(0.055f, 0.72f, 0.68f), p.Charcoal, keepCollider: true);
            CreateBox("ModestyPanel", root.transform, new Vector3(0f, 0.54f, -0.30f), new Vector3(1.10f, 0.34f, 0.025f), p.Charcoal);
            BuildOperatorChair(root.transform, new Vector3(0f, 0f, 0.66f), p.Charcoal, p.OffWhite);

            // 1. Vintage 1970s IBM Selectric Typewriter (left-center of desk)
            var tw = new GameObject("VintageSelectricTypewriter").transform;
            tw.SetParent(root.transform, false);
            tw.localPosition = new Vector3(-0.14f, 0.764f, 0.06f);
            tw.localRotation = Quaternion.Euler(0f, 6f, 0f);

            // Sculpted IBM Classic Blue wedge Selectric chassis
            CreateBox("SelectricPlinth", tw, new Vector3(0f, 0.012f, 0f), new Vector3(0.45f, 0.024f, 0.34f), matBlk);
            CreateBox("SelectricRearBody", tw, new Vector3(0f, 0.082f, -0.055f), new Vector3(0.46f, 0.120f, 0.22f), p.IbmBlue);
            CreateBox("SelectricSideL", tw, new Vector3(-0.215f, 0.060f, 0.05f), new Vector3(0.036f, 0.075f, 0.24f), p.IbmBlue);
            CreateBox("SelectricSideR", tw, new Vector3( 0.215f, 0.060f, 0.05f), new Vector3(0.036f, 0.075f, 0.24f), p.IbmBlue);
            CreateBox("SelectricFrontTrim", tw, new Vector3(0f, 0.038f, 0.168f), new Vector3(0.45f, 0.014f, 0.012f), p.Aluminum);

            // Black rubber platen roller + chrome end knobs + silver paper bail rod
            CreateCylinder("PlatenRoller", tw, new Vector3(0f, 0.145f, -0.075f), new Vector3(0f, 0f, 90f), new Vector3(0.044f, 0.185f, 0.044f), matBlk);
            CreateCylinder("PlatenKnobL", tw, new Vector3(-0.255f, 0.145f, -0.075f), new Vector3(0f, 0f, 90f), new Vector3(0.036f, 0.018f, 0.036f), p.Aluminum);
            CreateCylinder("PlatenKnobR", tw, new Vector3( 0.255f, 0.145f, -0.075f), new Vector3(0f, 0f, 90f), new Vector3(0.036f, 0.018f, 0.036f), p.Aluminum);
            CreateCylinder("PaperBailRod", tw, new Vector3(0f, 0.168f, -0.052f), new Vector3(0f, 0f, 90f), new Vector3(0.008f, 0.18f, 0.008f), p.Aluminum);

            // Typed operations memo sheet sticking up out of the platen
            var memo = CreateQuad("SelectricMemoSheet", tw, new Vector3(0f, 0.255f, -0.095f), new Vector3(-16f, 180f, 0f), new Vector3(0.21f, 0.24f, 1f), p.SelectricMemo != null ? p.SelectricMemo : p.OffWhite);
            var memoBack = CreateBox("SelectricMemoBack", memo.transform, new Vector3(0f, 0f, 0.002f), new Vector3(1f, 1f, 0.003f), p.OffWhite);

            // Recessed dark print well + iconic spherical silver Selectric "golf-ball" type element!
            CreateBox("SelectricPrintWell", tw, new Vector3(0f, 0.125f, -0.015f), new Vector3(0.36f, 0.032f, 0.09f), matBlk);
            var golfBall = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            golfBall.name = "SelectricGolfBall";
            golfBall.transform.SetParent(tw, false);
            golfBall.transform.localPosition = new Vector3(-0.02f, 0.142f, -0.030f);
            golfBall.transform.localScale = new Vector3(0.036f, 0.036f, 0.036f);
            golfBall.GetComponent<Renderer>().sharedMaterial = p.Aluminum;
            SafeDestroy(golfBall.GetComponent<Collider>());

            // Stepped rows of dark sculpted Selectric keycaps + spacebar & chrome return key (unit-scale pivot!)
            var twKeys = new GameObject("SelectricKeywellPivot").transform;
            twKeys.SetParent(tw, false);
            twKeys.localPosition = new Vector3(0f, 0.052f, 0.085f);
            twKeys.localRotation = Quaternion.Euler(14f, 0f, 0f);
            CreateBox("SelectricKeywell", twKeys, Vector3.zero, new Vector3(0.38f, 0.016f, 0.15f), matBlk);
            for (int r = 0; r < 4; r++)
            {
                float kz = -0.048f + r * 0.026f;
                for (int c = 0; c < 11; c++)
                {
                    float kx = -0.145f + c * 0.028f;
                    bool isRet = (r == 2 && c == 10);
                    CreateBox($"TwKey_{r}_{c}", twKeys, new Vector3(kx, 0.014f, kz), new Vector3(isRet ? 0.034f : 0.020f, 0.014f, 0.018f), isRet ? p.Aluminum : p.Charcoal);
                }
            }
            CreateBox("TwSpacebar", twKeys, new Vector3(0f, 0.013f, 0.056f), new Vector3(0.20f, 0.013f, 0.020f), p.Charcoal);

            // 2. 1970s Terracotta Potted Snake Plant (right-rear corner of desk)
            var plant = new GameObject("PottedOfficePlant").transform;
            plant.SetParent(root.transform, false);
            plant.localPosition = new Vector3(0.38f, 0.764f, -0.10f);

            CreateCylinder("PotSaucer", plant, new Vector3(0f, 0.010f, 0f), Vector3.zero, new Vector3(0.21f, 0.010f, 0.21f), matTerra);
            CreateCylinder("PotBody", plant, new Vector3(0f, 0.095f, 0f), Vector3.zero, new Vector3(0.18f, 0.085f, 0.18f), matTerra);
            CreateCylinder("PotRim", plant, new Vector3(0f, 0.172f, 0f), Vector3.zero, new Vector3(0.20f, 0.018f, 0.20f), matTerra);
            CreateCylinder("PotSoil", plant, new Vector3(0f, 0.168f, 0f), Vector3.zero, new Vector3(0.165f, 0.010f, 0.165f), matBlk);

            // 9 architectural upright variegated snake-plant leaves fanning organically
            float[] leafH = { 0.34f, 0.30f, 0.28f, 0.32f, 0.26f, 0.29f, 0.24f, 0.27f, 0.22f };
            float[] leafTilt = { 6f, 12f, 15f, 9f, 18f, 14f, 20f, 11f, 17f };
            for (int i = 0; i < leafH.Length; i++)
            {
                float ang = i * (360f / leafH.Length) + 15f;
                float rad = ang * Mathf.Deg2Rad;
                float dist = (i % 2 == 0) ? 0.028f : 0.048f;
                var leaf = CreateBox($"SnakeLeaf_{i}", plant,
                    new Vector3(Mathf.Cos(rad) * dist, 0.17f + leafH[i] * 0.45f, Mathf.Sin(rad) * dist),
                    new Vector3(0.034f, leafH[i], 0.008f),
                    (i % 2 == 0) ? matLeafD : matLeafL);
                leaf.transform.localRotation = Quaternion.Euler(Mathf.Sin(rad) * leafTilt[i], -ang, -Mathf.Cos(rad) * leafTilt[i]);
            }

            if (memoBack == null) return root;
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
