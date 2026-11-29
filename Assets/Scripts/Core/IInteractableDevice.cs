using System;

namespace ComputerRoom.Core
{
    public interface IInteractableDevice
    {
        string DeviceId { get; }
        string DisplayName { get; }
        string StatusSummary { get; }
        void OnInteract();
        void SetHighlighted(bool highlighted);
    }

    /// <summary>
    /// Shared interaction / UI modal state between Player controller and UI panels.
    /// </summary>
    public static class ComputerRoomUiState
    {
        public static bool IsPanelOpen { get; private set; }
        public static event Action<bool> PanelStateChanged;
        public static event Action CloseRequested;
        public static event Action SettingsToggleRequested;
        public static event Action ConfirmRequested;
        public static event Action GamepadExitRequested;
        public static event Action ExitPromptRequested;

        public static void SetPanelOpen(bool open)
        {
            if (IsPanelOpen == open)
                return;
            IsPanelOpen = open;
            PanelStateChanged?.Invoke(open);
        }

        public static void RequestClosePanel() => CloseRequested?.Invoke();
        public static void RequestToggleSettings() => SettingsToggleRequested?.Invoke();
        public static void RequestConfirm() => ConfirmRequested?.Invoke();
        public static void RequestGamepadExit() => GamepadExitRequested?.Invoke();
        public static void RequestExitPrompt() => ExitPromptRequested?.Invoke();
    }
}
