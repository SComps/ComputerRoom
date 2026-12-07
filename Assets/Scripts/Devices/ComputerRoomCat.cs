using System.Collections.Generic;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Patch — the computer room's resident white cat with a black patch over her/his right eye
    /// & right ear and a black tail with a white tip. Occasionally wanders through the raised-floor
    /// aisles, pauses briefly to stare at nothing in particular, and ignores everyone.
    /// </summary>
    public class ComputerRoomCat : MonoBehaviour, ComputerRoom.Core.IInteractableDevice
    {
        private enum CatState { Strolling, Pausing, JumpingUp, Napping, JumpingDown, ChasingLight, VisitingIdleUser, FollowingCE, BeingPetted, BeingCarried }

        private struct NapSpot
        {
            public string DeviceTag;
            public GameObject TargetObject;
            public Vector3 FloorTakeoff;
            public Vector3 CabinetTop;
            public float NapYaw;
        }

        private float _napSupportCheckTimer;
        private float _ceFollowCheckTimer;
        private float _ceFollowMeowTimer;

        // Connected open-aisle perimeter loop around the raised-floor walkways
        // (adjacent nodes have clear line-of-sight with no cabinets in between)
        private static readonly Vector3[] AisleLoop =
        {
            new Vector3(-3.4f, 0f, -4.6f), // SW aisle
            new Vector3( 0.0f, 0f, -4.6f), // S center aisle
            new Vector3( 3.6f, 0f, -4.4f), // SE aisle (in front of tape bank)
            new Vector3( 3.7f, 0f, -1.5f), // E aisle mid-south
            new Vector3( 3.7f, 0f,  1.8f), // E aisle mid-north
            new Vector3( 2.3f, 0f,  5.2f), // NE corner (clear of FICON & Ethernet switch racks)
            new Vector3( 0.0f, 0f,  5.0f), // N aisle (DASD storage wing)
            new Vector3(-3.4f, 0f,  4.9f), // NW corner
            new Vector3(-3.4f, 0f,  1.6f), // W aisle mid-north (in front of 3279s)
            new Vector3(-3.4f, 0f, -1.6f)  // W aisle mid-south
        };

        private static ComputerRoomCat _instance;

        private CatState _state = CatState.Strolling;
        private float _stateTimer;
        private int _nodesUntilNapEligible;
        private int _currentNodeIdx;
        private int _loopDirection = 1;
        private Vector3 _targetPos;
        private float _walkPhase;
        private float _walkSpeed = 0.85f;
        private float _wanderSeed;
        private float _currentTurnYawRate;
        private float _startledSprintTimer;
        private bool _isStartledJump;
        private NapSpot _activeNapSpot;
        private Vector3 _jumpStart;
        private Vector3 _jumpEnd;
        private float _jumpProgress;
        private float _jumpDuration = 0.65f;
        private float _reverseCooldown;
        private float _stuckTimer;
        private Vector3 _lastProgressPos;

        private Transform _visualRoot;
        private Transform _legFL, _legFR, _legBL, _legBR;
        private Transform _tailPivot;
        private Transform _tailTipPivot;
        private Transform _headPivot;
        private AudioSource _meowSource;
        private AudioSource _purrSource;
        private AudioClip[] _meowClips;
        private AudioClip[] _yowlClips;
        private float _meowCooldown = 18f;

        // Petting & purring state
        private float _petTimer;
        private float _purrTimer;
        private float _petPhase;
        private bool _isHighlighted;

        public string DeviceId => "PATCH-CAT";
        public string DisplayName => "Patch (Computer Room Cat)";
        public string StatusSummary => _purrTimer > 0f
            ? "Purring contentedly... • [E / L-Click] Pet  •  [R-Click / T] Pick Up"
            : (_state == CatState.Napping
                ? "Napping on warm hardware • [E / L-Click] Pet  •  [R-Click / T] Pick Up"
                : "Patrolling the computer room • [E / L-Click] Pet  •  [R-Click / T] Pick Up");

        public void SetHighlighted(bool highlighted) => _isHighlighted = highlighted;

        private BoxCollider _petCollider;
        private float _carryTimer;
        private float _carryPhase;
        private const float MaxCarrySeconds = 18f;

        public void OnInteract()
        {
            if (_state == CatState.JumpingUp || _state == CatState.JumpingDown || _state == CatState.BeingCarried)
                return;

            // Gently pet Patch! If he's napping, he stays curled up and purrs; otherwise he pauses to enjoy the pets.
            _purrTimer = 4.5f;
            if (_state == CatState.Napping)
            {
                if (Random.value < 0.35f)
                    PlayRandomMeow(0.65f);
                return;
            }

            bool firstPet = _state != CatState.BeingPetted;
            _state = CatState.BeingPetted;
            _petTimer = 4.5f;
            _startledSprintTimer = 0f;
            if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
            ResetLimbs();
            if (firstPet && Random.value < 0.55f)
                PlayRandomMeow(0.75f);
        }

        private void HandleSecondaryInteractRequested(IInteractableDevice device)
        {
            if (!ReferenceEquals(device, this))
                return;
            if (_state == CatState.JumpingUp || _state == CatState.JumpingDown || _state == CatState.BeingCarried)
                return;

            StartCarrying();
        }

        private void StartCarrying()
        {
            _state = CatState.BeingCarried;
            _carryTimer = MaxCarrySeconds;
            _carryPhase = 0f;
            _purrTimer = 2.0f;
            _startledSprintTimer = 0f;
            if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
            ResetLimbs();
            if (_petCollider != null) _petCollider.enabled = false;
            ComputerRoomUiState.IsCarryingCat = true;
            PlayRandomMeow(0.75f);
        }

        private void HandlePutDownRequested()
        {
            if (_state != CatState.BeingCarried)
                return;
            PutDownPatch(userTriggered: true);
        }

        private void PutDownPatch(bool userTriggered)
        {
            ComputerRoomUiState.IsCarryingCat = false;
            if (_petCollider != null) _petCollider.enabled = true;
            if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
            ResetLimbs();

            var cam = Camera.main;
            Vector3 fwdFlat = Vector3.forward;
            if (cam != null)
            {
                fwdFlat = new Vector3(cam.transform.forward.x, 0f, cam.transform.forward.z);
                if (fwdFlat.sqrMagnitude < 0.001f) fwdFlat = Vector3.forward;
                fwdFlat.Normalize();
            }

            Vector3 landingFloorHint = cam != null
                ? new Vector3(cam.transform.position.x, 0f, cam.transform.position.z) + fwdFlat * 0.75f
                : new Vector3(transform.position.x, 0f, transform.position.z);

            // 1) Primary check: whatever object Patch is directly over right now
            if (Physics.SphereCast(transform.position + Vector3.up * 0.25f, 0.14f, Vector3.down, out RaycastHit downHit, 2.8f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (downHit.point.y >= 0.20f && downHit.point.y <= 2.25f && downHit.normal.y >= 0.50f)
                {
                    Bounds b = downHit.collider.bounds;
                    float marginX = Mathf.Min(0.14f, b.extents.x * 0.40f);
                    float marginZ = Mathf.Min(0.14f, b.extents.z * 0.40f);
                    float px = Mathf.Clamp(downHit.point.x, b.min.x + marginX, b.max.x - marginX);
                    float pz = Mathf.Clamp(downHit.point.z, b.min.z + marginZ, b.max.z - marginZ);
                    if (TryResolveVisualSurfaceTopY(downHit.collider, px, pz, out float surfaceY))
                    {
                        Vector3 topPos = new Vector3(px, surfaceY, pz);
                        var dev = downHit.collider.GetComponentInParent<BaseDeviceUnit>();
                        GameObject targetGo = dev != null ? dev.gameObject : downHit.collider.gameObject;
                        if (TryPlacePatchOnObjectTop(topPos, landingFloorHint, cam, targetGo))
                            return;
                    }
                }
            }

            // 2) Secondary check: if standing right next to a taller cabinet/desk and aiming at it, hop onto its top (never inside or in mid-air)
            if (userTriggered && cam != null &&
                Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit aimHit, 1.85f, ~0, QueryTriggerInteraction.Ignore))
            {
                Bounds b = aimHit.collider.bounds;
                bool isFloor = b.max.y < 0.20f;
                bool isWallOrCeiling = b.size.y > 2.35f || b.max.y > 2.25f;
                bool hasTopRoom = b.size.x >= 0.30f && b.size.z >= 0.30f;

                if (!isFloor && !isWallOrCeiling && hasTopRoom && b.max.y >= 0.25f)
                {
                    float marginX = Mathf.Min(0.18f, b.extents.x * 0.45f);
                    float marginZ = Mathf.Min(0.18f, b.extents.z * 0.45f);
                    float px = Mathf.Clamp(aimHit.point.x, b.min.x + marginX, b.max.x - marginX);
                    float pz = Mathf.Clamp(aimHit.point.z, b.min.z + marginZ, b.max.z - marginZ);
                    if (TryResolveVisualSurfaceTopY(aimHit.collider, px, pz, out float surfaceY))
                    {
                        Vector3 topPos = new Vector3(px, surfaceY, pz);
                        var dev = aimHit.collider.GetComponentInParent<BaseDeviceUnit>();
                        GameObject targetGo = dev != null ? dev.gameObject : aimHit.collider.gameObject;
                        if (TryPlacePatchOnObjectTop(topPos, landingFloorHint, cam, targetGo))
                            return;
                    }
                }
            }

            // 3) Otherwise set Patch down on the floor beneath him, wait a short time, then resume normal activities
            Vector3 desiredFloor = new Vector3(transform.position.x, 0f, transform.position.z);
            transform.position = FindNearestClearFloorPoint(desiredFloor);
            if (cam != null)
                transform.rotation = Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f);
            _state = CatState.Pausing;
            _stateTimer = Random.Range(4.0f, 8.0f);
            _purrTimer = 2.5f;
        }

        private static bool IsNonSupportiveVisualName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            const System.StringComparison ic = System.StringComparison.OrdinalIgnoreCase;
            return name.IndexOf("Highlight", ic) >= 0 ||
                   name.IndexOf("Dymo", ic) >= 0 ||
                   name.IndexOf("Label", ic) >= 0 ||
                   name.IndexOf("Sign", ic) >= 0 ||
                   name.IndexOf("Glass", ic) >= 0 ||
                   name.IndexOf("Led", ic) >= 0 ||
                   name.IndexOf("Bulb", ic) >= 0 ||
                   name.IndexOf("Indicator", ic) >= 0 ||
                   name.IndexOf("ChairBack", ic) >= 0 ||
                   name.IndexOf("TapeReel", ic) >= 0 ||
                   name.IndexOf("TapeCanister", ic) >= 0 ||
                   name.IndexOf("Screen", ic) >= 0 ||
                   name.IndexOf("Crt", ic) >= 0 ||
                   name.IndexOf("Monitor", ic) >= 0 ||
                   name.IndexOf("Bezel", ic) >= 0 ||
                   name.IndexOf("Leg", ic) >= 0 ||
                   name.IndexOf("Wheel", ic) >= 0 ||
                   name.IndexOf("Caster", ic) >= 0 ||
                   name.IndexOf("Door", ic) >= 0;
        }

        private static bool TryResolveVisualSurfaceTopY(Collider col, float px, float pz, out float surfaceY)
        {
            surfaceY = 0f;
            if (col == null)
                return false;

            // Many devices (like 3279/3472 terminals, 0009 console, 1403 printers) use one large outer BoxCollider
            // that includes empty air above the desk or around the monitor. Strictly require an actual solid,
            // wide-enough visual mesh directly underneath (px, pz) — NEVER fall back to BoxCollider.bounds.max.y.
            var deviceRoot = col.GetComponentInParent<BaseDeviceUnit>();
            var renderers = deviceRoot != null
                ? deviceRoot.GetComponentsInChildren<Renderer>(false)
                : col.GetComponentsInChildren<Renderer>(false);

            float bestY = -1f;
            const float inset = 0.02f;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled) continue;
                if (IsNonSupportiveVisualName(r.gameObject.name)) continue;

                var rb = r.bounds;
                if (rb.size.y < 0.015f || rb.max.y < 0.20f || rb.max.y > 2.25f) continue;
                // Require a real horizontal surface wide enough for Patch to sit on (excludes thin frames, trims, poles, wires)
                if (rb.size.x < 0.18f || rb.size.z < 0.18f) continue;

                if (px >= rb.min.x + inset && px <= rb.max.x - inset &&
                    pz >= rb.min.z + inset && pz <= rb.max.z - inset)
                {
                    if (rb.max.y > bestY)
                        bestY = rb.max.y;
                }
            }

            if (bestY >= 0.20f)
            {
                surfaceY = bestY;
                return true;
            }
            return false;
        }

        private bool TryPlacePatchOnObjectTop(Vector3 topPos, Vector3 landingFloorHint, Camera cam, GameObject targetObject = null)
        {
            // Make sure space above the top surface is open so Patch never clips inside an object or shelf
            if (Physics.CheckSphere(topPos + Vector3.up * 0.26f, 0.14f, ~0, QueryTriggerInteraction.Ignore))
            {
                // Ignore the object's own outer bounding-box collider when checking headroom above a desk surface
                var hits = Physics.OverlapSphere(topPos + Vector3.up * 0.26f, 0.14f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++)
                {
                    if (hits[i] != null && hits[i].bounds.min.y > topPos.y + 0.05f)
                        return false;
                }
            }

            transform.position = topPos;
            if (cam != null)
                transform.rotation = Quaternion.Euler(0f, cam.transform.eulerAngles.y + 180f, 0f);
            _activeNapSpot = new NapSpot
            {
                DeviceTag = "CUSTOM_PERCH",
                TargetObject = targetObject,
                FloorTakeoff = FindNearestClearFloorPoint(landingFloorHint),
                CabinetTop = topPos,
                NapYaw = transform.eulerAngles.y
            };
            _napSupportCheckTimer = 0.25f;
            _state = CatState.Napping;
            _stateTimer = Random.Range(8.0f, 15.0f);
            _purrTimer = 3.5f;
            return true;
        }

        private void UpdateBeingCarried()
        {
            // Keep Patch purring warmly while held
            _purrTimer = 0.6f;
            _carryTimer -= Time.deltaTime;
            _carryPhase += Time.deltaTime * 3.2f;

            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 holdPos = cam.transform.position
                    + cam.transform.forward * 0.68f
                    - cam.transform.up * 0.25f
                    + cam.transform.right * 0.08f;
                transform.position = Vector3.Lerp(transform.position, holdPos, Time.deltaTime * 16f);

                // Face gently sideways across the player's arms, level with the horizon
                Vector3 sideDir = Vector3.Cross(Vector3.up, cam.transform.forward).normalized;
                if (sideDir.sqrMagnitude > 0.001f)
                {
                    Quaternion holdRot = Quaternion.LookRotation(sideDir, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, holdRot, Time.deltaTime * 12f);
                }
            }

            // Relaxed dangling paws, gentle breathing, curious head look, and curled swaying tail
            if (_visualRoot != null)
                _visualRoot.localPosition = new Vector3(0f, Mathf.Sin(_carryPhase * 1.1f) * 0.008f, 0f);
            if (_legFL != null) _legFL.localRotation = Quaternion.Euler(28f + Mathf.Sin(_carryPhase) * 6f, 0f, 0f);
            if (_legFR != null) _legFR.localRotation = Quaternion.Euler(24f - Mathf.Sin(_carryPhase) * 6f, 0f, 0f);
            if (_legBL != null) _legBL.localRotation = Quaternion.Euler(34f, 0f, 0f);
            if (_legBR != null) _legBR.localRotation = Quaternion.Euler(30f, 0f, 0f);
            if (_headPivot != null) _headPivot.localRotation = Quaternion.Euler(-8f, Mathf.Sin(_carryPhase * 0.6f) * 18f, 0f);
            if (_tailPivot != null) _tailPivot.localRotation = Quaternion.Euler(-30f, 0f, Mathf.Sin(_carryPhase * 0.9f) * 18f);

            // Don't let someone carry Patch around forever — after 18s he meows and hops down on his own!
            if (_carryTimer <= 0f)
            {
                PlayRandomMeow(0.85f);
                PutDownPatch(userTriggered: false);
            }
        }

        // Playful beacon / bright-flash light-chasing state
        private float _lightChaseCooldown = 12f;
        private float _lightChaseTimer;
        private float _lightPawSwatPhase;
        private Vector3 _lightOriginFloor;
        private bool _isChasingBeacon;

        // Idle-user visit state (Patch runs up into view after 10 minutes of user inactivity)
        private const float IdleVisitThresholdSeconds = 600f; // 10 minutes
        private Vector3 _lastCamPos;
        private Quaternion _lastCamRot = Quaternion.identity;
        private bool _hasCamSample;
        private float _userIdleTimer;
        private float _visitStayTimer;
        private float _visitMeowTimer;
        private bool _visitArrived;
        private bool _pendingIdleVisitAfterJump;

        public static void StartleIfNappingOn(string deviceTag)
        {
            if (_instance != null)
                _instance.TryStartle(deviceTag);
        }

        private void Awake()
        {
            _instance = this;
            BuildCatModel();
            SetupPetCollider();
            SetupMeowAudio();
            SetVisible(true);

            // Patch is always physically in the room—start strolling right away
            _wanderSeed = Random.Range(1f, 999f);
            _currentNodeIdx = Random.Range(0, AisleLoop.Length);
            _loopDirection = Random.value > 0.5f ? 1 : -1;
            transform.position = AisleLoop[_currentNodeIdx];
            AdvanceToNextLoopNode();
            Vector3 initDir = _targetPos - transform.position;
            initDir.y = 0f;
            if (initDir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(initDir.normalized, Vector3.up);
            _nodesUntilNapEligible = Random.Range(2, 5);
            _state = CatState.Strolling;
        }

        private void Update()
        {
            CheckMaybeMeow();
            UpdatePurrAudio();
            UpdateUserIdleTracking();
            CheckLightOrNoiseInterest();
            CheckCeFollowInterest();

            switch (_state)
            {
                case CatState.Strolling:
                    UpdateStrolling();
                    break;

                case CatState.Pausing:
                    UpdatePausing();
                    break;

                case CatState.JumpingUp:
                    UpdateJump(CatState.Napping);
                    break;

                case CatState.Napping:
                    UpdateNapping();
                    break;

                case CatState.JumpingDown:
                    UpdateJump(CatState.Strolling);
                    break;

                case CatState.ChasingLight:
                    UpdateChasingLight();
                    break;

                case CatState.VisitingIdleUser:
                    UpdateVisitingIdleUser();
                    break;

                case CatState.FollowingCE:
                    UpdateFollowingCE();
                    break;

                case CatState.BeingPetted:
                    UpdateBeingPetted();
                    break;

                case CatState.BeingCarried:
                    UpdateBeingCarried();
                    break;
            }

            // Safety net: if a dynamically spawned rack/cabinet or landing spot ever overlaps Patch on the floor,
            // smoothly step Patch out to the nearest clear aisle point so he can never get trapped inside a prop.
            if (_state != CatState.JumpingUp && _state != CatState.Napping && _state != CatState.JumpingDown && _state != CatState.BeingCarried)
            {
                _unstickCheckTimer += Time.deltaTime;
                if (_unstickCheckTimer >= 0.4f)
                {
                    _unstickCheckTimer = 0f;
                    if (Physics.CheckSphere(transform.position + Vector3.up * 0.28f, 0.18f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        transform.position = FindNearestClearFloorPoint(transform.position);
                        AdvanceToNextLoopNode();
                    }
                }
            }
        }

        private float _unstickCheckTimer;

        private static void GetLiveRoomHalfExtents(out float halfW, out float halfD)
        {
            var scaler = RoomDeviceManager.Instance != null ? RoomDeviceManager.Instance.RoomScaler : null;
            halfW = (scaler != null ? Mathf.Max(12f, scaler.CurrentWidth) : 22f) * 0.5f;
            halfD = (scaler != null ? Mathf.Max(10f, scaler.CurrentDepth) : 19f) * 0.5f;
        }

        private static Vector3 ClampInsideLiveRoom(Vector3 pos, float wallMargin = 0.70f)
        {
            GetLiveRoomHalfExtents(out float halfW, out float halfD);
            return new Vector3(
                Mathf.Clamp(pos.x, -halfW + wallMargin, halfW - wallMargin),
                pos.y,
                Mathf.Clamp(pos.z, -halfD + wallMargin, halfD - wallMargin));
        }

        private static Vector3 FindNearestClearFloorPoint(Vector3 desired)
        {
            Vector3 p = ClampInsideLiveRoom(new Vector3(desired.x, 0f, desired.z));
            if (!Physics.CheckSphere(p + Vector3.up * 0.28f, 0.26f, ~0, QueryTriggerInteraction.Ignore))
                return p;

            float[] radii = { 0.55f, 0.95f, 1.45f, 2.0f, 2.7f };
            for (int r = 0; r < radii.Length; r++)
            {
                float rad = radii[r];
                for (int a = 0; a < 12; a++)
                {
                    float ang = a * (Mathf.PI * 2f / 12f);
                    Vector3 cand = ClampInsideLiveRoom(new Vector3(p.x + Mathf.Cos(ang) * rad, 0f, p.z + Mathf.Sin(ang) * rad));
                    if (!Physics.CheckSphere(cand + Vector3.up * 0.28f, 0.26f, ~0, QueryTriggerInteraction.Ignore))
                        return cand;
                }
            }

            return ClampInsideLiveRoom(new Vector3(0f, 0f, 0f)); // Open center aisle fallback
        }

        private void AdvanceToNextLoopNode()
        {
            _currentNodeIdx = (_currentNodeIdx + _loopDirection + AisleLoop.Length) % AisleLoop.Length;
            // Add subtle random lateral offset so Patch doesn't follow an identical rigid track
            Vector2 jitter = Random.insideUnitCircle * 0.45f;
            _targetPos = FindNearestClearFloorPoint(ClampInsideLiveRoom(AisleLoop[_currentNodeIdx] + new Vector3(jitter.x, 0f, jitter.y), 1.15f));
        }

        private void UpdateStrolling()
        {
            Vector3 toTarget = _targetPos - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            if (_startledSprintTimer > 0f)
                _startledSprintTimer -= Time.deltaTime;
            if (_reverseCooldown > 0f)
                _reverseCooldown -= Time.deltaTime;

            // Stuck / pacing-in-place detector: if Patch hasn't made real progress for 2.5s,
            // pick the closest open-aisle perimeter node so he walks smoothly out of tight gaps.
            _stuckTimer += Time.deltaTime;
            if (_stuckTimer >= 2.5f)
            {
                if (Vector3.Distance(transform.position, _lastProgressPos) < 0.40f)
                    EscapeToNearestOpenAisleNode();
                _lastProgressPos = transform.position;
                _stuckTimer = 0f;
            }

            bool sprinting = _startledSprintTimer > 0f;
            // Natural pace variation (slight unhurried ebb and flow while strolling)
            float paceMod = sprinting ? 1f : Mathf.Lerp(0.82f, 1.15f, Mathf.PerlinNoise(Time.time * 0.28f, _wanderSeed + 17f));
            float speed = (sprinting ? 2.65f : _walkSpeed) * paceMod;

            // Begin curving smoothly into the next waypoint early instead of waiting for a sharp 90° corner
            float arrivalRadius = sprinting ? 0.55f : 0.95f;
            if (dist < arrivalRadius)
            {
                if (_nodesUntilNapEligible > 0)
                    _nodesUntilNapEligible--;

                // Occasionally jump up onto a nearby warm cabinet to take a nap!
                if (!sprinting && _nodesUntilNapEligible <= 0 && TryFindNearbyNapSpot(out _activeNapSpot))
                {
                    _nodesUntilNapEligible = Random.Range(4, 8);
                    StartJump(transform.position, _activeNapSpot.CabinetTop, CatState.JumpingUp, false);
                    return;
                }

                // Occasionally pause briefly (like a cat judging a warm floor tile)
                if (!sprinting && Random.value < 0.32f)
                {
                    _state = CatState.Pausing;
                    _stateTimer = Random.Range(2.2f, 5.0f);
                    ResetLimbs();
                }
                else
                {
                    if (!sprinting && Random.value < 0.15f)
                        _loopDirection = -_loopDirection;
                    AdvanceToNextLoopNode();
                }
                return;
            }

            Vector3 desiredDir = toTarget / dist;

            // Gentle Perlin-noise meander so straightaways have a soft organic feline weave
            if (!sprinting && dist > 1.2f)
            {
                float weaveAngle = (Mathf.PerlinNoise(Time.time * 0.42f, _wanderSeed) - 0.5f) * 32f;
                desiredDir = Quaternion.Euler(0f, weaveAngle, 0f) * desiredDir;
            }

            Vector3 moveDir = SteerAroundObstacles(desiredDir);

            // Check whether our current facing direction is immediately blocked (e.g. approaching S/370 CPU before finishing a turn)
            Vector3 probeOrigin = transform.position + Vector3.up * 0.28f;
            float stepDist = speed * Time.deltaTime;
            bool immediateBlocked = Physics.SphereCast(probeOrigin, 0.22f, transform.forward, out _, stepDist + 0.34f, ~0, QueryTriggerInteraction.Ignore);

            // Smooth arc steering (turn briskly in place if facing directly into a cabinet)
            Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
            float prevYaw = transform.eulerAngles.y;
            float turnSpeed = immediateBlocked ? 9.0f : (sprinting ? 7.5f : 3.4f);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
            float deltaYaw = Mathf.DeltaAngle(prevYaw, transform.eulerAngles.y);
            _currentTurnYawRate = Mathf.Lerp(_currentTurnYawRate, deltaYaw / Mathf.Max(0.001f, Time.deltaTime), Time.deltaTime * 6f);

            // Never step forward into an obstacle collider (prevents walking through the S/370 CPU or cabinets)
            if (!immediateBlocked)
            {
                float forwardAlign = Mathf.Clamp(Vector3.Dot(transform.forward, moveDir), 0.25f, 1f);
                Vector3 candidatePos = transform.position + transform.forward * (speed * forwardAlign * Time.deltaTime);
                if (!Physics.CheckSphere(candidatePos + Vector3.up * 0.28f, 0.20f, ~0, QueryTriggerInteraction.Ignore))
                    transform.position = candidatePos;
            }

            // 4-leg walking / startled sprinting cycle + swaying tail + curious head lead into turns
            _walkPhase += Time.deltaTime * (sprinting ? 22f : 9.5f * paceMod);
            float swing = Mathf.Sin(_walkPhase) * (sprinting ? 44f : 26f);
            if (_legFL != null) _legFL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (_legBR != null) _legBR.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (_legFR != null) _legFR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (_legBL != null) _legBL.localRotation = Quaternion.Euler(-swing, 0f, 0f);

            float headLookYaw = Mathf.Clamp(_currentTurnYawRate * 0.28f, -24f, 24f);
            if (_tailPivot != null)
                _tailPivot.localRotation = Quaternion.Euler(-52f, -headLookYaw * 0.5f, Mathf.Sin(_walkPhase * 0.6f) * 16f);
            if (_tailTipPivot != null)
                _tailTipPivot.localRotation = Quaternion.Euler(28f, -headLookYaw * 0.35f, Mathf.Sin(_walkPhase * 0.6f - 0.8f) * 14f);

            if (_headPivot != null)
                _headPivot.localRotation = Quaternion.Euler(Mathf.Sin(_walkPhase * 0.5f) * 3f, headLookYaw, 0f);
        }

        private Vector3 SteerAroundObstacles(Vector3 desiredDir)
        {
            Vector3 origin = transform.position + Vector3.up * 0.28f;
            const float radius = 0.20f;
            const float lookAhead = 1.05f;

            if (!Physics.SphereCast(origin, radius, desiredDir, out _, lookAhead, ~0, QueryTriggerInteraction.Ignore))
                return desiredDir;

            // Try finer angle increments to curve smoothly around cabinets or the player
            float[] angles = { 18f, -18f, 36f, -36f, 56f, -56f, 78f, -78f, 105f, -105f, 135f, -135f };
            foreach (float ang in angles)
            {
                Vector3 candidate = Quaternion.Euler(0f, ang, 0f) * desiredDir;
                if (!Physics.SphereCast(origin, radius, candidate, out _, lookAhead, ~0, QueryTriggerInteraction.Ignore))
                    return candidate.normalized;
            }

            // In tighter gaps (e.g. between S/370 CPU and terminals), retry with a shorter lookahead
            // so Patch steers cleanly out along the corridor instead of ping-ponging.
            const float tightLookAhead = 0.55f;
            foreach (float ang in angles)
            {
                Vector3 candidate = Quaternion.Euler(0f, ang, 0f) * desiredDir;
                if (!Physics.SphereCast(origin, radius, candidate, out _, tightLookAhead, ~0, QueryTriggerInteraction.Ignore))
                    return candidate.normalized;
            }

            // Only reverse loop direction with a cooldown so Patch never oscillates back and forth
            if (_reverseCooldown <= 0f)
            {
                _reverseCooldown = 3.0f;
                _loopDirection = -_loopDirection;
                AdvanceToNextLoopNode();
            }
            return -desiredDir;
        }

        private void EscapeToNearestOpenAisleNode()
        {
            Vector3 origin = transform.position + Vector3.up * 0.28f;
            int bestIdx = (_currentNodeIdx + _loopDirection + AisleLoop.Length) % AisleLoop.Length;
            float bestScore = float.MaxValue;

            for (int i = 0; i < AisleLoop.Length; i++)
            {
                if (i == _currentNodeIdx) continue;
                Vector3 toNode = AisleLoop[i] - transform.position;
                toNode.y = 0f;
                float d = toNode.magnitude;
                if (d < 1.2f) continue;

                bool blocked = Physics.SphereCast(origin, 0.20f, toNode / d, out _, Mathf.Min(d - 0.3f, 2.5f), ~0, QueryTriggerInteraction.Ignore);
                float score = d + (blocked ? 8f : 0f);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            _currentNodeIdx = bestIdx;
            _targetPos = AisleLoop[_currentNodeIdx];
            _reverseCooldown = 3.0f;
        }

        private readonly List<(GameObject go, string tag)> _napCandidateScratch = new List<(GameObject, string)>(32);

        private bool TryFindNearbyNapSpot(out NapSpot chosen)
        {
            chosen = default;
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null)
                return false;

            _napCandidateScratch.Clear();
            if (mgr.Mainframe != null && mgr.Mainframe.gameObject.activeInHierarchy)
                _napCandidateScratch.Add((mgr.Mainframe.gameObject, "MAINFRAME"));
            if (mgr.CardPunchUnit != null && mgr.CardPunchUnit.gameObject.activeInHierarchy)
                _napCandidateScratch.Add((mgr.CardPunchUnit.gameObject, "CARD_2540"));
            if (mgr.Printers != null)
            {
                for (int i = 0; i < mgr.Printers.Count; i++)
                {
                    var p = mgr.Printers[i];
                    if (p != null && p.gameObject.activeInHierarchy && !p.IsTabletopDotMatrixVisual)
                        _napCandidateScratch.Add((p.gameObject, "PRINTER_1403"));
                }
            }
            if (mgr.DasdUnits != null)
            {
                for (int i = 0; i < mgr.DasdUnits.Count; i++)
                {
                    var d = mgr.DasdUnits[i];
                    if (d != null && d.gameObject.activeInHierarchy)
                        _napCandidateScratch.Add((d.gameObject, "DASD"));
                }
            }
            if (mgr.Terminals != null)
            {
                for (int i = 0; i < mgr.Terminals.Count; i++)
                {
                    var t = mgr.Terminals[i];
                    if (t != null && t.gameObject.activeInHierarchy)
                        _napCandidateScratch.Add((t.gameObject, "TERMINAL"));
                }
            }
            var customProps = mgr.SpawnedCustomProps;
            if (customProps != null)
            {
                for (int i = 0; i < customProps.Count; i++)
                {
                    var cp = customProps[i];
                    if (cp != null && cp.gameObject.activeInHierarchy)
                        _napCandidateScratch.Add((cp.gameObject, "CUSTOM_PROP"));
                }
            }

            // Pick a nearby live object whose actual solid visual mesh top is open and reachable
            for (int i = 0; i < _napCandidateScratch.Count; i++)
            {
                var cand = _napCandidateScratch[i];
                Vector3 toObj = cand.go.transform.position - transform.position;
                toObj.y = 0f;
                if (toObj.sqrMagnitude > 16.0f) // > 4.0m away
                    continue;
                if (Random.value >= 0.45f)
                    continue;

                if (TryBuildLiveNapSpotForObject(cand.go, cand.tag, out var spot))
                {
                    chosen = spot;
                    return true;
                }
            }

            return false;
        }

        private bool TryBuildLiveNapSpotForObject(GameObject targetGo, string deviceTag, out NapSpot spot)
        {
            spot = default;
            if (targetGo == null || !targetGo.activeInHierarchy)
                return false;

            var renderers = targetGo.GetComponentsInChildren<Renderer>(false);
            if (renderers == null || renderers.Length == 0)
                return false;

            // Find the highest solid, wide-enough horizontal visual mesh with clear headroom directly above it
            float bestY = -1f;
            Bounds bestBounds = default;
            bool found = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled) continue;
                if (IsNonSupportiveVisualName(r.gameObject.name)) continue;

                var rb = r.bounds;
                if (rb.size.y < 0.02f || rb.max.y < 0.35f || rb.max.y > 2.15f) continue;
                if (rb.size.x < 0.28f || rb.size.z < 0.28f) continue;

                float cx = rb.center.x;
                float cz = rb.center.z;

                // Ensure no taller child mesh (like a CRT monitor sitting on a desk) occupies the headroom above (cx, cz)
                bool obstructedAbove = false;
                for (int j = 0; j < renderers.Length; j++)
                {
                    if (j == i) continue;
                    var other = renderers[j];
                    if (other == null || !other.enabled) continue;
                    var ob = other.bounds;
                    if (ob.max.y <= rb.max.y + 0.04f) continue;
                    if (ob.min.y >= rb.max.y + 0.38f) continue;
                    if (cx >= ob.min.x - 0.10f && cx <= ob.max.x + 0.10f &&
                        cz >= ob.min.z - 0.10f && cz <= ob.max.z + 0.10f)
                    {
                        obstructedAbove = true;
                        break;
                    }
                }
                if (obstructedAbove)
                    continue;

                if (!found || rb.max.y > bestY)
                {
                    bestY = rb.max.y;
                    bestBounds = rb;
                    found = true;
                }
            }

            if (!found)
                return false;

            Vector3 topPos = new Vector3(bestBounds.center.x, bestBounds.max.y, bestBounds.center.z);

            // Also verify no OTHER nearby device/prop/wall overhangs this landing point
            var overheadHits = Physics.OverlapSphere(topPos + Vector3.up * 0.24f, 0.14f, ~0, QueryTriggerInteraction.Ignore);
            for (int h = 0; h < overheadHits.Length; h++)
            {
                var oh = overheadHits[h];
                if (oh == null) continue;
                if (oh.transform.IsChildOf(targetGo.transform)) continue;
                if (oh.bounds.min.y > topPos.y + 0.04f)
                    return false;
            }

            Vector3 fwd = targetGo.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.back;
            fwd.Normalize();

            float standOff = Mathf.Max(bestBounds.extents.x, bestBounds.extents.z) + 0.65f;
            Vector3 desiredTakeoff = new Vector3(topPos.x, 0f, topPos.z) + fwd * standOff;
            Vector3 clearTakeoff = FindNearestClearFloorPoint(desiredTakeoff);

            spot = new NapSpot
            {
                DeviceTag = deviceTag,
                TargetObject = targetGo,
                CabinetTop = topPos,
                FloorTakeoff = clearTakeoff,
                NapYaw = targetGo.transform.eulerAngles.y + Random.Range(-20f, 20f)
            };
            return true;
        }

        private static bool HasSolidVisualSupportBeneath(Vector3 worldPos, GameObject expectedTarget)
        {
            const float inset = 0.02f;
            const float maxHeightDelta = 0.10f;

            if (expectedTarget != null)
            {
                if (!expectedTarget.activeInHierarchy)
                    return false;

                var renderers = expectedTarget.GetComponentsInChildren<Renderer>(false);
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || !r.enabled) continue;
                    if (IsNonSupportiveVisualName(r.gameObject.name)) continue;

                    var rb = r.bounds;
                    if (rb.size.y < 0.015f || rb.size.x < 0.18f || rb.size.z < 0.18f) continue;
                    if (Mathf.Abs(rb.max.y - worldPos.y) > maxHeightDelta) continue;

                    if (worldPos.x >= rb.min.x + inset && worldPos.x <= rb.max.x - inset &&
                        worldPos.z >= rb.min.z + inset && worldPos.z <= rb.max.z - inset)
                    {
                        return true;
                    }
                }
                return false;
            }

            // Fallback when TargetObject wasn't tracked: verify live collider + visual mesh directly underneath
            var hits = Physics.OverlapSphere(worldPos - Vector3.up * 0.10f, 0.22f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] == null) continue;
                if (TryResolveVisualSurfaceTopY(hits[i], worldPos.x, worldPos.z, out float surfY) &&
                    Mathf.Abs(surfY - worldPos.y) <= maxHeightDelta)
                {
                    return true;
                }
            }
            return false;
        }

        private void TryStartle(string deviceTag)
        {
            if (_state != CatState.Napping)
                return;
            if (!string.Equals(_activeNapSpot.DeviceTag, deviceTag, System.StringComparison.OrdinalIgnoreCase))
                return;

            // Yowl/hiss in surprise, spring straight up off the vibrating cabinet, and sprint away!
            float catVol = ComputerRoom.Core.RoomAudioMix.Muted ? 0f : ComputerRoom.Core.RoomAudioMix.CatVolume;
            if (_meowSource != null && _yowlClips != null && _yowlClips.Length > 0 && catVol > 0.001f)
            {
                _meowSource.pitch = Random.Range(0.96f, 1.06f);
                var yowl = _yowlClips[Random.Range(0, _yowlClips.Length)];
                _meowSource.PlayOneShot(yowl, 0.72f * catVol);
            }
            _purrTimer = 0f;

            if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
            ResetLimbs();
            _startledSprintTimer = 5.5f;
            _nodesUntilNapEligible = Random.Range(5, 9);
            StartJump(transform.position, _activeNapSpot.FloorTakeoff, CatState.JumpingDown, true);
        }

        private void StartJump(Vector3 from, Vector3 to, CatState jumpState, bool startled = false)
        {
            _jumpStart = from;
            _jumpEnd = to;
            _jumpProgress = 0f;
            _isStartledJump = startled;
            _jumpDuration = startled ? 0.45f : 0.65f;
            _state = jumpState;

            Vector3 flatDir = to - from;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
        }

        private void UpdateJump(CatState nextState)
        {
            _jumpProgress += Time.deltaTime / _jumpDuration;
            float t = Mathf.Clamp01(_jumpProgress);

            Vector3 pos = Vector3.Lerp(_jumpStart, _jumpEnd, t);
            float extraArc = _isStartledJump ? 0.95f : 0.55f;
            float peakBoost = Mathf.Max(_jumpStart.y, _jumpEnd.y) + extraArc - Mathf.Lerp(_jumpStart.y, _jumpEnd.y, 0.5f);
            pos.y += Mathf.Sin(t * Mathf.PI) * Mathf.Max(0.45f, peakBoost);
            transform.position = pos;

            // Mid-air stretched leap pose (extra dramatic if startled!)
            float legStretch = Mathf.Sin(t * Mathf.PI) * (_isStartledJump ? 60f : 42f);
            if (_legFL != null) _legFL.localRotation = Quaternion.Euler(-legStretch, 0f, 0f);
            if (_legFR != null) _legFR.localRotation = Quaternion.Euler(-legStretch, 0f, 0f);
            if (_legBL != null) _legBL.localRotation = Quaternion.Euler(legStretch, 0f, 0f);
            if (_legBR != null) _legBR.localRotation = Quaternion.Euler(legStretch, 0f, 0f);
            if (_tailPivot != null) _tailPivot.localRotation = Quaternion.Euler(_isStartledJump ? -10f : -25f, 0f, 0f);

            if (t >= 1f)
            {
                transform.position = nextState == CatState.Strolling
                    ? FindNearestClearFloorPoint(_jumpEnd)
                    : _jumpEnd;
                _isStartledJump = false;
                ResetLimbs();
                if (nextState == CatState.Napping)
                {
                    // Final live check at touchdown in case the target moved or was hidden mid-jump
                    if (!HasSolidVisualSupportBeneath(_jumpEnd, _activeNapSpot.TargetObject))
                    {
                        transform.position = FindNearestClearFloorPoint(new Vector3(_jumpEnd.x, 0f, _jumpEnd.z));
                        AdvanceToNextLoopNode();
                        _state = CatState.Strolling;
                        return;
                    }
                    transform.rotation = Quaternion.Euler(0f, _activeNapSpot.NapYaw, 0f);
                    _napSupportCheckTimer = 0.25f;
                    _stateTimer = Random.Range(12f, 25f);
                    _state = CatState.Napping;
                }
                else
                {
                    if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
                    if (_pendingIdleVisitAfterJump)
                    {
                        _pendingIdleVisitAfterJump = false;
                        BeginVisitingIdleUser();
                    }
                    else
                    {
                        AdvanceToNextLoopNode();
                        _state = CatState.Strolling;
                    }
                }
            }
        }

        private void UpdateNapping()
        {
            // Periodically verify a real solid visual mesh is STILL directly beneath Patch
            // (so moving/hiding equipment in the Floor Plan Editor or switching eras makes Patch hop down immediately)
            _napSupportCheckTimer -= Time.deltaTime;
            if (_napSupportCheckTimer <= 0f)
            {
                _napSupportCheckTimer = 0.25f;
                if (!HasSolidVisualSupportBeneath(transform.position, _activeNapSpot.TargetObject))
                {
                    if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
                    ResetLimbs();
                    Vector3 landing = FindNearestClearFloorPoint(new Vector3(transform.position.x, 0f, transform.position.z));
                    StartJump(transform.position, landing, CatState.JumpingDown, false);
                    return;
                }
            }

            _stateTimer -= Time.deltaTime;
            _walkPhase += Time.deltaTime * 1.8f;

            // Cozy loaf/curled nap pose on top of the warm cabinet with gentle breathing
            float breath = Mathf.Sin(_walkPhase) * 0.008f;
            if (_visualRoot != null)
                _visualRoot.localPosition = new Vector3(0f, -0.11f + breath, 0f);

            if (_legFL != null) _legFL.localRotation = Quaternion.Euler(78f, 0f, 0f);
            if (_legFR != null) _legFR.localRotation = Quaternion.Euler(78f, 0f, 0f);
            if (_legBL != null) _legBL.localRotation = Quaternion.Euler(-78f, 0f, 0f);
            if (_legBR != null) _legBR.localRotation = Quaternion.Euler(-78f, 0f, 0f);
            if (_headPivot != null) _headPivot.localRotation = Quaternion.Euler(22f, 18f, 12f);
            if (_tailPivot != null) _tailPivot.localRotation = Quaternion.Euler(-85f, 55f, 10f);

            if (_stateTimer <= 0f)
            {
                if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
                ResetLimbs();
                StartJump(transform.position, _activeNapSpot.FloorTakeoff, CatState.JumpingDown, false);
            }
        }

        private void UpdatePausing()
        {
            _stateTimer -= Time.deltaTime;
            _walkPhase += Time.deltaTime * 2.5f;

            // Slow aloof tail flick while ignoring everyone
            if (_tailPivot != null)
                _tailPivot.localRotation = Quaternion.Euler(-48f, 0f, Mathf.Sin(_walkPhase) * 20f);
            if (_tailTipPivot != null)
                _tailTipPivot.localRotation = Quaternion.Euler(24f, 0f, Mathf.Sin(_walkPhase - 0.7f) * 22f);

            if (_headPivot != null)
                _headPivot.localRotation = Quaternion.Euler(4f, Mathf.Sin(_walkPhase * 0.45f) * 18f, 0f);

            if (_stateTimer <= 0f)
            {
                AdvanceToNextLoopNode();
                _state = CatState.Strolling;
            }
        }

        private void ResetLimbs()
        {
            if (_legFL != null) _legFL.localRotation = Quaternion.identity;
            if (_legFR != null) _legFR.localRotation = Quaternion.identity;
            if (_legBL != null) _legBL.localRotation = Quaternion.identity;
            if (_legBR != null) _legBR.localRotation = Quaternion.identity;
        }

        /// <summary>
        /// Zero-overhead camera stillness tracker: if the user is away/idle for 10+ minutes and
        /// then returns (moves/looks around in the room), Patch trots briskly up into their view
        /// to greet them with a meow.
        /// </summary>
        private void UpdateUserIdleTracking()
        {
            var cam = Camera.main;
            if (cam == null)
                return;

            Vector3 cPos = cam.transform.position;
            Quaternion cRot = cam.transform.rotation;
            if (!_hasCamSample)
            {
                _lastCamPos = cPos;
                _lastCamRot = cRot;
                _hasCamSample = true;
                return;
            }

            bool moved = (cPos - _lastCamPos).sqrMagnitude > 0.0004f || Quaternion.Angle(cRot, _lastCamRot) > 0.35f;
            _lastCamPos = cPos;
            _lastCamRot = cRot;

            if (!moved)
            {
                // Accumulate idle time while camera is still (capped slightly past threshold)
                if (_state != CatState.VisitingIdleUser && _userIdleTimer < IdleVisitThresholdSeconds + 1f)
                    _userIdleTimer += Time.deltaTime;
                return;
            }

            // User moved — check if they just returned from being idle for 10+ minutes!
            bool returnedFromLongIdle = _userIdleTimer >= IdleVisitThresholdSeconds;
            _userIdleTimer = 0f;

            if (returnedFromLongIdle &&
                !ComputerRoom.Core.ComputerRoomUiState.IsPanelOpen &&
                _state != CatState.VisitingIdleUser)
            {
                if (_state == CatState.Napping)
                {
                    // Hop down off the cabinet first, then run right up to greet the returning user
                    _pendingIdleVisitAfterJump = true;
                    if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
                    ResetLimbs();
                    StartJump(transform.position, _activeNapSpot.FloorTakeoff, CatState.JumpingDown, false);
                }
                else if (_state == CatState.Strolling || _state == CatState.Pausing || _state == CatState.ChasingLight)
                {
                    BeginVisitingIdleUser();
                }
            }
        }

        private void BeginVisitingIdleUser()
        {
            _state = CatState.VisitingIdleUser;
            _visitArrived = false;
            _visitStayTimer = 18f;
            _visitMeowTimer = 0.4f;
            _stuckTimer = 0f;
            _lastProgressPos = transform.position;
            if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
            ResetLimbs();
        }

        private void CheckCeFollowInterest()
        {
            if (_state != CatState.Strolling && _state != CatState.Pausing)
                return;

            _ceFollowCheckTimer -= Time.deltaTime;
            if (_ceFollowCheckTimer > 0f)
                return;
            _ceFollowCheckTimer = 1.5f;

            var ce = ComputerRoomCE.ActiveInstance;
            if (ce != null && ce.gameObject.activeInHierarchy && ce.IsPresentInRoom)
            {
                _state = CatState.FollowingCE;
                _ceFollowMeowTimer = Random.Range(2.0f, 4.5f);
                PlayRandomMeow(0.82f);
            }
        }

        private void UpdateFollowingCE()
        {
            var ce = ComputerRoomCE.ActiveInstance;
            if (ce == null || !ce.gameObject.activeInHierarchy || !ce.IsPresentInRoom)
            {
                // CE walked back out the door — let out a parting meow and resume strolling
                ResetLimbs();
                PlayRandomMeow(0.70f);
                _ceFollowCheckTimer = 4.0f;
                AdvanceToNextLoopNode();
                _state = CatState.Strolling;
                return;
            }

            Vector3 cePos = ce.FloorPosition;
            Vector3 toCe = cePos - transform.position;
            toCe.y = 0f;
            float dist = toCe.magnitude;

            // Periodic curious meows aimed right at the grumbling CE
            _ceFollowMeowTimer -= Time.deltaTime;
            if (_ceFollowMeowTimer <= 0f)
            {
                if (dist < 4.5f)
                    PlayRandomMeow(0.85f);
                _ceFollowMeowTimer = Random.Range(4.5f, 8.5f);
            }

            // If we are more than 1.15m from the CE, trot happily after him!
            if (dist > 1.15f)
            {
                Vector3 moveDir = SteerAroundObstacles(toCe / dist);
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 6.5f);

                const float followSpeed = 1.38f;
                Vector3 probeOrigin = transform.position + Vector3.up * 0.28f;
                bool blocked = Physics.SphereCast(probeOrigin, 0.20f, transform.forward, out _, followSpeed * Time.deltaTime + 0.30f, ~0, QueryTriggerInteraction.Ignore);
                if (!blocked)
                {
                    Vector3 nextPos = ClampInsideLiveRoom(transform.position + transform.forward * (followSpeed * Time.deltaTime));
                    if (!Physics.CheckSphere(nextPos + Vector3.up * 0.28f, 0.18f, ~0, QueryTriggerInteraction.Ignore))
                        transform.position = nextPos;
                }

                _walkPhase += Time.deltaTime * 14f;
                float swing = Mathf.Sin(_walkPhase) * 32f;
                if (_legFL != null) _legFL.localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (_legBR != null) _legBR.localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (_legFR != null) _legFR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                if (_legBL != null) _legBL.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                if (_tailPivot != null) _tailPivot.localRotation = Quaternion.Euler(-66f, 0f, Mathf.Sin(_walkPhase * 0.5f) * 16f);
                if (_headPivot != null) _headPivot.localRotation = Quaternion.Euler(-10f, 0f, 0f);
            }
            else
            {
                // Right beside the CE: sit attentively, look up at him with a cheerful wagging tail
                ResetLimbs();
                if (dist > 0.05f)
                {
                    Quaternion faceCe = Quaternion.LookRotation((toCe / dist), Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, faceCe, Time.deltaTime * 5.0f);
                }
                if (_headPivot != null)
                    _headPivot.localRotation = Quaternion.Euler(-22f, 0f, Mathf.Sin(Time.time * 2.4f) * 8f);
                if (_tailPivot != null)
                    _tailPivot.localRotation = Quaternion.Euler(-55f, 0f, Mathf.Sin(Time.time * 4.2f) * 20f);
            }
        }

        private void UpdateVisitingIdleUser()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                AdvanceToNextLoopNode();
                _state = CatState.Strolling;
                return;
            }

            Vector3 camFwdFlat = cam.transform.forward;
            camFwdFlat.y = 0f;
            if (camFwdFlat.sqrMagnitude < 0.001f)
                camFwdFlat = Vector3.forward;
            camFwdFlat.Normalize();

            Vector3 camFloorPos = new Vector3(cam.transform.position.x, 0f, cam.transform.position.z);
            Vector3 desiredSpot = camFloorPos + camFwdFlat * 1.45f;

            if (!_visitArrived)
            {
                Vector3 toSpot = desiredSpot - transform.position;
                toSpot.y = 0f;
                float dist = toSpot.magnitude;

                if (dist < 0.48f)
                {
                    _visitArrived = true;
                    ResetLimbs();
                    PlayRandomMeow(0.88f);
                    _visitMeowTimer = Random.Range(5.5f, 8.5f);
                    return;
                }

                // Trot briskly toward the spot right in front of the user's view
                Vector3 moveDir = SteerAroundObstacles(toSpot / dist);
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 6.5f);

                const float trotSpeed = 1.55f;
                Vector3 probeOrigin = transform.position + Vector3.up * 0.28f;
                bool blocked = Physics.SphereCast(probeOrigin, 0.20f, transform.forward, out _, trotSpeed * Time.deltaTime + 0.30f, ~0, QueryTriggerInteraction.Ignore);
                if (!blocked)
                {
                    Vector3 nextPos = transform.position + transform.forward * (trotSpeed * Time.deltaTime);
                    if (!Physics.CheckSphere(nextPos + Vector3.up * 0.28f, 0.18f, ~0, QueryTriggerInteraction.Ignore))
                        transform.position = nextPos;
                }

                _walkPhase += Time.deltaTime * 15f;
                float swing = Mathf.Sin(_walkPhase) * 34f;
                if (_legFL != null) _legFL.localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (_legBR != null) _legBR.localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (_legFR != null) _legFR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                if (_legBL != null) _legBL.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                if (_tailPivot != null) _tailPivot.localRotation = Quaternion.Euler(-68f, 0f, Mathf.Sin(_walkPhase * 0.5f) * 14f);
                if (_headPivot != null) _headPivot.localRotation = Quaternion.Euler(-8f, 0f, 0f);

                // Timeout if obstructed for too long
                _visitStayTimer -= Time.deltaTime;
                if (_visitStayTimer <= 0f)
                {
                    ResetLimbs();
                    AdvanceToNextLoopNode();
                    _state = CatState.Strolling;
                }
                return;
            }

            // Arrived right in front of the idle user: face them, look up with a curious head tilt, and meow!
            Vector3 toUser = camFloorPos - transform.position;
            toUser.y = 0f;
            if (toUser.sqrMagnitude > 0.001f)
            {
                Quaternion faceUser = Quaternion.LookRotation(toUser.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, faceUser, Time.deltaTime * 5.0f);
            }

            _walkPhase += Time.deltaTime * 2.6f;
            if (_headPivot != null)
                _headPivot.localRotation = Quaternion.Euler(-20f, Mathf.Sin(_walkPhase * 0.6f) * 10f, Mathf.Sin(_walkPhase * 0.45f) * 14f);
            if (_tailPivot != null)
                _tailPivot.localRotation = Quaternion.Euler(-66f, 0f, Mathf.Sin(_walkPhase) * 22f);
            if (_tailTipPivot != null)
                _tailTipPivot.localRotation = Quaternion.Euler(26f, 0f, Mathf.Sin(_walkPhase - 0.6f) * 24f);

            _visitMeowTimer -= Time.deltaTime;
            if (_visitMeowTimer <= 0f)
            {
                PlayRandomMeow(0.82f);
                _visitMeowTimer = Random.Range(12.0f, 16.0f);
            }

            _visitStayTimer -= Time.deltaTime;
            if (_visitStayTimer <= 0f)
            {
                // Cat got bored waiting for pets — saunter back off
                ResetLimbs();
                AdvanceToNextLoopNode();
                _state = CatState.Strolling;
            }
        }

        /// <summary>
        /// Checks for sweeping alert beacon reflections or loud/flashing nearby devices (printers/tapes)
        /// that catch Patch's feline curiosity.
        /// </summary>
        private void CheckLightOrNoiseInterest()
        {
            if (_lightChaseCooldown > 0f)
                _lightChaseCooldown -= Time.deltaTime;

            if (_lightChaseCooldown > 0f || _startledSprintTimer > 0f)
                return;
            if (_state != CatState.Strolling && _state != CatState.Pausing)
                return;

            var mgr = RoomDeviceManager.Instance;
            if (mgr == null)
                return;

            // 1. Rotating alert beacons (amber/red sweeping light spots on the raised floor!)
            if (mgr.AlertSystem != null && mgr.AlertSystem.AlertsEnabled &&
                mgr.AlertSystem.ActiveSeverity != OperatorAlertSeverity.Normal)
            {
                // Pick an open floor area in front of the live mainframe / beacon sweep zone
                Transform mfTr = mgr.Mainframe != null ? mgr.Mainframe.transform : null;
                Vector3 mfFwd = mfTr != null ? mfTr.forward : Vector3.back;
                mfFwd.y = 0f;
                if (mfFwd.sqrMagnitude < 0.01f) mfFwd = Vector3.back;
                mfFwd.Normalize();
                Vector3 mfBase = mfTr != null ? mfTr.position : new Vector3(0f, 0f, 4.25f);
                Vector3 playZone = FindNearestClearFloorPoint(mfBase + mfFwd * 2.35f);
                if (Vector3.Distance(transform.position, playZone) < 7.5f)
                {
                    StartLightChase(playZone, isBeacon: true, duration: Random.Range(9f, 14f));
                    return;
                }
            }

            // 2. Active printing / flashing tape drive nearby -> Patch investigates the bright moving reflection
            if (mgr.Printers != null)
            {
                for (int i = 0; i < mgr.Printers.Count; i++)
                {
                    var p = mgr.Printers[i];
                    if (p != null && p.gameObject.activeInHierarchy && p.IsPrinting)
                    {
                        Vector3 pFwd = p.transform.forward;
                        pFwd.y = 0f;
                        if (pFwd.sqrMagnitude < 0.01f) pFwd = Vector3.back;
                        pFwd.Normalize();
                        Vector3 pFloor = FindNearestClearFloorPoint(p.transform.position + pFwd * 1.35f);
                        if (Vector3.Distance(transform.position, pFloor) < 4.5f && Random.value < 0.015f)
                        {
                            StartLightChase(pFloor, isBeacon: false, duration: Random.Range(5f, 8f));
                            return;
                        }
                    }
                }
            }
        }

        private void StartLightChase(Vector3 zoneCenter, bool isBeacon, float duration)
        {
            _state = CatState.ChasingLight;
            _lightOriginFloor = zoneCenter;
            _isChasingBeacon = isBeacon;
            _lightChaseTimer = duration;
            _lightPawSwatPhase = 0f;
            _lightChaseCooldown = Random.Range(24f, 42f);
            if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
            ResetLimbs();
        }

        private void UpdateChasingLight()
        {
            _lightChaseTimer -= Time.deltaTime;
            if (_lightChaseTimer <= 0f)
            {
                if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
                ResetLimbs();
                AdvanceToNextLoopNode();
                _state = CatState.Strolling;
                return;
            }

            // If chasing a beacon and it was acknowledged/cleared, lose interest shortly after
            if (_isChasingBeacon)
            {
                var alert = RoomDeviceManager.Instance?.AlertSystem;
                if (alert == null || alert.ActiveSeverity == OperatorAlertSeverity.Normal)
                {
                    _lightChaseTimer = Mathf.Min(_lightChaseTimer, 0.8f);
                }
            }

            // Sweeping reflected light spot on the raised floor (figure-8 / sweeping arc)
            float t = Time.time * (_isChasingBeacon ? 1.85f : 1.15f);
            float sweepX = Mathf.Sin(t) * (_isChasingBeacon ? 1.45f : 0.65f);
            float sweepZ = Mathf.Sin(t * 2f) * (_isChasingBeacon ? 0.55f : 0.35f);
            Vector3 lightSpot = _lightOriginFloor + new Vector3(sweepX, 0f, sweepZ);

            Vector3 toSpot = lightSpot - transform.position;
            toSpot.y = 0f;
            float dist = toSpot.magnitude;

            if (dist > 0.55f)
            {
                // Playful darting pounce-trot toward the sweeping light reflection!
                Vector3 moveDir = SteerAroundObstacles(toSpot / dist);
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 8.5f);

                float chaseSpeed = _isChasingBeacon ? 1.85f : 1.20f;
                Vector3 probeOrigin = transform.position + Vector3.up * 0.28f;
                bool blocked = Physics.SphereCast(probeOrigin, 0.20f, transform.forward, out _, chaseSpeed * Time.deltaTime + 0.30f, ~0, QueryTriggerInteraction.Ignore);
                if (!blocked)
                {
                    Vector3 nextPos = transform.position + transform.forward * (chaseSpeed * Time.deltaTime);
                    if (!Physics.CheckSphere(nextPos + Vector3.up * 0.28f, 0.18f, ~0, QueryTriggerInteraction.Ignore))
                        transform.position = nextPos;
                }

                if (_visualRoot != null) _visualRoot.localPosition = new Vector3(0f, -0.025f, 0f); // Slight stalking crouch
                _walkPhase += Time.deltaTime * 17f;
                float swing = Mathf.Sin(_walkPhase) * 38f;
                if (_legFL != null) _legFL.localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (_legBR != null) _legBR.localRotation = Quaternion.Euler(swing, 0f, 0f);
                if (_legFR != null) _legFR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                if (_legBL != null) _legBL.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                if (_headPivot != null) _headPivot.localRotation = Quaternion.Euler(14f, 0f, 0f);
                if (_tailPivot != null) _tailPivot.localRotation = Quaternion.Euler(-40f, 0f, Mathf.Sin(Time.time * 13f) * 30f);
            }
            else
            {
                // Close to the reflected light spot: crouch and playfully bat at the floor light with front paws!
                if (dist > 0.05f)
                {
                    Quaternion faceSpot = Quaternion.LookRotation(toSpot / dist, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, faceSpot, Time.deltaTime * 9f);
                }

                _lightPawSwatPhase += Time.deltaTime * 11f;
                float swatL = Mathf.Max(0f, Mathf.Sin(_lightPawSwatPhase)) * -68f;
                float swatR = Mathf.Max(0f, Mathf.Sin(_lightPawSwatPhase + Mathf.PI)) * -68f;
                if (_visualRoot != null) _visualRoot.localPosition = new Vector3(0f, -0.03f, 0f);
                if (_legFL != null) _legFL.localRotation = Quaternion.Euler(swatL, 0f, 0f);
                if (_legFR != null) _legFR.localRotation = Quaternion.Euler(swatR, 0f, 0f);
                if (_legBL != null) _legBL.localRotation = Quaternion.Euler(16f, 0f, 0f);
                if (_legBR != null) _legBR.localRotation = Quaternion.Euler(16f, 0f, 0f);
                if (_headPivot != null) _headPivot.localRotation = Quaternion.Euler(24f, Mathf.Sin(_lightPawSwatPhase * 0.5f) * 18f, 0f);
                if (_tailPivot != null) _tailPivot.localRotation = Quaternion.Euler(-35f, 0f, Mathf.Sin(Time.time * 15f) * 34f);
            }
        }

        private void PlayRandomMeow(float volumeScale = 0.85f)
        {
            if (_meowSource == null || _meowClips == null || _meowClips.Length == 0)
                return;
            if (ComputerRoom.Core.RoomAudioMix.Muted || ComputerRoom.Core.RoomAudioMix.CatVolume <= 0.001f)
                return;
            _meowSource.pitch = Random.Range(0.95f, 1.06f);
            var clip = _meowClips[Random.Range(0, _meowClips.Length)];
            _meowSource.PlayOneShot(clip, volumeScale * ComputerRoom.Core.RoomAudioMix.CatVolume);
        }

        private void SetupPetCollider()
        {
            // Trigger collider allows InteractionController raycasts to target Patch for pick-up
            // without interfering with Patch's own QueryTriggerInteraction.Ignore obstacle checks or player movement.
            _petCollider = gameObject.AddComponent<BoxCollider>();
            _petCollider.isTrigger = true;
            _petCollider.center = new Vector3(0f, 0.22f, 0.02f);
            _petCollider.size = new Vector3(0.32f, 0.42f, 0.62f);
            ComputerRoomUiState.PutDownCatRequested += HandlePutDownRequested;
            ComputerRoomUiState.Focus3DRequested += HandleSecondaryInteractRequested;
        }

        private void OnDestroy()
        {
            ComputerRoomUiState.PutDownCatRequested -= HandlePutDownRequested;
            ComputerRoomUiState.Focus3DRequested -= HandleSecondaryInteractRequested;
            if (_state == CatState.BeingCarried)
                ComputerRoomUiState.IsCarryingCat = false;
        }

        private void UpdateBeingPetted()
        {
            _petTimer -= Time.deltaTime;
            _petPhase += Time.deltaTime * 3.8f;

            // Gently face the user, arch back slightly into the pet, nuzzle head up, and raise happy question-mark tail
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 toUser = new Vector3(cam.transform.position.x - transform.position.x, 0f, cam.transform.position.z - transform.position.z);
                if (toUser.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toUser.normalized, Vector3.up), Time.deltaTime * 4.5f);
            }

            float archLift = 0.022f + Mathf.Sin(_petPhase * 0.9f) * 0.008f;
            if (_visualRoot != null)
                _visualRoot.localPosition = new Vector3(0f, archLift, 0f);

            if (_headPivot != null)
                _headPivot.localRotation = Quaternion.Euler(-22f + Mathf.Sin(_petPhase) * 6f, Mathf.Sin(_petPhase * 0.7f) * 14f, Mathf.Sin(_petPhase * 0.8f) * 16f);
            if (_tailPivot != null)
                _tailPivot.localRotation = Quaternion.Euler(-82f, 0f, Mathf.Sin(_petPhase * 0.8f) * 10f);
            if (_tailTipPivot != null)
                _tailTipPivot.localRotation = Quaternion.Euler(34f, 0f, Mathf.Sin(_petPhase * 0.8f - 0.5f) * 14f);

            if (_petTimer <= 0f)
            {
                if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
                ResetLimbs();
                AdvanceToNextLoopNode();
                _state = CatState.Strolling;
            }
        }

        private void UpdatePurrAudio()
        {
            if (_purrTimer > 0f)
                _purrTimer = Mathf.Max(0f, _purrTimer - Time.deltaTime);

            if (_purrSource == null)
                return;

            float catVol = ComputerRoom.Core.RoomAudioMix.Muted ? 0f : ComputerRoom.Core.RoomAudioMix.CatVolume;
            float targetVol = (_purrTimer > 0f) ? (0.34f * catVol) : 0f;
            if (targetVol > 0.001f && !_purrSource.isPlaying)
                _purrSource.Play();
            _purrSource.volume = Mathf.MoveTowards(_purrSource.volume, targetVol, Time.deltaTime * 1.4f);
            if (_purrSource.volume <= 0.001f && _purrSource.isPlaying)
                _purrSource.Stop();
        }

        private void SetVisible(bool visible)
        {
            if (_visualRoot != null)
                _visualRoot.gameObject.SetActive(visible);
        }

        private void CheckMaybeMeow()
        {
            if (_meowSource == null || _state == CatState.Napping)
                return;

            _meowCooldown -= Time.deltaTime;
            if (_meowCooldown > 0f)
                return;

            var cam = Camera.main;
            if (cam == null)
                return;

            Vector3 toCat = (transform.position + Vector3.up * 0.25f) - cam.transform.position;
            float dist = toCat.magnitude;
            if (dist > 3.6f || dist < 0.25f)
                return;

            // Check if Patch is roughly in front of the user
            if (Vector3.Dot(cam.transform.forward, toCat / dist) > 0.65f)
            {
                // Keep Patch naturally aloof — only meow occasionally when looked at
                if (Random.value < 0.25f)
                {
                    PlayRandomMeow(0.80f);
                }
                _meowCooldown = Random.Range(45f, 90f);
            }
        }

        private void SetupMeowAudio()
        {
            _meowSource = gameObject.AddComponent<AudioSource>();
            _meowSource.spatialBlend = 0.85f;
            _meowSource.volume = 0.45f;
            _meowSource.minDistance = 1.0f;
            _meowSource.maxDistance = 12.0f;
            _meowSource.playOnAwake = false;

            _purrSource = gameObject.AddComponent<AudioSource>();
            _purrSource.clip = SynthesizeCatPurrLoop();
            _purrSource.loop = true;
            _purrSource.spatialBlend = 0.85f;
            _purrSource.volume = 0f;
            _purrSource.minDistance = 0.8f;
            _purrSource.maxDistance = 6.5f;
            _purrSource.playOnAwake = false;

            // Prefer authentic feline recordings in Assets/Resources/Audio/Cat/
            var loadedMeows = new List<AudioClip>();
            foreach (var resPath in new[] { "Audio/Cat/patch_meow_curious", "Audio/Cat/patch_meow_bossy", "Audio/Cat/patch_meow_friendly", "Audio/Cat/patch_meow_plaintive" })
            {
                var c = Resources.Load<AudioClip>(resPath);
                if (c != null) loadedMeows.Add(c);
            }
            if (loadedMeows.Count > 0)
            {
                _meowClips = loadedMeows.ToArray();
            }
            else
            {
                _meowClips = new[]
                {
                    SynthesizeFormantMeow("PatchMeow_Classic", duration: 0.54f, f0Start: 485f, f0Peak: 745f, f0End: 430f, peakT: 0.38f, trillStrength: 0.28f, breathiness: 0.09f, seed: 101),
                    SynthesizeFormantMeow("PatchMeow_Curious", duration: 0.42f, f0Start: 455f, f0Peak: 635f, f0End: 780f, peakT: 0.55f, trillStrength: 0.32f, breathiness: 0.08f, seed: 202),
                    SynthesizeFormantMeow("PatchMeow_Chirp",   duration: 0.26f, f0Start: 410f, f0Peak: 770f, f0End: 690f, peakT: 0.72f, trillStrength: 0.45f, breathiness: 0.11f, seed: 303)
                };
            }

            var loadedYowls = new List<AudioClip>();
            foreach (var resPath in new[] { "Audio/Cat/patch_yowl_angry", "Audio/Cat/patch_yowl_alarmed", "Audio/Cat/patch_hiss_startled" })
            {
                var c = Resources.Load<AudioClip>(resPath);
                if (c != null) loadedYowls.Add(c);
            }
            if (loadedYowls.Count > 0)
            {
                _yowlClips = loadedYowls.ToArray();
            }
            else
            {
                _yowlClips = new[]
                {
                    SynthesizeFormantMeow("PatchStartledYowl", duration: 0.68f, f0Start: 620f, f0Peak: 1120f, f0End: 540f, peakT: 0.24f, trillStrength: 0.15f, breathiness: 0.14f, seed: 404, isYowl: true)
                };
            }
        }

        private static AudioClip SynthesizeCatPurrLoop()
        {
            // Authentic rhythmic 26 Hz feline purr with inhale/exhale breathing envelope (~2.0s seamless loop)
            const int sampleRate = 48000;
            const float duration = 2.0f;
            int totalSamples = Mathf.RoundToInt(sampleRate * duration);
            var samples = new float[totalSamples];
            var rng = new System.Random(2626);
            float lp1 = 0f;
            float lp2 = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                // Two-phase breathing cycle (inhale slightly fuller than exhale, seamless at 2.0s)
                float breath = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 0.5f * t);
                // 26 Hz feline vocal-fold purr rumble + soft 52 Hz / 78 Hz warm harmonics
                float pulse = Mathf.Sin(2f * Mathf.PI * 26f * t)
                            + 0.45f * Mathf.Sin(2f * Mathf.PI * 52f * t + 0.4f)
                            + 0.18f * Mathf.Sin(2f * Mathf.PI * 78f * t + 1.1f);
                // Soft breathy throat rattle texture (heavily low-pass filtered noise modulated by 26 Hz)
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp1 = lp1 * 0.94f + white * 0.06f;
                lp2 = lp2 * 0.92f + lp1 * 0.08f;
                float rumbleMod = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 26f * t);

                float s = (pulse * 0.22f + lp2 * 2.2f * rumbleMod) * breath;
                samples[i] = Mathf.Clamp(s, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create("PatchCatPurr", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private struct FormantResonator
        {
            private float _y1, _y2;

            public float Process(float x, float centerHz, float bandwidthHz, float sampleRate)
            {
                float r = Mathf.Exp(-Mathf.PI * bandwidthHz / sampleRate);
                float c1 = 2f * r * Mathf.Cos(2f * Mathf.PI * centerHz / sampleRate);
                float c2 = -r * r;
                float gain = 1f - r;
                float y = gain * x + c1 * _y1 + c2 * _y2;
                _y2 = _y1;
                _y1 = y;
                return y;
            }
        }

        /// <summary>
        /// Synthesizes a lifelike feline vocalization at 48 kHz using a Rosenberg-style glottal pulse train,
        /// breathy aspiration noise, nasal trill onset ("mrr-"), and 3 moving vocal-tract formants (m -> ee -> aa -> ow).
        /// </summary>
        private static AudioClip SynthesizeFormantMeow(
            string clipName, float duration, float f0Start, float f0Peak, float f0End,
            float peakT, float trillStrength, float breathiness, int seed, bool isYowl = false)
        {
            const int sampleRate = 48000;
            int totalSamples = Mathf.RoundToInt(sampleRate * duration);
            var samples = new float[totalSamples];
            var rng = new System.Random(seed);

            var r1 = new FormantResonator();
            var r2 = new FormantResonator();
            var r3 = new FormantResonator();

            float phase = 0f;
            float prevGlottal = 0f;
            float jitterState = 0f;
            float peakAmp = 0.001f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;

                // Smooth cat pitch contour with subtle organic vibrato & micro-jitter
                float baseF0;
                if (t < peakT)
                {
                    float u = Mathf.SmoothStep(0f, 1f, t / peakT);
                    baseF0 = Mathf.Lerp(f0Start, f0Peak, u);
                }
                else
                {
                    float u = Mathf.SmoothStep(0f, 1f, (t - peakT) / (1f - peakT));
                    baseF0 = Mathf.Lerp(f0Peak, f0End, u);
                }

                float vibRate = isYowl ? 15f : 6.2f;
                float vibDepth = isYowl ? 28f : 11f * Mathf.Sin(t * Mathf.PI);
                jitterState = jitterState * 0.996f + ((float)rng.NextDouble() * 2f - 1f) * 0.004f;
                float f0 = Mathf.Max(220f, baseF0 + Mathf.Sin(2f * Mathf.PI * vibRate * t * duration) * vibDepth + jitterState * 90f);

                // Glottal pulse excitation (warm vocal-fold wave with natural harmonic rolloff)
                phase += f0 / sampleRate;
                if (phase >= 1f) phase -= 1f;
                const float openQuota = 0.62f;
                float glottal = phase < openQuota
                    ? Mathf.Pow(Mathf.Sin(Mathf.PI * phase / openQuota), 1.5f)
                    : -0.16f * Mathf.Sin(Mathf.PI * (phase - openQuota) / (1f - openQuota));

                // Differentiate glottal wave (lip radiation tilt) + add subtle breathy aspiration
                float rad = (glottal - prevGlottal) * 14f;
                prevGlottal = glottal;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * breathiness * (1f + 0.7f * t);
                float source = rad + noise;

                // Soft feline "mrr-" trill at onset
                float trillEnv = Mathf.Clamp01(1f - t / 0.24f);
                float trill = 1f - trillStrength * trillEnv * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 27f * t * duration));
                source *= trill;

                // Moving feline vocal-tract formants: closed "m" -> open "ee/aa" -> rounded "oo/w"
                float mouthOpen = Mathf.Sin(Mathf.Pow(t, 0.85f) * Mathf.PI);
                float f1 = Mathf.Lerp(370f, isYowl ? 960f : 820f, mouthOpen);
                float f2 = t < 0.45f
                    ? Mathf.Lerp(1250f, isYowl ? 2550f : 2320f, Mathf.SmoothStep(0f, 1f, t / 0.45f))
                    : Mathf.Lerp(isYowl ? 2550f : 2320f, 1020f, Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f));
                float f3 = Mathf.Lerp(2650f, 3450f, mouthOpen);

                float y1 = r1.Process(source, f1, 110f, sampleRate);
                float y2 = r2.Process(source, f2, 165f, sampleRate);
                float y3 = r3.Process(source, f3, 240f, sampleRate);

                float vocal = y1 * 0.56f + y2 * 0.31f + y3 * 0.13f;

                // Natural amplitude envelope (soft onset, warm sustain, gentle breathy release)
                float attack = Mathf.Clamp01(t / (isYowl ? 0.05f : 0.12f));
                float release = Mathf.Clamp01((1f - t) / 0.24f);
                float env = Mathf.SmoothStep(0f, 1f, attack) * Mathf.SmoothStep(0f, 1f, release);

                float s = vocal * env;
                samples[i] = s;
                float a = Mathf.Abs(s);
                if (a > peakAmp) peakAmp = a;
            }

            // Normalize to a clean, consistent loudness without clipping
            float targetPeak = isYowl ? 0.86f : 0.72f;
            float norm = targetPeak / peakAmp;
            for (int i = 0; i < totalSamples; i++)
                samples[i] *= norm;

            var clip = AudioClip.Create(clipName, totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void BuildCatModel()
        {
            _visualRoot = new GameObject("CatVisuals").transform;
            _visualRoot.SetParent(transform, false);

            var shader = ComputerRoom.Core.SafeShaderCache.LitShader;
            var matWhite     = MakeMat(shader, new Color(0.95f, 0.94f, 0.92f), 0.08f);
            var matCream     = MakeMat(shader, new Color(0.91f, 0.89f, 0.86f), 0.08f);
            var matBlack     = MakeMat(shader, new Color(0.06f, 0.06f, 0.07f), 0.12f);
            var matPink      = MakeMat(shader, new Color(0.95f, 0.56f, 0.66f), 0.35f);
            var matDarkPink  = MakeMat(shader, new Color(0.55f, 0.32f, 0.38f), 0.25f);
            var matEyeIris   = MakeMat(shader, new Color(0.62f, 0.80f, 0.24f), 0.92f);
            var matPupil     = MakeMat(shader, new Color(0.02f, 0.02f, 0.03f), 0.95f);
            var matCatchlight = MakeMat(shader, new Color(1.0f, 1.0f, 1.0f), 1.0f);
            var matWhisker   = MakeMat(shader, new Color(0.90f, 0.90f, 0.88f), 0.15f);

            // --- Sculpted Feline Torso (chest, sleek waist, rounded haunches, angled neck) ---
            MakePart(PrimitiveType.Sphere,  "Chest",    _visualRoot, new Vector3(0f, 0.215f,  0.105f), new Vector3(0.145f, 0.145f, 0.165f), Quaternion.identity, matWhite);
            MakePart(PrimitiveType.Capsule, "Body",     _visualRoot, new Vector3(0f, 0.210f,  0.000f), new Vector3(0.132f, 0.165f, 0.138f), Quaternion.Euler(90f, 0f, 0f), matWhite);
            MakePart(PrimitiveType.Sphere,  "Haunches", _visualRoot, new Vector3(0f, 0.218f, -0.105f), new Vector3(0.148f, 0.148f, 0.165f), Quaternion.identity, matWhite);
            MakePart(PrimitiveType.Sphere,  "Belly",    _visualRoot, new Vector3(0f, 0.178f,  0.005f), new Vector3(0.118f, 0.095f, 0.210f), Quaternion.identity, matCream);
            MakePart(PrimitiveType.Capsule, "Neck",     _visualRoot, new Vector3(0f, 0.268f,  0.170f), new Vector3(0.088f, 0.068f, 0.088f), Quaternion.Euler(34f, 0f, 0f), matWhite);

            // --- Sculpted Cat Head ---
            _headPivot = new GameObject("HeadPivot").transform;
            _headPivot.SetParent(_visualRoot, false);
            _headPivot.localPosition = new Vector3(0f, 0.305f, 0.215f);

            // Slightly wider cheekbones and rounded cranium
            MakePart(PrimitiveType.Sphere, "HeadCranium", _headPivot, new Vector3(0f, 0.005f, 0f), new Vector3(0.152f, 0.128f, 0.138f), Quaternion.identity, matWhite);
            MakePart(PrimitiveType.Sphere, "Forehead",    _headPivot, new Vector3(0f, 0.022f, 0.014f), new Vector3(0.126f, 0.105f, 0.120f), Quaternion.identity, matWhite);

            // Signature black patch contoured smoothly over RIGHT eye & right side of forehead/ear (+X is cat's right)
            MakePart(PrimitiveType.Sphere, "RightEyeBlackPatch", _headPivot, new Vector3(0.032f, 0.018f, 0.016f), new Vector3(0.106f, 0.098f, 0.108f), Quaternion.Euler(0f, 12f, -8f), matBlack);
            MakePart(PrimitiveType.Sphere, "RightEarBasePatch",  _headPivot, new Vector3(0.042f, 0.044f, -0.005f), new Vector3(0.072f, 0.056f, 0.072f), Quaternion.identity, matBlack);

            // Soft feline muzzle: twin whisker pads + chin
            MakePart(PrimitiveType.Sphere, "MuzzlePadL", _headPivot, new Vector3(-0.020f, -0.022f, 0.060f), new Vector3(0.044f, 0.034f, 0.040f), Quaternion.identity, matWhite);
            MakePart(PrimitiveType.Sphere, "MuzzlePadR", _headPivot, new Vector3( 0.020f, -0.022f, 0.060f), new Vector3(0.044f, 0.034f, 0.040f), Quaternion.identity, matWhite);
            MakePart(PrimitiveType.Sphere, "Chin",       _headPivot, new Vector3( 0.000f, -0.039f, 0.054f), new Vector3(0.042f, 0.024f, 0.036f), Quaternion.identity, matWhite);

            // Pointed triangular cat ears (custom mesh — left ear white/pink, right ear BLACK!)
            Mesh earMesh = CreateCatEarMesh();
            MakeCustomMesh("LeftEarOuter",  _headPivot, earMesh, new Vector3(-0.046f, 0.058f, -0.002f), new Vector3(0.050f, 0.068f, 0.036f), Quaternion.Euler(6f, -10f,  18f), matWhite);
            MakeCustomMesh("LeftEarInner",  _headPivot, earMesh, new Vector3(-0.045f, 0.059f,  0.007f), new Vector3(0.030f, 0.044f, 0.018f), Quaternion.Euler(6f, -10f,  18f), matPink);
            MakeCustomMesh("RightEarBlack", _headPivot, earMesh, new Vector3( 0.046f, 0.058f, -0.002f), new Vector3(0.050f, 0.068f, 0.036f), Quaternion.Euler(6f,  10f, -18f), matBlack);
            MakeCustomMesh("RightEarInner", _headPivot, earMesh, new Vector3( 0.045f, 0.059f,  0.007f), new Vector3(0.028f, 0.042f, 0.018f), Quaternion.Euler(6f,  10f, -18f), matDarkPink);

            // Expressive almond cat eyes with vertical-slit pupils and specular catchlights
            BuildCatEye(_headPivot, "LeftEye",  new Vector3(-0.033f, 0.012f, 0.062f), -12f, matEyeIris, matPupil, matCatchlight);
            BuildCatEye(_headPivot, "RightEye", new Vector3( 0.033f, 0.012f, 0.062f),  12f, matEyeIris, matPupil, matCatchlight);

            // Delicate pink nose & Patch's signature little pink blep tongue
            MakePart(PrimitiveType.Sphere, "Nose",       _headPivot, new Vector3(0f, -0.011f, 0.077f), new Vector3(0.020f, 0.014f, 0.014f), Quaternion.identity, matPink);
            MakePart(PrimitiveType.Cube,   "BlepTongue", _headPivot, new Vector3(0f, -0.032f, 0.074f), new Vector3(0.018f, 0.006f, 0.022f), Quaternion.Euler(24f, 0f, 0f), matPink);

            // Delicate fanned whiskers (3 per side)
            BuildWhiskers(_headPivot, -1f, matWhisker);
            BuildWhiskers(_headPivot,  1f, matWhisker);

            // --- 4 Articulated Cat Legs with Haunches & Paws ---
            _legFL = MakeLeg("LegFL", new Vector3(-0.052f, 0.165f,  0.115f), isHind: false, matWhite, matPink);
            _legFR = MakeLeg("LegFR", new Vector3( 0.052f, 0.165f,  0.115f), isHind: false, matWhite, matPink);
            _legBL = MakeLeg("LegBL", new Vector3(-0.054f, 0.170f, -0.115f), isHind: true,  matWhite, matPink);
            _legBR = MakeLeg("LegBR", new Vector3( 0.054f, 0.170f, -0.115f), isHind: true,  matWhite, matPink);

            // --- Gracefully Curved Multi-Segment Black Tail with White Tip ---
            _tailPivot = new GameObject("TailPivot").transform;
            _tailPivot.SetParent(_visualRoot, false);
            _tailPivot.localPosition = new Vector3(0f, 0.245f, -0.175f);
            _tailPivot.localRotation = Quaternion.Euler(-52f, 0f, 0f);

            MakePart(PrimitiveType.Capsule, "TailSeg1", _tailPivot, new Vector3(0f, 0.055f, 0.000f), new Vector3(0.032f, 0.062f, 0.032f), Quaternion.identity, matBlack);
            MakePart(PrimitiveType.Capsule, "TailSeg2", _tailPivot, new Vector3(0f, 0.135f, 0.016f), new Vector3(0.029f, 0.058f, 0.029f), Quaternion.Euler(14f, 0f, 0f), matBlack);

            _tailTipPivot = new GameObject("TailTipPivot").transform;
            _tailTipPivot.SetParent(_tailPivot, false);
            _tailTipPivot.localPosition = new Vector3(0f, 0.180f, 0.030f);
            _tailTipPivot.localRotation = Quaternion.Euler(28f, 0f, 0f);

            MakePart(PrimitiveType.Capsule, "TailSeg3",     _tailTipPivot, new Vector3(0f, 0.038f, 0.006f), new Vector3(0.026f, 0.044f, 0.026f), Quaternion.Euler(12f, 0f, 0f), matBlack);
            MakePart(PrimitiveType.Sphere,  "TailWhiteTip", _tailTipPivot, new Vector3(0f, 0.088f, 0.018f), new Vector3(0.030f, 0.048f, 0.030f), Quaternion.Euler(18f, 0f, 0f), matWhite);
        }

        private static void BuildCatEye(Transform head, string name, Vector3 pos, float yaw, Material matIris, Material matPupil, Material matCatchlight)
        {
            var eyeRoot = new GameObject(name).transform;
            eyeRoot.SetParent(head, false);
            eyeRoot.localPosition = pos;
            eyeRoot.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // Golden-green iris
            MakePart(PrimitiveType.Sphere, name + "_Iris",       eyeRoot, Vector3.zero,                        new Vector3(0.025f, 0.023f, 0.014f), Quaternion.identity, matIris);
            // Vertical-slit feline pupil
            MakePart(PrimitiveType.Sphere, name + "_Pupil",      eyeRoot, new Vector3(0f, 0f, 0.0055f),        new Vector3(0.007f, 0.019f, 0.006f), Quaternion.identity, matPupil);
            // Bright specular catchlight
            MakePart(PrimitiveType.Sphere, name + "_Catchlight", eyeRoot, new Vector3(-0.005f, 0.005f, 0.007f), new Vector3(0.005f, 0.005f, 0.004f), Quaternion.identity, matCatchlight);
        }

        private static void BuildWhiskers(Transform head, float sideSign, Material matWhisker)
        {
            float[] pitchAngles = { -8f, 2f, 12f };
            float[] yOffsets    = { -0.016f, -0.022f, -0.028f };
            for (int i = 0; i < 3; i++)
            {
                var rot = Quaternion.Euler(pitchAngles[i], sideSign * -14f, sideSign * (86f + i * 5f));
                MakePart(PrimitiveType.Cylinder, $"Whisker_{(sideSign < 0 ? "L" : "R")}_{i}", head,
                    new Vector3(sideSign * 0.068f, yOffsets[i], 0.058f),
                    new Vector3(0.0020f, 0.046f, 0.0020f), rot, matWhisker);
            }
        }

        private Transform MakeLeg(string name, Vector3 hipPos, bool isHind, Material matFur, Material matPawPad)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(_visualRoot, false);
            pivot.localPosition = hipPos;

            if (isHind)
            {
                // Rounded feline thigh + angled lower leg + neat paw
                MakePart(PrimitiveType.Sphere,  name + "_Thigh", pivot, new Vector3(0f, -0.025f, -0.006f), new Vector3(0.058f, 0.088f, 0.072f), Quaternion.Euler(14f, 0f, 0f), matFur);
                MakePart(PrimitiveType.Capsule, name + "_Shin",  pivot, new Vector3(0f, -0.105f, -0.010f), new Vector3(0.036f, 0.058f, 0.036f), Quaternion.Euler(-10f, 0f, 0f), matFur);
                MakePart(PrimitiveType.Sphere,  name + "_Paw",   pivot, new Vector3(0f, -0.156f,  0.008f), new Vector3(0.042f, 0.028f, 0.054f), Quaternion.identity, matFur);
            }
            else
            {
                // Slender front upper & lower leg + neat forward paw
                MakePart(PrimitiveType.Capsule, name + "_Upper", pivot, new Vector3(0f, -0.050f,  0.000f), new Vector3(0.042f, 0.055f, 0.042f), Quaternion.Euler(6f, 0f, 0f), matFur);
                MakePart(PrimitiveType.Capsule, name + "_Lower", pivot, new Vector3(0f, -0.115f,  0.004f), new Vector3(0.034f, 0.048f, 0.034f), Quaternion.identity, matFur);
                MakePart(PrimitiveType.Sphere,  name + "_Paw",   pivot, new Vector3(0f, -0.152f,  0.016f), new Vector3(0.040f, 0.026f, 0.050f), Quaternion.identity, matFur);
            }
            return pivot;
        }

        private static Mesh CreateCatEarMesh()
        {
            // Pointed 3D triangular cat ear with outward-facing normals and crisp edges
            var mesh = new Mesh { name = "CatEarMesh" };
            Vector3 fl = new Vector3(-0.5f, 0f,  0.45f);
            Vector3 fr = new Vector3( 0.5f, 0f,  0.45f);
            Vector3 bk = new Vector3( 0.0f, 0f, -0.55f);
            Vector3 tp = new Vector3( 0.0f, 1f,  0.05f);

            mesh.vertices = new[]
            {
                fl, fr, tp, // front face (+Z)
                fr, bk, tp, // right-back face (+X, -Z)
                bk, fl, tp, // left-back face (-X, -Z)
                fl, bk, fr  // bottom face (-Y)
            };
            mesh.triangles = new[]
            {
                0, 1, 2,
                3, 4, 5,
                6, 7, 8,
                9, 10, 11
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void MakeCustomMesh(string name, Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void MakePart(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.Destroy(go.GetComponent<Collider>());
        }

        private static Material MakeMat(Shader shader, Color color, float smoothness)
        {
            var m = new Material(shader);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            return m;
        }
    }
}
