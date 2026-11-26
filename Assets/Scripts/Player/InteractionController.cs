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

                if (interactPressed)
                    CurrentTarget.OnInteract();
            }
        }

        private IInteractableDevice FindTargetedDevice()
        {
            var hits = Physics.RaycastAll(RayOrigin.position, RayOrigin.forward, InteractDistance, InteractLayers, QueryTriggerInteraction.Collide);
            if (hits != null && hits.Length > 0)
            {
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                IInteractableDevice primary = null;
                float primaryDist = float.MaxValue;

                for (int i = 0; i < hits.Length; i++)
                {
                    var dev = hits[i].collider.GetComponentInParent<IInteractableDevice>();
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
                        primaryDist = hits[i].distance;
                    }
                    else if (!ReferenceEquals(dev, primary) && hits[i].distance <= primaryDist + 0.25f)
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
