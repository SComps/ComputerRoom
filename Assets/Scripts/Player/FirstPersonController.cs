using System;
using System.Collections.Generic;
using ComputerRoom.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ComputerRoom.Player
{
    public enum ControllerFamily { None, Xbox, PlayStation, NintendoSwitch, GenericGamepad }

    public static class GamepadPromptHelper
    {
        public static ControllerFamily DetectActiveController()
        {
            var pad = Gamepad.current;
            if (pad == null)
                return ControllerFamily.None;

            string info = $"{pad.layout} {pad.displayName} {pad.description.manufacturer} {pad.description.product}".ToLowerInvariant();

            if (info.Contains("dualshock") || info.Contains("dualsense") || info.Contains("sony") ||
                info.Contains("playstation") || info.Contains("ps4") || info.Contains("ps5") ||
                info.Contains("wireless controller"))
                return ControllerFamily.PlayStation;

            if (info.Contains("switch") || info.Contains("nintendo") || info.Contains("pro controller") || info.Contains("joy-con"))
                return ControllerFamily.NintendoSwitch;

            if (info.Contains("xbox") || info.Contains("xinput") || info.Contains("microsoft") || info.Contains("steam"))
                return ControllerFamily.Xbox;

            return ControllerFamily.GenericGamepad;
        }

        public static void GetControllerLabels(out string interactBtn, out string closeBtn, out string menuBtn, out bool hasPad)
        {
            switch (DetectActiveController())
            {
                case ControllerFamily.Xbox:
                    hasPad = true; interactBtn = "A"; closeBtn = "B"; menuBtn = "Menu";
                    return;
                case ControllerFamily.PlayStation:
                    hasPad = true; interactBtn = "Cross"; closeBtn = "Circle"; menuBtn = "Options";
                    return;
                case ControllerFamily.NintendoSwitch:
                    hasPad = true; interactBtn = "B"; closeBtn = "A"; menuBtn = "+";
                    return;
                case ControllerFamily.GenericGamepad:
                    hasPad = true; interactBtn = "A"; closeBtn = "B"; menuBtn = "Start";
                    return;
                default:
                    hasPad = false; interactBtn = ""; closeBtn = ""; menuBtn = "";
                    return;
            }
        }
    }

    [Serializable]
    public class StationBookmark
    {
        public string StationName = "Mainframe";
        public Vector3 Position;
        public float YawDegrees;
        public float PitchDegrees;
    }

    /// <summary>
    /// First-person walk-through controller supporting Keyboard/Mouse, Xbox Gamepad,
    /// and quick-station teleport hotkeys (1-5 or Gamepad D-Pad).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Movement")]
        public float WalkSpeed = 3.2f;
        public float SprintSpeed = 5.4f;
        public float Gravity = -15f;

        [Header("Look Sensitivity")]
        public Transform CameraTransform;
        public float MouseSensitivity = 0.14f;
        public float GamepadLookSensitivity = 135f;
        public float GamepadDeadzone = 0.15f;
        public float MinPitch = -80f;
        public float MaxPitch = 80f;

        [Header("Camera Zoom (Mouse Wheel)")]
        public float MinZoomFov = 18f;
        public float MaxZoomFov = 70f;
        public float ZoomStepFov = 5f;
        public float ZoomSmoothSpeed = 12f;

        [Header("Quick-Teleport Stations (Keys 1-5 / D-Pad)")]
        public List<StationBookmark> Stations = new List<StationBookmark>();

        private CharacterController _controller;
        private Camera _camera;
        private float _defaultFov = 60f;
        private float _targetFov = 60f;
        private float _pitch;
        private float _verticalVelocity;
        private Vector3 _smoothedHorizontalVel;
        private bool _cursorLocked = true;

        // 3D Direct-Type Terminal Focus Mode (smooth camera lean-in to curved 3279 CRT without 2D popup)
        private bool _in3DFocus;
        private bool _returningFrom3DFocus;
        private int _focusEnteredFrame = -1;
        private Vector3 _defaultCamLocalPos = new Vector3(0f, 1.62f, 0f);
        private Vector3 _focusWorldPos;
        private Quaternion _focusWorldRot;
        private const float FocusTargetFov = 42f;
        private const float FocusLerpSpeed = 10f;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _camera = GetComponentInChildren<Camera>();
            if (_camera != null)
            {
                if (CameraTransform == null)
                    CameraTransform = _camera.transform;
                _defaultCamLocalPos = CameraTransform.localPosition;
                _defaultFov = RoomGraphicsSettings.TargetCameraFov > 1f ? RoomGraphicsSettings.TargetCameraFov : _camera.fieldOfView;
                MaxZoomFov = Mathf.Max(70f, _defaultFov + 10f);
                _targetFov = _defaultFov;
                _camera.fieldOfView = _defaultFov;
            }
            RoomGraphicsSettings.CameraFovChanged += OnGraphicsFovChanged;
        }

        private void OnDestroy()
        {
            RoomGraphicsSettings.CameraFovChanged -= OnGraphicsFovChanged;
        }

        private void OnGraphicsFovChanged(float newFov)
        {
            _defaultFov = Mathf.Clamp(newFov, 55f, 90f);
            MaxZoomFov = Mathf.Max(70f, _defaultFov + 10f);
            _targetFov = _defaultFov;
        }

        public void Enter3DTerminalFocus(Transform screenTransform)
        {
            if (screenTransform == null || CameraTransform == null)
                return;

            // Position the eye cleanly in front of the 3D CRT screen so the full phosphor display & bezel fill the view
            _focusWorldPos = screenTransform.position + screenTransform.forward * 0.56f + Vector3.up * 0.008f;
            _focusWorldRot = Quaternion.LookRotation((screenTransform.position - _focusWorldPos).normalized, Vector3.up);
            _in3DFocus = true;
            _returningFrom3DFocus = false;
            _focusEnteredFrame = Time.frameCount;
        }

        public void Exit3DTerminalFocus()
        {
            if (!_in3DFocus)
                return;
            _in3DFocus = false;
            _returningFrom3DFocus = true;
        }

        private void OnEnable()
        {
            ComputerRoomUiState.PanelStateChanged += HandlePanelStateChanged;
            SetCursorLock(!ComputerRoomUiState.IsPanelOpen);
        }

        private void OnDisable()
        {
            ComputerRoomUiState.PanelStateChanged -= HandlePanelStateChanged;
            SetCursorLock(false);
        }

        private void HandlePanelStateChanged(bool isPanelOpen)
        {
            SetCursorLock(!isPanelOpen);
        }

        public void SetCursorLock(bool locked)
        {
            _cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;

            // 3D Direct-Type Terminal Focus Mode: smooth camera lean-in, allow Esc / B / Y to step back,
            // and never steal F10 (F10 passes through as PF10!)
            if (ComputerRoomUiState.Is3DTerminalFocused)
            {
                if (_in3DFocus && CameraTransform != null)
                {
                    float t = 1f - Mathf.Exp(-FocusLerpSpeed * Time.unscaledDeltaTime);
                    CameraTransform.position = Vector3.Lerp(CameraTransform.position, _focusWorldPos, t);
                    CameraTransform.rotation = Quaternion.Slerp(CameraTransform.rotation, _focusWorldRot, t);
                    if (_camera != null)
                        _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, FocusTargetFov, t);
                }

                if (Time.frameCount > _focusEnteredFrame &&
                    ((kb != null && kb.escapeKey.wasPressedThisFrame) ||
                     (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame))))
                {
                    ComputerRoomUiState.RequestClosePanel();
                }
                return;
            }

            if (_returningFrom3DFocus && CameraTransform != null)
            {
                float t = 1f - Mathf.Exp(-FocusLerpSpeed * Time.unscaledDeltaTime);
                CameraTransform.localPosition = Vector3.Lerp(CameraTransform.localPosition, _defaultCamLocalPos, t);
                var targetLocalRot = Quaternion.Euler(_pitch, 0f, 0f);
                CameraTransform.localRotation = Quaternion.Slerp(CameraTransform.localRotation, targetLocalRot, t);
                if (_camera != null)
                    _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, _targetFov, t);

                if ((CameraTransform.localPosition - _defaultCamLocalPos).sqrMagnitude < 0.0001f)
                {
                    CameraTransform.localPosition = _defaultCamLocalPos;
                    CameraTransform.localRotation = targetLocalRot;
                    if (_camera != null) _camera.fieldOfView = _targetFov;
                    _returningFrom3DFocus = false;
                }
            }

            // Toggle Settings (F10 or Xbox Start)
            if ((kb != null && kb.f10Key.wasPressedThisFrame) ||
                (pad != null && pad.startButton.wasPressedThisFrame))
            {
                ComputerRoomUiState.RequestToggleSettings();
                return;
            }

            // Close open panel (Escape or Xbox B) / Confirm Exit dialog (Enter or Xbox A) / Gamepad Exit (Xbox X)
            if (ComputerRoomUiState.IsPanelOpen)
            {
                if ((kb != null && kb.escapeKey.wasPressedThisFrame) ||
                    (pad != null && pad.buttonEast.wasPressedThisFrame))
                {
                    ComputerRoomUiState.RequestClosePanel();
                }
                else if ((kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) ||
                         (pad != null && pad.buttonSouth.wasPressedThisFrame))
                {
                    ComputerRoomUiState.RequestConfirm();
                }
                else if (pad != null && pad.buttonWest.wasPressedThisFrame)
                {
                    ComputerRoomUiState.RequestGamepadExit();
                }
                return;
            }

            // Open Exit Confirmation prompt while roaming (F12 or Xbox View / Select)
            if ((kb != null && kb.f12Key.wasPressedThisFrame) ||
                (pad != null && pad.selectButton.wasPressedThisFrame))
            {
                ComputerRoomUiState.RequestExitPrompt();
                return;
            }

            // Toggle Lights-Out ("Night Shift") Data Center Mode while roaming (L key)
            if (kb != null && kb.lKey.wasPressedThisFrame)
                ComputerRoomUiState.RequestToggleLights();

            // Toggle Annotated Computer Room Floor Plan Map while roaming (M key)
            if (kb != null && kb.mKey.wasPressedThisFrame)
            {
                ComputerRoomUiState.RequestToggleMap();
                return;
            }

            // Cursor lock toggle with Escape / Left-Click away from the top HUD bar
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
                SetCursorLock(!_cursorLocked);
            else if (!_cursorLocked && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                var clickPos = mouse.position.ReadValue();
                // Do not re-lock when clicking buttons in the top HUD bar (e.g., Exit Computer Room)
                if (clickPos.y < Screen.height - 75f)
                    SetCursorLock(true);
            }

            HandleQuickStationTeleport(kb, pad);
            HandleZoom(mouse);
            HandleLook(mouse, pad);
            HandleMovement(kb, pad);
        }

        private void HandleZoom(Mouse mouse)
        {
            if (_camera == null)
                return;

            if (mouse != null)
            {
                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    // Normalize wheel notches across Windows (±120) and Linux (±1 / ±120)
                    float notches = Mathf.Abs(scrollY) >= 10f
                        ? Mathf.Clamp(scrollY / 120f, -2f, 2f)
                        : Mathf.Sign(scrollY);
                    _targetFov = Mathf.Clamp(_targetFov - notches * ZoomStepFov, MinZoomFov, MaxZoomFov);
                }

                // Middle-click resets zoom cleanly to default 1.0x FOV
                if (mouse.middleButton.wasPressedThisFrame)
                    _targetFov = _defaultFov;
            }

            if (Mathf.Abs(_camera.fieldOfView - _targetFov) > 0.01f)
                _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, _targetFov, 1f - Mathf.Exp(-ZoomSmoothSpeed * Time.unscaledDeltaTime));
        }

        private void HandleLook(Mouse mouse, Gamepad pad)
        {
            float yawDelta = 0f;
            float pitchDelta = 0f;
            float zoomSensitivityScale = (_camera != null && _defaultFov > 1f)
                ? Mathf.Clamp(_camera.fieldOfView / _defaultFov, 0.25f, 1.2f)
                : 1f;

            if (_cursorLocked && mouse != null)
            {
                var delta = mouse.delta.ReadValue();
                yawDelta += delta.x * MouseSensitivity * zoomSensitivityScale;
                pitchDelta -= delta.y * MouseSensitivity * zoomSensitivityScale;
            }

            if (pad != null)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.05f);
                var rightStick = pad.rightStick.ReadValue();
                if (rightStick.magnitude > GamepadDeadzone)
                {
                    yawDelta += rightStick.x * GamepadLookSensitivity * dt;
                    pitchDelta -= rightStick.y * GamepadLookSensitivity * dt;
                }
            }

            if (Mathf.Abs(yawDelta) > 0.0001f)
                transform.Rotate(Vector3.up, yawDelta, Space.World);

            if (CameraTransform != null && Mathf.Abs(pitchDelta) > 0.0001f)
            {
                _pitch = Mathf.Clamp(_pitch + pitchDelta, MinPitch, MaxPitch);
                CameraTransform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void HandleMovement(Keyboard kb, Gamepad pad)
        {
            Vector2 moveInput = Vector2.zero;

            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveInput.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveInput.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveInput.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveInput.x -= 1f;
            }

            if (pad != null)
            {
                var leftStick = pad.leftStick.ReadValue();
                if (leftStick.magnitude > GamepadDeadzone)
                    moveInput += leftStick;
            }

            if (moveInput.sqrMagnitude > 1f)
                moveInput.Normalize();

            bool sprint = (kb != null && kb.leftShiftKey.isPressed) ||
                          (pad != null && pad.leftStickButton.isPressed);
            float speed = sprint ? SprintSpeed : WalkSpeed;

            Vector3 targetHoriz = (transform.forward * moveInput.y + transform.right * moveInput.x) * speed;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float accelRate = moveInput.sqrMagnitude > 0.001f ? 18f : 20f;
            _smoothedHorizontalVel = Vector3.Lerp(_smoothedHorizontalVel, targetHoriz, 1f - Mathf.Exp(-accelRate * dt));
            if (_smoothedHorizontalVel.sqrMagnitude < 0.0004f && moveInput.sqrMagnitude < 0.001f)
                _smoothedHorizontalVel = Vector3.zero;

            Vector3 move = _smoothedHorizontalVel;
            if (_controller.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = -2f;
            _verticalVelocity += Gravity * dt;
            move.y = _verticalVelocity;

            _controller.Move(move * dt);
        }

        private void HandleQuickStationTeleport(Keyboard kb, Gamepad pad)
        {
            if (Stations == null || Stations.Count == 0)
                return;

            int index = -1;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) index = 0;
                else if (kb.digit2Key.wasPressedThisFrame) index = 1;
                else if (kb.digit3Key.wasPressedThisFrame) index = 2;
                else if (kb.digit4Key.wasPressedThisFrame) index = 3;
                else if (kb.digit5Key.wasPressedThisFrame) index = 4;
                else if (kb.digit6Key.wasPressedThisFrame) index = 5;
                else if (kb.digit7Key.wasPressedThisFrame) index = 6;
                else if (kb.digit8Key.wasPressedThisFrame) index = 7;
            }

            if (index < 0 && pad != null)
            {
                if (pad.dpad.up.wasPressedThisFrame) index = 0;
                else if (pad.dpad.right.wasPressedThisFrame) index = 2;
                else if (pad.dpad.down.wasPressedThisFrame) index = 3;
                else if (pad.dpad.left.wasPressedThisFrame) index = 4;
            }

            if (index >= 0 && index < Stations.Count)
                TeleportToStation(index);
        }

        public void TeleportToStation(int index)
        {
            if (index < 0 || index >= Stations.Count)
                return;

            var s = Stations[index];
            TeleportToWorld(s.Position, s.YawDegrees, s.PitchDegrees);
        }

        public void TeleportToWorld(Vector3 worldPos, float yawDegrees, float pitchDegrees = 0f)
        {
            _controller.enabled = false;
            transform.position = worldPos;
            transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            _pitch = Mathf.Clamp(pitchDegrees, MinPitch, MaxPitch);
            if (CameraTransform != null)
                CameraTransform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            _controller.enabled = true;
        }
    }
}
