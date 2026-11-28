using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Procedural 3D architectural builders for the Modern IBM Z Data Center era:
    ///   - IBM zEnterprise dual-frame matte-black CPU with live green accent strip
    ///   - IBM System Storage DS8000 quad-bezel storage frame with electric-blue I/O glow
    ///   - IBM 3494 Tape Library Dataserver enclosed cabinet with recessed Library Manager alcove
    ///   - Brocade X6-8 (IBM SAN512B) FICON Director in a 42U rack with raised-floor fiber grommet
    ///   - Cisco Catalyst Ethernet Switch Rack with Velcro patch cables, PDUs, and blinking port LEDs
    /// </summary>
    public static class ModernZModelBuilder
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static Material _matteBlack;
        private static Material _anthracite;
        private static Material _charcoalBezel;
        private static Material _pearlGrey;
        private static Material _brushedAluminum;
        private static Material _rackSteel;
        private static Material _ciscoTeal;
        private static Material _cableBlue;
        private static Material _cableYellow;
        private static Material _cableGreen;
        private static Material _cableAqua;
        private static Material _grommetRubber;
        private static Material _brocadeRed;
        private static Material _trackPointRed;
        private static Material _pduRedGlow;
        private static Material _ds8000TopBadge;
        private static Material _ibmSilverBadge;
        private static Material _ds8000PhotoFront;
        private static Material _brocadePhotoFront;
        private static Material _ciscoPhotoFront;
        private static Material _zDoorRightDetail;
        private static Material _lcd3494Screen;

        private static Texture2D LoadHiResModernTex(string resourceName)
        {
            var tex = Resources.Load<Texture2D>($"Textures/ModernZ/{resourceName}");
            if (tex != null)
            {
                tex.filterMode = FilterMode.Trilinear;
                tex.anisoLevel = 8;
                tex.wrapMode = TextureWrapMode.Clamp;
            }
            return tex;
        }

        private static Material MakePhotoMaterial(string resourceName, float metallic, float smoothness, float emissionBoost = 0f)
        {
            var tex = LoadHiResModernTex(resourceName);
            if (tex == null) return null;
            var m = MakeTexturedLit(tex, metallic, smoothness);
            if (emissionBoost > 0.001f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", tex);
                m.SetColor(EmissionColorId, new Color(emissionBoost, emissionBoost, emissionBoost));
            }
            return m;
        }

        private static GameObject FrontQuad(string name, Transform parent, Vector3 localPos, Vector2 size, Material mat, Vector3 extraEuler = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            // Unity Quad faces -Z by default; rotate 180° around Y so it faces +Z forward with upright UVs
            go.transform.localRotation = Quaternion.Euler(extraEuler.x, 180f + extraEuler.y, extraEuler.z);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
            return go;
        }

        private static void EnsureMaterials()
        {
            if (_matteBlack != null) return;

            _matteBlack      = MakeLit(new Color(0.085f, 0.088f, 0.095f), 0.16f, 0.28f);
            _anthracite      = MakeLit(new Color(0.135f, 0.140f, 0.150f), 0.22f, 0.36f);
            _charcoalBezel   = MakeLit(new Color(0.165f, 0.172f, 0.184f), 0.18f, 0.40f);
            _pearlGrey       = MakeLit(new Color(0.84f, 0.83f, 0.79f),    0.06f, 0.34f);
            _brushedAluminum = MakeLit(new Color(0.74f, 0.76f, 0.79f),    0.82f, 0.68f);
            _rackSteel       = MakeLit(new Color(0.55f, 0.57f, 0.60f),    0.72f, 0.56f);
            _ciscoTeal       = MakeLit(new Color(0.24f, 0.35f, 0.40f),    0.26f, 0.44f);
            _cableBlue       = MakeLit(new Color(0.12f, 0.42f, 0.86f),    0.06f, 0.46f);
            _cableYellow     = MakeLit(new Color(0.92f, 0.76f, 0.12f),    0.06f, 0.44f);
            _cableGreen      = MakeLit(new Color(0.14f, 0.68f, 0.34f),    0.06f, 0.44f);
            _cableAqua       = MakeLit(new Color(0.14f, 0.76f, 0.84f),    0.06f, 0.48f);
            _grommetRubber   = MakeLit(new Color(0.05f, 0.05f, 0.055f),   0.04f, 0.12f);
            _brocadeRed      = MakeLit(new Color(0.82f, 0.16f, 0.14f),    0.18f, 0.50f);
            _trackPointRed   = MakeLit(new Color(0.86f, 0.12f, 0.12f),    0.05f, 0.35f);
            _pduRedGlow        = MakeEmissive(new Color(0.95f, 0.18f, 0.12f), new Color(2.0f, 0.25f, 0.15f));
            _ds8000TopBadge    = MakeTexturedLit(CreateDs8000TopBadgeTexture(), 0.18f, 0.40f);
            _ibmSilverBadge    = MakeTexturedLit(CreateIbmSilverBadgeTexture(), 0.70f, 0.68f);
            _ds8000PhotoFront  = MakePhotoMaterial("ds8000_front", 0.22f, 0.48f, 0.16f);
            _brocadePhotoFront = MakePhotoMaterial("brocade_x6_front", 0.55f, 0.58f, 0.08f);
            _ciscoPhotoFront   = MakePhotoMaterial("cisco_switches_front", 0.28f, 0.46f, 0.08f);
            _zDoorRightDetail  = MakePhotoMaterial("zenterprise_door_right", 0.24f, 0.42f, 0f);
            _lcd3494Screen     = MakePhotoMaterial("ibm3494_lcd_screen", 0.05f, 0.55f, 0.85f);
        }

        private static Material MakeLit(Color col, float metallic, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.SetColor(BaseColorId, col);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private static Material MakeTexturedLit(Texture2D tex, float metallic, float smoothness)
        {
            var m = MakeLit(Color.white, metallic, smoothness);
            m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            return m;
        }

        private static Material MakeEmissive(Color baseCol, Color emissionCol)
        {
            var m = MakeLit(baseCol, 0.05f, 0.55f);
            m.EnableKeyword("_EMISSION");
            m.SetColor(EmissionColorId, emissionCol);
            return m;
        }

        private static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, Vector3 localEuler = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            return go;
        }

        private static GameObject Cyl(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, Vector3 localEuler = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            return go;
        }

        // =========================================================================
        // 1. IBM zEnterprise (z196 / zEC12) Dual-Frame Matte-Black Mainframe
        // =========================================================================
        public static GameObject BuildZEnterpriseVisual(Transform parent, out List<Renderer> greenBarRenderers)
        {
            EnsureMaterials();
            greenBarRenderers = new List<Renderer>(12);

            var root = new GameObject("VisualRoot_zEnterprise");
            root.transform.SetParent(parent, false);

            // Base plinth & main dual-frame monolith body (1.62m W x 1.96m H x 1.38m D)
            Box("Plinth", root.transform, new Vector3(0f, 0.04f, 0f), new Vector3(1.58f, 0.08f, 1.32f), _grommetRubber);
            Box("CoreChassis", root.transform, new Vector3(0f, 1.00f, -0.06f), new Vector3(1.56f, 1.88f, 1.18f), _matteBlack);
            Box("TopCap", root.transform, new Vector3(0f, 1.95f, -0.02f), new Vector3(1.60f, 0.04f, 1.28f), _anthracite);

            // Vertical side panel seams (4 panels per side, matching zenterprise.jpg)
            for (int side = -1; side <= 1; side += 2)
            {
                for (int p = 0; p < 4; p++)
                {
                    float z = -0.50f + p * 0.30f;
                    Box($"SidePanel_{side}_{p}", root.transform,
                        new Vector3(side * 0.795f, 1.00f, z),
                        new Vector3(0.028f, 1.84f, 0.275f), _anthracite);
                }
            }

            // Central accordion-pleated intake louver column between front doors
            for (int i = -3; i <= 3; i++)
            {
                float x = i * 0.042f;
                Box($"CenterPleat_{i + 3}", root.transform,
                    new Vector3(x, 0.99f, 0.56f),
                    new Vector3(0.022f, 1.84f, 0.07f),
                    (i % 2 == 0) ? _matteBlack : _charcoalBezel,
                    new Vector3(0f, (i % 2 == 0) ? 18f : -18f, 0f));
            }

            // Left sculpted front door (with recessed dark channel)
            float leftX = -0.49f;
            Box("LeftDoorOuterL", root.transform, new Vector3(leftX - 0.16f, 1.00f, 0.62f), new Vector3(0.24f, 1.88f, 0.08f), _anthracite);
            Box("LeftDoorOuterR", root.transform, new Vector3(leftX + 0.16f, 1.00f, 0.62f), new Vector3(0.24f, 1.88f, 0.08f), _anthracite);
            Box("LeftDoorTop",    root.transform, new Vector3(leftX, 1.75f, 0.62f), new Vector3(0.12f, 0.38f, 0.08f), _anthracite);
            Box("LeftDoorBot",    root.transform, new Vector3(leftX, 0.16f, 0.62f), new Vector3(0.12f, 0.20f, 0.08f), _anthracite);
            Box("LeftChannelBack",root.transform, new Vector3(leftX, 0.96f, 0.585f), new Vector3(0.10f, 1.44f, 0.02f), _grommetRubber);
            Box("LeftChannelTrim",root.transform, new Vector3(leftX, 0.96f, 0.598f), new Vector3(0.022f, 1.38f, 0.015f), _rackSteel);

            // Right sculpted front door (with iconic glowing vertical green accent strip + IBM badge)
            float rightX = 0.49f;
            Box("RightDoorOuterL", root.transform, new Vector3(rightX - 0.16f, 1.00f, 0.62f), new Vector3(0.24f, 1.88f, 0.08f), _anthracite);
            Box("RightDoorOuterR", root.transform, new Vector3(rightX + 0.16f, 1.00f, 0.62f), new Vector3(0.24f, 1.88f, 0.08f), _anthracite);
            Box("RightDoorTop",    root.transform, new Vector3(rightX, 1.75f, 0.62f), new Vector3(0.12f, 0.38f, 0.08f), _anthracite);
            Box("RightDoorBot",    root.transform, new Vector3(rightX, 0.16f, 0.62f), new Vector3(0.12f, 0.20f, 0.08f), _anthracite);
            Box("RightChannelBack",root.transform, new Vector3(rightX, 0.96f, 0.585f), new Vector3(0.10f, 1.44f, 0.02f), _grommetRubber);

            // Segmented vertical glowing green LED strip (driven live by MainframeUnit CPU/PSW activity)
            var greenLedMat = MakeEmissive(new Color(0.12f, 0.95f, 0.28f), new Color(0.25f, 2.2f, 0.55f));
            const int segments = 10;
            float segHeight = 1.34f / segments;
            for (int s = 0; s < segments; s++)
            {
                float y = 0.30f + (s + 0.5f) * segHeight;
                var seg = Box($"ZGreenLed_{s}", root.transform,
                    new Vector3(rightX, y, 0.602f),
                    new Vector3(0.026f, segHeight * 0.92f, 0.016f), greenLedMat);
                greenBarRenderers.Add(seg.GetComponent<Renderer>());
            }

            // High-res powder-coated acoustic door surface & authentic 8-bar IBM logo on right door
            if (_zDoorRightDetail != null)
            {
                FrontQuad("RightDoorHiResSkin", root.transform, new Vector3(rightX, 1.00f, 0.663f), new Vector2(0.56f, 1.86f), _zDoorRightDetail);
                // Re-expose the recessed green LED channel cleanly in front of the skin
                Box("RightChannelRim", root.transform, new Vector3(rightX, 0.96f, 0.666f), new Vector3(0.085f, 1.40f, 0.008f), _grommetRubber);
                foreach (var r in greenBarRenderers)
                {
                    if (r != null)
                        r.transform.localPosition = new Vector3(rightX, r.transform.localPosition.y, 0.673f);
                }
            }
            else
            {
                // Fallback brushed silver IBM badge on upper-right of right door
                Box("IbmBadge", root.transform, new Vector3(rightX + 0.16f, 1.84f, 0.663f), new Vector3(0.16f, 0.065f, 0.008f), _ibmSilverBadge);
            }

            // Raised-floor under-frame FICON cable grommet at rear
            Box("RearFloorGrommet", root.transform, new Vector3(0f, 0.006f, -0.78f), new Vector3(0.55f, 0.012f, 0.22f), _grommetRubber);

            return root;
        }

        // =========================================================================
        // 2. IBM System Storage DS8000 (Quad-Bezel + Electric Blue I/O Glow)
        // =========================================================================
        public static GameObject BuildDs8000Visual(Transform parent, out List<Renderer> blueGlowRenderers)
        {
            EnsureMaterials();
            blueGlowRenderers = new List<Renderer>(6);

            var root = new GameObject("VisualRoot_DS8000");
            root.transform.SetParent(parent, false);

            // Main matte-black enterprise storage frame (0.84m W x 1.94m H x 1.02m D)
            Box("Plinth", root.transform, new Vector3(0f, 0.03f, 0f), new Vector3(0.82f, 0.06f, 0.98f), _grommetRubber);
            Box("Body",   root.transform, new Vector3(0f, 0.99f, -0.02f), new Vector3(0.84f, 1.88f, 0.96f), _matteBlack);
            Box("LeftRail",  root.transform, new Vector3(-0.395f, 0.99f, 0.455f), new Vector3(0.05f, 1.88f, 0.06f), _anthracite);
            Box("RightRail", root.transform, new Vector3( 0.395f, 0.99f, 0.455f), new Vector3(0.05f, 1.88f, 0.06f), _anthracite);

            // High-res photorealistic DS8000 front facade (512x1536 mipmapped) + live I/O-reactive blue LED channel
            if (_ds8000PhotoFront != null)
            {
                FrontQuad("Ds8000PhotoFacade", root.transform, new Vector3(0f, 0.99f, 0.486f), new Vector2(0.83f, 1.88f), _ds8000PhotoFront);
                // Live pulsing electric-blue accent strips aligned right along the exposed right service channel
                var blueLedMat = MakeEmissive(new Color(0.16f, 0.42f, 1.0f), new Color(0.30f, 0.75f, 2.8f));
                for (int i = 0; i < 4; i++)
                {
                    float y = 0.28f + i * 0.46f;
                    var rStrip = Box($"BlueGlowRight_{i}", root.transform,
                        new Vector3(0.345f, y, 0.492f),
                        new Vector3(0.022f, 0.36f, 0.010f), blueLedMat);
                    blueGlowRenderers.Add(rStrip.GetComponent<Renderer>());
                }
            }
            else
            {
                // Procedural fallback if high-res texture is absent
                var blueLedMat = MakeEmissive(new Color(0.16f, 0.42f, 1.0f), new Color(0.30f, 0.75f, 2.8f));
                for (int i = 0; i < 4; i++)
                {
                    float y = 0.28f + i * 0.46f;
                    var rStrip = Box($"BlueGlowRight_{i}", root.transform,
                        new Vector3(0.32f, y, 0.462f),
                        new Vector3(0.065f, 0.40f, 0.012f), blueLedMat);
                    blueGlowRenderers.Add(rStrip.GetComponent<Renderer>());
                }
                var leftGlow = Box("BlueGlowLeft", root.transform,
                    new Vector3(-0.34f, 0.85f, 0.455f),
                    new Vector3(0.03f, 1.45f, 0.01f), blueLedMat);
                blueGlowRenderers.Add(leftGlow.GetComponent<Renderer>());

                float modX = -0.045f;
                for (int m = 0; m < 4; m++)
                {
                    float baseY = 0.27f + m * 0.465f;
                    Box($"Quad_{m}_TL", root.transform, new Vector3(modX - 0.145f, baseY + 0.105f, 0.482f), new Vector3(0.282f, 0.205f, 0.032f), _anthracite);
                    Box($"Quad_{m}_TR", root.transform, new Vector3(modX + 0.145f, baseY + 0.105f, 0.485f), new Vector3(0.282f, 0.205f, 0.036f), _charcoalBezel);
                    Box($"Quad_{m}_BL", root.transform, new Vector3(modX - 0.145f, baseY - 0.105f, 0.485f), new Vector3(0.282f, 0.205f, 0.036f), _charcoalBezel);
                    Box($"Quad_{m}_BR", root.transform, new Vector3(modX + 0.145f, baseY - 0.105f, 0.480f), new Vector3(0.282f, 0.205f, 0.028f), _anthracite);
                }
                Box("Ds8000FrontLabel", root.transform, new Vector3(modX, 1.665f, 0.506f), new Vector3(0.56f, 0.41f, 0.005f), _ds8000TopBadge);
                Box("DoorLatch", root.transform, new Vector3(0.32f, 1.05f, 0.485f), new Vector3(0.045f, 0.11f, 0.025f), _matteBlack);
            }

            return root;
        }

        // =========================================================================
        // 3. IBM 3494 Tape Library Dataserver (Enclosed L-Frame + Expansion Bay)
        // =========================================================================
        public static GameObject Build3494TapeLibraryVisual(Transform parent, out Renderer lcdScreenRenderer, out Renderer statusLedRenderer)
        {
            EnsureMaterials();

            var root = new GameObject("VisualRoot_IBM3494");
            root.transform.SetParent(parent, false);

            // Primary Library Manager Frame (left, centered at x = -0.46m) + Expansion Drive Frame (right, x = +0.48m)
            float lx = -0.46f;
            Box("LM_BodyDark", root.transform, new Vector3(lx, 0.94f, -0.04f), new Vector3(0.88f, 1.88f, 1.04f), _matteBlack);

            // Pearl-grey front fascia surrounding the deep recessed operator alcove
            Box("LM_FasciaTop",   root.transform, new Vector3(lx, 1.75f, 0.495f), new Vector3(0.90f, 0.26f, 0.04f), _pearlGrey);
            Box("LM_FasciaLeft",  root.transform, new Vector3(lx - 0.365f, 1.32f, 0.495f), new Vector3(0.17f, 0.62f, 0.04f), _pearlGrey);
            Box("LM_FasciaRight", root.transform, new Vector3(lx + 0.365f, 1.32f, 0.495f), new Vector3(0.17f, 0.62f, 0.04f), _pearlGrey);
            Box("LM_FasciaBot",   root.transform, new Vector3(lx, 0.505f, 0.495f), new Vector3(0.90f, 1.01f, 0.04f), _pearlGrey);

            // Recessed operator alcove walls & desk shelf
            Box("AlcoveBack",  root.transform, new Vector3(lx, 1.32f, 0.16f), new Vector3(0.58f, 0.62f, 0.02f), _pearlGrey);
            Box("AlcoveShelf", root.transform, new Vector3(lx, 1.02f, 0.32f), new Vector3(0.58f, 0.025f, 0.34f), _pearlGrey);
            Box("AlcoveTop",   root.transform, new Vector3(lx, 1.62f, 0.32f), new Vector3(0.58f, 0.025f, 0.34f), _pearlGrey);
            Box("AlcoveSideL", root.transform, new Vector3(lx - 0.285f, 1.32f, 0.32f), new Vector3(0.02f, 0.62f, 0.34f), _pearlGrey);
            Box("AlcoveSideR", root.transform, new Vector3(lx + 0.285f, 1.32f, 0.32f), new Vector3(0.02f, 0.62f, 0.34f), _pearlGrey);

            // Tilted Library Manager LCD Console on cylindrical hinge bar
            Cyl("LcdHinge", root.transform, new Vector3(lx, 1.24f, 0.24f), new Vector3(0.055f, 0.16f, 0.055f), _pearlGrey, new Vector3(0f, 0f, 90f));
            Box("LcdBezel", root.transform, new Vector3(lx, 1.40f, 0.24f), new Vector3(0.36f, 0.27f, 0.045f), _pearlGrey, new Vector3(-8f, 0f, 0f));

            var lcdMat = _lcd3494Screen != null
                ? _lcd3494Screen
                : MakeEmissive(new Color(0.08f, 0.16f, 0.24f), new Color(0.22f, 0.45f, 0.65f));
            var lcdGo = FrontQuad("LcdScreen", root.transform, new Vector3(lx, 1.40f, 0.268f), new Vector2(0.29f, 0.20f), lcdMat, new Vector3(8f, 0f, 0f));
            lcdScreenRenderer = lcdGo.GetComponent<Renderer>();

            // Compact IBM TrackPoint keyboard on the recessed shelf
            Box("LmKeyboard",   root.transform, new Vector3(lx - 0.02f, 1.045f, 0.38f), new Vector3(0.33f, 0.022f, 0.14f), _pearlGrey, new Vector3(7f, 0f, 0f));
            Box("LmKeyField",   root.transform, new Vector3(lx - 0.02f, 1.057f, 0.38f), new Vector3(0.30f, 0.008f, 0.11f), _charcoalBezel, new Vector3(7f, 0f, 0f));
            Box("TrackPoint",   root.transform, new Vector3(lx - 0.02f, 1.064f, 0.38f), new Vector3(0.014f, 0.010f, 0.014f), _trackPointRed, new Vector3(7f, 0f, 0f));

            // Upper 4-slat louver grille & lower 8-slat louver grille
            for (int g = 0; g < 4; g++)
                Box($"UpperLouver_{g}", root.transform, new Vector3(lx, 0.90f - g * 0.026f, 0.517f), new Vector3(0.60f, 0.012f, 0.010f), _anthracite);
            for (int g = 0; g < 8; g++)
                Box($"LowerLouver_{g}", root.transform, new Vector3(lx, 0.62f - g * 0.032f, 0.517f), new Vector3(0.60f, 0.014f, 0.010f), _anthracite);

            // Door latch, spec nameplate, and Library Manager status LED
            Cyl("DoorLatch", root.transform, new Vector3(lx - 0.34f, 0.72f, 0.518f), new Vector3(0.032f, 0.012f, 0.032f), _matteBlack, new Vector3(90f, 0f, 0f));
            Box("SpecPlate", root.transform, new Vector3(lx + 0.32f, 0.22f, 0.518f), new Vector3(0.09f, 0.16f, 0.006f), _rackSteel);
            var ledMat = MakeEmissive(new Color(0.18f, 0.95f, 0.35f), new Color(0.35f, 2.2f, 0.65f));
            var ledGo = Box("StatusLed3494", root.transform, new Vector3(lx + 0.34f, 1.77f, 0.518f), new Vector3(0.028f, 0.028f, 0.010f), ledMat);
            statusLedRenderer = ledGo.GetComponent<Renderer>();

            // Adjacent Enclosed 3590 Drive/Cartridge Storage Frame (right side, x = +0.48m)
            float rx = 0.48f;
            Box("Exp_BodyDark", root.transform, new Vector3(rx, 0.94f, -0.04f), new Vector3(0.92f, 1.88f, 1.04f), _matteBlack);
            Box("Exp_DoorL",    root.transform, new Vector3(rx - 0.225f, 0.94f, 0.495f), new Vector3(0.43f, 1.84f, 0.036f), _pearlGrey);
            Box("Exp_DoorR",    root.transform, new Vector3(rx + 0.225f, 0.94f, 0.495f), new Vector3(0.43f, 1.84f, 0.036f), _pearlGrey);
            Box("Exp_IbmBadge", root.transform, new Vector3(rx + 0.31f, 1.76f, 0.516f), new Vector3(0.14f, 0.055f, 0.008f), _ibmSilverBadge);
            for (int g = 0; g < 6; g++)
                Box($"ExpLouver_{g}", root.transform, new Vector3(rx, 0.42f - g * 0.032f, 0.516f), new Vector3(0.68f, 0.014f, 0.010f), _anthracite);

            return root;
        }

        // =========================================================================
        // 4. Brocade X6-8 (IBM SAN512B) FICON Director in 42U Rack
        // =========================================================================
        public static GameObject BuildBrocadeFiconRackVisual(Transform parent, out List<Renderer> portLedRenderers)
        {
            EnsureMaterials();
            portLedRenderers = new List<Renderer>(32);

            var root = new GameObject("VisualRoot_BrocadeFiconRack");
            root.transform.SetParent(parent, false);

            Build42URackShell(root.transform);

            // 14U Brushed-Aluminum Brocade X6-8 Chassis (y = 0.74m .. 1.66m)
            Box("X6_Body", root.transform, new Vector3(0f, 1.20f, 0.02f), new Vector3(0.64f, 0.92f, 0.84f), _brushedAluminum);
            var ledMat = MakeEmissive(new Color(0.18f, 0.95f, 0.35f), new Color(0.25f, 2.0f, 0.45f));

            if (_brocadePhotoFront != null)
            {
                // High-res 1024x1024 Brocade X6-8 front face + live blinking 3D FICON port LED overlays
                FrontQuad("X6_HiResFace", root.transform, new Vector3(0f, 1.20f, 0.448f), new Vector2(0.64f, 0.91f), _brocadePhotoFront);
                for (int b = 1; b < 12; b++)
                {
                    float bx = -0.275f + b * 0.050f;
                    var l1 = Box($"FiconLedA_{b}", root.transform, new Vector3(bx - 0.012f, 1.32f, 0.454f), new Vector3(0.007f, 0.036f, 0.006f), ledMat);
                    var l2 = Box($"FiconLedB_{b}", root.transform, new Vector3(bx - 0.012f, 1.00f, 0.454f), new Vector3(0.007f, 0.036f, 0.006f), ledMat);
                    portLedRenderers.Add(l1.GetComponent<Renderer>());
                    portLedRenderers.Add(l2.GetComponent<Renderer>());
                }
            }
            else
            {
                Box("X6_TopBezel",  root.transform, new Vector3(0f, 1.59f, 0.45f), new Vector3(0.64f, 0.13f, 0.03f), _brushedAluminum);
                Box("X6_VentLeft",  root.transform, new Vector3(-0.18f, 1.59f, 0.464f), new Vector3(0.20f, 0.075f, 0.01f), _matteBlack);
                Box("X6_VentRight", root.transform, new Vector3( 0.18f, 1.59f, 0.464f), new Vector3(0.20f, 0.075f, 0.01f), _matteBlack);
                Box("X6_Logo",      root.transform, new Vector3(0f, 1.59f, 0.466f), new Vector3(0.055f, 0.045f, 0.01f), _brocadeRed);

                for (int b = 0; b < 12; b++)
                {
                    float bx = -0.275f + b * 0.050f;
                    bool isCore = (b == 5 || b == 6);
                    bool isCp = (b == 0);
                    Box($"Blade_{b}", root.transform, new Vector3(bx, 1.15f, 0.448f), new Vector3(0.042f, 0.72f, 0.025f), isCp ? _rackSteel : _brushedAluminum);
                    Box($"PortBay_{b}", root.transform, new Vector3(bx, 1.15f, 0.462f), new Vector3(0.024f, isCore ? 0.44f : 0.62f, 0.010f), _matteBlack);
                    if (isCore)
                    {
                        Box($"CoreTagTop_{b}", root.transform, new Vector3(bx, 1.44f, 0.464f), new Vector3(0.028f, 0.045f, 0.008f), _cableBlue);
                        Box($"CoreTagYel_{b}", root.transform, new Vector3(bx, 1.38f, 0.464f), new Vector3(0.028f, 0.045f, 0.008f), _cableYellow);
                    }
                    if (!isCp)
                    {
                        var l1 = Box($"FiconLedA_{b}", root.transform, new Vector3(bx - 0.014f, 1.32f, 0.466f), new Vector3(0.008f, 0.045f, 0.008f), ledMat);
                        var l2 = Box($"FiconLedB_{b}", root.transform, new Vector3(bx - 0.014f, 1.00f, 0.466f), new Vector3(0.008f, 0.045f, 0.008f), ledMat);
                        portLedRenderers.Add(l1.GetComponent<Renderer>());
                        portLedRenderers.Add(l2.GetComponent<Renderer>());
                    }
                }
                Box("X6_BotBar", root.transform, new Vector3(0f, 0.755f, 0.455f), new Vector3(0.64f, 0.065f, 0.03f), _brushedAluminum);
            }
            for (int c = 0; c < 10; c++)
            {
                float cx = -0.27f + c * 0.060f;
                Cyl($"CombPost_{c}", root.transform, new Vector3(cx, 0.70f, 0.50f), new Vector3(0.014f, 0.045f, 0.014f), _rackSteel, new Vector3(90f, 0f, 0f));
                Box($"CombTab_{c}",  root.transform, new Vector3(cx, 0.70f, 0.545f), new Vector3(0.046f, 0.018f, 0.014f), _cableBlue);
            }

            // Neat yellow (SMF) & aqua (OM3) FICON fiber bundles sweeping into side troughs & down into raised floor
            Box("FiberHorizYel", root.transform, new Vector3(0f, 0.68f, 0.51f), new Vector3(0.62f, 0.022f, 0.022f), _cableYellow);
            Box("FiberHorizAqu", root.transform, new Vector3(0f, 0.65f, 0.51f), new Vector3(0.62f, 0.020f, 0.020f), _cableAqua);
            // Vertical drop trunks into recessed raised-floor brush grommet
            Cyl("FiberDropL_Yel", root.transform, new Vector3(-0.335f, 0.35f, 0.46f), new Vector3(0.032f, 0.35f, 0.032f), _cableYellow);
            Cyl("FiberDropR_Aqu", root.transform, new Vector3( 0.335f, 0.35f, 0.46f), new Vector3(0.032f, 0.35f, 0.032f), _cableAqua);

            // Bottom 1U PDU + glowing red rocker switch
            BuildRackPdu(root.transform, 0.16f);

            // Recessed raised-floor brush grommet cutout under front/side cable drop
            Box("FloorBrushGrommet", root.transform, new Vector3(0f, 0.006f, 0.46f), new Vector3(0.76f, 0.012f, 0.18f), _grommetRubber);

            return root;
        }

        // =========================================================================
        // 5. Cisco Catalyst Ethernet Switch Rack (Velcro Patch Management + LEDs)
        // =========================================================================
        public static GameObject BuildCiscoSwitchRackVisual(Transform parent, out List<Renderer> portLedRenderers)
        {
            EnsureMaterials();
            portLedRenderers = new List<Renderer>(36);

            var root = new GameObject("VisualRoot_CiscoSwitchRack");
            root.transform.SetParent(parent, false);

            Build42URackShell(root.transform);

            var ledMat = MakeEmissive(new Color(0.18f, 0.95f, 0.35f), new Color(0.25f, 2.0f, 0.45f));

            if (_ciscoPhotoFront != null)
            {
                // High-res 1024x1024 Cisco switch stack with blue/yellow/green Velcro-managed patch cords
                Box("SwitchStackCore", root.transform, new Vector3(0f, 1.24f, 0.04f), new Vector3(0.64f, 1.26f, 0.78f), _matteBlack);
                FrontQuad("CiscoHiResStack", root.transform, new Vector3(0f, 1.24f, 0.440f), new Vector2(0.66f, 1.26f), _ciscoPhotoFront);

                // Animated blinking port LEDs aligned across the 7 switch rows
                for (int s = 0; s < 7; s++)
                {
                    float y = 1.78f - s * 0.175f;
                    for (int l = 0; l < 5; l++)
                    {
                        float lx = -0.17f + l * 0.088f;
                        var led = Box($"SwLed_{s}_{l}", root.transform,
                            new Vector3(lx, y, 0.446f),
                            new Vector3(0.009f, 0.008f, 0.006f), ledMat);
                        portLedRenderers.Add(led.GetComponent<Renderer>());
                    }
                }
            }
            else
            {
                // Procedural fallback if high-res texture is absent
                Material[] cordPalette = { _cableBlue, _cableBlue, _cableYellow, _cableGreen, _cableBlue, _cableYellow };
                for (int s = 0; s < 6; s++)
                {
                    float y = 1.66f - s * 0.18f;
                    bool isTeal = s >= 3;
                    Material chassisMat = isTeal ? _ciscoTeal : _anthracite;
                    Box($"Switch_{s}", root.transform, new Vector3(0f, y, 0.04f), new Vector3(0.64f, 0.072f, 0.78f), chassisMat);
                    Box($"PortsL_{s}", root.transform, new Vector3(-0.08f, y, 0.436f), new Vector3(0.20f, 0.040f, 0.014f), _matteBlack);
                    Box($"PortsR_{s}", root.transform, new Vector3( 0.14f, y, 0.436f), new Vector3(0.20f, 0.040f, 0.014f), _matteBlack);
                    Box($"SfpBay_{s}", root.transform, new Vector3( 0.275f, y, 0.436f), new Vector3(0.055f, 0.042f, 0.014f), _rackSteel);
                    if (isTeal)
                    {
                        Box($"YelStripL_{s}", root.transform, new Vector3(-0.08f, y + 0.026f, 0.437f), new Vector3(0.20f, 0.008f, 0.008f), _cableYellow);
                        Box($"YelStripR_{s}", root.transform, new Vector3( 0.14f, y + 0.026f, 0.437f), new Vector3(0.20f, 0.008f, 0.008f), _cableYellow);
                    }
                    for (int l = 0; l < 6; l++)
                    {
                        float lx = (l == 0) ? -0.27f : (-0.16f + (l - 1) * 0.085f);
                        var led = Box($"SwLed_{s}_{l}", root.transform, new Vector3(lx, y + 0.018f, 0.440f), new Vector3(0.012f, 0.009f, 0.008f), ledMat);
                        portLedRenderers.Add(led.GetComponent<Renderer>());
                    }
                    float cmY = y - 0.082f;
                    Box($"CableMgr_{s}", root.transform, new Vector3(0f, cmY, 0.44f), new Vector3(0.64f, 0.048f, 0.05f), _matteBlack);
                    Material cordMat = cordPalette[s % cordPalette.Length];
                    Box($"PatchBundle_{s}", root.transform, new Vector3(0f, cmY, 0.472f), new Vector3(0.64f, 0.022f, 0.022f), cordMat);
                }
            }

            // Dual 1U Rackmount PDUs at bottom with glowing red rocker power switches
            BuildRackPdu(root.transform, 0.34f);
            BuildRackPdu(root.transform, 0.22f);

            // Vertical trunk cable bundles running down both side raceways straight into the raised floor
            Cyl("TrunkL_Blue",   root.transform, new Vector3(-0.345f, 0.85f, 0.45f), new Vector3(0.034f, 0.85f, 0.034f), _cableBlue);
            Cyl("TrunkR_Yellow", root.transform, new Vector3( 0.345f, 0.85f, 0.45f), new Vector3(0.034f, 0.85f, 0.034f), _cableYellow);
            Cyl("TrunkR_Green",  root.transform, new Vector3( 0.320f, 0.65f, 0.44f), new Vector3(0.022f, 0.65f, 0.022f), _cableGreen);

            // Recessed raised-floor brush grommet cutout for under-floor trunk egress
            Box("FloorBrushGrommet", root.transform, new Vector3(0f, 0.006f, 0.45f), new Vector3(0.76f, 0.012f, 0.18f), _grommetRubber);

            return root;
        }

        private static void Build42URackShell(Transform parent)
        {
            // Matte-black 42U 19-inch enterprise cabinet frame (0.78m W x 2.02m H x 0.94m D)
            Box("RackPlinth", parent, new Vector3(0f, 0.03f, 0f),    new Vector3(0.78f, 0.06f, 0.94f), _grommetRubber);
            Box("RackTop",    parent, new Vector3(0f, 1.99f, 0f),    new Vector3(0.78f, 0.06f, 0.94f), _matteBlack);
            Box("RackSideL",  parent, new Vector3(-0.38f, 1.01f, 0f), new Vector3(0.025f, 1.92f, 0.92f), _matteBlack);
            Box("RackSideR",  parent, new Vector3( 0.38f, 1.01f, 0f), new Vector3(0.025f, 1.92f, 0.92f), _matteBlack);
            Box("RackBack",   parent, new Vector3(0f, 1.01f, -0.455f), new Vector3(0.76f, 1.92f, 0.025f), _matteBlack);

            // Vertical 19-inch silver mounting rails
            Box("RailFrontL", parent, new Vector3(-0.325f, 1.01f, 0.435f), new Vector3(0.028f, 1.90f, 0.022f), _rackSteel);
            Box("RailFrontR", parent, new Vector3( 0.325f, 1.01f, 0.435f), new Vector3(0.028f, 1.90f, 0.022f), _rackSteel);
        }

        private static void BuildRackPdu(Transform parent, float y)
        {
            Box($"PduBody_{y:F2}", parent, new Vector3(0f, y, 0.34f), new Vector3(0.64f, 0.075f, 0.22f), _matteBlack);
            Box($"PduRocker_{y:F2}", parent, new Vector3(-0.24f, y, 0.454f), new Vector3(0.036f, 0.028f, 0.012f), _pduRedGlow);
            for (int o = 0; o < 6; o++)
                Box($"PduOutlet_{y:F2}_{o}", parent, new Vector3(-0.12f + o * 0.072f, y, 0.453f), new Vector3(0.044f, 0.042f, 0.010f), _anthracite);
        }

        // =========================================================================
        // Crisp Procedural Silkscreen Textures (DS8000 top module & IBM silver badge)
        // =========================================================================
        private static Texture2D CreateDs8000TopBadgeTexture()
        {
            const int w = 256, h = 192;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var bg = new Color32(34, 36, 40, 255);
            var hi = new Color32(46, 49, 54, 255);
            var seam = new Color32(18, 19, 22, 255);
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool isSeam = (Mathf.Abs(x - w / 2) <= 2) || (Mathf.Abs(y - h / 2) <= 2);
                    bool isTopRight = (x > w / 2 && y > h / 2);
                    pixels[y * w + x] = isSeam ? seam : (isTopRight ? hi : bg);
                }
            }
            tex.SetPixels32(pixels);

            // Crisp white "DS8000" on lower-left + silver "IBM" on upper-right
            DrawBlockText(tex, "DS8000", 14, 18, 3, new Color32(240, 242, 246, 255));
            DrawBlockText(tex, "IBM", 162, 134, 4, new Color32(196, 202, 212, 255));
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateIbmSilverBadgeTexture()
        {
            const int w = 128, h = 56;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var bg = new Color32(30, 32, 36, 255);
            var pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bg;
            tex.SetPixels32(pixels);
            DrawBlockText(tex, "IBM", 20, 12, 5, new Color32(228, 232, 240, 255));
            tex.Apply();
            return tex;
        }

        private static void DrawBlockText(Texture2D tex, string text, int startX, int startY, int scale, Color32 color)
        {
            int cx = startX;
            foreach (char ch in text)
            {
                string[] g = GetGlyph5x7(ch);
                for (int row = 0; row < 7; row++)
                {
                    for (int col = 0; col < 5; col++)
                    {
                        if (g[row][col] != '#') continue;
                        int py = startY + (6 - row) * scale;
                        int px = cx + col * scale;
                        for (int dy = 0; dy < scale; dy++)
                            for (int dx = 0; dx < scale; dx++)
                                if (px + dx >= 0 && px + dx < tex.width && py + dy >= 0 && py + dy < tex.height)
                                    tex.SetPixel(px + dx, py + dy, color);
                    }
                }
                cx += 6 * scale;
            }
        }

        private static string[] GetGlyph5x7(char c)
        {
            switch (char.ToUpperInvariant(c))
            {
                case 'I': return new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "#####" };
                case 'B': return new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." };
                case 'M': return new[] { "#...#", "##.##", "#.#.#", "#...#", "#...#", "#...#", "#...#" };
                case 'D': return new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." };
                case 'S': return new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." };
                case '8': return new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." };
                case '0': return new[] { ".###.", "#..##", "#.#.#", "#.#.#", "##..#", "#...#", ".###." };
                default:  return new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." };
            }
        }
    }
}
