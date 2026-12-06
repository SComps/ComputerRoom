using System;
using System.Collections.Generic;
using System.IO;
using ComputerRoom.Core;
using ComputerRoom.Devices;
using ComputerRoom.Player;
using j3270;
using UnityEngine;

namespace ComputerRoom.UI
{
    public partial class ComputerRoomUiController
    {
        private void DrawTerminal3279Body(Terminal3279Unit term)
        {
            var cfg = RoomDeviceManager.Instance?.Config;
            var session = term.BuiltInSession;
            bool isUserTerm = !term.IsMvsConsole;

            if (string.IsNullOrEmpty(_ftLocalPath))
            {
                string baseDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Transfers"));
                _ftLocalPath = Path.Combine(baseDir, "host_file.txt");
            }

            GUILayout.BeginHorizontal();
            if (!term.IsBuiltInConnected)
            {
                if (term.IsMvsConsole)
                {
                    GUI.enabled = !term.IsDisconnecting;
                    GUI.backgroundColor = new Color(0.22f, 0.72f, 0.35f);
                    string reconnectLabel = term.IsDisconnecting
                        ? "Disconnecting..."
                        : $"Reconnect j3270 ({term.ResolvedHerculesHost}:{term.ResolvedHerculesPort})";
                    if (GUILayout.Button(reconnectLabel, GUILayout.Width(270), GUILayout.Height(26)))
                        _ = ConnectJ3270Async(term);
                    GUI.backgroundColor = Color.white;
                    GUI.enabled = true;
                }
                else
                {
                    GUILayout.Label($"Unconnected User Terminal [{term.CuuAddress}] — Select or enter a TN3270 host below", _subHeaderStyle);
                }
            }
            else
            {
                GUI.backgroundColor = new Color(0.85f, 0.30f, 0.25f);
                if (GUILayout.Button("Disconnect", GUILayout.Width(95), GUILayout.Height(26)))
                {
                    term.DisconnectBuiltInJ3270();
                    if (isUserTerm)
                        PopulateTerminalConnectionInputs(term);
                    _actionFeedback = "Disconnected j3270 session.";
                }
                GUI.backgroundColor = Color.white;

                if (GUILayout.Button("Reconnect", GUILayout.Width(90), GUILayout.Height(26)))
                    _ = ConnectJ3270Async(term);

                string conCuu = string.IsNullOrWhiteSpace(term.CuuAddress) ? "0010" : term.CuuAddress.ToUpperInvariant().PadLeft(4, '0');
                string shortConCuu = conCuu.StartsWith("0") && conCuu.Length == 4 ? conCuu.Substring(1) : conCuu;
                if (term.IsMvsConsole && GUILayout.Button($"Vary {shortConCuu} Console", GUILayout.Width(140), GUILayout.Height(26)))
                    _ = VaryConsoleAndSendEnterAsync(term);
            }

            GUILayout.Space(6);
            GUILayout.Label("Model:", GUILayout.Width(44));
            DrawModelButton(term, "M2 24x80", 24, 80);
            DrawModelButton(term, "M3 32x80", 32, 80);
            DrawModelButton(term, "M4 43x80", 43, 80);
            DrawModelButton(term, "M5 27x132", 27, 132);

            if (cfg != null)
            {
                GUILayout.Space(6);
                GUILayout.Label("Style:", GUILayout.Width(38));
                DrawTerminalStyleButton(term, cfg, "3278");
                DrawTerminalStyleButton(term, cfg, "3279");
                DrawTerminalStyleButton(term, cfg, "3472");
            }

            if (isUserTerm && session != null)
            {
                GUILayout.Space(6);
                bool ftActive = session.FileTransfer != null && session.FileTransfer.IsTransferActive;
                if (ftActive)
                    GUI.backgroundColor = new Color(0.20f, 0.78f, 0.42f);
                else if (_showIndFilePanel)
                    GUI.backgroundColor = new Color(0.28f, 0.55f, 0.88f);

                if (GUILayout.Button(ftActive ? "IND$FILE (ACTIVE)" : "IND$FILE", GUILayout.Width(ftActive ? 132 : 84), GUILayout.Height(26)))
                    _showIndFilePanel = !_showIndFilePanel;
                GUI.backgroundColor = Color.white;

                if (term.IsBuiltInConnected)
                {
                    if (GUILayout.Button("Copy", GUILayout.Width(50), GUILayout.Height(26)))
                    {
                        GUIUtility.systemCopyBuffer = session.Screen.ExtractScreenText();
                        _actionFeedback = "Copied 3270 screen text to clipboard.";
                    }
                    if (GUILayout.Button("Paste", GUILayout.Width(52), GUILayout.Height(26)))
                    {
                        int n = session.Screen.PasteText(GUIUtility.systemCopyBuffer);
                        _actionFeedback = $"Pasted {n} character(s) into 3270 screen.";
                    }
                }
            }

            GUILayout.FlexibleSpace();
            if (cfg != null && !string.IsNullOrWhiteSpace(cfg.ExternalTerminalPath))
            {
                if (GUILayout.Button("External Term", GUILayout.Width(110), GUILayout.Height(26)))
                    _actionFeedback = term.LaunchOrFocusTerminal(cfg, false);
            }
            GUILayout.EndHorizontal();

            // Detect IND$FILE transfer completion: auto-hide drawer, clear Host DSN on successful PUT (prevents accidental overwrites), and toast!
            if (isUserTerm && session?.FileTransfer != null)
            {
                var ftDone = session.FileTransfer;
                if (!ReferenceEquals(_lastTrackedFt, ftDone))
                {
                    _lastTrackedFt = ftDone;
                    _lastHandledFtRevision = ftDone.CompletedTransferRevision;
                }
                else if (ftDone.CompletedTransferRevision != _lastHandledFtRevision)
                {
                    _lastHandledFtRevision = ftDone.CompletedTransferRevision;
                    if (ftDone.LastTransferSucceeded)
                    {
                        _showIndFilePanel = false;
                        GUI.FocusControl(null);
                        if (ftDone.LastTransferWasSend)
                            _ftHostDataset = "";
                        _actionFeedback = ftDone.StatusMessage;
                        ShowHudTransferToast(ftDone.StatusMessage, isError: false);
                    }
                    else
                    {
                        _actionFeedback = ftDone.StatusMessage;
                        ShowHudTransferToast(ftDone.StatusMessage, isError: true);
                    }
                }
            }

            if (isUserTerm && _showIndFilePanel && session != null)
            {
                DrawIndFileTransferDrawer(session);
            }

            GUILayout.Space(4);

            if (term.IsBuiltInConnected && term.BuiltInScreenTexture != null)
            {
                // Dynamically fill all available vertical space so the entire CRT and AID/PF key bar are never clipped
                var crtRect = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true), GUILayout.MinHeight(160f));
                GUI.DrawTexture(crtRect, term.BuiltInScreenTexture, ScaleMode.ScaleToFit);
                HandleCrtPointerClick(crtRect, term);

