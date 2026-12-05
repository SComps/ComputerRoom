using UnityEngine;

namespace ComputerRoom.Devices
{
    public class TapeDriveUnit : BaseDeviceUnit
    {
        [Header("3420 Tape Drive Visuals")]
        public Transform UpperReel;
        public Transform LowerReel;
        public Renderer ReadyLedRenderer;
        public float IdleReelSpinSpeed = 0f;
        public float ActiveReelSpinSpeed = 420f;

        public string MountedFilePath { get; private set; } = "";
        public bool HasTapeMounted => !string.IsNullOrEmpty(MountedFilePath) && MountedFilePath != "*";
        public bool IsBusy => _activityTimer > 0f;

        private int _lastIoCount = -1;
        private float _activityTimer;
        private float _airLoadProgress = 1f;
        private bool _isAirLoading;
        private AudioSource _whisperSource;

        // Authentic 3420 3D animated mechanics (built at runtime on VisualRoot)
        private Transform _leftReelPivot;
        private Transform _rightReelPivot;
        private GameObject _leftMountedReelVisual;
        private Renderer _rightReelFaceRenderer;
        private Material _matRightEmptyFace;
        private Material _matRightLoadedFace;
        private Transform _capstanPivot;
        private Transform _leftLoopRoot;
        private Transform _leftLoopLegOuter;
        private Transform _leftLoopLegInner;
        private Transform _leftLoopBottom;
        private Transform _rightLoopRoot;
        private Transform _rightLoopLegOuter;
        private Transform _rightLoopLegInner;
        private Transform _rightLoopBottom;
        private Renderer _leftColumnBacklight;
        private Renderer _rightColumnBacklight;
        private Renderer _lampPower;
        private Renderer _lampLoad;
        private Renderer _lampReady;
        private Renderer _lampOnline;
        private Renderer _lampBusy;
        private float _loadBulbGlow;
        private float _readyBulbGlow;
        private float _onlineBulbGlow;
        private Renderer _lampFileProtect;
        private float _busyBulbGlow;
        private float _fileProtectGlow;
        public bool IsFileProtected { get; private set; }
        private long _lastTapeBlockPos = -1;
        private float _spinDirection = 1f;       // +1 = forward, -1 = rewind/backspace
        private float _rewindSpeedBoost = 1f;    // >1 during high-speed rewind to BOT

        private static Texture2D _texSupplyLoaded;
        private static Texture2D _texTakeupLoaded;
        private static Texture2D _texTakeupEmpty;
        private static Mesh _reelDiscMesh;

        // Servo simulation state for realistic start-stop 3420 tape motion
        private float _servoPhase;
        private float _leftLoopDepth = 0.55f;   // 0 = top of column, 1 = bottom of column
        private float _rightLoopDepth = 0.55f;
        private float _leftReelVel;
        private float _rightReelVel;
        private float _capstanVel;

        private const float ColumnTopY = 0.905f;
        private const float ColumnUsableHeight = 0.515f;

        private void Awake()
        {
            _whisperSource = MainframeAudioSynth.CreateSpatialLoop(gameObject, MainframeAudioSynth.TapeWhisper, 0.09f, 6f);
            RemoveLegacyCovers();
            EnsureAuthentic3420Visuals();
            SyncMountedVisuals(instantLoad: true);
        }

        private void RemoveLegacyCovers()
        {
            if (UpperReel != null && UpperReel.name == "UpperTapeReel")
            {
                Destroy(UpperReel.gameObject);
                UpperReel = null;
            }
            if (LowerReel != null && LowerReel.name == "LowerTapeReel")
            {
                Destroy(LowerReel.gameObject);
                LowerReel = null;
            }
            if (VisualRoot != null)
            {
                var u = VisualRoot.Find("UpperTapeReel");
                if (u != null) Destroy(u.gameObject);
                var l = VisualRoot.Find("LowerTapeReel");
                if (l != null) Destroy(l.gameObject);
                var oldGlow = VisualRoot.Find("VacuumColumnGlowStrip");
                if (oldGlow != null) Destroy(oldGlow.gameObject);
            }
        }

        private void EnsureAuthentic3420Visuals()
        {
            if (VisualRoot == null) return;

            var existing = VisualRoot.Find("Tape3420_MechanicsRoot");
            if (existing != null)
            {
                BindExistingMechanics(existing);
                return;
            }

            var shader = ComputerRoom.Core.SafeShaderCache.LitShader;
            Material MakeMat(Color color, float metallic = 0.1f, float smoothness = 0.45f, bool emissive = false)
            {
                var m = new Material(shader);
                m.SetColor(BaseColorId, color);
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Smoothness", smoothness);
                if (emissive)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor(EmissionColorId, Color.black);
                }
                return m;
            }

            var matCharcoal = MakeMat(new Color(0.11f, 0.12f, 0.14f), 0.15f, 0.35f);
            var matChamber = MakeMat(new Color(0.08f, 0.09f, 0.11f), 0.10f, 0.25f);
            var matAluminum = MakeMat(new Color(0.76f, 0.78f, 0.81f), 0.78f, 0.65f);
            var matDarkSteel = MakeMat(new Color(0.30f, 0.32f, 0.35f), 0.65f, 0.55f);
            var matTapeOxide = MakeMat(new Color(0.16f, 0.10f, 0.07f), 0.18f, 0.72f);
            var matWhite = MakeMat(new Color(0.92f, 0.92f, 0.90f), 0.05f, 0.50f);
            var matColBack = MakeMat(new Color(0.68f, 0.78f, 0.84f), 0.05f, 0.35f, emissive: true);

