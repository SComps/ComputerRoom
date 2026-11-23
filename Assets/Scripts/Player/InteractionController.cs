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
        public float InteractDistance = 4.2f;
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

            IInteractableDevice hitDevice = null;
            if (Physics.Raycast(RayOrigin.position, RayOrigin.forward, out var hit, InteractDistance, InteractLayers, QueryTriggerInteraction.Collide))
            {
                hitDevice = hit.collider.GetComponentInParent<IInteractableDevice>();
            }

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
