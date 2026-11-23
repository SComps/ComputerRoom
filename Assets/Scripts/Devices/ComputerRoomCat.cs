using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Patch — the computer room's resident white cat with a black patch over her/his right eye
    /// & right ear and a black tail with a white tip. Occasionally wanders through the raised-floor
    /// aisles, pauses briefly to stare at nothing in particular, and ignores everyone.
    /// </summary>
    public class ComputerRoomCat : MonoBehaviour
    {
        private enum CatState { Hidden, Strolling, Pausing }

        // Connected open-aisle perimeter loop around the raised-floor walkways
        // (adjacent nodes have clear line-of-sight with no cabinets in between)
        private static readonly Vector3[] AisleLoop =
        {
            new Vector3(-3.4f, 0f, -4.6f), // SW aisle
            new Vector3( 0.0f, 0f, -4.6f), // S center aisle
            new Vector3( 3.6f, 0f, -4.4f), // SE aisle (in front of tape bank)
            new Vector3( 3.7f, 0f, -1.5f), // E aisle mid-south
            new Vector3( 3.7f, 0f,  1.8f), // E aisle mid-north
            new Vector3( 3.6f, 0f,  4.9f), // NE corner (between mainframe & DASD)
            new Vector3( 0.0f, 0f,  5.0f), // N aisle (DASD storage wing)
            new Vector3(-3.4f, 0f,  4.9f), // NW corner
            new Vector3(-3.4f, 0f,  1.6f), // W aisle mid-north (in front of 3279s)
            new Vector3(-3.4f, 0f, -1.6f)  // W aisle mid-south
        };

        private CatState _state = CatState.Hidden;
        private float _stateTimer;
        private int _stopsRemaining;
        private int _currentNodeIdx;
        private int _loopDirection = 1;
        private Vector3 _targetPos;
        private float _walkPhase;
        private float _walkSpeed = 0.85f;

        private Transform _visualRoot;
        private Transform _legFL, _legFR, _legBL, _legBR;
        private Transform _tailPivot;
        private Transform _headPivot;

        private void Awake()
        {
            BuildCatModel();
            SetVisible(false);
            // First appearance after a brief 8-14s delay so you spot it soon after entering
            _state = CatState.Hidden;
            _stateTimer = Random.Range(8f, 14f);
        }

        private void Update()
        {
            switch (_state)
            {
                case CatState.Hidden:
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f)
                        BeginVisit();
                    break;

                case CatState.Strolling:
                    UpdateStrolling();
                    break;

                case CatState.Pausing:
                    UpdatePausing();
                    break;
            }
        }

        private void BeginVisit()
        {
            _currentNodeIdx = Random.Range(0, AisleLoop.Length);
            _loopDirection = Random.value > 0.5f ? 1 : -1;
            transform.position = AisleLoop[_currentNodeIdx];
            AdvanceToNextLoopNode();
            _stopsRemaining = Random.Range(4, 8);
            SetVisible(true);
            _state = CatState.Strolling;
        }

        private void AdvanceToNextLoopNode()
        {
            _currentNodeIdx = (_currentNodeIdx + _loopDirection + AisleLoop.Length) % AisleLoop.Length;
            _targetPos = AisleLoop[_currentNodeIdx];
        }

        private void UpdateStrolling()
        {
            Vector3 toTarget = _targetPos - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            if (dist < 0.28f)
            {
                _stopsRemaining--;
                if (_stopsRemaining <= 0)
                {
                    // Casually vanish until the next visit (25-55 seconds later)
                    SetVisible(false);
                    _state = CatState.Hidden;
                    _stateTimer = Random.Range(25f, 55f);
                    return;
                }

                // Occasionally pause briefly (like a cat judging a warm floor tile)
                if (Random.value < 0.45f)
                {
                    _state = CatState.Pausing;
                    _stateTimer = Random.Range(2.2f, 4.8f);
                    ResetLimbs();
                }
                else
                {
                    AdvanceToNextLoopNode();
                }
                return;
            }

            Vector3 desiredDir = toTarget / dist;
            Vector3 moveDir = SteerAroundObstacles(desiredDir);

            Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 5.0f);
            transform.position += moveDir * (_walkSpeed * Time.deltaTime);

            // Cute 4-leg walking cycle + upright swaying tail
            _walkPhase += Time.deltaTime * 9.5f;
            float swing = Mathf.Sin(_walkPhase) * 26f;
            if (_legFL != null) _legFL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (_legBR != null) _legBR.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (_legFR != null) _legFR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (_legBL != null) _legBL.localRotation = Quaternion.Euler(-swing, 0f, 0f);

            if (_tailPivot != null)
                _tailPivot.localRotation = Quaternion.Euler(-55f, 0f, Mathf.Sin(_walkPhase * 0.6f) * 18f);

            if (_headPivot != null)
                _headPivot.localRotation = Quaternion.Euler(Mathf.Sin(_walkPhase * 0.5f) * 3f, 0f, 0f);
        }

        private Vector3 SteerAroundObstacles(Vector3 desiredDir)
        {
            Vector3 origin = transform.position + Vector3.up * 0.25f;
            const float radius = 0.20f;
            const float lookAhead = 0.72f;

            if (!Physics.SphereCast(origin, radius, desiredDir, out _, lookAhead, ~0, QueryTriggerInteraction.Ignore))
                return desiredDir;

            // Try steering left or right in 30/60/90 degree increments to walk cleanly around cabinets/player
            float[] angles = { 30f, -30f, 60f, -60f, 90f, -90f };
            foreach (float ang in angles)
            {
                Vector3 candidate = Quaternion.Euler(0f, ang, 0f) * desiredDir;
                if (!Physics.SphereCast(origin, radius, candidate, out _, lookAhead, ~0, QueryTriggerInteraction.Ignore))
                    return candidate.normalized;
            }

            // If boxed in, reverse direction along the aisle loop
            _loopDirection = -_loopDirection;
            AdvanceToNextLoopNode();
            return -desiredDir;
        }

        private void UpdatePausing()
        {
            _stateTimer -= Time.deltaTime;
            _walkPhase += Time.deltaTime * 2.5f;

            // Slow aloof tail flick while ignoring everyone
            if (_tailPivot != null)
                _tailPivot.localRotation = Quaternion.Euler(-48f, 0f, Mathf.Sin(_walkPhase) * 24f);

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

        private void SetVisible(bool visible)
        {
            if (_visualRoot != null)
                _visualRoot.gameObject.SetActive(visible);
        }

        private void BuildCatModel()
        {
            _visualRoot = new GameObject("CatVisuals").transform;
            _visualRoot.SetParent(transform, false);

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var matWhite = MakeMat(shader, new Color(0.95f, 0.95f, 0.94f), 0.12f);
            var matBlack = MakeMat(shader, new Color(0.07f, 0.07f, 0.08f), 0.15f);
            var matPink = MakeMat(shader, new Color(0.94f, 0.52f, 0.64f), 0.2f);
            var matEye = MakeMat(shader, new Color(0.68f, 0.72f, 0.34f), 0.8f);

            // Body (white)
            MakePart(PrimitiveType.Capsule, "Body", _visualRoot, new Vector3(0f, 0.21f, 0f), new Vector3(0.16f, 0.20f, 0.16f), Quaternion.Euler(90f, 0f, 0f), matWhite);

            // Head pivot (white)
            _headPivot = new GameObject("HeadPivot").transform;
            _headPivot.SetParent(_visualRoot, false);
            _headPivot.localPosition = new Vector3(0f, 0.29f, 0.21f);

            MakePart(PrimitiveType.Sphere, "Head", _headPivot, Vector3.zero, new Vector3(0.15f, 0.14f, 0.15f), Quaternion.identity, matWhite);

            // Black patch over RIGHT eye & right side of head (+X is cat's right when facing +Z)
            MakePart(PrimitiveType.Sphere, "RightEyeBlackPatch", _headPivot, new Vector3(0.036f, 0.022f, 0.028f), new Vector3(0.105f, 0.105f, 0.105f), Quaternion.identity, matBlack);

            // Ears: Left ear white (with pink inner), Right ear BLACK!
            MakePart(PrimitiveType.Cube, "LeftEar", _headPivot, new Vector3(-0.048f, 0.075f, 0.0f), new Vector3(0.036f, 0.055f, 0.024f), Quaternion.Euler(0f, 0f, 14f), matWhite);
            MakePart(PrimitiveType.Cube, "LeftEarInner", _headPivot, new Vector3(-0.046f, 0.072f, 0.011f), new Vector3(0.020f, 0.034f, 0.008f), Quaternion.Euler(0f, 0f, 14f), matPink);
            MakePart(PrimitiveType.Cube, "RightEarBlack", _headPivot, new Vector3(0.048f, 0.075f, 0.0f), new Vector3(0.036f, 0.055f, 0.024f), Quaternion.Euler(0f, 0f, -14f), matBlack);

            // Eyes & Pink Nose
            MakePart(PrimitiveType.Sphere, "LeftEye", _headPivot, new Vector3(-0.034f, 0.014f, 0.068f), new Vector3(0.022f, 0.022f, 0.014f), Quaternion.identity, matEye);
            MakePart(PrimitiveType.Sphere, "RightEye", _headPivot, new Vector3(0.034f, 0.014f, 0.068f), new Vector3(0.022f, 0.022f, 0.014f), Quaternion.identity, matEye);
            MakePart(PrimitiveType.Sphere, "Nose", _headPivot, new Vector3(0f, -0.012f, 0.074f), new Vector3(0.022f, 0.016f, 0.016f), Quaternion.identity, matPink);
            // Patch's signature little pink blep tongue!
            MakePart(PrimitiveType.Cube, "BlepTongue", _headPivot, new Vector3(0f, -0.032f, 0.076f), new Vector3(0.020f, 0.007f, 0.024f), Quaternion.Euler(22f, 0f, 0f), matPink);

            // 4 White Legs with hip pivots
            _legFL = MakeLeg("LegFL", new Vector3(-0.052f, 0.16f,  0.12f), matWhite);
            _legFR = MakeLeg("LegFR", new Vector3( 0.052f, 0.16f,  0.12f), matWhite);
            _legBL = MakeLeg("LegBL", new Vector3(-0.052f, 0.16f, -0.12f), matWhite);
            _legBR = MakeLeg("LegBR", new Vector3( 0.052f, 0.16f, -0.12f), matWhite);

            // Black Tail with White Tip!
            _tailPivot = new GameObject("TailPivot").transform;
            _tailPivot.SetParent(_visualRoot, false);
            _tailPivot.localPosition = new Vector3(0f, 0.24f, -0.18f);
            _tailPivot.localRotation = Quaternion.Euler(-55f, 0f, 0f);

            MakePart(PrimitiveType.Capsule, "TailBlackBase", _tailPivot, new Vector3(0f, 0.11f, 0f), new Vector3(0.032f, 0.11f, 0.032f), Quaternion.identity, matBlack);
            MakePart(PrimitiveType.Sphere, "TailWhiteTip", _tailPivot, new Vector3(0f, 0.235f, 0f), new Vector3(0.036f, 0.052f, 0.036f), Quaternion.identity, matWhite);
        }

        private Transform MakeLeg(string name, Vector3 hipPos, Material mat)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(_visualRoot, false);
            pivot.localPosition = hipPos;
            MakePart(PrimitiveType.Capsule, name + "_Mesh", pivot, new Vector3(0f, -0.08f, 0f), new Vector3(0.042f, 0.08f, 0.042f), Quaternion.identity, mat);
            return pivot;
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