            if (_texSupplyLoaded == null) _texSupplyLoaded = BuildPhotorealisticReelTexture(isSupply: true, hasTape: true);
            if (_texTakeupLoaded == null) _texTakeupLoaded = BuildPhotorealisticReelTexture(isSupply: false, hasTape: true);
            if (_texTakeupEmpty == null)  _texTakeupEmpty  = BuildPhotorealisticReelTexture(isSupply: false, hasTape: false);

            Material MakeReelFaceMat(Texture2D tex)
            {
                var m = new Material(shader);
                m.SetTexture("_BaseMap", tex);
                m.SetColor(BaseColorId, Color.white);
                m.SetFloat("_Metallic", 0.28f);
                m.SetFloat("_Smoothness", 0.62f);
                return m;
            }

            var matSupplyLoadedFace = MakeReelFaceMat(_texSupplyLoaded);
            _matRightLoadedFace = MakeReelFaceMat(_texTakeupLoaded);
            _matRightEmptyFace = MakeReelFaceMat(_texTakeupEmpty);

            var mechRoot = new GameObject("Tape3420_MechanicsRoot").transform;
            mechRoot.SetParent(VisualRoot, false);

            // =====================================================================
            // 1. UPPER TAPE TRANSPORT: Photorealistic 512x512 Spinning 3D Reels
            // Aligned millimeter-exact to ibm3420_tape_front.jpg mapped on FrontFacade (0.72 x 1.62 @ y=0.96).
            // Non-uniform aspect parent (1.0, 1.246, 1.0) matches FrontFacade's UV stretch so the spinning
            // circular child rotates smoothly inside the exact painted reel outline with zero offset or wobble.
            // =====================================================================
            _leftReelPivot = Build3DReel(mechRoot, "LeftSupplyReelHolder", "LeftSupplyReelPivot",
                new Vector3(0.155f, 1.498f, 0.396f), isSupplyReel: true, matSupplyLoadedFace, matAluminum, matDarkSteel,
                out _leftMountedReelVisual, out _);

            _rightReelPivot = Build3DReel(mechRoot, "RightTakeupReelHolder", "RightTakeupReelPivot",
                new Vector3(-0.155f, 1.498f, 0.396f), isSupplyReel: false, _matRightLoadedFace, matAluminum, matDarkSteel,
                out _, out _rightReelFaceRenderer);

            UpperReel = _leftReelPivot;
            LowerReel = _rightReelPivot;

            // Spinning capstan roller aligned to the painted capstan between the reels
            _capstanPivot = new GameObject("CapstanPivot").transform;
            _capstanPivot.SetParent(mechRoot, false);
            _capstanPivot.localPosition = new Vector3(0.088f, 1.278f, 0.397f);
            MakeCyl("CapstanDrum", _capstanPivot, Vector3.zero, new Vector3(0.036f, 0.008f, 0.036f), matCharcoal);
            MakeCyl("CapstanHub", _capstanPivot, new Vector3(0f, 0f, 0.005f), new Vector3(0.018f, 0.004f, 0.018f), matAluminum);
            MakeBox("CapstanIndexMark", _capstanPivot, new Vector3(0f, 0.010f, 0.008f), new Vector3(0.005f, 0.012f, 0.003f), matWhite);

            // =====================================================================
            // 2. LOWER TWIN VACUUM COLUMNS (Aligned strictly inside the two painted column windows
            //    at x = ±0.184, y = 0.355..0.915 so the center IBM 3420 badge & louvers stay 100% visible!)
            // =====================================================================
            var vacRoot = new GameObject("VacuumColumnsRoot").transform;
            vacRoot.SetParent(mechRoot, false);

            // Backlit interior vacuum column panels tucked inside the left & right column slots
            _leftColumnBacklight = MakeBox("LeftColumnBacklight", vacRoot, new Vector3(0.184f, 0.635f, 0.396f), new Vector3(0.082f, 0.555f, 0.003f), matColBack).GetComponent<Renderer>();
            _rightColumnBacklight = MakeBox("RightColumnBacklight", vacRoot, new Vector3(-0.184f, 0.635f, 0.396f), new Vector3(0.082f, 0.555f, 0.003f), matColBack).GetComponent<Renderer>();

            // Subtle vacuum-sensor photo-cell ticks along the inner edge of each column
            for (int i = 0; i < 5; i++)
            {
                float ty = 0.43f + i * 0.105f;
                MakeBox($"VacSensorMarkL_{i}", vacRoot, new Vector3(0.146f, ty, 0.399f), new Vector3(0.010f, 0.005f, 0.002f), matCharcoal);
                MakeBox($"VacSensorMarkR_{i}", vacRoot, new Vector3(-0.146f, ty, 0.399f), new Vector3(0.010f, 0.005f, 0.002f), matCharcoal);
            }

            // Animated 3D magnetic tape U-loops inside Left & Right vacuum column slots
            BuildTapeLoop(vacRoot, "LeftTapeLoop", 0.184f, matTapeOxide,
                out _leftLoopRoot, out _leftLoopLegOuter, out _leftLoopLegInner, out _leftLoopBottom);
            BuildTapeLoop(vacRoot, "RightTapeLoop", -0.184f, matTapeOxide,
                out _rightLoopRoot, out _rightLoopLegOuter, out _rightLoopLegInner, out _rightLoopBottom);

            // =====================================================================
            // 3. LIVE OPERATOR PANEL INDICATOR LAMPS (POWER, LOAD, READY, ONLINE, BUSY)
            // Uses ReadyLedRenderer's compiled emissive Led.mat + MaterialPropertyBlock so
            // _EMISSION is guaranteed intact in standalone Windows/Linux player builds.
            // =====================================================================
            Material ledMat = ReadyLedRenderer != null && ReadyLedRenderer.sharedMaterial != null
                ? ReadyLedRenderer.sharedMaterial
                : MakeMat(Color.white, 0.05f, 0.6f, emissive: true);

