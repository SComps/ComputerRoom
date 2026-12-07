using System;
using System.Collections.Generic;
using ComputerRoom.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// The Computer Room's resident IBM Customer Engineer (CE) — slightly overweight, pot-bellied,
    /// cigarette perpetually dangling from his mouth — who shuffles randomly from cabinet to cabinet
    /// inspecting hardware while comic thought bubbles pop up over his head spouting stylized
    /// expletives about cat hair, sysprogs, and dumb users.
    /// </summary>
    public sealed class ComputerRoomCE : MonoBehaviour, IInteractableDevice
    {
        public static ComputerRoomCE ActiveInstance { get; private set; }
        public bool IsPresentInRoom => _state != CeState.Away;
        public Vector3 FloorPosition => new Vector3(transform.position.x, 0f, transform.position.z);

        private enum CeState
        {
            Away,
            EnteringRoom,
            WalkingToCabinet,
            InspectingCabinet,
            LeavingRoom
        }

        private struct CabinetStop
        {
            public string Label;
            public GameObject TargetObject;
            public Vector3 StandPoint;
            public Vector3 LookPoint;
        }

        private struct ComplaintLine
        {
            public string Expletive;
            public string Body;
            public string Category; // "CAT", "SYSPROG", "USER"
        }

        private static readonly ComplaintLine[] Complaints =
        {
            // Cat hair complaints
            new ComplaintLine { Expletive = "@#$%!", Body = "CAT HAIR CLOGGING THE 3380 AIR FILTER AGAIN!", Category = "CAT" },
            new ComplaintLine { Expletive = "*&^%!", Body = "WHO LET THAT CAT NAP ON THE 1403 RIBBON?!", Category = "CAT" },
            new ComplaintLine { Expletive = "#@&*!", Body = "FULL OF CAT FUR... VOIDED THE IBM CONTRACT!", Category = "CAT" },
            new ComplaintLine { Expletive = "%$#@!", Body = "PATCH SHED ALL OVER THE 3420 TAPE HEADS!", Category = "CAT" },
            new ComplaintLine { Expletive = "$#@&!", Body = "PULLING CAT HAIR OUT OF THE CHANNEL BLOWER...", Category = "CAT" },
            new ComplaintLine { Expletive = "@#*&!", Body = "STATIC FROM CAT HAIR JUST CRASHED THE CPU!", Category = "CAT" },

            // Sysprog complaints
            new ComplaintLine { Expletive = "#@$%!", Body = "SYSPROGS BLAMING HARDWARE FOR THEIR BAD IPL!", Category = "SYSPROG" },
            new ComplaintLine { Expletive = "*&^%!", Body = "IT IS NOT A CHANNEL CHECK, SYSPROG... FIX YOUR JCL!", Category = "SYSPROG" },
            new ComplaintLine { Expletive = "%$#@!", Body = "SYSPROG BROKE THE IOCDS AND CALLED FIELD SERVICE!", Category = "SYSPROG" },
            new ComplaintLine { Expletive = "@#$%!", Body = "TELL THE SYSPROG TO READ PRINCIPLES OF OPERATION!", Category = "SYSPROG" },
            new ComplaintLine { Expletive = "&%$#!", Body = "SYSPROGS NEVER READ THE PTF COVER LETTER!", Category = "SYSPROG" },
            new ComplaintLine { Expletive = "#@&*!", Body = "THREE HOURS FOR A SYSPROG TYPO IN PARMLIB!", Category = "SYSPROG" },

            // Dumb user complaints
            new ComplaintLine { Expletive = "$#@%!", Body = "DUMB USER JAMMED THE 2540 WITH FOLDED CARDS!", Category = "USER" },
            new ComplaintLine { Expletive = "@#$%!", Body = "USER SPILLED COFFEE IN THE 3279 KEYBOARD AGAIN!", Category = "USER" },
            new ComplaintLine { Expletive = "*&^%!", Body = "SCREEN IS BLANK? TRY THE POWER SWITCH, GENIUS!", Category = "USER" },
            new ComplaintLine { Expletive = "#@&*!", Body = "USERS KEEP POUNDING RESET LIKE A SLOT MACHINE!", Category = "USER" },
            new ComplaintLine { Expletive = "%$#@!", Body = "WHO TOLD THE USERS THEY COULD TOUCH THE CONSOLE?!", Category = "USER" },
            new ComplaintLine { Expletive = "@#*&!", Body = "DUMB USER TRIED TO LOAD A FLOPPY IN THE TAPE DRIVE!", Category = "USER" },
        };

        // Open-aisle perimeter loop (matches ComputerRoomCat walkways) used as fallback waypoints
        private static readonly Vector3[] AisleWaypoints =
        {
            new Vector3(-3.4f, 0f, -4.6f),
            new Vector3( 0.0f, 0f, -4.6f),
            new Vector3( 3.6f, 0f, -4.4f),
            new Vector3( 3.7f, 0f, -1.5f),
            new Vector3( 3.7f, 0f,  1.8f),
            new Vector3( 2.3f, 0f,  5.2f),
            new Vector3( 0.0f, 0f,  5.0f),
            new Vector3(-3.4f, 0f,  4.9f),
            new Vector3(-3.4f, 0f,  1.6f),
            new Vector3(-3.4f, 0f, -1.6f)
        };

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");

        // Character physical scale (meters)
        private const float SpriteHeight = 1.78f;
        private const float FallbackSpriteWidth = 0.72f;
        private const float WalkSpeed = 1.08f;

        // Thought bubble dimensions & texture size
        private const int BubbleTexW = 512;
        private const int BubbleTexH = 256;
        private const float BubbleWorldW = 1.38f;
        private const float BubbleWorldH = 0.69f;

        private CeState _state = CeState.Away;
        private CabinetStop _currentStop;
        private GameObject _lastVisitedObject;
        private float _awayTimer;
        private int _stopsRemainingThisVisit;
        private float _inspectTimer;
        private float _walkPhase;
        private float _idlePhase;
        private float _stuckTimer;
        private Vector3 _lastProgressPos;
        private readonly List<Vector3> _pathWaypoints = new List<Vector3>(32);
        private int _pathIndex;
        private GameObject _floorShadowGo;

        // Visual hierarchy
        private Transform _billboardRoot;
        private Transform _spriteQuad;
        private float _spriteWidth = FallbackSpriteWidth;
        private Material _spriteMat;
        private Material _shadowMat;
        private Texture2D _shadowTex;
        private BoxCollider _interactCollider;

        // Thought bubble visual state
        private Transform _bubbleRoot;
        private Transform _bubbleQuad;
        private Material _bubbleMat;
        private Texture2D _bubbleTex;
        private float _bubbleCooldown;
        private float _bubbleVisibleTimer;
        private float _bubbleDuration;
        private int _lastComplaintIndex = -1;
        private string _activeComplaintSummary = "Shuffling between cabinets";

        // Cigarette smoke puffs
        private struct SmokePuff
        {
            public Transform Tr;
            public Material Mat;
            public float Age;
            public float Lifetime;
            public float DriftX;
            public float RiseSpeed;
        }

        private readonly List<SmokePuff> _smokePuffs = new List<SmokePuff>(6);
        private Texture2D _smokeTex;
        private float _smokeSpawnTimer;

        private readonly List<(GameObject go, string label)> _cabinetScratch = new List<(GameObject, string)>(32);
        private readonly HashSet<GameObject> _visitedThisVisit = new HashSet<GameObject>();

        public string DeviceId => "ROOM-CE";
        public string DisplayName => "IBM Customer Engineer (CE)";
        public string StatusSummary
        {
            get
            {
                if (_state == CeState.LeavingRoom)
                    return "Heading back out to the hallway • [E / Click] Ask what's wrong";
                if (_state == CeState.InspectingCabinet && !string.IsNullOrEmpty(_currentStop.Label))
                    return $"Grumbling at {_currentStop.Label} • [E / Click] Ask what's wrong";
                return $"{_activeComplaintSummary} • [E / Click] Ask what's wrong";
            }
        }

        public void SetHighlighted(bool highlighted)
        {
            if (_spriteMat == null) return;
            Color tint = highlighted ? new Color(1.12f, 1.12f, 1.04f, 1f) : Color.white;
            if (_spriteMat.HasProperty(BaseColorId)) _spriteMat.SetColor(BaseColorId, tint);
            else _spriteMat.color = tint;
        }

        public void OnInteract()
        {
            TriggerRandomThoughtBubble(forceNow: true);
        }

        private void Awake()
        {
            ActiveInstance = this;
        }

        private void Start()
        {
            BuildVisuals();
            BuildThoughtBubble();
            BuildSmokePuffs();

            // Start away from the room so the CE periodically walks in through the South Exit Door
            // instead of standing around constantly (first visit arrives after 20–45 seconds).
            SetCeVisible(false);
            _state = CeState.Away;
            _awayTimer = UnityEngine.Random.Range(20f, 45f);
            _bubbleCooldown = UnityEngine.Random.Range(3.0f, 6.5f);
        }

        private void SetCeVisible(bool visible)
        {
            if (_billboardRoot != null)
                _billboardRoot.gameObject.SetActive(visible);
            if (_floorShadowGo != null)
                _floorShadowGo.SetActive(visible);
            if (_interactCollider != null)
                _interactCollider.enabled = visible;
            if (!visible && _bubbleRoot != null)
            {
                _bubbleVisibleTimer = 0f;
                _bubbleRoot.gameObject.SetActive(false);
            }
        }

        private static Vector3 GetSouthExitDoorInsidePoint(float insetFromWall = 0.65f)
        {
            GetLiveRoomHalfExtents(out _, out float halfD);
            return new Vector3(0f, 0f, -halfD + insetFromWall);
        }

        private void BeginNewVisit()
        {
            Vector3 doorSpawn = GetSouthExitDoorInsidePoint(0.55f);
            Vector3 doorEntry = FindNearestClearFloorPoint(GetSouthExitDoorInsidePoint(1.85f), 0.55f);
            transform.position = doorSpawn;
            transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            _lastProgressPos = transform.position;
            _stuckTimer = 0f;
            _stopsRemainingThisVisit = UnityEngine.Random.Range(1, 4); // 1 to 3 visible cabinets per visit
            _visitedThisVisit.Clear();
            _bubbleCooldown = UnityEngine.Random.Range(2.5f, 5.5f);

            SetCeVisible(true);
            _pathWaypoints.Clear();
            _pathWaypoints.Add(doorEntry);
            _pathIndex = 0;
            _state = CeState.EnteringRoom;
        }

        private void BeginLeavingRoom()
        {
            Vector3 doorTarget = FindNearestClearFloorPoint(GetSouthExitDoorInsidePoint(1.25f), 0.45f);
            Vector3 doorExit = GetSouthExitDoorInsidePoint(0.55f);

            ComputeGridPath(transform.position, doorTarget, _pathWaypoints);
            _pathWaypoints.Add(doorExit);
            _pathIndex = 0;
            _stuckTimer = 0f;
            _lastProgressPos = transform.position;
            _state = CeState.LeavingRoom;
        }

        private void OnDestroy()
        {
            if (ActiveInstance == this)
                ActiveInstance = null;
            if (_spriteMat != null) Destroy(_spriteMat);
            if (_shadowMat != null) Destroy(_shadowMat);
            if (_shadowTex != null) Destroy(_shadowTex);
            if (_bubbleMat != null) Destroy(_bubbleMat);
            if (_bubbleTex != null) Destroy(_bubbleTex);
            if (_smokeTex != null) Destroy(_smokeTex);
            for (int i = 0; i < _smokePuffs.Count; i++)
            {
                if (_smokePuffs[i].Mat != null)
                    Destroy(_smokePuffs[i].Mat);
            }
            _smokePuffs.Clear();
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            if (_state == CeState.Away)
            {
                _awayTimer -= dt;
                if (_awayTimer <= 0f)
                    BeginNewVisit();
                return;
            }

            _idlePhase += dt;

            if (_state == CeState.InspectingCabinet)
                UpdateInspecting(dt);
            else
                UpdateWalking(dt);

            UpdateBillboarding();
            UpdateThoughtBubble(dt);
            UpdateCigaretteSmoke(dt);
        }

        // =====================================================================
        // Visual Setup
        // =====================================================================

        private void BuildVisuals()
        {
            var tex = Resources.Load<Texture2D>("Textures/Characters/computer_engineer");
            _spriteWidth = FallbackSpriteWidth;
            if (tex != null)
            {
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                if (tex.height > 0 && tex.width > 0)
                    _spriteWidth = SpriteHeight * ((float)tex.width / tex.height);
            }

            // Interaction collider trimmed tightly to the visible CE silhouette (trigger so it never blocks player movement)
            _interactCollider = gameObject.AddComponent<BoxCollider>();
            _interactCollider.center = new Vector3(0f, SpriteHeight * 0.5f, 0f);
            _interactCollider.size = new Vector3(Mathf.Max(0.55f, _spriteWidth), SpriteHeight, 0.55f);
            _interactCollider.isTrigger = true;

            // Soft contact shadow disc on the raised floor
            _shadowTex = CreateRadialSoftTexture(64, new Color(0.02f, 0.03f, 0.05f, 0.42f));
            _shadowMat = CreateTransparentUnlitMaterial(_shadowTex);
            var shadowGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadowGo.name = "CE_FloorShadow";
            _floorShadowGo = shadowGo;
            shadowGo.transform.SetParent(transform, false);
            shadowGo.transform.localPosition = new Vector3(0f, 0.008f, 0f);
            shadowGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadowGo.transform.localScale = new Vector3(0.76f, 0.76f, 1f);
            Destroy(shadowGo.GetComponent<Collider>());
            var shadowRend = shadowGo.GetComponent<Renderer>();
            shadowRend.sharedMaterial = _shadowMat;
            shadowRend.shadowCastingMode = ShadowCastingMode.Off;
            shadowRend.receiveShadows = false;

            // Cylindrical Y-axis billboard root
            var bbGo = new GameObject("CE_BillboardRoot");
            bbGo.transform.SetParent(transform, false);
            bbGo.transform.localPosition = Vector3.zero;
            _billboardRoot = bbGo.transform;

            // Character sprite quad sized precisely to the trimmed texture aspect ratio
            var quadGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quadGo.name = "CE_Sprite";
            quadGo.transform.SetParent(_billboardRoot, false);
            quadGo.transform.localPosition = new Vector3(0f, SpriteHeight * 0.5f, 0f);
            quadGo.transform.localScale = new Vector3(_spriteWidth, SpriteHeight, 1f);
            Destroy(quadGo.GetComponent<Collider>());
            _spriteQuad = quadGo.transform;

            _spriteMat = CreateTransparentLitSpriteMaterial(tex);
            var rend = quadGo.GetComponent<Renderer>();
            rend.sharedMaterial = _spriteMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        private void BuildThoughtBubble()
        {
            var rootGo = new GameObject("CE_ThoughtBubbleRoot");
            rootGo.transform.SetParent(_billboardRoot, false);
            rootGo.transform.localPosition = new Vector3(0.18f, SpriteHeight + 0.44f, 0.02f);
            rootGo.transform.localScale = Vector3.zero;
            _bubbleRoot = rootGo.transform;

            var quadGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quadGo.name = "CE_ThoughtBubbleQuad";
            quadGo.transform.SetParent(_bubbleRoot, false);
            quadGo.transform.localPosition = Vector3.zero;
            quadGo.transform.localScale = new Vector3(BubbleWorldW, BubbleWorldH, 1f);
            Destroy(quadGo.GetComponent<Collider>());
            _bubbleQuad = quadGo.transform;

            _bubbleTex = new Texture2D(BubbleTexW, BubbleTexH, TextureFormat.RGBA32, true)
            {
                name = "CE_ThoughtBubbleTex",
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 4
            };

            _bubbleMat = CreateTransparentUnlitMaterial(_bubbleTex);
            var rend = quadGo.GetComponent<Renderer>();
            rend.sharedMaterial = _bubbleMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;

            _bubbleRoot.gameObject.SetActive(false);
        }

        private void BuildSmokePuffs()
        {
            _smokeTex = CreateRadialSoftTexture(32, new Color(0.84f, 0.86f, 0.90f, 0.55f));
            for (int i = 0; i < 4; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = $"CE_CigSmoke_{i}";
                go.transform.SetParent(_billboardRoot, false);
                go.transform.localPosition = new Vector3(-0.15f, SpriteHeight * 0.82f, -0.02f);
                go.transform.localScale = Vector3.zero;
                Destroy(go.GetComponent<Collider>());

                var mat = CreateTransparentUnlitMaterial(_smokeTex);
                var rend = go.GetComponent<Renderer>();
                rend.sharedMaterial = mat;
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;

                _smokePuffs.Add(new SmokePuff
                {
                    Tr = go.transform,
                    Mat = mat,
                    Age = -1f,
                    Lifetime = 1.6f,
                    DriftX = 0f,
                    RiseSpeed = 0.16f
                });
            }
        }

        private static Material CreateTransparentLitSpriteMaterial(Texture2D tex)
        {
            // Use URP Lit Alpha Cutout (_AlphaClip = 1 / _ALPHATEST_ON) so transparent background
            // pixels are hard-discarded in the fragment shader (zero black square, proper depth sorting).
            var mat = new Material(SafeShaderCache.LitShader);
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.45f);
            mat.SetInt("_SrcBlend", (int)BlendMode.One);
            mat.SetInt("_DstBlend", (int)BlendMode.Zero);
            mat.SetInt("_ZWrite", 1);
            mat.SetInt("_Cull", (int)CullMode.Off);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)RenderQueue.AlphaTest;

            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, Color.white);
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, 0.05f);
            if (mat.HasProperty(MetallicId)) mat.SetFloat(MetallicId, 0f);

            if (tex != null)
            {
                if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, tex);
                else mat.mainTexture = tex;

                // Mild emission lift so the CE remains clearly readable in dimmer aisles
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty(EmissionMapId)) mat.SetTexture(EmissionMapId, tex);
                if (mat.HasProperty(EmissionColorId)) mat.SetColor(EmissionColorId, new Color(0.28f, 0.28f, 0.28f));
            }
            return mat;
        }

        private static Material CreateTransparentUnlitMaterial(Texture2D tex)
        {
            var mat = new Material(SafeShaderCache.UnlitTransparentShader);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = 3050;

            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, Color.white);
            else mat.color = Color.white;

            if (tex != null)
            {
                if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, tex);
                else mat.mainTexture = tex;
            }
            return mat;
        }

        private static Texture2D CreateRadialSoftTexture(int size, Color centerColor)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a;
                    px[y * size + x] = new Color(centerColor.r, centerColor.g, centerColor.b, centerColor.a * a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }

        // =====================================================================
        // Cabinet Discovery & Roaming AI
        // =====================================================================

        private void PickNextCabinetTarget()
        {
            var mgr = RoomDeviceManager.Instance;
            _cabinetScratch.Clear();

            if (mgr != null)
            {
                AddIfActive(mgr.Mainframe, "Mainframe CPU");
                AddIfActive(mgr.OperatorConsole, "Operator Console");
                AddIfActive(mgr.CardUnit, "Card Reader");
                AddIfActive(mgr.CardPunchUnit, "2540 Card Punch");
                AddIfActive(mgr.TapeLibrary3494, "3494 Tape Library");
                AddIfActive(mgr.FiconDirectorRack, "FICON Director Rack");
                AddIfActive(mgr.EthernetSwitchRack, "Ethernet Switch Rack");

                if (mgr.DasdUnits != null)
                {
                    for (int i = 0; i < mgr.DasdUnits.Count; i++)
                        AddIfActive(mgr.DasdUnits[i], $"DASD Cabinet #{i + 1}");
                }
                if (mgr.TapeDrives != null)
                {
                    for (int i = 0; i < mgr.TapeDrives.Count; i++)
                        AddIfActive(mgr.TapeDrives[i], $"Tape Drive #{i + 1}");
                }
                if (mgr.Printers != null)
                {
                    for (int i = 0; i < mgr.Printers.Count; i++)
                        AddIfActive(mgr.Printers[i], $"Printer #{i + 1}");
                }
            }

            if (_cabinetScratch.Count > 0)
            {
                // Try up to 10 random picks to find a visible cabinet not yet visited this trip with a clean A* path
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    var pick = _cabinetScratch[UnityEngine.Random.Range(0, _cabinetScratch.Count)];
                    if (_cabinetScratch.Count > 1 && (_visitedThisVisit.Contains(pick.go) || pick.go == _lastVisitedObject) && attempt < 7)
                        continue;

                    if (TryComputeCabinetStandSpot(pick.go, pick.label, out CabinetStop stop) &&
                        ComputeGridPath(transform.position, stop.StandPoint, _pathWaypoints))
                    {
                        _currentStop = stop;
                        _visitedThisVisit.Add(pick.go);
                        _pathIndex = 0;
                        _state = CeState.WalkingToCabinet;
                        _stuckTimer = 0f;
                        _lastProgressPos = transform.position;
                        return;
                    }
                }
            }

            // Fallback: pick a random open aisle node reachable via A*
            Vector3 wp = AisleWaypoints[UnityEngine.Random.Range(0, AisleWaypoints.Length)];
            Vector3 clearWp = FindNearestClearFloorPoint(wp, 0.58f);
            _currentStop = new CabinetStop
            {
                Label = "Raised-Floor Aisle",
                TargetObject = null,
                StandPoint = clearWp,
                LookPoint = Vector3.zero
            };
            ComputeGridPath(transform.position, clearWp, _pathWaypoints);
            _pathIndex = 0;
            _state = CeState.WalkingToCabinet;
            _stuckTimer = 0f;
            _lastProgressPos = transform.position;
        }

        private void AddIfActive(Component comp, string label)
        {
            if (comp == null || !comp.gameObject.activeInHierarchy)
                return;

            // Only target genuinely visible cabinets (at least one enabled Renderer)
            var renderers = comp.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i].enabled)
                {
                    _cabinetScratch.Add((comp.gameObject, label));
                    return;
                }
            }
        }

        private bool TryComputeCabinetStandSpot(GameObject targetGo, string label, out CabinetStop stop)
        {
            stop = default;
            if (targetGo == null) return false;

            Bounds combined = new Bounds(targetGo.transform.position, Vector3.zero);
            bool hasBounds = false;
            var renderers = targetGo.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled) continue;
                if (!hasBounds)
                {
                    combined = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }

            Vector3 center = hasBounds ? combined.center : targetGo.transform.position;
            float standOff = hasBounds
                ? Mathf.Clamp(Mathf.Max(combined.extents.x, combined.extents.z) + 1.05f, 1.15f, 2.35f)
                : 1.35f;

            Vector3 fwd = targetGo.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.back;
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

            // Try open aisle spots in front of the cabinet first, then front-left/front-right/back,
            // requiring generous 0.60m clearance so the CE NEVER picks a tight gap between two cabinets.
            Vector3[] dirs = { fwd, (fwd + right * 0.45f).normalized, (fwd - right * 0.45f).normalized, -fwd, right, -right };
            Vector3 chosen = Vector3.zero;
            bool found = false;
            for (int i = 0; i < dirs.Length; i++)
            {
                Vector3 cand = ClampInsideLiveRoom(new Vector3(center.x, 0f, center.z) + dirs[i] * standOff, 1.0f);
                if (!IsBlockedAt(cand, 0.60f))
                {
                    chosen = cand;
                    found = true;
                    break;
                }
            }

            if (!found)
                return false;

            stop = new CabinetStop
            {
                Label = label,
                TargetObject = targetGo,
                StandPoint = chosen,
                LookPoint = new Vector3(center.x, 0f, center.z)
            };
            return true;
        }

        private void UpdateWalking(float dt)
        {
            if (_pathWaypoints.Count == 0 || _pathIndex >= _pathWaypoints.Count)
            {
                OnArrivedAtPathDestination();
                return;
            }

            Vector3 goal = _pathWaypoints[_pathIndex];
            Vector3 toGoal = goal - transform.position;
            toGoal.y = 0f;
            float dist = toGoal.magnitude;
            float arriveThresh = (_pathIndex == _pathWaypoints.Count - 1) ? 0.35f : 0.42f;

            if (dist < arriveThresh)
            {
                _pathIndex++;
                if (_pathIndex >= _pathWaypoints.Count)
                {
                    OnArrivedAtPathDestination();
                    return;
                }
                goal = _pathWaypoints[_pathIndex];
                toGoal = goal - transform.position;
                toGoal.y = 0f;
                dist = toGoal.magnitude;
                if (dist < 0.001f) return;
            }

            // Safety stuck recovery: recompute A* path if blocked for 2s; if still stuck, move on or leave
            _stuckTimer += dt;
            if (_stuckTimer >= 2.0f)
            {
                if (Vector3.Distance(transform.position, _lastProgressPos) < 0.30f)
                {
                    if (_state == CeState.LeavingRoom)
                    {
                        // Smoothly finish leaving if doorway is crowded
                        FinishLeavingRoom();
                        return;
                    }
                    else if (_state == CeState.EnteringRoom)
                    {
                        PickNextCabinetTarget();
                        return;
                    }
                    else
                    {
                        // Re-pick another reachable cabinet (or head out if done)
                        _stopsRemainingThisVisit--;
                        if (_stopsRemainingThisVisit <= 0)
                            BeginLeavingRoom();
                        else
                            PickNextCabinetTarget();
                        return;
                    }
                }
                _lastProgressPos = transform.position;
                _stuckTimer = 0f;
            }

            Vector3 moveDir = toGoal / dist;
            Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 6.0f);

            float step = Mathf.Min(WalkSpeed * dt, dist);
            float wallMargin = (_state == CeState.EnteringRoom || _state == CeState.LeavingRoom) ? 0.45f : 0.85f;
            Vector3 candidate = ClampInsideLiveRoom(transform.position + moveDir * step, wallMargin);

            // Only check tight physics block when inside main room; allow doorway entry/exit cleanly
            bool allowStep = (_state == CeState.EnteringRoom || _state == CeState.LeavingRoom) || !IsBlockedAt(candidate, 0.36f);
            if (allowStep)
            {
                transform.position = candidate;
            }
            else
            {
                // Nudge around immediate obstacle and trigger quick re-path on next stuck tick
                Vector3 side = new Vector3(-moveDir.z, 0f, moveDir.x);
                Vector3 leftCand = ClampInsideLiveRoom(transform.position + (moveDir + side * 0.7f).normalized * step, wallMargin);
                Vector3 rightCand = ClampInsideLiveRoom(transform.position + (moveDir - side * 0.7f).normalized * step, wallMargin);
                if (!IsBlockedAt(leftCand, 0.34f))
                    transform.position = leftCand;
                else if (!IsBlockedAt(rightCand, 0.34f))
                    transform.position = rightCand;
            }

            // Gentle, heavy-footed CE waddle animation on the sprite quad
            _walkPhase += dt * 6.8f;
            if (_spriteQuad != null)
            {
                float bob = Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.055f;
                float sway = Mathf.Sin(_walkPhase) * 2.8f;
                _spriteQuad.localPosition = new Vector3(0f, SpriteHeight * 0.5f + bob, 0f);
                _spriteQuad.localRotation = Quaternion.Euler(0f, 0f, sway);
            }
        }

        private void OnArrivedAtPathDestination()
        {
            if (_state == CeState.EnteringRoom)
            {
                PickNextCabinetTarget();
                return;
            }

            if (_state == CeState.LeavingRoom)
            {
                FinishLeavingRoom();
                return;
            }

            // Arrived at the cabinet! Pause and inspect it.
            _state = CeState.InspectingCabinet;
            _lastVisitedObject = _currentStop.TargetObject;
            _inspectTimer = UnityEngine.Random.Range(5.5f, 10.5f);

            // Higher chance of grumbling shortly after arriving at a cabinet
            if (_bubbleVisibleTimer <= 0f && _bubbleCooldown > 2.2f && UnityEngine.Random.value < 0.75f)
                _bubbleCooldown = UnityEngine.Random.Range(0.5f, 2.0f);
        }

        private void FinishLeavingRoom()
        {
            SetCeVisible(false);
            _pathWaypoints.Clear();
            _pathIndex = 0;
            _state = CeState.Away;
            // Stay out of the room for 75–180 seconds before the next service visit
            _awayTimer = UnityEngine.Random.Range(75f, 180f);
        }

        private void UpdateInspecting(float dt)
        {
            _inspectTimer -= dt;

            // Subtle breathing / tired shoulder heave while staring at the cabinet
            if (_spriteQuad != null)
            {
                float breathe = Mathf.Sin(_idlePhase * 1.9f) * 0.012f;
                _spriteQuad.localPosition = Vector3.Lerp(
                    _spriteQuad.localPosition,
                    new Vector3(0f, SpriteHeight * 0.5f + breathe, 0f),
                    dt * 6f);
                _spriteQuad.localRotation = Quaternion.Slerp(
                    _spriteQuad.localRotation,
                    Quaternion.identity,
                    dt * 6f);
            }

            if (_inspectTimer <= 0f)
            {
                _stopsRemainingThisVisit--;
                if (_stopsRemainingThisVisit <= 0)
                    BeginLeavingRoom();
                else
                    PickNextCabinetTarget();
            }
        }

        private void UpdateBillboarding()
        {
            if (_billboardRoot == null) return;
            var cam = Camera.main;
            if (cam == null) return;

            Vector3 toCam = cam.transform.position - transform.position;
            toCam.y = 0f;
            if (toCam.sqrMagnitude < 0.0001f) return;

            // Unity Quad front face points along -Z, so point -Z toward camera (i.e. +Z away from camera)
            _billboardRoot.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);

            // Subtle horizontal flip when walking right vs left in camera space so he looks where he's going
            if ((_state == CeState.WalkingToCabinet || _state == CeState.EnteringRoom || _state == CeState.LeavingRoom) && _spriteQuad != null)
            {
                float lateral = Vector3.Dot(transform.forward, cam.transform.right);
                if (Mathf.Abs(lateral) > 0.25f)
                {
                    float sign = lateral > 0f ? -1f : 1f;
                    _spriteQuad.localScale = new Vector3(_spriteWidth * sign, SpriteHeight, 1f);
                }
            }
        }

        // =====================================================================
        // Raised-Floor 2D Grid A* Pathfinding & Obstacle Clearance
        // =====================================================================

        private static void GetLiveRoomHalfExtents(out float halfW, out float halfD)
        {
            var scaler = RoomDeviceManager.Instance != null ? RoomDeviceManager.Instance.RoomScaler : null;
            halfW = (scaler != null ? Mathf.Max(12f, scaler.CurrentWidth) : 22f) * 0.5f;
            halfD = (scaler != null ? Mathf.Max(10f, scaler.CurrentDepth) : 19f) * 0.5f;
        }

        private static Vector3 ClampInsideLiveRoom(Vector3 pos, float wallMargin = 0.85f)
        {
            GetLiveRoomHalfExtents(out float halfW, out float halfD);
            return new Vector3(
                Mathf.Clamp(pos.x, -halfW + wallMargin, halfW - wallMargin),
                0f,
                Mathf.Clamp(pos.z, -halfD + wallMargin, halfD - wallMargin));
        }

        private static bool IsBlockedAt(Vector3 floorPos, float radius = 0.48f)
        {
            // Check at waist/chest height (0.65m) with generous radius so narrow gaps between cabinets are excluded
            return Physics.CheckSphere(floorPos + Vector3.up * 0.65f, radius, ~0, QueryTriggerInteraction.Ignore);
        }

        private static Vector3 FindNearestClearFloorPoint(Vector3 desired, float radius = 0.52f)
        {
            Vector3 p = ClampInsideLiveRoom(new Vector3(desired.x, 0f, desired.z), 0.90f);
            if (!IsBlockedAt(p, radius))
                return p;

            float[] radii = { 0.6f, 1.05f, 1.6f, 2.2f, 3.0f, 4.0f };
            for (int r = 0; r < radii.Length; r++)
            {
                float rad = radii[r];
                for (int a = 0; a < 12; a++)
                {
                    float ang = a * (Mathf.PI * 2f / 12f);
                    Vector3 cand = ClampInsideLiveRoom(new Vector3(p.x + Mathf.Cos(ang) * rad, 0f, p.z + Mathf.Sin(ang) * rad), 0.90f);
                    if (!IsBlockedAt(cand, radius))
                        return cand;
                }
            }

            return ClampInsideLiveRoom(Vector3.zero, 0.90f);
        }

        /// <summary>
        /// Computes a clean, obstacle-free path across the raised-floor tile grid (0.5m resolution)
        /// using A* so the CE walks smoothly down open aisles and never gets wedged between cabinets.
        /// </summary>
        private static bool ComputeGridPath(Vector3 startWorld, Vector3 goalWorld, List<Vector3> outPath)
        {
            outPath.Clear();

            const float cellSize = 0.5f;
            GetLiveRoomHalfExtents(out float halfW, out float halfD);
            float minX = -halfW + 0.75f;
            float maxX =  halfW - 0.75f;
            float minZ = -halfD + 0.75f;
            float maxZ =  halfD - 0.75f;

            int cols = Mathf.Max(4, Mathf.FloorToInt((maxX - minX) / cellSize) + 1);
            int rows = Mathf.Max(4, Mathf.FloorToInt((maxZ - minZ) / cellSize) + 1);
            int total = cols * rows;

            int sx = Mathf.Clamp(Mathf.RoundToInt((startWorld.x - minX) / cellSize), 0, cols - 1);
            int sz = Mathf.Clamp(Mathf.RoundToInt((startWorld.z - minZ) / cellSize), 0, rows - 1);
            int gx = Mathf.Clamp(Mathf.RoundToInt((goalWorld.x - minX) / cellSize), 0, cols - 1);
            int gz = Mathf.Clamp(Mathf.RoundToInt((goalWorld.z - minZ) / cellSize), 0, rows - 1);

            int startIdx = sz * cols + sx;
            int goalIdx = gz * cols + gx;

            if (startIdx == goalIdx)
            {
                outPath.Add(new Vector3(goalWorld.x, 0f, goalWorld.z));
                return true;
            }

            // Build walkability grid lazily per cell (0 = unknown, 1 = walkable, 2 = blocked)
            byte[] walk = new byte[total];
            walk[startIdx] = 1;
            walk[goalIdx] = 1;

            float[] gScore = new float[total];
            float[] fScore = new float[total];
            int[] cameFrom = new int[total];
            bool[] inOpen = new bool[total];
            bool[] closed = new bool[total];

            for (int i = 0; i < total; i++)
            {
                gScore[i] = float.MaxValue;
                fScore[i] = float.MaxValue;
                cameFrom[i] = -1;
            }

            gScore[startIdx] = 0f;
            fScore[startIdx] = Mathf.Sqrt((gx - sx) * (gx - sx) + (gz - sz) * (gz - sz));
            var openList = new List<int>(128) { startIdx };
            inOpen[startIdx] = true;

            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
            int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
            float[] stepCost = { 1f, 1f, 1f, 1f, 1.4142f, 1.4142f, 1.4142f, 1.4142f };

            bool found = false;
            int iterations = 0;
            while (openList.Count > 0 && iterations++ < 2500)
            {
                // Pop lowest fScore
                int bestPos = 0;
                int current = openList[0];
                float bestF = fScore[current];
                for (int i = 1; i < openList.Count; i++)
                {
                    int idx = openList[i];
                    if (fScore[idx] < bestF)
                    {
                        bestF = fScore[idx];
                        current = idx;
                        bestPos = i;
                    }
                }

                if (current == goalIdx)
                {
                    found = true;
                    break;
                }

                openList[bestPos] = openList[openList.Count - 1];
                openList.RemoveAt(openList.Count - 1);
                inOpen[current] = false;
                closed[current] = true;

                int cx = current % cols;
                int cz = current / cols;

                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + dx[d];
                    int nz = cz + dz[d];
                    if (nx < 0 || nx >= cols || nz < 0 || nz >= rows) continue;
                    int nIdx = nz * cols + nx;
                    if (closed[nIdx]) continue;

                    // Prevent diagonal corner-cutting through adjacent blocked cells
                    if (d >= 4)
                    {
                        int adj1 = cz * cols + nx;
                        int adj2 = nz * cols + cx;
                        if (walk[adj1] == 0)
                            walk[adj1] = IsBlockedAt(new Vector3(minX + nx * cellSize, 0f, minZ + cz * cellSize), 0.48f) ? (byte)2 : (byte)1;
                        if (walk[adj2] == 0)
                            walk[adj2] = IsBlockedAt(new Vector3(minX + cx * cellSize, 0f, minZ + nz * cellSize), 0.48f) ? (byte)2 : (byte)1;
                        if (walk[adj1] == 2 || walk[adj2] == 2)
                            continue;
                    }

                    if (walk[nIdx] == 0)
                    {
                        Vector3 cellWorld = new Vector3(minX + nx * cellSize, 0f, minZ + nz * cellSize);
                        walk[nIdx] = IsBlockedAt(cellWorld, 0.48f) ? (byte)2 : (byte)1;
                    }
                    if (walk[nIdx] == 2) continue;

                    float tentativeG = gScore[current] + stepCost[d];
                    if (tentativeG < gScore[nIdx])
                    {
                        cameFrom[nIdx] = current;
                        gScore[nIdx] = tentativeG;
                        float h = Mathf.Sqrt((gx - nx) * (gx - nx) + (gz - nz) * (gz - nz));
                        fScore[nIdx] = tentativeG + h;
                        if (!inOpen[nIdx])
                        {
                            openList.Add(nIdx);
                            inOpen[nIdx] = true;
                        }
                    }
                }
            }

            if (!found)
                return false;

            // Reconstruct raw path from start -> goal
            var raw = new List<Vector3>(64);
            int trace = goalIdx;
            while (trace != -1 && trace != startIdx)
            {
                int tx = trace % cols;
                int tz = trace / cols;
                raw.Add(new Vector3(minX + tx * cellSize, 0f, minZ + tz * cellSize));
                trace = cameFrom[trace];
            }
            raw.Reverse();

            // Replace final cell center with exact goalWorld
            if (raw.Count > 0)
                raw[raw.Count - 1] = new Vector3(goalWorld.x, 0f, goalWorld.z);

            // Light line-of-sight string-pulling so he walks smoothly without zig-zagging
            Vector3 anchor = new Vector3(startWorld.x, 0f, startWorld.z);
            int iCur = 0;
            while (iCur < raw.Count)
            {
                int furthest = iCur;
                for (int j = raw.Count - 1; j > iCur; j--)
                {
                    if (HasClearCorridor(anchor, raw[j], 0.44f))
                    {
                        furthest = j;
                        break;
                    }
                }
                outPath.Add(raw[furthest]);
                anchor = raw[furthest];
                iCur = furthest + 1;
            }

            return outPath.Count > 0;
        }

        private static bool HasClearCorridor(Vector3 a, Vector3 b, float radius)
        {
            Vector3 diff = b - a;
            diff.y = 0f;
            float dist = diff.magnitude;
            if (dist < 0.05f) return true;
            return !Physics.SphereCast(a + Vector3.up * 0.65f, radius, diff / dist, out _, dist, ~0, QueryTriggerInteraction.Ignore);
        }

        // =====================================================================
        // Random Comic Thought Bubbles
        // =====================================================================

        private void UpdateThoughtBubble(float dt)
        {
            if (_bubbleVisibleTimer > 0f)
            {
                _bubbleVisibleTimer -= dt;
                float elapsed = _bubbleDuration - _bubbleVisibleTimer;

                // Snappy pop-in, gentle hover, smooth shrink-out
                float scale;
                if (elapsed < 0.22f)
                {
                    float t = elapsed / 0.22f;
                    scale = Mathf.SmoothStep(0.01f, 1.08f, t);
                }
                else if (elapsed < 0.34f)
                {
                    float t = (elapsed - 0.22f) / 0.12f;
                    scale = Mathf.Lerp(1.08f, 1.0f, t);
                }
                else if (_bubbleVisibleTimer < 0.30f)
                {
                    scale = Mathf.Clamp01(_bubbleVisibleTimer / 0.30f);
                }
                else
                {
                    scale = 1.0f;
                }

                float hoverY = Mathf.Sin(_idlePhase * 2.4f) * 0.025f;
                _bubbleRoot.localPosition = new Vector3(0.18f, SpriteHeight + 0.44f + hoverY, -0.02f);
                _bubbleRoot.localScale = new Vector3(scale, scale, 1f);

                if (_bubbleVisibleTimer <= 0f)
                {
                    _bubbleRoot.gameObject.SetActive(false);
                    _bubbleCooldown = UnityEngine.Random.Range(6.5f, 14.0f);
                }
            }
            else
            {
                _bubbleCooldown -= dt;
                if (_bubbleCooldown <= 0f)
                    TriggerRandomThoughtBubble(forceNow: false);
            }
        }

        private void TriggerRandomThoughtBubble(bool forceNow)
        {
            if (_bubbleRoot == null || _bubbleTex == null) return;
            if (!forceNow && _bubbleVisibleTimer > 0f) return;

            // Bias toward cat hair complaints if Patch is nearby!
            int picked = PickComplaintIndex();
            _lastComplaintIndex = picked;
            ComplaintLine line = Complaints[picked];

            RenderThoughtBubbleTexture(_bubbleTex, line.Expletive, line.Body);
            _activeComplaintSummary = $"Muttering: \"{line.Expletive} {line.Body}\"";

            _bubbleDuration = UnityEngine.Random.Range(5.2f, 6.8f);
            _bubbleVisibleTimer = _bubbleDuration;
            _bubbleRoot.gameObject.SetActive(true);
            _bubbleRoot.localScale = new Vector3(0.01f, 0.01f, 1f);
        }

        private int PickComplaintIndex()
        {
            // Check if Patch the cat is close by — if so, 65% chance to complain about cat hair!
            bool catNearby = false;
            var cat = FindAnyObjectByType<ComputerRoomCat>();
            if (cat != null && cat.gameObject.activeInHierarchy)
            {
                if (Vector3.Distance(transform.position, cat.transform.position) < 4.5f)
                    catNearby = true;
            }

            if (catNearby && UnityEngine.Random.value < 0.65f)
            {
                var catIndices = new List<int>(8);
                for (int i = 0; i < Complaints.Length; i++)
                {
                    if (Complaints[i].Category == "CAT" && i != _lastComplaintIndex)
                        catIndices.Add(i);
                }
                if (catIndices.Count > 0)
                    return catIndices[UnityEngine.Random.Range(0, catIndices.Count)];
            }

            int idx = UnityEngine.Random.Range(0, Complaints.Length);
            if (Complaints.Length > 1 && idx == _lastComplaintIndex)
                idx = (idx + 1) % Complaints.Length;
            return idx;
        }

        // =====================================================================
        // Subtle Cigarette Smoke Puffs
        // =====================================================================

        private void UpdateCigaretteSmoke(float dt)
        {
            if (_smokePuffs.Count == 0) return;

            _smokeSpawnTimer -= dt;
            if (_smokeSpawnTimer <= 0f)
            {
                _smokeSpawnTimer = UnityEngine.Random.Range(0.45f, 0.90f);
                for (int i = 0; i < _smokePuffs.Count; i++)
                {
                    var p = _smokePuffs[i];
                    if (p.Age < 0f)
                    {
                        float facingSign = _spriteQuad != null && _spriteQuad.localScale.x < 0f ? -1f : 1f;
                        p.Age = 0f;
                        p.Lifetime = UnityEngine.Random.Range(1.4f, 2.2f);
                        p.DriftX = UnityEngine.Random.Range(-0.06f, 0.06f);
                        p.RiseSpeed = UnityEngine.Random.Range(0.14f, 0.22f);
                        p.Tr.localPosition = new Vector3(-0.15f * facingSign, SpriteHeight * 0.81f, -0.025f);
                        _smokePuffs[i] = p;
                        break;
                    }
                }
            }

            for (int i = 0; i < _smokePuffs.Count; i++)
            {
                var p = _smokePuffs[i];
                if (p.Age < 0f) continue;

                p.Age += dt;
                if (p.Age >= p.Lifetime)
                {
                    p.Age = -1f;
                    p.Tr.localScale = Vector3.zero;
                    _smokePuffs[i] = p;
                    continue;
                }

                float t = p.Age / p.Lifetime;
                Vector3 pos = p.Tr.localPosition;
                pos.y += p.RiseSpeed * dt;
                pos.x += (p.DriftX + Mathf.Sin(_idlePhase * 3.0f + i) * 0.025f) * dt;
                p.Tr.localPosition = pos;

                float size = Mathf.Lerp(0.045f, 0.14f, t);
                p.Tr.localScale = new Vector3(size, size, 1f);

                float alpha = Mathf.Sin(t * Mathf.PI) * 0.55f;
                Color c = new Color(0.85f, 0.88f, 0.92f, alpha);
                if (p.Mat.HasProperty(BaseColorId)) p.Mat.SetColor(BaseColorId, c);
                else p.Mat.color = c;

                _smokePuffs[i] = p;
            }
        }

        // =====================================================================
        // Procedural Comic Thought Bubble Texture Renderer (100% Depth-Tested)
        // =====================================================================

        private static void RenderThoughtBubbleTexture(Texture2D tex, string expletive, string body)
        {
            const int w = BubbleTexW;
            const int h = BubbleTexH;
            var pixels = new Color32[w * h];

            // Cloud puffs (cx, cy, radius) forming a classic comic thought cloud in the upper 78% of the texture
            Vector3[] cloudPuffs =
            {
                new Vector3(115f, 152f, 68f),
                new Vector3(195f, 174f, 74f),
                new Vector3(285f, 178f, 76f),
                new Vector3(375f, 170f, 72f),
                new Vector3(430f, 146f, 60f),
                new Vector3(410f, 114f, 56f),
                new Vector3(330f, 102f, 60f),
                new Vector3(235f, 100f, 62f),
                new Vector3(145f, 108f, 58f),
                new Vector3( 86f, 130f, 54f),
            };

            // Trailing small thought circles leading down toward the CE's head
            Vector3[] trailPuffs =
            {
                new Vector3(142f, 44f, 16f),
                new Vector3(112f, 18f, 10f),
            };

            var outlineCol = new Color32(22, 24, 30, 255);
            var fillCol = new Color32(255, 253, 244, 255);
            var shadeCol = new Color32(236, 233, 220, 255);

            // Rasterize cloud + trailing thought circles with crisp anti-aliased dark comic outline
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    float minDist = 9999f;
                    for (int i = 0; i < cloudPuffs.Length; i++)
                    {
                        float dx = x - cloudPuffs[i].x;
                        float dy = y - cloudPuffs[i].y;
                        float d = Mathf.Sqrt(dx * dx + dy * dy) - cloudPuffs[i].z;
                        if (d < minDist) minDist = d;
                    }
                    for (int i = 0; i < trailPuffs.Length; i++)
                    {
                        float dx = x - trailPuffs[i].x;
                        float dy = y - trailPuffs[i].y;
                        float d = Mathf.Sqrt(dx * dx + dy * dy) - trailPuffs[i].z;
                        if (d < minDist) minDist = d;
                    }

                    if (minDist > 1.5f)
                    {
                        pixels[row + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Outer anti-aliased edge
                    float outerAlpha = Mathf.Clamp01((1.2f - minDist) / 2.2f);

                    // 4.5px dark comic border
                    const float borderThickness = 4.5f;
                    if (minDist > -borderThickness)
                    {
                        float borderMix = Mathf.Clamp01((minDist + borderThickness) / 1.4f);
                        Color32 interior = y < 95 ? shadeCol : fillCol;
                        byte r = (byte)Mathf.Lerp(interior.r, outlineCol.r, borderMix);
                        byte g = (byte)Mathf.Lerp(interior.g, outlineCol.g, borderMix);
                        byte b = (byte)Mathf.Lerp(interior.b, outlineCol.b, borderMix);
                        pixels[row + x] = new Color32(r, g, b, (byte)Mathf.RoundToInt(outerAlpha * 255f));
                    }
                    else
                    {
                        // Subtle bottom shading inside the cloud for comic depth
                        Color32 c = (y < 96 && minDist > -16f) ? shadeCol : fillCol;
                        pixels[row + x] = c;
                    }
                }
            }

            // Draw bold crimson stylized expletive header
            var expletiveInk = new Color32(198, 28, 32, 255);
            DrawCenteredText(pixels, w, h, expletive.ToUpperInvariant(), centerX: 258f, baselineY: 186f, glyphW: 16f, glyphH: 26f, advance: 21f, strokeR: 2.3f, ink: expletiveInk);

            // Word-wrap complaint body across up to 3 lines inside the cloud
            var bodyInk = new Color32(22, 24, 30, 255);
            var lines = WrapText(body.ToUpperInvariant(), maxCharsPerLine: 25);
            float startY = lines.Count <= 2 ? 142f : 150f;
            float lineStep = lines.Count <= 2 ? 32f : 27f;

            for (int i = 0; i < lines.Count && i < 3; i++)
            {
                DrawCenteredText(pixels, w, h, lines[i], centerX: 258f, baselineY: startY - i * lineStep, glyphW: 10.5f, glyphH: 18f, advance: 13.8f, strokeR: 1.55f, ink: bodyInk);
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);
        }

        private static List<string> WrapText(string text, int maxCharsPerLine)
        {
            var result = new List<string>(3);
            if (string.IsNullOrEmpty(text)) return result;

            string[] words = text.Split(' ');
            string current = "";
            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];
                if (string.IsNullOrEmpty(word)) continue;
                if (current.Length == 0)
                {
                    current = word;
                }
                else if (current.Length + 1 + word.Length <= maxCharsPerLine)
                {
                    current = current + " " + word;
                }
                else
                {
                    result.Add(current);
                    current = word;
                }
            }
            if (current.Length > 0)
                result.Add(current);
            return result;
        }

        private static void DrawCenteredText(
            Color32[] px, int w, int h, string text,
            float centerX, float baselineY, float glyphW, float glyphH, float advance, float strokeR, Color32 ink)
        {
            if (string.IsNullOrEmpty(text)) return;
            float totalW = (text.Length - 1) * advance + glyphW;
            float startX = centerX - totalW * 0.5f;

            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == ' ') continue;
                if (!ComicGlyphs.TryGetValue(ch, out float[] strokes)) continue;

                float x0 = startX + i * advance;
                for (int s = 0; s < strokes.Length; s += 4)
                {
                    float ax = x0 + strokes[s] * glyphW;
                    float ay = baselineY + strokes[s + 1] * glyphH;
                    float bx = x0 + strokes[s + 2] * glyphW;
                    float by = baselineY + strokes[s + 3] * glyphH;
                    DrawCapsule(px, w, h, ax, ay, bx, by, strokeR, ink);
                }
            }
        }

        private static void DrawCapsule(Color32[] px, int w, int h, float ax, float ay, float bx, float by, float r, Color32 ink)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, bx) - r - 1.5f));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(ax, bx) + r + 1.5f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, by) - r - 1.5f));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(ay, by) + r + 1.5f));

            float vx = bx - ax;
            float vy = by - ay;
            float lenSq = vx * vx + vy * vy;

            for (int y = minY; y <= maxY; y++)
            {
                int row = y * w;
                for (int x = minX; x <= maxX; x++)
                {
                    float wx = x - ax;
                    float wy = y - ay;
                    float t = lenSq > 1e-4f ? Mathf.Clamp01((wx * vx + wy * vy) / lenSq) : 0f;
                    float dx = wx - vx * t;
                    float dy = wy - vy * t;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((r + 0.6f - dist) / 1.2f);
                    if (a <= 0.01f) continue;

                    Color32 dst = px[row + x];
                    if (dst.a < 20) continue; // Keep ink strictly inside the cloud
                    px[row + x] = new Color32(
                        (byte)Mathf.Lerp(dst.r, ink.r, a),
                        (byte)Mathf.Lerp(dst.g, ink.g, a),
                        (byte)Mathf.Lerp(dst.b, ink.b, a),
                        dst.a);
                }
            }
        }

        // Normalized [0..1] vector stroke table for uppercase letters, digits, punctuation, and grawlix symbols
        private static readonly Dictionary<char, float[]> ComicGlyphs = new Dictionary<char, float[]>
        {
            ['A'] = new[] { 0.05f, 0f, 0.50f, 1f, 0.50f, 1f, 0.95f, 0f, 0.22f, 0.36f, 0.78f, 0.36f },
            ['B'] = new[] { 0.10f, 0f, 0.10f, 1f, 0.10f, 1f, 0.72f, 1f, 0.72f, 1f, 0.88f, 0.82f, 0.88f, 0.82f, 0.72f, 0.54f, 0.10f, 0.54f, 0.74f, 0.54f, 0.74f, 0.54f, 0.92f, 0.34f, 0.92f, 0.34f, 0.92f, 0.16f, 0.92f, 0.16f, 0.72f, 0f, 0.72f, 0f, 0.10f, 0f },
            ['C'] = new[] { 0.90f, 0.82f, 0.68f, 1f, 0.68f, 1f, 0.30f, 1f, 0.30f, 1f, 0.10f, 0.78f, 0.10f, 0.78f, 0.10f, 0.22f, 0.10f, 0.22f, 0.30f, 0f, 0.30f, 0f, 0.68f, 0f, 0.68f, 0f, 0.90f, 0.18f },
            ['D'] = new[] { 0.10f, 0f, 0.10f, 1f, 0.10f, 1f, 0.62f, 1f, 0.62f, 1f, 0.90f, 0.74f, 0.90f, 0.74f, 0.90f, 0.26f, 0.90f, 0.26f, 0.62f, 0f, 0.62f, 0f, 0.10f, 0f },
            ['E'] = new[] { 0.12f, 0f, 0.12f, 1f, 0.12f, 1f, 0.88f, 1f, 0.12f, 0.52f, 0.74f, 0.52f, 0.12f, 0f, 0.88f, 0f },
            ['F'] = new[] { 0.14f, 0f, 0.14f, 1f, 0.14f, 1f, 0.88f, 1f, 0.14f, 0.52f, 0.74f, 0.52f },
            ['G'] = new[] { 0.90f, 0.82f, 0.68f, 1f, 0.68f, 1f, 0.30f, 1f, 0.30f, 1f, 0.10f, 0.78f, 0.10f, 0.78f, 0.10f, 0.22f, 0.10f, 0.22f, 0.30f, 0f, 0.30f, 0f, 0.72f, 0f, 0.72f, 0f, 0.90f, 0.20f, 0.90f, 0.20f, 0.90f, 0.46f, 0.90f, 0.46f, 0.54f, 0.46f },
            ['H'] = new[] { 0.12f, 0f, 0.12f, 1f, 0.88f, 0f, 0.88f, 1f, 0.12f, 0.52f, 0.88f, 0.52f },
            ['I'] = new[] { 0.24f, 1f, 0.76f, 1f, 0.50f, 0f, 0.50f, 1f, 0.24f, 0f, 0.76f, 0f },
            ['J'] = new[] { 0.26f, 1f, 0.86f, 1f, 0.72f, 1f, 0.72f, 0.22f, 0.72f, 0.22f, 0.50f, 0f, 0.50f, 0f, 0.24f, 0f, 0.24f, 0f, 0.10f, 0.18f },
            ['K'] = new[] { 0.12f, 0f, 0.12f, 1f, 0.88f, 1f, 0.16f, 0.46f, 0.36f, 0.60f, 0.90f, 0f },
            ['L'] = new[] { 0.14f, 1f, 0.14f, 0f, 0.14f, 0f, 0.88f, 0f },
            ['M'] = new[] { 0.08f, 0f, 0.08f, 1f, 0.08f, 1f, 0.50f, 0.38f, 0.50f, 0.38f, 0.92f, 1f, 0.92f, 1f, 0.92f, 0f },
            ['N'] = new[] { 0.12f, 0f, 0.12f, 1f, 0.12f, 1f, 0.88f, 0f, 0.88f, 0f, 0.88f, 1f },
            ['O'] = new[] { 0.30f, 1f, 0.70f, 1f, 0.70f, 1f, 0.90f, 0.78f, 0.90f, 0.78f, 0.90f, 0.22f, 0.90f, 0.22f, 0.70f, 0f, 0.70f, 0f, 0.30f, 0f, 0.30f, 0f, 0.10f, 0.22f, 0.10f, 0.22f, 0.10f, 0.78f, 0.10f, 0.78f, 0.30f, 1f },
            ['P'] = new[] { 0.12f, 0f, 0.12f, 1f, 0.12f, 1f, 0.70f, 1f, 0.70f, 1f, 0.90f, 0.82f, 0.90f, 0.82f, 0.90f, 0.66f, 0.90f, 0.66f, 0.70f, 0.48f, 0.70f, 0.48f, 0.12f, 0.48f },
            ['Q'] = new[] { 0.30f, 1f, 0.70f, 1f, 0.70f, 1f, 0.90f, 0.78f, 0.90f, 0.78f, 0.90f, 0.22f, 0.90f, 0.22f, 0.70f, 0f, 0.70f, 0f, 0.30f, 0f, 0.30f, 0f, 0.10f, 0.22f, 0.10f, 0.22f, 0.10f, 0.78f, 0.10f, 0.78f, 0.30f, 1f, 0.58f, 0.28f, 0.95f, -0.04f },
            ['R'] = new[] { 0.12f, 0f, 0.12f, 1f, 0.12f, 1f, 0.70f, 1f, 0.70f, 1f, 0.90f, 0.82f, 0.90f, 0.82f, 0.90f, 0.66f, 0.90f, 0.66f, 0.70f, 0.48f, 0.70f, 0.48f, 0.12f, 0.48f, 0.54f, 0.48f, 0.90f, 0f },
            ['S'] = new[] { 0.88f, 0.84f, 0.68f, 1f, 0.68f, 1f, 0.28f, 1f, 0.28f, 1f, 0.10f, 0.82f, 0.10f, 0.82f, 0.10f, 0.66f, 0.10f, 0.66f, 0.30f, 0.54f, 0.30f, 0.54f, 0.70f, 0.46f, 0.70f, 0.46f, 0.90f, 0.32f, 0.90f, 0.32f, 0.90f, 0.16f, 0.90f, 0.16f, 0.70f, 0f, 0.70f, 0f, 0.28f, 0f, 0.28f, 0f, 0.10f, 0.16f },
            ['T'] = new[] { 0.08f, 1f, 0.92f, 1f, 0.50f, 0f, 0.50f, 1f },
            ['U'] = new[] { 0.12f, 1f, 0.12f, 0.24f, 0.12f, 0.24f, 0.32f, 0f, 0.32f, 0f, 0.68f, 0f, 0.68f, 0f, 0.88f, 0.24f, 0.88f, 0.24f, 0.88f, 1f },
            ['V'] = new[] { 0.08f, 1f, 0.50f, 0f, 0.50f, 0f, 0.92f, 1f },
            ['W'] = new[] { 0.05f, 1f, 0.26f, 0f, 0.26f, 0f, 0.50f, 0.56f, 0.50f, 0.56f, 0.74f, 0f, 0.74f, 0f, 0.95f, 1f },
            ['X'] = new[] { 0.10f, 1f, 0.90f, 0f, 0.10f, 0f, 0.90f, 1f },
            ['Y'] = new[] { 0.08f, 1f, 0.50f, 0.48f, 0.92f, 1f, 0.50f, 0.48f, 0.50f, 0.48f, 0.50f, 0f },
            ['Z'] = new[] { 0.10f, 1f, 0.90f, 1f, 0.90f, 1f, 0.10f, 0f, 0.10f, 0f, 0.90f, 0f },
            ['0'] = new[] { 0.30f, 1f, 0.70f, 1f, 0.70f, 1f, 0.88f, 0.78f, 0.88f, 0.78f, 0.88f, 0.22f, 0.88f, 0.22f, 0.70f, 0f, 0.70f, 0f, 0.30f, 0f, 0.30f, 0f, 0.12f, 0.22f, 0.12f, 0.22f, 0.12f, 0.78f, 0.12f, 0.78f, 0.30f, 1f, 0.20f, 0.20f, 0.80f, 0.80f },
            ['1'] = new[] { 0.26f, 0.78f, 0.52f, 1f, 0.52f, 1f, 0.52f, 0f, 0.22f, 0f, 0.82f, 0f },
            ['2'] = new[] { 0.12f, 0.78f, 0.32f, 1f, 0.32f, 1f, 0.70f, 1f, 0.70f, 1f, 0.88f, 0.80f, 0.88f, 0.80f, 0.88f, 0.62f, 0.88f, 0.62f, 0.12f, 0f, 0.12f, 0f, 0.90f, 0f },
            ['3'] = new[] { 0.14f, 0.84f, 0.34f, 1f, 0.34f, 1f, 0.72f, 1f, 0.72f, 1f, 0.88f, 0.80f, 0.88f, 0.80f, 0.70f, 0.52f, 0.42f, 0.52f, 0.70f, 0.52f, 0.70f, 0.52f, 0.90f, 0.32f, 0.90f, 0.32f, 0.90f, 0.16f, 0.90f, 0.16f, 0.70f, 0f, 0.70f, 0f, 0.30f, 0f, 0.30f, 0f, 0.12f, 0.16f },
            ['4'] = new[] { 0.72f, 0f, 0.72f, 1f, 0.72f, 1f, 0.10f, 0.34f, 0.10f, 0.34f, 0.92f, 0.34f },
            ['5'] = new[] { 0.86f, 1f, 0.16f, 1f, 0.16f, 1f, 0.16f, 0.56f, 0.16f, 0.56f, 0.70f, 0.56f, 0.70f, 0.56f, 0.90f, 0.38f, 0.90f, 0.38f, 0.90f, 0.18f, 0.90f, 0.18f, 0.70f, 0f, 0.70f, 0f, 0.26f, 0f, 0.26f, 0f, 0.12f, 0.14f },
            ['6'] = new[] { 0.82f, 0.88f, 0.62f, 1f, 0.62f, 1f, 0.30f, 1f, 0.30f, 1f, 0.12f, 0.72f, 0.12f, 0.72f, 0.12f, 0.20f, 0.12f, 0.20f, 0.32f, 0f, 0.32f, 0f, 0.72f, 0f, 0.72f, 0f, 0.90f, 0.20f, 0.90f, 0.20f, 0.90f, 0.40f, 0.90f, 0.40f, 0.70f, 0.56f, 0.70f, 0.56f, 0.14f, 0.56f },
            ['7'] = new[] { 0.10f, 1f, 0.90f, 1f, 0.90f, 1f, 0.36f, 0f },
            ['8'] = new[] { 0.30f, 1f, 0.70f, 1f, 0.70f, 1f, 0.86f, 0.82f, 0.86f, 0.82f, 0.70f, 0.54f, 0.70f, 0.54f, 0.30f, 0.54f, 0.30f, 0.54f, 0.14f, 0.82f, 0.14f, 0.82f, 0.30f, 1f, 0.30f, 0.54f, 0.10f, 0.30f, 0.10f, 0.30f, 0.10f, 0.16f, 0.10f, 0.16f, 0.30f, 0f, 0.30f, 0f, 0.70f, 0f, 0.70f, 0f, 0.90f, 0.16f, 0.90f, 0.16f, 0.90f, 0.30f, 0.90f, 0.30f, 0.70f, 0.54f },
            ['9'] = new[] { 0.18f, 0.12f, 0.38f, 0f, 0.38f, 0f, 0.70f, 0f, 0.70f, 0f, 0.88f, 0.28f, 0.88f, 0.28f, 0.88f, 0.80f, 0.88f, 0.80f, 0.68f, 1f, 0.68f, 1f, 0.28f, 1f, 0.28f, 1f, 0.10f, 0.80f, 0.10f, 0.80f, 0.10f, 0.60f, 0.10f, 0.60f, 0.30f, 0.44f, 0.30f, 0.44f, 0.86f, 0.44f },

            // Punctuation & stylized comic grawlix symbols
            ['!'] = new[] { 0.50f, 1f, 0.50f, 0.30f, 0.50f, 0.08f, 0.50f, 0.02f },
            ['?'] = new[] { 0.16f, 0.80f, 0.34f, 1f, 0.34f, 1f, 0.70f, 1f, 0.70f, 1f, 0.86f, 0.80f, 0.86f, 0.80f, 0.86f, 0.64f, 0.86f, 0.64f, 0.50f, 0.44f, 0.50f, 0.44f, 0.50f, 0.30f, 0.50f, 0.08f, 0.50f, 0.02f },
            ['.'] = new[] { 0.50f, 0.08f, 0.50f, 0.02f },
            [','] = new[] { 0.52f, 0.14f, 0.38f, -0.06f },
            ['\''] = new[] { 0.50f, 1f, 0.44f, 0.74f },
            ['-'] = new[] { 0.18f, 0.50f, 0.82f, 0.50f },
            ['@'] = new[] { 0.78f, 0.10f, 0.54f, 0f, 0.54f, 0f, 0.24f, 0.06f, 0.24f, 0.06f, 0.08f, 0.30f, 0.08f, 0.30f, 0.08f, 0.72f, 0.08f, 0.72f, 0.30f, 0.96f, 0.30f, 0.96f, 0.72f, 0.96f, 0.72f, 0.96f, 0.92f, 0.74f, 0.92f, 0.74f, 0.92f, 0.34f, 0.92f, 0.34f, 0.74f, 0.28f, 0.74f, 0.28f, 0.66f, 0.66f, 0.66f, 0.66f, 0.40f, 0.66f, 0.40f, 0.66f, 0.34f, 0.34f, 0.34f, 0.34f, 0.68f, 0.34f },
            ['#'] = new[] { 0.32f, 0.04f, 0.40f, 0.96f, 0.62f, 0.04f, 0.70f, 0.96f, 0.12f, 0.66f, 0.90f, 0.66f, 0.08f, 0.34f, 0.86f, 0.34f },
            ['$'] = new[] { 0.50f, 0f, 0.50f, 1f, 0.84f, 0.78f, 0.64f, 0.90f, 0.64f, 0.90f, 0.30f, 0.90f, 0.30f, 0.90f, 0.14f, 0.74f, 0.14f, 0.74f, 0.14f, 0.60f, 0.14f, 0.60f, 0.86f, 0.42f, 0.86f, 0.42f, 0.86f, 0.24f, 0.86f, 0.24f, 0.66f, 0.10f, 0.66f, 0.10f, 0.30f, 0.10f, 0.30f, 0.10f, 0.14f, 0.24f },
            ['%'] = new[] { 0.14f, 0.06f, 0.86f, 0.94f, 0.20f, 0.88f, 0.34f, 0.88f, 0.34f, 0.88f, 0.34f, 0.72f, 0.34f, 0.72f, 0.20f, 0.72f, 0.20f, 0.72f, 0.20f, 0.88f, 0.66f, 0.28f, 0.80f, 0.28f, 0.80f, 0.28f, 0.80f, 0.12f, 0.80f, 0.12f, 0.66f, 0.12f, 0.66f, 0.12f, 0.66f, 0.28f },
            ['&'] = new[] { 0.88f, 0.04f, 0.20f, 0.74f, 0.20f, 0.74f, 0.36f, 0.96f, 0.36f, 0.96f, 0.62f, 0.96f, 0.62f, 0.96f, 0.68f, 0.76f, 0.68f, 0.76f, 0.12f, 0.32f, 0.12f, 0.32f, 0.26f, 0.04f, 0.26f, 0.04f, 0.62f, 0.04f, 0.62f, 0.04f, 0.88f, 0.44f },
            ['*'] = new[] { 0.50f, 0.14f, 0.50f, 0.92f, 0.14f, 0.34f, 0.86f, 0.72f, 0.14f, 0.72f, 0.86f, 0.34f },
            ['^'] = new[] { 0.16f, 0.54f, 0.50f, 0.96f, 0.50f, 0.96f, 0.84f, 0.54f },
        };
    }
}