                GUILayout.Space(4);
                // 3270 AID Key Bar
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Enter", GUILayout.MinWidth(44))) session.SendEnter();
                if (GUILayout.Button("Clear", GUILayout.MinWidth(42))) session.SendClear();
                if (GUILayout.Button("Reset", GUILayout.MinWidth(42))) session.Screen.ResetKeyboardLock();
                if (isUserTerm)
                {
                    GUI.backgroundColor = session.Screen.InsertMode ? new Color(0.95f, 0.72f, 0.18f) : Color.white;
                    if (GUILayout.Button("Ins", GUILayout.MinWidth(32))) session.Screen.ToggleInsertMode();
                    GUI.backgroundColor = Color.white;
                }
                if (GUILayout.Button("Tab", GUILayout.MinWidth(32))) session.Screen.TabNext();
                if (isUserTerm && GUILayout.Button("ErEOF", GUILayout.MinWidth(44))) session.Screen.EraseEof();
                if (GUILayout.Button("PA1", GUILayout.MinWidth(32))) session.SendPa(1);
                if (GUILayout.Button("PA2", GUILayout.MinWidth(32))) session.SendPa(2);
                if (isUserTerm)
                {
                    if (GUILayout.Button("PA3", GUILayout.MinWidth(32))) session.SendPa(3);
                    if (GUILayout.Button("Attn", GUILayout.MinWidth(36))) session.SendAttn();
                    if (GUILayout.Button("SysRq", GUILayout.MinWidth(44))) session.SendSysReq();

                    GUI.backgroundColor = _showPf13To24 ? new Color(0.32f, 0.62f, 0.95f) : Color.white;
                    if (GUILayout.Button(_showPf13To24 ? "PF1-12" : "PF13-24", GUILayout.MinWidth(58)))
                        _showPf13To24 = !_showPf13To24;
                    GUI.backgroundColor = Color.white;
                }

                int pfBase = (isUserTerm && _showPf13To24) ? 13 : 1;
                for (int i = 0; i < 12; i++)
                {
                    int pf = pfBase + i;
                    if (GUILayout.Button($"PF{pf}", GUILayout.MinWidth(32)))
                        session.SendPf(pf);
                }
                GUILayout.EndHorizontal();