            _lampPower  = MakeCyl("Lamp_Power",  mechRoot, new Vector3( 0.275f, 1.055f, 0.396f), new Vector3(0.022f, 0.005f, 0.022f), ledMat).GetComponent<Renderer>();
            _lampLoad   = MakeBox("Lamp_Load",   mechRoot, new Vector3( 0.168f, 1.054f, 0.396f), new Vector3(0.025f, 0.031f, 0.005f), ledMat).GetComponent<Renderer>();
            _lampFileProtect = MakeBox("Lamp_FileProtect", mechRoot, new Vector3( 0.114f, 1.054f, 0.396f), new Vector3(0.025f, 0.031f, 0.005f), ledMat).GetComponent<Renderer>();
            _lampReady  = MakeCyl("Lamp_Ready",  mechRoot, new Vector3(-0.211f, 1.055f, 0.396f), new Vector3(0.013f, 0.005f, 0.013f), ledMat).GetComponent<Renderer>();
            _lampOnline = MakeCyl("Lamp_Online", mechRoot, new Vector3(-0.248f, 1.055f, 0.396f), new Vector3(0.013f, 0.005f, 0.013f), ledMat).GetComponent<Renderer>();
            _lampBusy   = MakeCyl("Lamp_Busy",   mechRoot, new Vector3(-0.287f, 1.055f, 0.396f), new Vector3(0.013f, 0.005f, 0.013f), ledMat).GetComponent<Renderer>();
        }

        private void BindExistingMechanics(Transform mechRoot)
        {
            var leftHolder = mechRoot.Find("LeftSupplyReelHolder");
            var rightHolder = mechRoot.Find("RightTakeupReelHolder");
            _leftReelPivot = leftHolder != null ? leftHolder.Find("LeftSupplyReelPivot") : mechRoot.Find("LeftSupplyReelPivot");
            _rightReelPivot = rightHolder != null ? rightHolder.Find("RightTakeupReelPivot") : mechRoot.Find("RightTakeupReelPivot");
            UpperReel = _leftReelPivot;
            LowerReel = _rightReelPivot;
            _leftMountedReelVisual = _leftReelPivot != null ? _leftReelPivot.Find("MountedReelGroup")?.gameObject : null;
            _rightReelFaceRenderer = _rightReelPivot != null ? _rightReelPivot.Find("ReelFaceQuad")?.GetComponent<Renderer>() : null;
            if (_rightReelFaceRenderer != null && _matRightLoadedFace == null)
            {
                if (_texTakeupLoaded == null) _texTakeupLoaded = BuildPhotorealisticReelTexture(isSupply: false, hasTape: true);
                if (_texTakeupEmpty == null)  _texTakeupEmpty  = BuildPhotorealisticReelTexture(isSupply: false, hasTape: false);
                _matRightLoadedFace = _rightReelFaceRenderer.sharedMaterial;
                _matRightEmptyFace = new Material(_matRightLoadedFace);
                _matRightEmptyFace.SetTexture("_BaseMap", _texTakeupEmpty);
            }
            _capstanPivot = mechRoot.Find("CapstanPivot");
            _lampPower  = mechRoot.Find("Lamp_Power")?.GetComponent<Renderer>();
            _lampLoad   = mechRoot.Find("Lamp_Load")?.GetComponent<Renderer>();
            _lampFileProtect = mechRoot.Find("Lamp_FileProtect")?.GetComponent<Renderer>();
            _lampReady  = mechRoot.Find("Lamp_Ready")?.GetComponent<Renderer>();
            _lampOnline = mechRoot.Find("Lamp_Online")?.GetComponent<Renderer>();
            _lampBusy   = mechRoot.Find("Lamp_Busy")?.GetComponent<Renderer>();

            var vacRoot = mechRoot.Find("VacuumColumnsRoot");
            if (vacRoot != null)
            {
                _leftColumnBacklight = vacRoot.Find("LeftColumnBacklight")?.GetComponent<Renderer>();
                _rightColumnBacklight = vacRoot.Find("RightColumnBacklight")?.GetComponent<Renderer>();

                _leftLoopRoot = vacRoot.Find("LeftTapeLoop");
                if (_leftLoopRoot != null)
                {
                    _leftLoopLegOuter = _leftLoopRoot.Find("LegOuter");
                    _leftLoopLegInner = _leftLoopRoot.Find("LegInner");
                    _leftLoopBottom = _leftLoopRoot.Find("LoopBottom");
                }
                _rightLoopRoot = vacRoot.Find("RightTapeLoop");
                if (_rightLoopRoot != null)
                {
                    _rightLoopLegOuter = _rightLoopRoot.Find("LegOuter");
                    _rightLoopLegInner = _rightLoopRoot.Find("LegInner");
                    _rightLoopBottom = _rightLoopRoot.Find("LoopBottom");
                }
            }
        }

