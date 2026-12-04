using System;
using ComputerRoom.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ComputerRoom.Player
{
    /// <summary>
    /// Center-screen raycaster that highlights targeted mainframe devices and triggers interaction
    /// on E / Left-Click / Xbox A-Button.
    /// </summary>
    public class InteractionController : MonoBehaviour
    {
        public Transform RayOrigin;
        public float InteractDistance = 5.0f;
        public LayerMask InteractLayers = ~0;

        public IInteractableDevice CurrentTarget { get; private set; }
        public event Action<IInteractableDevice> TargetChanged;

        // Pre-allocated hit buffer to avoid per-frame GC allocations from Physics.RaycastAll
        private readonly RaycastHit[] _hitBuffer = new RaycastHit[16];

        private void Awake()
        {
            if (RayOrigin == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null)
                    RayOrigin = cam.transform;
            }
        }

        private void Update()
        {
            if (ComputerRoomUiState.IsPanelOpen || RayOrigin == null)
            {
                SetTarget(null);
                return;
            }

            // While carrying Patch the Cat, block interacting with all other devices;
            // pressing Interact puts Patch down cleanly instead.
            if (ComputerRoomUiState.IsCarryingCat)
            {
                SetTarget(null);
                var kbC = Keyboard.current;
                var mouseC = Mouse.current;
                var padC = Gamepad.current;
                bool putDownPressed =
                    (kbC != null && (kbC.eKey.wasPressedThisFrame || kbC.tKey.wasPressedThisFrame)) ||
                    (mouseC != null && Cursor.lockState == CursorLockMode.Locked &&
                        (mouseC.leftButton.wasPressedThisFrame || mouseC.rightButton.wasPressedThisFrame)) ||
                    (padC != null && (padC.buttonSouth.wasPressedThisFrame || padC.buttonNorth.wasPressedThisFrame));
                if (putDownPressed)
                    ComputerRoomUiState.RequestPutDownCat();
                return;
            }

            IInteractableDevice hitDevice = FindTargetedDevice();
            SetTarget(hitDevice);

            if (CurrentTarget != null)
            {
                var kb = Keyboard.current;
                var mouse = Mouse.current;
                var pad = Gamepad.current;

                bool interactPressed =
                    (kb != null && kb.eKey.wasPressedThisFrame) ||
                    (mouse != null && Cursor.lockState == CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame) ||
                    (pad != null && pad.buttonSouth.wasPressedThisFrame);

                bool focus3DPressed =
                    (kb != null && kb.tKey.wasPressedThisFrame) ||
                    (mouse != null && Cursor.lockState == CursorLockMode.Locked && mouse.rightButton.wasPressedThisFrame) ||
                    (pad != null && pad.buttonNorth.wasPressedThisFrame);

                if (interactPressed)
                    CurrentTarget.OnInteract();
                else if (focus3DPressed)
                    ComputerRoomUiState.RequestFocus3D(CurrentTarget);
            }
        }

        private IInteractableDevice FindTargetedDevice()
        {
            int hitCount = Physics.RaycastNonAlloc(RayOrigin.position, RayOrigin.forward, _hitBuffer, InteractDistance, InteractLayers, QueryTriggerInteraction.Collide);
            if (hitCount > 0)
            {
                // Zero-allocation insertion sort by distance
                for (int i = 1; i < hitCount; i++)
                {
                    var key = _hitBuffer[i];
                    int j = i - 1;
                    while (j >= 0 && _hitBuffer[j].distance > key.distance)
                    {
                        _hitBuffer[j + 1] = _hitBuffer[j];
                        j--;
                    }
                    _hitBuffer[j + 1] = key;
                }

                IInteractableDevice primary = null;
                float primaryDist = float.MaxValue;

                for (int i = 0; i < hitCount; i++)
                {
                    var dev = _hitBuffer[i].collider.GetComponentInParent<IInteractableDevice>();
                    if (dev == null)
                    {
                        // Solid non-interactable geometry (wall/pillar) blocks devices behind it
                        if (primary == null)
                            break;
                        continue;
                    }

                    if (primary == null)
                    {
                        primary = dev;
                        primaryDist = _hitBuffer[i].distance;
                    }
                    else if (!ReferenceEquals(dev, primary) && _hitBuffer[i].distance <= primaryDist + 0.25f)
                    {
                        // Prefer a smaller nested interactable (e.g. Green Card sitting on 0009 desk)
                        if (dev is Component subComp && primary is Component parentComp &&
                            subComp.transform.IsChildOf(parentComp.transform))
                        {
                            return dev;
                        }
                    }
                }

                if (primary != null)
                    return primary;
            }

            // Forgiving narrow sphere-cast fallback for thin bezels, keyboards, and angled controls
            if (Physics.SphereCast(RayOrigin.position, 0.06f, RayOrigin.forward, out var sHit, InteractDistance, InteractLayers, QueryTriggerInteraction.Collide))
                return sHit.collider.GetComponentInParent<IInteractableDevice>();

            return null;
        }

        private void SetTarget(IInteractableDevice next)
        {
            if (ReferenceEquals(CurrentTarget, next))
                return;

            CurrentTarget?.SetHighlighted(false);
            CurrentTarget = next;
            CurrentTarget?.SetHighlighted(true);
            TargetChanged?.Invoke(CurrentTarget);
        }
    }
}