                string ftBanner = (isUserTerm && session.FileTransfer != null && session.FileTransfer.StatusMessage != "Idle")
                    ? $"  •  IND$FILE: {session.FileTransfer.StatusMessage}"
                    : "";
                GUILayout.Label($"IBM 3279 / 3179G (GDDM PSS + GOCA Vector + IND$FILE) — Click screen to place cursor, F1-F12 (Shift=PF13-24), Right Ctrl/Enter.{ftBanner}");
            }
            else if (isUserTerm)
            {
                DrawUnconnectedUserTerminalSetup(term, cfg, session);
            }
            else
            {
                GUILayout.TextArea(
                    "  j3270 — IBM 3279 / 3179G COLOR GRAPHICS DISPLAY STATION\n" +
                    "  =======================================================\n" +
                    $"  Device CUU     : {term.CuuAddress}\n" +
                    $"  Hercules Host  : {term.ResolvedHerculesHost}\n" +
                    $"  Hercules Port  : {term.ResolvedHerculesPort} (discovered via Hercules cnslport / devlist)\n" +
                    $"  Status         : {(session != null ? session.StatusMessage : "Connecting...")}\n\n" +
                    "  Waiting for j3270 TN3270 connection to Hercules...",
                    _monoStyle, GUILayout.Height(310));
            }
        }

        private void PopulateTerminalConnectionInputs(Terminal3279Unit term)
        {
            if (term == null) return;
            term.ApplySavedLastConnection(RoomDeviceManager.Instance?.Config);
            _termHostInput = term.ActiveTargetHost ?? "";
            _termPortInput = (term.ActiveTargetPort > 0 ? term.ActiveTargetPort : 3270).ToString();
            _termLuInput = term.ActiveTargetLu ?? "";
            _termConnDropdownOpen = false;
        }

        private bool TryBuildConnectionSpecFromInputs(out TerminalConnectionSpec spec, out string error)
        {
            spec = default;
            error = null;

            string hostField = (_termHostInput ?? "").Trim();
            string portField = (_termPortInput ?? "").Trim();
            string luField = (_termLuInput ?? "").Trim();

            int fallbackPort = 3270;
            if (!string.IsNullOrEmpty(portField))
            {
                if (!int.TryParse(portField, out fallbackPort) || fallbackPort < 1 || fallbackPort > 65535)
                {
                    error = $"Invalid port '{portField}' (must be 1-65535).";
                    return false;
                }
            }

            // Support typing full "[lu@]hostname[:port]" directly into the Host box
            if (hostField.Contains("@") || hostField.Contains(":"))
            {
                if (!TerminalConnectionSpec.TryParse(hostField, out spec, out error, fallbackPort))
                    return false;
                if (string.IsNullOrWhiteSpace(spec.LuName) && !string.IsNullOrEmpty(luField))
                    spec.LuName = luField;
                return true;
            }

            if (string.IsNullOrEmpty(hostField))
            {
                error = "Host name is required.";
                return false;
            }

            spec = new TerminalConnectionSpec
            {
                Host = hostField,
                Port = fallbackPort,
                LuName = luField
            };
            return true;
        }

        private void DrawUnconnectedUserTerminalSetup(Terminal3279Unit term, RoomConfig cfg, J3270Session session)
        {
            var savedList = cfg != null && cfg.SavedTerminalConnections != null
                ? cfg.SavedTerminalConnections
                : new List<string>();
            bool isAdminLocked = cfg != null && cfg.LockSavedTerminalConnections;

            bool previewValid = TryBuildConnectionSpecFromInputs(out var previewSpec, out string previewErr);
            string canonicalPreview = previewValid ? previewSpec.FormatCanonical() : "(invalid connection target)";

            GUILayout.BeginVertical(_hudBadgeStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("TN3270 Connection Setup", _subHeaderStyle);
            if (isAdminLocked)
            {
                GUILayout.FlexibleSpace();
                GUI.contentColor = new Color(1.0f, 0.80f, 0.32f);
                GUILayout.Label("[Saved List Locked by Administrator — F10 Settings]");
                GUI.contentColor = Color.white;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4);

            // Row 1: Saved Connections Dropdown
            GUILayout.BeginHorizontal();
            GUILayout.Label("Saved List:", GUILayout.Width(82));
            string dropdownLabel = $"{(savedList.Count > 0 ? canonicalPreview : "No saved connections")}   {(_termConnDropdownOpen ? "▲" : "▼")}";
            if (GUILayout.Button(dropdownLabel, GUILayout.Height(24), GUILayout.ExpandWidth(true)))
                _termConnDropdownOpen = !_termConnDropdownOpen;

            bool existsInSaved = previewValid && savedList.Exists(s => string.Equals(s, canonicalPreview, StringComparison.OrdinalIgnoreCase));
            GUI.enabled = !isAdminLocked && existsInSaved && cfg != null;
            if (GUILayout.Button("Remove", GUILayout.Width(72), GUILayout.Height(24)))
            {
                if (cfg.RemoveSavedConnection(canonicalPreview))
                {
                    RoomConfigService.Save(cfg);
                    _actionFeedback = $"Removed '{canonicalPreview}' from saved connections.";
                }
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            // Expandable Dropdown List of saved lu@hostname:port / hostname:port entries
            if (_termConnDropdownOpen)
            {
                GUILayout.Space(2);
                GUILayout.BeginVertical(GUI.skin.box);
                if (savedList.Count == 0)
                {
                    GUILayout.Label("  (No saved hosts yet — enter Host, Port, and optional LU below and click Save or Connect.)");
                }
                else
                {
                    float listHeight = Mathf.Min(140f, savedList.Count * 26f + 8f);
                    _termConnDropdownScroll = GUILayout.BeginScrollView(_termConnDropdownScroll, GUILayout.Height(listHeight));
                    for (int i = 0; i < savedList.Count; i++)
                    {
                        string entry = savedList[i];
                        bool isCurrent = previewValid && string.Equals(entry, canonicalPreview, StringComparison.OrdinalIgnoreCase);
                        GUI.backgroundColor = isCurrent ? new Color(0.28f, 0.58f, 0.92f) : Color.white;
                        if (GUILayout.Button(entry, GUILayout.Height(24)))
                        {
                            if (TerminalConnectionSpec.TryParse(entry, out var parsed, out _))
                            {
                                _termHostInput = parsed.Host;
                                _termPortInput = parsed.Port.ToString();
                                _termLuInput = parsed.LuName ?? "";
                            }
                            else
                            {
                                _termHostInput = entry;
                                _termPortInput = "3270";
                                _termLuInput = "";
                            }
                            _termConnDropdownOpen = false;
                            _actionFeedback = $"Selected saved connection: {entry}";
                        }
                        GUI.backgroundColor = Color.white;
                    }
                    GUILayout.EndScrollView();
                }
                GUILayout.EndVertical();
            }

            GUILayout.Space(6);

            // Row 2: Direct entry for Host (also accepts lu@host:port), Port, and optional LU
            GUILayout.BeginHorizontal();
            GUILayout.Label("Host:", GUILayout.Width(40));
            _termHostInput = GUILayout.TextField(_termHostInput ?? "", GUILayout.ExpandWidth(true));

            GUILayout.Space(8);
            GUILayout.Label("Port:", GUILayout.Width(36));
            _termPortInput = GUILayout.TextField(_termPortInput ?? "3270", GUILayout.Width(64));

            GUILayout.Space(8);
            GUILayout.Label("LU (optional):", GUILayout.Width(86));
            _termLuInput = GUILayout.TextField(_termLuInput ?? "", GUILayout.Width(130));
            GUILayout.EndHorizontal();

            GUILayout.Space(4);

            // Row 3: Canonical format preview + Save / Connect actions
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Target: {canonicalPreview}", GUILayout.ExpandWidth(true));
            if (!isAdminLocked)
            {
                _termAutoSaveConnection = GUILayout.Toggle(_termAutoSaveConnection, " Save on Connect", GUILayout.Width(130));

                if (GUILayout.Button("Save to List", GUILayout.Width(96), GUILayout.Height(28)))
                {
                    if (!TryBuildConnectionSpecFromInputs(out var spec, out string err))
                    {
                        _actionFeedback = err;
                    }
                    else if (cfg != null)
                    {
                        string canonical = spec.FormatCanonical();
                        _termHostInput = spec.Host;
                        _termPortInput = spec.Port.ToString();
                        _termLuInput = spec.LuName ?? "";
                        cfg.AddOrUpdateSavedConnection(canonical);
                        RoomConfigService.Save(cfg);
                        _actionFeedback = $"Saved connection: {canonical}";
                    }
                }
            }

            GUI.backgroundColor = new Color(0.22f, 0.72f, 0.35f);
            if (GUILayout.Button("Connect", GUILayout.Width(100), GUILayout.Height(28)))
            {
                if (!TryBuildConnectionSpecFromInputs(out var spec, out string err))
                {
                    _actionFeedback = err;
                }
                else
                {
                    string canonical = spec.FormatCanonical();
                    _termHostInput = spec.Host;
                    _termPortInput = spec.Port.ToString();
                    _termLuInput = spec.LuName ?? "";
                    _termConnDropdownOpen = false;

                    term.SetCustomConnectionTarget(spec.Host, spec.Port, spec.LuName);
                    if (cfg != null)
                    {
                        if (!isAdminLocked && _termAutoSaveConnection)
                            cfg.AddOrUpdateSavedConnection(canonical);
                        cfg.SetTerminalLastConnection(term.CuuAddress, canonical);
                        RoomConfigService.Save(cfg);
                    }
                    _ = ConnectJ3270Async(term);
                }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Label("Tip: You may enter Host / Port / optional LU separately, or paste lu@hostname:port (or hostname:port) into Host.");
            GUILayout.EndVertical();

            GUILayout.Space(6);
            string statusLine = session != null && !string.IsNullOrWhiteSpace(session.StatusMessage)
                ? session.StatusMessage
                : "Unconnected";
            GUILayout.TextArea(
                "  j3270 — IBM 3279 / 3179G COLOR GRAPHICS DISPLAY STATION (UNCONNECTED)\n" +
                "  =====================================================================\n" +
                $"  Device CUU     : {term.CuuAddress}\n" +
                $"  Target         : {canonicalPreview}\n" +
                $"  Status         : {statusLine}\n\n" +
                "  Choose a saved host from the dropdown above or type a new Host, Port,\n" +
                "  and optional LU name, then click Connect.",
                _monoStyle, GUILayout.ExpandHeight(true));
        }

        private void DrawTerminalStyleButton(Terminal3279Unit term, RoomConfig cfg, string styleKey)
        {
            bool active = string.Equals(term.VisualStyle, styleKey, StringComparison.OrdinalIgnoreCase);
            GUI.backgroundColor = active ? new Color(0.24f, 0.62f, 0.90f) : Color.white;
            if (GUILayout.Button(styleKey, GUILayout.Width(42), GUILayout.Height(24)) && !active)
            {
                term.ApplyVisualStyle(styleKey);
                cfg.SetTerminalVisualStyle(term.CuuAddress, styleKey);
                RoomConfigService.Save(cfg);
                _actionFeedback = $"Switched terminal {term.CuuAddress} appearance to IBM {styleKey} (saved).";
            }
            GUI.backgroundColor = Color.white;
        }

        private void DrawModelButton(Terminal3279Unit term, string label, int altRows, int altCols)
        {
            var s = term.BuiltInSession;
            var cfg = RoomDeviceManager.Instance?.Config;
            bool selected;
            if (s != null)
            {
                selected = s.Screen.AlternateRows == altRows && s.Screen.AlternateCols == altCols;
            }
            else if (cfg != null && cfg.TryGetSavedTerminalModel(term.CuuAddress, out int savedR, out int savedC))
            {
                selected = savedR == altRows && savedC == altCols;
            }
            else
            {
                var mgr = RoomDeviceManager.Instance;
                var activeOs = MainframeOsProfiles.Parse(cfg?.MainframeOs).Os;
                bool zosConsoleDefault = term.IsMvsConsole && (activeOs == MainframeOsType.Zos || (mgr != null && mgr.IsModernZMode));
                selected = zosConsoleDefault ? (altRows == 43 && altCols == 80) : (altRows == 24 && altCols == 80);
            }

            if (selected)
                GUI.backgroundColor = new Color(0.28f, 0.58f, 0.92f);
            if (GUILayout.Button(label, GUILayout.Width(68), GUILayout.Height(26)))
            {
                s?.SetTerminalModel(altRows, altCols);
                if (cfg != null)
                {
                    cfg.SetSavedTerminalModel(term.CuuAddress, altRows, altCols);
                    RoomConfigService.Save(cfg);
                }
                if (term.IsBuiltInConnected)
                    _ = ConnectJ3270Async(term);
            }
            GUI.backgroundColor = Color.white;
        }

        private object _lastTrackedFt;
        private int _lastHandledFtRevision;

        private void DrawIndFileTransferDrawer(J3270Session session)
        {
            var ft = session.FileTransfer;
            GUILayout.Space(3);

            // Tint drawer border/background subtly by direction: Warm Amber = Send (PUT), Cool Blue = Receive (GET)
            var prevBg = GUI.backgroundColor;
            GUI.backgroundColor = _ftIsSend
                ? new Color(1.00f, 0.78f, 0.48f)
                : new Color(0.55f, 0.82f, 1.00f);
            GUILayout.BeginVertical(_hudBadgeStyle);
            GUI.backgroundColor = prevBg;

            // Direction Banner (unmistakable visual distinction between Send PUT and Receive GET)
            GUILayout.BeginHorizontal();
            GUI.contentColor = _ftIsSend ? new Color(1.00f, 0.78f, 0.36f) : new Color(0.48f, 0.85f, 1.00f);
            GUILayout.Label(_ftIsSend
                ? "▲  SEND TO HOST (PUT)   —   PC Local File  →  Mainframe Host Dataset"
                : "▼  RECEIVE FROM HOST (GET)   —   Mainframe Host Dataset  →  PC Local File",
                _subHeaderStyle);
            GUI.contentColor = Color.white;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Hide", GUILayout.Width(48), GUILayout.Height(20)))
            {
                _showIndFilePanel = false;
                GUI.FocusControl(null);
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                return;
            }
            GUILayout.EndHorizontal();

            // Row 1: Direction toggle, Host OS, Transfer Mode, Exist Action, Start/Cancel
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = !_ftIsSend ? new Color(0.22f, 0.60f, 0.96f) : new Color(0.55f, 0.55f, 0.58f);
            if (GUILayout.Button("▼ Receive (GET)", GUILayout.Width(114))) _ftIsSend = false;
            GUI.backgroundColor = _ftIsSend ? new Color(0.92f, 0.54f, 0.16f) : new Color(0.55f, 0.55f, 0.58f);
            if (GUILayout.Button("▲ Send (PUT)", GUILayout.Width(104))) _ftIsSend = true;
            GUI.backgroundColor = Color.white;

            GUILayout.Space(8);
            string[] hosts = { "TSO", "CMS", "CICS" };
            for (int i = 0; i < hosts.Length; i++)
            {
                GUI.backgroundColor = _ftHostSystemIdx == i ? new Color(0.28f, 0.58f, 0.92f) : Color.white;
                if (GUILayout.Button(hosts[i], GUILayout.Width(44))) _ftHostSystemIdx = i;
            }
            GUI.backgroundColor = Color.white;

            GUILayout.Space(8);
            GUI.backgroundColor = !_ftIsBinary ? new Color(0.25f, 0.72f, 0.45f) : Color.white;
            if (GUILayout.Button("ASCII+CRLF", GUILayout.Width(84))) _ftIsBinary = false;
            GUI.backgroundColor = _ftIsBinary ? new Color(0.25f, 0.72f, 0.45f) : Color.white;
            if (GUILayout.Button("Binary", GUILayout.Width(58))) _ftIsBinary = true;
            GUI.backgroundColor = Color.white;

            GUILayout.Space(8);
            _ftIsAppend = GUILayout.Toggle(_ftIsAppend, "Append", GUILayout.Width(66));

            GUILayout.FlexibleSpace();
            if (ft != null && ft.IsTransferActive)
            {
                GUI.backgroundColor = new Color(0.90f, 0.28f, 0.25f);
                if (GUILayout.Button("Cancel Transfer", GUILayout.Width(124), GUILayout.Height(24)))
                {
                    ft.Cancel();
                    _actionFeedback = "Cancelling IND$FILE transfer...";
                }
                GUI.backgroundColor = Color.white;
            }
            else
            {
                GUI.backgroundColor = _ftIsSend ? new Color(0.92f, 0.54f, 0.16f) : new Color(0.22f, 0.62f, 0.95f);
                if (GUILayout.Button(_ftIsSend ? "▲ Upload to Host" : "▼ Download to PC", GUILayout.Width(138), GUILayout.Height(24)))
                {
                    GUI.FocusControl(null);
                    var ftCfg = new FTConfig
                    {
                        HostFilename = _ftHostDataset ?? "",
                        LocalFilename = _ftLocalPath ?? "",
                        Direction = _ftIsSend ? FTConfig.TransferDirection.Send : FTConfig.TransferDirection.Receive,
                        HostType = _ftHostSystemIdx == 1 ? FTConfig.HostSystem.Cms : _ftHostSystemIdx == 2 ? FTConfig.HostSystem.Cics : FTConfig.HostSystem.Tso,
                        Mode = _ftIsBinary ? FTConfig.TransferMode.Binary : FTConfig.TransferMode.Ascii,
                        CrHandling = _ftIsBinary ? FTConfig.CrAction.Keep : FTConfig.CrAction.Remove,
                        Exists = _ftIsAppend ? FTConfig.ExistAction.Append : FTConfig.ExistAction.Replace
                    };
                    if (_ftIsSend && !string.IsNullOrWhiteSpace(_ftExtraOptions))
                        ftCfg.ParseOptions(_ftExtraOptions);

                    string err = ft?.StartTransfer(ftCfg);
                    _actionFeedback = err ?? $"IND$FILE started ({ft?.StatusMessage})";
                }
                GUI.backgroundColor = Color.white;
            }
            GUILayout.EndHorizontal();

            // Row 2: Source -> Destination order matches direction!
            // Send (PUT):    Local Source File  ->  Host Dest DSN
            // Receive (GET): Host Source DSN    ->  Save Local As
            GUILayout.BeginHorizontal();
            if (_ftIsSend)
            {
                GUILayout.Label("From PC File:", GUILayout.Width(86));
                GUI.SetNextControlName("FtLocalField");
                _ftLocalPath = GUILayout.TextField(_ftLocalPath ?? "", GUILayout.ExpandWidth(true));
                DrawIndFileBrowseButton(isSend: true);

                GUILayout.Space(8);
                GUILayout.Label("→ Host DSN:", GUILayout.Width(78));
                GUI.SetNextControlName("FtHostField");
                _ftHostDataset = GUILayout.TextField(_ftHostDataset ?? "", GUILayout.Width(240));
            }
            else
            {
                GUILayout.Label("From Host DSN:", GUILayout.Width(96));
                GUI.SetNextControlName("FtHostField");
                _ftHostDataset = GUILayout.TextField(_ftHostDataset ?? "", GUILayout.Width(240));

                GUILayout.Space(8);
                GUILayout.Label("→ Save PC File:", GUILayout.Width(96));
                GUI.SetNextControlName("FtLocalField");
                _ftLocalPath = GUILayout.TextField(_ftLocalPath ?? "", GUILayout.ExpandWidth(true));
                DrawIndFileBrowseButton(isSend: false);
            }
            GUILayout.EndHorizontal();

            // Row 3: Upload DCB/SPACE options (only when Send PUT is selected) + live status
            GUILayout.BeginHorizontal();
            if (_ftIsSend)
            {
                GUILayout.Label("PUT Opts:", GUILayout.Width(68));
                GUI.SetNextControlName("FtOptsField");
                _ftExtraOptions = GUILayout.TextField(_ftExtraOptions ?? "", GUILayout.Width(350));
                GUILayout.Space(8);
            }
            GUILayout.Label($"Transfer Status: {(ft != null ? ft.StatusMessage : "Idle")}");
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
        }

        private void DrawIndFileBrowseButton(bool isSend)
        {
            if (GUILayout.Button("Browse...", GUILayout.Width(72)))
            {
                GUI.FocusControl(null);
                string defaultDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Transfers"));
                string startDir = defaultDir;
                string defaultName = "host_file.txt";
                try
                {
                    if (!string.IsNullOrWhiteSpace(_ftLocalPath))
                    {
                        string d = Path.GetDirectoryName(_ftLocalPath);
                        if (!string.IsNullOrEmpty(d) && Directory.Exists(d))
                            startDir = d;
                        string fn = Path.GetFileName(_ftLocalPath);
                        if (!string.IsNullOrWhiteSpace(fn))
                            defaultName = fn;
                    }
                    if (!Directory.Exists(startDir))
                        Directory.CreateDirectory(startDir);
                }
                catch { }

                string picked = isSend
                    ? NativeFileBrowser.PickFile("Select Local File to Send (IND$FILE PUT)", startDir)
                    : NativeFileBrowser.SaveFile("Save Received File As (IND$FILE GET)", startDir, defaultName);

                if (!string.IsNullOrWhiteSpace(picked))
                {
                    _ftLocalPath = picked;
                    _actionFeedback = isSend
                        ? $"Selected file to send: {Path.GetFileName(picked)}"
                        : $"Will save received file to: {picked}";
                }
            }
        }

        private static void HandleCrtPointerClick(Rect crtRect, Terminal3279Unit term)
        {
            var e = Event.current;
            if (e == null || e.type != EventType.MouseDown || !crtRect.Contains(e.mousePosition))
                return;

            GUI.FocusControl(null);
            var tex = term.BuiltInScreenTexture;
            var session = term.BuiltInSession;
            if (tex == null || session == null || tex.width <= 0 || tex.height <= 0)
                return;

            // Compute actual ScaleToFit inner rectangle inside crtRect
            float texAspect = (float)tex.width / tex.height;
            float rectAspect = crtRect.width / Mathf.Max(1f, crtRect.height);
            Rect fitted;
            if (rectAspect > texAspect)
            {
                float w = crtRect.height * texAspect;
                fitted = new Rect(crtRect.x + (crtRect.width - w) * 0.5f, crtRect.y, w, crtRect.height);
            }
            else
            {
                float h = crtRect.width / texAspect;
                fitted = new Rect(crtRect.x, crtRect.y + (crtRect.height - h) * 0.5f, crtRect.width, h);
            }

            if (!fitted.Contains(e.mousePosition))
                return;

            int rows = session.Screen.Rows;
            float activeHeightFraction = (float)rows / (rows + 1); // exclude OIA status row at bottom
            float relX = (e.mousePosition.x - fitted.x) / Mathf.Max(1f, fitted.width);
            float relYTotal = (e.mousePosition.y - fitted.y) / Mathf.Max(1f, fitted.height);
            if (relYTotal >= activeHeightFraction)
                return;

            float normY = relYTotal / activeHeightFraction;
            int btn = e.button == 1 ? 2 : 1;
            session.HandleScreenPointerClick(relX, normY, btn, transmitGraphicPick: true, shift: e.shift, ctrl: e.control);
            e.Use();
        }

        private async System.Threading.Tasks.Task ConnectJ3270Async(Terminal3279Unit term)
        {
            _actionFeedback = $"Connecting built-in j3270 to {term.FormatActiveConnectionSpec()}...";
            _actionFeedback = await term.ConnectBuiltInJ3270Async();
        }

        private static void HandleJ3270KeyboardInput(Terminal3279Unit term)
        {
            var e = Event.current;
            if (e == null || e.type != EventType.KeyDown || term.BuiltInSession == null)
                return;

            // Keep IMGUI button focus clear so Tab, Space, Enter, and Arrows always go to the 3270 screen
            GUI.FocusControl(null);

            var session = term.BuiltInSession;
            int pfShiftOffset = e.shift ? 12 : 0;

            // 3270 Alt+ special function bindings (work identically in 3D Focus and 2D Window)
            if (e.alt && !e.control)
            {
                switch (e.keyCode)
                {
                    case KeyCode.C:
                        term.PlayKeyClick();
                        session.SendClear();
                        e.Use();
                        return;
                    case KeyCode.Alpha1:
                    case KeyCode.Keypad1:
                        term.PlayKeyClick();
                        session.SendPa(1);
                        e.Use();
                        return;
                    case KeyCode.Alpha2:
                    case KeyCode.Keypad2:
                        term.PlayKeyClick();
                        session.SendPa(2);
                        e.Use();
                        return;
                    case KeyCode.Alpha3:
                    case KeyCode.Keypad3:
                        term.PlayKeyClick();
                        session.SendPa(3);
                        e.Use();
                        return;
                    case KeyCode.R:
                        term.PlayKeyClick();
                        session.Screen.ResetKeyboardLock();
                        e.Use();
                        return;
                    case KeyCode.S:
                        term.PlayKeyClick();
                        session.SendSysReq();
                        e.Use();
                        return;
                    case KeyCode.A:
                        term.PlayKeyClick();
                        session.SendAttn();
                        e.Use();
                        return;
                    case KeyCode.E:
                        term.PlayKeyClick();
                        session.Screen.EraseEof();
                        e.Use();
                        return;
                    case KeyCode.I:
                        term.PlayKeyClick();
                        session.Screen.EraseInput();
                        e.Use();
                        return;
                }
            }

            switch (e.keyCode)
            {
                case KeyCode.Pause:
                case KeyCode.Break:
                    term.PlayKeyClick();
                    session.SendClear();
                    e.Use();
                    return;
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                case KeyCode.RightControl:
                    term.PlayKeyClick();
                    session.SendEnter();
                    e.Use();
                    return;
                case KeyCode.Tab:
                    term.PlayKeyClick();
                    if (e.shift) session.Screen.BackTab();
                    else session.Screen.TabNext();
                    e.Use();
                    return;
                case KeyCode.Home:
                    term.PlayKeyClick();
                    session.Screen.Home();
                    e.Use();
                    return;
                case KeyCode.End:
                    term.PlayKeyClick();
                    session.Screen.EraseEof();
                    e.Use();
                    return;
                case KeyCode.Insert:
                    term.PlayKeyClick();
                    session.Screen.ToggleInsertMode();
                    e.Use();
                    return;
                case KeyCode.Delete:
                    term.PlayKeyClick();
                    session.Screen.DeleteChar();
                    e.Use();
                    return;
                case KeyCode.Backspace:
                    term.PlayKeyClick();
                    session.Screen.Backspace();
                    e.Use();
                    return;
                case KeyCode.PageUp:
                    term.PlayKeyClick();
                    session.SendPf(7);
                    e.Use();
                    return;
                case KeyCode.PageDown:
                    term.PlayKeyClick();
                    session.SendPf(8);
                    e.Use();
                    return;
                case KeyCode.UpArrow:
                    session.Screen.MoveCursor(-1, 0);
                    e.Use();
                    return;
                case KeyCode.DownArrow:
                    session.Screen.MoveCursor(1, 0);
                    e.Use();
                    return;
                case KeyCode.LeftArrow:
                    session.Screen.MoveCursor(0, -1);
                    e.Use();
                    return;
                case KeyCode.RightArrow:
                    session.Screen.MoveCursor(0, 1);
                    e.Use();
                    return;
                case KeyCode.F1: term.PlayKeyClick(); session.SendPf(1 + pfShiftOffset); e.Use(); return;
                case KeyCode.F2: term.PlayKeyClick(); session.SendPf(2 + pfShiftOffset); e.Use(); return;
                case KeyCode.F3: term.PlayKeyClick(); session.SendPf(3 + pfShiftOffset); e.Use(); return;
                case KeyCode.F4: term.PlayKeyClick(); session.SendPf(4 + pfShiftOffset); e.Use(); return;
                case KeyCode.F5: term.PlayKeyClick(); session.SendPf(5 + pfShiftOffset); e.Use(); return;
                case KeyCode.F6: term.PlayKeyClick(); session.SendPf(6 + pfShiftOffset); e.Use(); return;
                case KeyCode.F7: term.PlayKeyClick(); session.SendPf(7 + pfShiftOffset); e.Use(); return;
                case KeyCode.F8: term.PlayKeyClick(); session.SendPf(8 + pfShiftOffset); e.Use(); return;
                case KeyCode.F9: term.PlayKeyClick(); session.SendPf(9 + pfShiftOffset); e.Use(); return;
                case KeyCode.F10: term.PlayKeyClick(); session.SendPf(10 + pfShiftOffset); e.Use(); return;
                case KeyCode.F11: term.PlayKeyClick(); session.SendPf(11 + pfShiftOffset); e.Use(); return;
                case KeyCode.F12: term.PlayKeyClick(); session.SendPf(12 + pfShiftOffset); e.Use(); return;
            }

            // Unity IMGUI emits a second KeyDown with keyCode == None and character == '\t'/'\r'/'\n'/'\b'.
            // Consume these control characters so IMGUI never uses '\t' to cycle focus onto GUI buttons.
            if (e.character == '\t' || e.character == '\r' || e.character == '\n' || e.character == '\b')
            {
                e.Use();
                return;
            }

            if (!e.alt && !e.control && e.character >= 0x20 && e.character <= 0x7E)
            {
                term.PlayKeyClick();
                session.Screen.TypeAsciiChar(e.character);
                e.Use();
            }
        }

    }
}