        private static Transform Build3DReel(
            Transform parent, string holderName, string pivotName, Vector3 localPos, bool isSupplyReel,
            Material matReelFace, Material matAluminum, Material matDarkSteel,
            out GameObject mountedReelGroup, out Renderer reelFaceRenderer)
        {
            var holder = new GameObject(holderName).transform;
            holder.SetParent(parent, false);
            holder.localPosition = localPos;
            // Matches FrontFacade UV aspect ratio (768/1376 vs 0.72/1.62) so spinning reels align 1:1 with the backdrop
            holder.localScale = new Vector3(1f, 1.246f, 1f);

            var pivot = new GameObject(pivotName).transform;
            pivot.SetParent(holder, false);
            pivot.localPosition = Vector3.zero;

            // Permanent aluminum spindle hub (visible when left supply reel is unmounted)
            MakeCyl("SpindleBase", pivot, new Vector3(0f, 0f, 0.002f), new Vector3(0.064f, 0.004f, 0.064f), matDarkSteel);
            MakeCyl("SpindleShaft", pivot, new Vector3(0f, 0f, 0.006f), new Vector3(0.032f, 0.008f, 0.032f), matAluminum);

            Transform reelParent;
            if (isSupplyReel)
            {
                var grp = new GameObject("MountedReelGroup");
                grp.transform.SetParent(pivot, false);
                mountedReelGroup = grp;
                reelParent = grp.transform;
            }
            else
            {
                mountedReelGroup = null;
                reelParent = pivot;
            }

            // Smooth 48-segment circular disc mesh (100% opaque — never shows black corners in Player builds)
            var face = new GameObject("ReelFaceQuad");
            face.transform.SetParent(reelParent, false);
            face.transform.localPosition = new Vector3(0f, 0f, 0.004f);
            face.transform.localRotation = Quaternion.identity;
            face.transform.localScale = new Vector3(0.260f, 0.260f, 1f);
            var mf = face.AddComponent<MeshFilter>();
            mf.sharedMesh = GetReelDiscMesh();
            reelFaceRenderer = face.AddComponent<MeshRenderer>();
            reelFaceRenderer.sharedMaterial = matReelFace;
            reelFaceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Raised central aluminum locking hub cap for real 3D relief
            MakeCyl("CenterHubCap", reelParent, new Vector3(0f, 0f, 0.006f), new Vector3(0.038f, 0.003f, 0.038f), matAluminum);

            return pivot;
        }

        private static Mesh GetReelDiscMesh()
        {
            if (_reelDiscMesh != null) return _reelDiscMesh;

            const int segs = 48;
            var verts = new Vector3[segs + 1];
            var norms = new Vector3[segs + 1];
            var uvs = new Vector2[segs + 1];
            var tris = new int[segs * 3];

            verts[0] = Vector3.zero;
            norms[0] = Vector3.forward;
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float cx = Mathf.Cos(a);
                float cy = Mathf.Sin(a);
                verts[i + 1] = new Vector3(cx * 0.5f, cy * 0.5f, 0f);
                norms[i + 1] = Vector3.forward;
                // Map disc radius (0.5) to texture radius (0.485) so the smooth metallic rim aligns with the disc edge
                uvs[i + 1] = new Vector2(0.5f - cx * 0.485f, 0.5f + cy * 0.485f);

                int next = (i + 1) % segs;
                // Unity left-handed CW winding viewed from +Z facing -Z (front of cabinet)
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = next + 1;
            }

            _reelDiscMesh = new Mesh { name = "IBM3420_ReelDiscMesh" };
            _reelDiscMesh.vertices = verts;
            _reelDiscMesh.normals = norms;
            _reelDiscMesh.uv = uvs;
            _reelDiscMesh.triangles = tris;
            _reelDiscMesh.RecalculateBounds();
            return _reelDiscMesh;
        }

        private static Texture2D BuildPhotorealisticReelTexture(bool isSupply, bool hasTape)
        {
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];

            float half = size * 0.5f;
            float invHalf = 1f / half;
            float packOuter = isSupply ? 0.855f : 0.725f;
            float packInner = 0.345f;

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f - half) * invHalf;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - half) * invHalf;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 0.985f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float ang = Mathf.Atan2(ny, nx); // -PI..PI
                    float deg = (ang * Mathf.Rad2Deg + 360f) % 360f;
                    // Subtle top-left studio lighting gradient across the reel
                    float sheen = Mathf.Clamp01(0.55f + (-nx * 0.28f + ny * 0.32f));

                    Color col;
                    if (r > 0.945f)
                    {
                        // Outer smooth dark-metallic flange edge bevel
                        float rimLit = 0.34f + sheen * 0.24f;
                        col = new Color(rimLit * 0.94f, rimLit * 0.96f, rimLit, 1f);
                    }
                    else if (r > 0.895f)
                    {
                        // Smoked polycarbonate outer flange ring
                        float v = 0.22f + sheen * 0.14f;
                        col = new Color(v, v * 1.02f, v * 1.05f, 1f);
                    }
                    else if (r > 0.345f)
                    {
                        // 3-spoke IBM 3420 flange with 3 smooth rounded cutout windows
                        float sector = (deg + (isSupply ? 15f : 45f)) % 120f;
                        bool inCutout = sector > 19f && sector < 101f && r > 0.415f && r < 0.870f;

                        // Subtle wound iron-oxide tape pack texture underneath
                        float groove = 0.5f + 0.5f * Mathf.Sin(r * 210f);
                        bool onPack = hasTape && r >= packInner && r <= packOuter;
                        Color underCol = onPack
                            ? new Color(
                                0.135f + groove * 0.032f + sheen * 0.045f,
                                0.105f + groove * 0.024f + sheen * 0.035f,
                                0.095f + groove * 0.020f + sheen * 0.032f, 1f)
                            : new Color(0.11f + sheen * 0.05f, 0.12f + sheen * 0.05f, 0.13f + sheen * 0.05f, 1f);

                        if (inCutout)
                        {
                            // Open cutout window: shows crisp wound tape pack directly
                            col = underCol;
                            // Thin beveled highlight along cutout border
                            if (sector < 21.5f || sector > 98.5f || r < 0.432f || r > 0.855f)
                                col = Color.Lerp(col, new Color(0.45f, 0.47f, 0.50f, 1f), 0.45f);
                        }
                        else
                        {
                            // Semi-smoked clear/grey IBM reel flange spoke over the tape pack
                            Color flangeTint = new Color(0.36f + sheen * 0.18f, 0.38f + sheen * 0.18f, 0.40f + sheen * 0.18f, 1f);
                            col = Color.Lerp(underCol, flangeTint, 0.58f);

                            // Classic IBM reel ID label sticker on one spoke so spin is clearly readable
                            float labelSector = (deg + (isSupply ? 15f : 45f)) % 360f;
                            if (labelSector > 3.5f && labelSector < 15.5f && r > 0.56f && r < 0.82f)
                            {
                                col = isSupply
                                    ? new Color(0.84f, 0.86f, 0.88f, 1f)
                                    : new Color(0.76f, 0.78f, 0.80f, 1f);
                                if (r > 0.65f && r < 0.72f)
                                    col = isSupply ? new Color(0.12f, 0.42f, 0.74f, 1f) : new Color(0.28f, 0.30f, 0.34f, 1f);
                            }
                        }
                    }
                    else if (r > 0.255f)
                    {
                        // Inner precision hub flange & write-protect ring groove
                        float v = 0.50f + sheen * 0.26f;
                        col = new Color(v, v * 1.01f, v * 1.03f, 1f);
                        if (r > 0.295f && r < 0.320f)
                            col = isSupply && hasTape ? new Color(0.14f, 0.44f, 0.76f, 1f) : new Color(0.18f, 0.19f, 0.21f, 1f);
                    }
                    else if (r > 0.135f)
                    {
                        // Recessed dark steel locking collar
                        float v = 0.18f + sheen * 0.12f;
                        col = new Color(v, v, v * 1.04f, 1f);
                    }
                    else
                    {
                        // Central machined aluminum spindle hub
                        float v = 0.62f + sheen * 0.26f;
                        col = new Color(v, v, v * 1.02f, 1f);
                    }

                    // Soft circular anti-aliased outer edge
                    float alpha = Mathf.Clamp01((0.985f - r) / 0.015f);
                    col.a = alpha;
                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        private static void BuildTapeLoop(
            Transform parent, string name, float centerX, Material matTapeOxide,
            out Transform loopRoot, out Transform legOuter, out Transform legInner, out Transform loopBottom)
        {
            loopRoot = new GameObject(name).transform;
            loopRoot.SetParent(parent, false);
            loopRoot.localPosition = new Vector3(centerX, 0f, 0.400f);

            legOuter = MakeBox("LegOuter", loopRoot, new Vector3(0.028f, 0.72f, 0f), new Vector3(0.006f, 0.25f, 0.006f), matTapeOxide).transform;
            legInner = MakeBox("LegInner", loopRoot, new Vector3(-0.028f, 0.72f, 0f), new Vector3(0.006f, 0.25f, 0.006f), matTapeOxide).transform;

            // Sleek curved U-bend arc tucked cleanly inside the narrow vacuum column slot
            var arcRoot = new GameObject("LoopBottom").transform;
            arcRoot.SetParent(loopRoot, false);
            arcRoot.localPosition = new Vector3(0f, 0.60f, 0f);
            const int segs = 7;
            const float radX = 0.028f;
            const float radY = 0.022f;
            for (int i = 0; i < segs; i++)
            {
                float a0 = Mathf.PI + (i / (float)segs) * Mathf.PI;
                float a1 = Mathf.PI + ((i + 1) / (float)segs) * Mathf.PI;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radX, Mathf.Sin(a0) * radY, 0f);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radX, Mathf.Sin(a1) * radY, 0f);
                Vector3 mid = 0.5f * (p0 + p1);
                Vector3 d = p1 - p0;
                float segLen = d.magnitude + 0.003f;
                float rotZ = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                var seg = MakeBox($"ArcSeg_{i}", arcRoot, mid, new Vector3(segLen, 0.006f, 0.006f), matTapeOxide);
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            }
            loopBottom = arcRoot;
        }

        private static GameObject MakeBox(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static GameObject MakeCyl(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = localScale;
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static string ExtractMountedMediaFromAssignment(string assignment)
        {
            if (string.IsNullOrWhiteSpace(assignment))
                return "";

            string s = assignment.Trim();
            // Strip bracketed block/position/IO metadata like "[1:00000000]" or "IO[5]"
            int bracket = s.IndexOf('[');
            if (bracket > 0)
                s = s.Substring(0, bracket).Trim();

            if (s.StartsWith("\""))
            {
                int endQ = s.IndexOf('"', 1);
                if (endQ > 1)
                    s = s.Substring(1, endQ - 1).Trim();
            }
            else
            {
                int sp = s.IndexOf(' ');
                if (sp > 0)
                    s = s.Substring(0, sp).Trim();
            }

            if (string.IsNullOrWhiteSpace(s) || s == "*" || s.Equals("none", System.StringComparison.OrdinalIgnoreCase))
                return "";
            return s;
        }

        private void SyncMountedVisuals(bool instantLoad)
        {
            bool mounted = HasTapeMounted;
            if (_leftMountedReelVisual != null)
                _leftMountedReelVisual.SetActive(mounted);
            if (_rightReelFaceRenderer != null)
                _rightReelFaceRenderer.sharedMaterial = mounted ? _matRightLoadedFace : _matRightEmptyFace;
            if (_leftLoopRoot != null)
                _leftLoopRoot.gameObject.SetActive(mounted);
            if (_rightLoopRoot != null)
                _rightLoopRoot.gameObject.SetActive(mounted);

            if (mounted)
            {
                if (instantLoad)
                {
                    _isAirLoading = false;
                    _airLoadProgress = 1f;
                    _leftLoopDepth = 0.54f;
                    _rightLoopDepth = 0.56f;
                }
                else
                {
                    _isAirLoading = true;
                    _airLoadProgress = 0f;
                    _leftLoopDepth = 0.06f;
                    _rightLoopDepth = 0.06f;
                }
                UpdateVacuumLoopGeometry();
            }
            UpdateLed();
        }

        private void UpdateVacuumLoopGeometry()
        {
            ApplySingleLoop(_leftLoopLegOuter, _leftLoopLegInner, _leftLoopBottom, _leftLoopDepth);
            ApplySingleLoop(_rightLoopLegOuter, _rightLoopLegInner, _rightLoopBottom, _rightLoopDepth);
        }

        private static void ApplySingleLoop(Transform legOuter, Transform legInner, Transform bottom, float depth01)
        {
            if (legOuter == null || legInner == null || bottom == null)
                return;

            float d = Mathf.Clamp(depth01, 0.05f, 0.96f);
            float bottomY = ColumnTopY - d * ColumnUsableHeight;
            float legHeight = Mathf.Max(0.02f, ColumnTopY - bottomY);
            float legCenterY = bottomY + legHeight * 0.5f;

            legOuter.localPosition = new Vector3(0.028f, legCenterY, 0f);
            legOuter.localScale = new Vector3(0.006f, legHeight, 0.006f);

            legInner.localPosition = new Vector3(-0.028f, legCenterY, 0f);
            legInner.localScale = new Vector3(0.006f, legHeight, 0.006f);

            bottom.localPosition = new Vector3(0f, bottomY, 0f);
        }

        public string SafeMountedFileName
        {
            get
            {
                if (!HasTapeMounted) return "";
                string raw = (MountedFilePath ?? "").Trim().Trim('"', '\'');
                int sep = raw.LastIndexOfAny(new[] { '/', '\\' });
                return sep >= 0 && sep + 1 < raw.Length ? raw.Substring(sep + 1) : raw;
            }
        }

        protected override Vector3 DymoLabelLocalPosition => new Vector3(0.18f, 1.79f, 0.402f);
        protected override string DymoLabelText => $"{CuuAddress}  {(string.IsNullOrWhiteSpace(DeviceModel) ? "3420" : DeviceModel)}";

        public override string StatusSummary => HasTapeMounted
            ? $"{(IsBusy ? "ACTIVE I/O" : "Ready")} • Mounted: {SafeMountedFileName}"
            : "Empty • Ready to mount .aws / .het tape";

        public override void BindHerculesDevice(Core.HerculesDeviceInfo info)
        {
            base.BindHerculesDevice(info);
            if (info != null)
            {
                if (_lastIoCount >= 0 && info.IoCount > _lastIoCount)
                    TriggerActivity(2.6f);
                _lastIoCount = info.IoCount;
                SetMountedTape(info.HasMediaMounted ? info.AttachedResource : "");
            }
        }

        public void UpdateLiveTelemetry(Core.HerculesDeviceInfo info)
        {
            if (info == null) return;
            BoundDeviceInfo = info;
            if (_lastIoCount >= 0 && info.IoCount > _lastIoCount)
                TriggerActivity(2.6f);
            _lastIoCount = info.IoCount;

            string newPath = info.HasMediaMounted ? info.AttachedResource : "";
            if (newPath != MountedFilePath)
                SetMountedTape(newPath);
        }

        public void TriggerActivity(float durationSeconds = 2.6f)
        {
            _activityTimer = Mathf.Max(_activityTimer, durationSeconds);
        }

        public void SetMountedTape(string path)
        {
            string normalized = path ?? "";
            bool wasMounted = HasTapeMounted;
            bool changed = MountedFilePath != normalized;
            MountedFilePath = normalized;

            if (changed)
            {
                if (HasTapeMounted)
                {
                    TriggerActivity(3.8f); // Air-column load + load-point spin!
                    SyncMountedVisuals(instantLoad: false);
                }
                else
                {
                    SyncMountedVisuals(instantLoad: true);
                }
            }
            else
            {
                UpdateLed();
            }
        }

        public void ApplyTelemetryState(ComputerRoom.Core.HerculesSilentDeviceState st)
        {
            if (st == null) return;

            // Synchronize live mounted tape path from Hercules assignment text (catches external devinit/unload!)
            if (!string.IsNullOrEmpty(st.AssignmentText))
            {
                string livePath = ExtractMountedMediaFromAssignment(st.AssignmentText);
                if (!string.Equals(livePath, MountedFilePath, System.StringComparison.Ordinal))
                    SetMountedTape(livePath);
                if (BoundDeviceInfo != null)
                    BoundDeviceInfo.AttachedResource = string.IsNullOrEmpty(livePath) ? "*" : livePath;
            }

            if (st.IoCount >= 0)
            {
                if (_lastIoCount >= 0 && st.IoCount > _lastIoCount)
                    TriggerActivity(2.4f);
                _lastIoCount = (int)Mathf.Min(int.MaxValue, st.IoCount);
            }

            IsFileProtected = HasTapeMounted && st.IsReadOnly;

            if (st.TapeBlockPos >= 0)
            {
                if (_lastTapeBlockPos >= 0)
                {
                    if (st.TapeBlockPos > _lastTapeBlockPos)
                    {
                        _spinDirection = 1f;
                        _rewindSpeedBoost = 1f;
                        TriggerActivity(2.2f);
                    }
                    else if (st.TapeBlockPos < _lastTapeBlockPos)
                    {
                        _spinDirection = -1f;
                        _rewindSpeedBoost = st.TapeBlockPos == 0 ? 1.85f : 1.25f;
                        TriggerActivity(2.4f);
                    }
                }
                _lastTapeBlockPos = st.TapeBlockPos;
            }
            else if (st.IsBusy)
            {
                _spinDirection = 1f;
                _rewindSpeedBoost = 1f;
            }

            if (st.IsBusy)
                TriggerActivity(2.2f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool wasBusy = _activityTimer > 0f;
            if (_activityTimer > 0f)
                _activityTimer = Mathf.Max(0f, _activityTimer - dt);

            bool busy = _activityTimer > 0f;

            if (HasTapeMounted)
            {
                if (_isAirLoading)
                {
                    // Authentic IBM 3420 automatic air-column threading: tape loops shoot down into vacuum columns
                    _airLoadProgress = Mathf.Min(1f, _airLoadProgress + dt / 1.35f);
                    float easeOut = 1f - Mathf.Pow(1f - _airLoadProgress, 3f);
                    float bounce = Mathf.Sin(_airLoadProgress * Mathf.PI * 3.5f) * (1f - _airLoadProgress) * 0.08f;
                    float targetDepth = Mathf.Lerp(0.06f, 0.55f, easeOut) + bounce;
                    _leftLoopDepth = targetDepth;
                    _rightLoopDepth = Mathf.Clamp(targetDepth + 0.03f, 0.06f, 0.92f);

                    _leftReelVel = Mathf.Lerp(_leftReelVel, ActiveReelSpinSpeed * 0.85f, dt * 8f);
                    _rightReelVel = Mathf.Lerp(_rightReelVel, ActiveReelSpinSpeed * 0.95f, dt * 8f);
                    _capstanVel = Mathf.Lerp(_capstanVel, 1400f, dt * 10f);

                    if (_airLoadProgress >= 1f)
                        _isAirLoading = false;
                }
                else if (busy)
                {
                    // Authentic IBM 3420 start-stop block I/O:
                    // Capstan zips in rapid bursts, vacuum loops bounce in anti-phase, and reel servos kick in to re-center them.
                    _servoPhase += dt * 7.8f;
                    float burstWave = Mathf.Sin(_servoPhase);
                    float fastJitter = Mathf.Sin(_servoPhase * 2.7f) * 0.35f;
                    float servoPulse = Mathf.Clamp01((burstWave + 0.35f) * 1.15f);
                    float dirSign = _spinDirection < 0f
                        ? -_rewindSpeedBoost
                        : ((Mathf.Sin(_servoPhase * 0.31f) > -0.78f) ? 1f : -0.45f);

                    float targetLeftDepth = 0.54f - burstWave * 0.24f - fastJitter * 0.08f;
                    float targetRightDepth = 0.56f + burstWave * 0.24f + fastJitter * 0.07f;
                    _leftLoopDepth = Mathf.Lerp(_leftLoopDepth, targetLeftDepth, dt * 14f);
                    _rightLoopDepth = Mathf.Lerp(_rightLoopDepth, targetRightDepth, dt * 14f);

                    float targetLeftVel = ActiveReelSpinSpeed * (0.28f + 0.95f * servoPulse) * dirSign;
                    float targetRightVel = ActiveReelSpinSpeed * 1.12f * (0.25f + 0.95f * (1f - servoPulse * 0.45f)) * dirSign;
                    _leftReelVel = Mathf.Lerp(_leftReelVel, targetLeftVel, dt * 12f);
                    _rightReelVel = Mathf.Lerp(_rightReelVel, targetRightVel, dt * 12f);
                    _capstanVel = Mathf.Lerp(_capstanVel, 1850f * dirSign, dt * 16f);
                }
                else
                {
                    // Mounted & Ready: gentle air-cushion float at mid-column, reels smoothly brake to stop
                    float floatWave = Mathf.Sin(Time.time * 2.1f + (transform.position.x + transform.position.z) * 0.7f) * 0.012f;
                    _leftLoopDepth = Mathf.Lerp(_leftLoopDepth, 0.54f + floatWave, dt * 4f);
                    _rightLoopDepth = Mathf.Lerp(_rightLoopDepth, 0.56f - floatWave, dt * 4f);

                    float idleTarget = IdleReelSpinSpeed;
                    _leftReelVel = Mathf.MoveTowards(_leftReelVel, idleTarget, dt * 900f);
                    _rightReelVel = Mathf.MoveTowards(_rightReelVel, idleTarget, dt * 900f);
                    _capstanVel = Mathf.MoveTowards(_capstanVel, 0f, dt * 3600f);
                }

                if (Mathf.Abs(_leftReelVel) > 0.1f && _leftReelPivot != null)
                    _leftReelPivot.Rotate(Vector3.forward, -_leftReelVel * dt, Space.Self);
                if (Mathf.Abs(_rightReelVel) > 0.1f && _rightReelPivot != null)
                    _rightReelPivot.Rotate(Vector3.forward, -_rightReelVel * dt, Space.Self);
                if (Mathf.Abs(_capstanVel) > 0.1f && _capstanPivot != null)
                    _capstanPivot.Rotate(Vector3.forward, _capstanVel * dt, Space.Self);

                UpdateVacuumLoopGeometry();
            }

            float fpTarget = IsFileProtected ? 1f : 0f;
            if (wasBusy != busy || busy || _busyBulbGlow > 0.001f || _loadBulbGlow > 0.001f || Mathf.Abs(_fileProtectGlow - fpTarget) > 0.001f)
                UpdateLed();

            if (_whisperSource != null)
            {
                float targetVol = (busy || _isAirLoading) ? 0.09f : 0f;
                if (targetVol > 0f && !_whisperSource.isPlaying) _whisperSource.Play();
                _whisperSource.volume = Mathf.MoveTowards(_whisperSource.volume, targetVol, dt * 1.5f);
                if (_whisperSource.volume <= 0.001f && _whisperSource.isPlaying) _whisperSource.Stop();
            }
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock _ledMpb;

        private void UpdateLed()
        {
            if (_ledMpb == null) _ledMpb = new MaterialPropertyBlock();

            if (ReadyLedRenderer != null)
            {
                Color c;
                float intensity;
                if (_activityTimer > 0f)
                {
                    bool flash = (Time.time * 10f) % 1f < 0.6f;
                    c = flash ? new Color(0.25f, 1.0f, 0.45f) : new Color(0.10f, 0.55f, 0.22f);
                    intensity = flash ? 2.8f : 1.0f;
                }
                else if (HasTapeMounted)
                {
                    c = new Color(0.15f, 0.90f, 0.35f);
                    intensity = 1.8f;
                }
                else
                {
                    c = new Color(0.95f, 0.65f, 0.1f);
                    intensity = 1.2f;
                }

                ReadyLedRenderer.GetPropertyBlock(_ledMpb);
                _ledMpb.SetColor(BaseColorId, c);
                _ledMpb.SetColor(EmissionColorId, c * intensity);
                ReadyLedRenderer.SetPropertyBlock(_ledMpb);
            }

            // Internal fluorescent backlighting of the twin vacuum columns
            Color colBase;
            Color colEmissive;
            if (_activityTimer > 0f || _isAirLoading)
            {
                colBase = new Color(0.76f, 0.88f, 0.94f);
                colEmissive = new Color(0.45f, 0.68f, 0.78f);
            }
            else if (HasTapeMounted)
            {
                colBase = new Color(0.62f, 0.72f, 0.78f);
                colEmissive = new Color(0.22f, 0.34f, 0.42f);
            }
            else
            {
                colBase = new Color(0.24f, 0.27f, 0.30f);
                colEmissive = new Color(0.03f, 0.04f, 0.05f);
            }

            ApplyBacklight(_leftColumnBacklight, colBase, colEmissive);
            ApplyBacklight(_rightColumnBacklight, colBase, colEmissive);

            // Live IBM 3420 incandescent tungsten operator-panel bulbs (warm filament rise & afterglow decay)
            float dt = Time.deltaTime;
            bool busyNow = _activityTimer > 0f || _isAirLoading;
            bool busyPulse = (Time.time * 9f) % 1f < 0.65f;
            bool isOnline = BoundDeviceInfo != null || (RoomDeviceManager.Instance?.LatestSnapshot != null && RoomDeviceManager.Instance.LatestSnapshot.Connected);
            bool isReady = HasTapeMounted && !_isAirLoading;

            _loadBulbGlow   = StepIncandescent(_loadBulbGlow,   _isAirLoading ? (busyPulse ? 1f : 0.55f) : 0f, dt);
            _fileProtectGlow = StepIncandescent(_fileProtectGlow, IsFileProtected ? 1f : 0f, dt);
            _readyBulbGlow  = StepIncandescent(_readyBulbGlow,  isReady ? 1f : 0f, dt);
            _onlineBulbGlow = StepIncandescent(_onlineBulbGlow, isOnline ? 1f : 0f, dt);
            _busyBulbGlow   = StepIncandescent(_busyBulbGlow,   busyNow ? (busyPulse ? 1f : 0.40f) : 0f, dt);

            // POWER: steady warm tungsten behind ruby-red lens
            ApplyIncandescentBulb(_lampPower,  new Color(0.20f, 0.05f, 0.04f), new Color(1.00f, 0.30f, 0.16f), 1.0f, 1.55f);
            // LOAD: warm incandescent olive-green pushbutton lens during air-loading
            ApplyIncandescentBulb(_lampLoad,   new Color(0.11f, 0.28f, 0.12f), new Color(0.55f, 0.92f, 0.32f), _loadBulbGlow, 1.95f);
            // FILE PROTECT: warm amber-gold incandescent lens when mounted read-only (no write-ring)
            ApplyIncandescentBulb(_lampFileProtect, new Color(0.20f, 0.14f, 0.05f), new Color(1.00f, 0.78f, 0.24f), _fileProtectGlow, 1.95f);
            // READY: warm vintage yellow-green tungsten jewel
            ApplyIncandescentBulb(_lampReady,  new Color(0.08f, 0.14f, 0.07f), new Color(0.52f, 0.90f, 0.30f), _readyBulbGlow, 1.85f);
            // ONLINE: warm golden-amber tungsten jewel
            ApplyIncandescentBulb(_lampOnline, new Color(0.16f, 0.11f, 0.05f), new Color(1.00f, 0.72f, 0.22f), _onlineBulbGlow, 1.85f);
            // BUSY: warm ruby-orange tungsten jewel with soft filament flicker on I/O
            ApplyIncandescentBulb(_lampBusy,   new Color(0.16f, 0.06f, 0.05f), new Color(1.00f, 0.32f, 0.16f), _busyBulbGlow, 2.20f);
        }

        private static float StepIncandescent(float current, float target, float dt)
        {
            // Authentic tungsten filament: brisk warm-up, softer warm afterglow cool-down
            float rate = target > current ? 18f : 5.5f;
            return Mathf.MoveTowards(current, target, rate * Mathf.Max(0.001f, dt));
        }

        private void ApplyIncandescentBulb(Renderer r, Color offLens, Color litTungsten, float glow01, float emissionScale)
        {
            if (r == null) return;
            Color baseCol = Color.Lerp(offLens, litTungsten, glow01);
            Color emCol = litTungsten * (glow01 * glow01 * emissionScale);
            ApplyBacklight(r, baseCol, emCol);
        }

        private void ApplyBacklight(Renderer r, Color baseCol, Color emissiveCol)
        {
            if (r == null) return;
            r.GetPropertyBlock(_ledMpb);
            _ledMpb.SetColor(BaseColorId, baseCol);
            _ledMpb.SetColor(EmissionColorId, emissiveCol);
            r.SetPropertyBlock(_ledMpb);
        }
    }
}
