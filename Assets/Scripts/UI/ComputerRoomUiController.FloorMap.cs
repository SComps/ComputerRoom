using System;
using ComputerRoom.Core;
using ComputerRoom.Devices;
using ComputerRoom.Player;
using UnityEngine;

namespace ComputerRoom.UI
{
    public partial class ComputerRoomUiController
    {
        private GUIStyle _mapLabelStyle;
        private GUIStyle _mapSmallLabelStyle;
        private GUIStyle _mapCompassStyle;
        private string _mapHoverInfo = "";

        // Interactive Floor Plan Editor state
        private bool _mapEditMode;
        private bool _mapConfirmReset;
        private Vector2 _mapPropsScroll;

        private enum MapSelectionKind { None, Device, BuiltInProp, WallProp, CustomProp }
        private MapSelectionKind _mapSelKind = MapSelectionKind.None;
        private string _mapSelKey = "";        // DEV:..., PROP:..., or custom PlacementId
        private string _mapSelLabel = "";
        private string _mapSelPropObjName = "";
        private BuiltInRoomPropInfo _mapSelWallPropInfo;
        private float _mapSelWidth = 1.0f;
        private float _mapSelDepth = 0.85f;
        private GameObject _mapSelGo;
        private bool _mapDragging;
        private float _mapDragOffsetX;
        private float _mapDragOffsetZ;
        private bool _mapSelOverlapping;
        private float _mapGridSnapMeters = 0.25f;
        private string _mapOverlapNotice = "";
        private float _mapOverlapNoticeUntil = -1f;

        private void ToggleFloorMap()
        {
            // Never steal M while typing in a terminal, console, or settings
            if (_activeDevice != null || _focused3DTerminal != null || _focused3DConsole != null || _showSettings || _showFirstRunWizard)
                return;

            if (_showFloorMap)
            {
                CloseAllPanels();
                return;
            }

            _showFloorMap = true;
            _mapHoverInfo = "";
            _mapDragging = false;
            _mapConfirmReset = false;
            _panelOpenedAt = Time.unscaledTime;
            ComputerRoomUiState.SetPanelOpen(true);
        }

        private void ClearMapSelection()
        {
            _mapSelKind = MapSelectionKind.None;
            _mapSelKey = "";
            _mapSelLabel = "";
            _mapSelPropObjName = "";
            _mapSelGo = null;
            _mapDragging = false;
        }

        private void EnsureMapStyles()
        {
            if (_mapLabelStyle != null)
                return;

            _mapLabelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = 11,
                clipping = TextClipping.Overflow,
                wordWrap = false,
                padding = new RectOffset(0, 0, 0, 0)
            };
            _mapLabelStyle.normal.textColor = Color.white;

            _mapSmallLabelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 10,
                clipping = TextClipping.Overflow,
                wordWrap = false,
                padding = new RectOffset(0, 0, 0, 0)
            };
            _mapSmallLabelStyle.normal.textColor = new Color(0.75f, 0.86f, 0.98f);

            _mapCompassStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = 12
            };
            _mapCompassStyle.normal.textColor = new Color(0.55f, 0.80f, 1.0f);
        }

        private void DrawFloorPlanMapWindow()
        {
            EnsureMapStyles();

            var mgr = RoomDeviceManager.Instance;
            var ev = Event.current;

            // Press M again (after the frame it opened) to close the floor plan
            if (ev != null && ev.type == EventType.KeyDown && ev.keyCode == KeyCode.M && (Time.unscaledTime - _panelOpenedAt) > 0.12f)
            {
                ev.Use();
                _mapEditMode = false;
                ClearMapSelection();
                CloseAllPanels();
                return;
            }

            // In Edit Mode, press R to rotate selected item 90°, Arrow keys to nudge, Delete to remove/hide
            if (_mapEditMode && ev != null && ev.type == EventType.KeyDown && mgr != null && _mapSelKind != MapSelectionKind.None)
            {
                if (ev.keyCode == KeyCode.R)
                {
                    RotateSelectedMapItem(mgr);
                    ev.Use();
                }
                else if (_mapSelKind != MapSelectionKind.WallProp && _mapSelGo != null &&
                         (ev.keyCode == KeyCode.LeftArrow || ev.keyCode == KeyCode.RightArrow ||
                          ev.keyCode == KeyCode.UpArrow || ev.keyCode == KeyCode.DownArrow))
                {
                    float step = ev.shift ? 0.05f : _mapGridSnapMeters;
                    float dx = ev.keyCode == KeyCode.RightArrow ? step : (ev.keyCode == KeyCode.LeftArrow ? -step : 0f);
                    float dz = ev.keyCode == KeyCode.UpArrow ? step : (ev.keyCode == KeyCode.DownArrow ? -step : 0f);
                    float roomWNow = (mgr.RoomScaler != null) ? Mathf.Max(14f, mgr.RoomScaler.CurrentWidth) : 22f;
                    float roomDNow = (mgr.RoomScaler != null) ? Mathf.Max(12f, mgr.RoomScaler.CurrentDepth) : 19f;
                    float curYaw = _mapSelGo.transform.eulerAngles.y;
                    float nx = _mapSelGo.transform.position.x + dx;
                    float nz = _mapSelGo.transform.position.z + dz;
                    ClampMapWorldPosition(ref nx, ref nz, _mapSelWidth, _mapSelDepth, curYaw, roomWNow * 0.5f, roomDNow * 0.5f);
                    if (_mapSelKind == MapSelectionKind.CustomProp)
                        mgr.MoveCustomCatalogProp(_mapSelKey, nx, nz, saveConfig: true);
                    else
                        mgr.SetLayoutItemPosition(_mapSelKey, _mapSelGo, nx, nz, saveConfig: true);
                    _mapSelOverlapping = mgr.WouldOverlapAnyFloorItem(_mapSelKey, nx, nz, _mapSelWidth, _mapSelDepth, curYaw);
                    ev.Use();
                }
                else if (ev.keyCode == KeyCode.Delete || ev.keyCode == KeyCode.Backspace)
                {
                    if (_mapSelKind == MapSelectionKind.CustomProp)
                    {
                        mgr.RemoveCustomCatalogProp(_mapSelKey);
                        ClearMapSelection();
                        ev.Use();
                    }
                    else if ((_mapSelKind == MapSelectionKind.BuiltInProp || _mapSelKind == MapSelectionKind.WallProp) && !string.IsNullOrEmpty(_mapSelPropObjName))
                    {
                        mgr.SetBuiltInPropHidden(_mapSelPropObjName, true);
                        ClearMapSelection();
                        ev.Use();
                    }
                }
            }

            // Mouse-wheel rotation on selected floor item in Edit Mode (Bullpen-style)
            if (_mapEditMode && ev != null && ev.type == EventType.ScrollWheel && mgr != null &&
                _mapSelKind != MapSelectionKind.None && _mapSelKind != MapSelectionKind.WallProp && _mapSelGo != null)
            {
                if (Mathf.Abs(ev.delta.y) > 0.01f)
                {
                    RotateSelectedMapItem(mgr);
                    ev.Use();
                }
            }

            float roomW = (mgr != null && mgr.RoomScaler != null) ? Mathf.Max(14f, mgr.RoomScaler.CurrentWidth) : 22f;
            float roomD = (mgr != null && mgr.RoomScaler != null) ? Mathf.Max(12f, mgr.RoomScaler.CurrentDepth) : 19f;
            float halfW = roomW * 0.5f;
            float halfD = roomD * 0.5f;

            float winW = Mathf.Min(_mapEditMode ? 1160f : 980f, UiWidth - 32f);
            float winH = Mathf.Min(700f, UiHeight - 44f);
            var winRect = new Rect((UiWidth - winW) * 0.5f, (UiHeight - winH) * 0.5f, winW, winH);

            GUILayout.BeginArea(winRect, _boxStyle);

            // Header bar
            GUILayout.BeginHorizontal();
            string eraTag = (mgr != null && mgr.IsModernZMode) ? "IBM Z Enterprise" : "IBM System/370";
            string modeTag = _mapEditMode ? "  [EDIT LAYOUT]" : "";
            GUILayout.Label($"IBM COMPUTER CENTER — FLOOR PLAN ({eraTag}  •  {roomW:0.#}m × {roomD:0.#}m){modeTag}", _headerStyle);
            GUILayout.FlexibleSpace();

            GUI.backgroundColor = _mapEditMode ? new Color(0.92f, 0.62f, 0.16f) : new Color(0.24f, 0.56f, 0.86f);
            if (GUILayout.Button(_mapEditMode ? "Done Editing" : "Edit Layout", GUILayout.Width(112), GUILayout.Height(26)))
            {
                _mapEditMode = !_mapEditMode;
                _mapConfirmReset = false;
                if (!_mapEditMode) ClearMapSelection();
            }
            GUI.backgroundColor = Color.white;
            GUILayout.Space(6);

            if (GUILayout.Button("Close (M / Esc)", GUILayout.Width(116), GUILayout.Height(26)))
            {
                _mapEditMode = false;
                ClearMapSelection();
                CloseAllPanels();
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                return;
            }
            GUILayout.EndHorizontal();

            // Reserve blueprint canvas area inside the window (make room for sidebar in Edit Mode)
            float sidebarW = _mapEditMode ? 256f : 0f;
            float canvasX = 14f;
            float canvasY = 44f;
            float canvasW = winW - 28f - (sidebarW > 0f ? sidebarW + 10f : 0f);
            float canvasH = winH - 122f;
            var canvasOuter = new Rect(canvasX, canvasY, canvasW, canvasH);

            // Blueprint navy backdrop
            DrawMapSolidRect(canvasOuter, new Color(0.04f, 0.10f, 0.19f, 0.98f));
            DrawMapBorder(canvasOuter, 1.5f, _mapEditMode
                ? new Color(0.95f, 0.68f, 0.22f, 0.90f)
                : new Color(0.28f, 0.56f, 0.85f, 0.85f));

            // Aspect-preserving room rectangle inside canvas (with margin for compass labels)
            const float pad = 26f;
            float availW = Mathf.Max(100f, canvasW - pad * 2f);
            float availH = Mathf.Max(100f, canvasH - pad * 2f);
            float scale = Mathf.Min(availW / roomW, availH / roomD);
            float mapW = roomW * scale;
            float mapH = roomD * scale;
            float mapX = canvasOuter.x + (canvasOuter.width - mapW) * 0.5f;
            float mapY = canvasOuter.y + (canvasOuter.height - mapH) * 0.5f;
            var roomRect = new Rect(mapX, mapY, mapW, mapH);

            // Handle active drag movement across the blueprint canvas (Bullpen-style: preserves grab offset & never traps on overlap)
            if (_mapEditMode && _mapDragging && mgr != null && ev != null)
            {
                if (ev.type == EventType.MouseDrag || ev.type == EventType.MouseUp)
                {
                    float rawWx = MapToWorldX(ev.mousePosition.x, halfW, roomRect);
                    float rawWz = MapToWorldZ(ev.mousePosition.y, halfD, roomRect);
                    bool finish = ev.type == EventType.MouseUp;

                    if (_mapSelKind == MapSelectionKind.WallProp && _mapSelGo != null)
                    {
                        mgr.SetWallPropSnappedPosition(_mapSelWallPropInfo, _mapSelGo, rawWx, rawWz, halfW, halfD, fineSnap: ev.shift, saveConfig: finish);
                        _mapSelOverlapping = false;
                    }
                    else if (_mapSelGo != null)
                    {
                        float snap = ev.shift ? 0.05f : _mapGridSnapMeters;
                        float wx = Mathf.Round((rawWx + _mapDragOffsetX) / snap) * snap;
                        float wz = Mathf.Round((rawWz + _mapDragOffsetZ) / snap) * snap;
                        float curYaw = _mapSelGo.transform.eulerAngles.y;
                        ClampMapWorldPosition(ref wx, ref wz, _mapSelWidth, _mapSelDepth, curYaw, halfW, halfD);

                        if (_mapSelKind == MapSelectionKind.CustomProp)
                            mgr.MoveCustomCatalogProp(_mapSelKey, wx, wz, saveConfig: finish);
                        else if (_mapSelKind == MapSelectionKind.Device || _mapSelKind == MapSelectionKind.BuiltInProp)
                            mgr.SetLayoutItemPosition(_mapSelKey, _mapSelGo, wx, wz, saveConfig: finish);

                        _mapSelOverlapping = mgr.WouldOverlapAnyFloorItem(_mapSelKey, wx, wz, _mapSelWidth, _mapSelDepth, curYaw);
                        if (_mapSelOverlapping)
                        {
                            _mapOverlapNotice = $"Overlapping another unit at ({wx:0.00}m, {wz:0.00}m) — drag to clear space or nudge with Arrow keys.";
                            _mapOverlapNoticeUntil = Time.unscaledTime + 1.2f;
                        }
                    }

                    if (finish)
                        _mapDragging = false;
                    ev.Use();
                }
            }

            // Raised-floor interior fill + 2m x 2m blueprint grid
            DrawMapSolidRect(roomRect, new Color(0.06f, 0.14f, 0.26f, 1.0f));
            var gridColor = new Color(0.14f, 0.30f, 0.48f, 0.55f);
            for (float wx = -Mathf.Floor(halfW / 2f) * 2f; wx <= halfW; wx += 2f)
            {
                float px = WorldToMapX(wx, halfW, roomRect);
                DrawMapSolidRect(new Rect(px, roomRect.y, 1f, roomRect.height), gridColor);
            }
            for (float wz = -Mathf.Floor(halfD / 2f) * 2f; wz <= halfD; wz += 2f)
            {
                float py = WorldToMapY(wz, halfD, roomRect);
                DrawMapSolidRect(new Rect(roomRect.x, py, roomRect.width, 1f), gridColor);
            }

            // Perimeter architectural walls (South observation glass highlighted in cyan)
            DrawMapBorder(roomRect, 2.5f, new Color(0.45f, 0.72f, 0.98f, 0.95f));
            DrawMapSolidRect(new Rect(roomRect.x + 2f, roomRect.yMax - 3f, roomRect.width - 4f, 3f), new Color(0.25f, 0.88f, 0.95f, 0.95f));

            // Compass labels
            GUI.Label(new Rect(roomRect.x, roomRect.y - 22f, roomRect.width, 20f), "NORTH  (Wall Clock • Since Last IPL • Alert Annunciator)", _mapCompassStyle);
            GUI.Label(new Rect(roomRect.x, roomRect.yMax + 2f, roomRect.width, 20f), "SOUTH  (Observation Glass Wall • Exit Door • EPO Switch)", _mapCompassStyle);
            GUI.Label(new Rect(roomRect.x - 24f, roomRect.y + roomRect.height * 0.5f - 10f, 22f, 20f), "W", _mapCompassStyle);
            GUI.Label(new Rect(roomRect.xMax + 2f, roomRect.y + roomRect.height * 0.5f - 10f, 22f, 20f), "E", _mapCompassStyle);

            // Exit door marker on South wall
            DrawMapLandmark("EXIT", 0f, -halfD + 0.35f, 1.4f, 0.5f, halfW, halfD, roomRect, scale, new Color(0.75f, 0.22f, 0.22f, 0.85f));

            _mapHoverInfo = _mapEditMode
                ? $"Edit Mode: Drag freely to move ({_mapGridSnapMeters:0.##}m snap; Shift=0.05m) • Arrows nudge • Wheel/Right-click/R rotate 90° • Cyan edge = Front."
                : "Click any device on the floor plan to teleport directly in front of it.";

            if (mgr != null)
            {
                // Built-in floor & wall props (wall props snap automatically to North/West/East walls in Edit Mode)
                for (int i = 0; i < RoomDeviceManager.BuiltInRoomProps.Length; i++)
                {
                    var pInfo = RoomDeviceManager.BuiltInRoomProps[i];
                    var go = mgr.FindBuiltInPropObject(pInfo.ObjectName);
                    if (go == null || !go.activeInHierarchy) continue;
                    if (pInfo.IsFloorMovable)
                        DrawMapBuiltInFloorProp(mgr, pInfo, go, halfW, halfD, roomRect, scale);
                    else if (_mapEditMode)
                        DrawMapWallProp(mgr, pInfo, go, halfW, halfD, roomRect, scale);
                }

                // User-added atmospheric catalog props (IBM 3272, 3174, 3803, 3705)
                var customProps = mgr.SpawnedCustomProps;
                for (int i = 0; i < customProps.Count; i++)
                {
                    var cp = customProps[i];
                    if (cp == null || !cp.gameObject.activeInHierarchy) continue;
                    DrawMapCustomCatalogProp(mgr, cp, halfW, halfD, roomRect, scale);
                }

                // 1. Mainframe CPU
                if (mgr.Mainframe != null && mgr.Mainframe.gameObject.activeInHierarchy)
                {
                    string mfLabel = mgr.IsModernZMode ? "IBM Z CPU" : "S/370 CPU";
                    DrawMapDevice(mgr, mgr.Mainframe, mfLabel, 3.6f, 1.8f, new Color(0.12f, 0.44f, 0.86f, 0.95f), halfW, halfD, roomRect, scale, 2.6f);
                }

                // 2. Operator Console 0009
                if (mgr.OperatorConsole != null && mgr.OperatorConsole.gameObject.activeInHierarchy)
                {
                    string cLabel = string.IsNullOrEmpty(mgr.OperatorConsole.CuuAddress) ? "0009" : mgr.OperatorConsole.CuuAddress;
                    DrawMapDevice(mgr, mgr.OperatorConsole, $"CON {cLabel}", 1.1f, 0.9f, new Color(0.10f, 0.68f, 0.72f, 0.95f), halfW, halfD, roomRect, scale, 1.35f);
                }

                // 3. Master Console (MVS/VM)
                if (mgr.MvsConsoleTerminal != null && mgr.MvsConsoleTerminal.gameObject.activeInHierarchy)
                {
                    string mLabel = string.IsNullOrEmpty(mgr.MvsConsoleTerminal.CuuAddress) ? "MSTR" : mgr.MvsConsoleTerminal.CuuAddress;
                    DrawMapDevice(mgr, mgr.MvsConsoleTerminal, $"MSTR {mLabel}", 1.1f, 0.9f, new Color(0.14f, 0.76f, 0.66f, 0.95f), halfW, halfD, roomRect, scale, 1.35f);
                }

                // 4. DASD Units
                if (mgr.DasdUnits != null)
                {
                    for (int i = 0; i < mgr.DasdUnits.Count; i++)
                    {
                        var d = mgr.DasdUnits[i];
                        if (d == null || !d.gameObject.activeInHierarchy) continue;
                        string dLabel = !string.IsNullOrEmpty(d.CuuAddress) ? d.CuuAddress : "DASD";
                        DrawMapDevice(mgr, d, dLabel, 1.35f, 0.95f, new Color(0.84f, 0.60f, 0.14f, 0.95f), halfW, halfD, roomRect, scale, 1.45f);
                    }
                }

                // 5. 3420 Tape Drives
                if (mgr.TapeDrives != null)
                {
                    for (int i = 0; i < mgr.TapeDrives.Count; i++)
                    {
                        var t = mgr.TapeDrives[i];
                        if (t == null || !t.gameObject.activeInHierarchy) continue;
                        string tLabel = !string.IsNullOrEmpty(t.CuuAddress) ? t.CuuAddress : "TAPE";
                        DrawMapDevice(mgr, t, tLabel, 0.85f, 0.85f, new Color(0.86f, 0.36f, 0.24f, 0.95f), halfW, halfD, roomRect, scale, 1.4f);
                    }
                }

                // 6. IBM 3494 Automated Tape Library (IBM Z mode)
                if (mgr.TapeLibrary3494 != null && mgr.TapeLibrary3494.gameObject.activeInHierarchy)
                    DrawMapDevice(mgr, mgr.TapeLibrary3494, "3494 ATL", 1.2f, 4.2f, new Color(0.86f, 0.36f, 0.24f, 0.95f), halfW, halfD, roomRect, scale, 1.8f);

                // 7. System Line & Laser Printers (1403 / 3211 / 3800)
                if (mgr.Printers != null)
                {
                    for (int i = 0; i < mgr.Printers.Count; i++)
                    {
                        var p = mgr.Printers[i];
                        if (p == null || !p.gameObject.activeInHierarchy) continue;
                        RoomDeviceManager.GetDeviceFootprintMeters(p, out float pw, out float pd);
                        string pLabel = p.IsLaserPrinter3800
                            ? $"3800 {p.CuuAddress}"
                            : (!string.IsNullOrEmpty(p.CuuAddress) ? p.CuuAddress : "PRT");
                        Color pCol = p.IsLaserPrinter3800
                            ? new Color(0.76f, 0.86f, 0.94f, 0.96f)
                            : new Color(0.78f, 0.82f, 0.86f, 0.95f);
                        DrawMapDevice(mgr, p, pLabel, pw, pd, pCol, halfW, halfD, roomRect, scale, p.IsLaserPrinter3800 ? 1.85f : 1.4f);
                    }
                }

                // 8. 3287 Cluster Printers
                if (mgr.ClusterPrinters != null)
                {
                    for (int i = 0; i < mgr.ClusterPrinters.Count; i++)
                    {
                        var cp = mgr.ClusterPrinters[i];
                        if (cp == null || !cp.gameObject.activeInHierarchy) continue;
                        string cpLabel = !string.IsNullOrEmpty(cp.CuuAddress) ? cp.CuuAddress : "3287";
                        DrawMapDevice(mgr, cp, cpLabel, 0.85f, 0.75f, new Color(0.72f, 0.80f, 0.90f, 0.95f), halfW, halfD, roomRect, scale, 1.3f);
                    }
                }

                // 9. 3279 / 3472 User Terminals
                if (mgr.Terminals != null)
                {
                    for (int i = 0; i < mgr.Terminals.Count; i++)
                    {
                        var term = mgr.Terminals[i];
                        if (term == null || !term.gameObject.activeInHierarchy || term == mgr.MvsConsoleTerminal) continue;
                        string tmLabel = !string.IsNullOrEmpty(term.CuuAddress) ? term.CuuAddress : "3279";
                        DrawMapDevice(mgr, term, tmLabel, 1.05f, 0.80f, new Color(0.18f, 0.66f, 0.36f, 0.95f), halfW, halfD, roomRect, scale, 1.35f);
                    }
                }

                // 10. 3505 Card Reader & 3525 Card Punch
                if (mgr.CardUnit != null && mgr.CardUnit.gameObject.activeInHierarchy)
                {
                    string rLabel = !string.IsNullOrEmpty(mgr.CardUnit.ReaderCuu) ? mgr.CardUnit.ReaderCuu : "000C";
                    DrawMapDevice(mgr, mgr.CardUnit, $"RDR {rLabel}", 1.15f, 0.80f, new Color(0.58f, 0.34f, 0.80f, 0.95f), halfW, halfD, roomRect, scale, 1.4f);
                }
                if (mgr.CardPunchUnit != null && mgr.CardPunchUnit.gameObject.activeInHierarchy)
                {
                    string puLabel = !string.IsNullOrEmpty(mgr.CardPunchUnit.PunchCuu) ? mgr.CardPunchUnit.PunchCuu : "000D";
                    DrawMapDevice(mgr, mgr.CardPunchUnit, $"PCH {puLabel}", 1.15f, 0.80f, new Color(0.58f, 0.34f, 0.80f, 0.95f), halfW, halfD, roomRect, scale, 1.4f);
                }

                // 10b. IBM 3540 Diskette Input/Output Units
                if (mgr.DisketteDrives != null)
                {
                    for (int i = 0; i < mgr.DisketteDrives.Count; i++)
                    {
                        var d3540 = mgr.DisketteDrives[i];
                        if (d3540 == null || !d3540.gameObject.activeInHierarchy) continue;
                        string dLabel = !string.IsNullOrEmpty(d3540.CuuAddress) ? $"3540 {d3540.CuuAddress}" : "3540";
                        DrawMapDevice(mgr, d3540, dLabel, 1.28f, 0.82f, new Color(0.24f, 0.56f, 0.92f, 0.95f), halfW, halfD, roomRect, scale, 1.4f);
                    }
                }

                // 11. IBM Z Network Racks (when active)
                if (mgr.FiconDirectorRack != null && mgr.FiconDirectorRack.gameObject.activeInHierarchy)
                    DrawMapDevice(mgr, mgr.FiconDirectorRack, "FICON", 0.95f, 1.0f, new Color(0.32f, 0.50f, 0.72f, 0.95f), halfW, halfD, roomRect, scale, 1.4f);
                if (mgr.EthernetSwitchRack != null && mgr.EthernetSwitchRack.gameObject.activeInHierarchy)
                    DrawMapDevice(mgr, mgr.EthernetSwitchRack, "OSA", 0.95f, 1.0f, new Color(0.32f, 0.50f, 0.72f, 0.95f), halfW, halfD, roomRect, scale, 1.4f);
            }

            // Live Patch the Cat indicator (if enabled & active)
            var patchCat = FindAnyObjectByType<ComputerRoomCat>();
            if (patchCat != null && patchCat.gameObject.activeInHierarchy)
            {
                Vector3 cp = patchCat.transform.position;
                float cx = WorldToMapX(cp.x, halfW, roomRect);
                float cy = WorldToMapY(cp.z, halfD, roomRect);
                DrawMapSolidRect(new Rect(cx - 4f, cy - 4f, 8f, 8f), new Color(1.0f, 0.92f, 0.55f, 1.0f));
                DrawMapBorder(new Rect(cx - 4f, cy - 4f, 8f, 8f), 1f, Color.black);
                GUI.Label(new Rect(cx - 22f, cy - 17f, 44f, 14f), "Patch", _mapSmallLabelStyle);
            }

            // Live Player marker ("YOU") + facing direction indicator
            if (_fpsController == null)
                _fpsController = FindAnyObjectByType<FirstPersonController>();
            if (_fpsController != null)
            {
                Vector3 pp = _fpsController.transform.position;
                Vector3 pf = _fpsController.transform.forward;
                float px = WorldToMapX(pp.x, halfW, roomRect);
                float py = WorldToMapY(pp.z, halfD, roomRect);

                float dirX = px + pf.x * 12f;
                float dirY = py - pf.z * 12f;
                DrawMapSolidRect(new Rect(dirX - 3f, dirY - 3f, 6f, 6f), new Color(0.35f, 1.0f, 0.95f, 1.0f));

                DrawMapSolidRect(new Rect(px - 6f, py - 6f, 12f, 12f), new Color(0.20f, 1.0f, 0.45f, 1.0f));
                DrawMapBorder(new Rect(px - 6f, py - 6f, 12f, 12f), 1.5f, Color.black);
                GUI.Label(new Rect(px - 20f, py + 7f, 40f, 14f), "YOU", _mapLabelStyle);
            }

            // Edit Mode Right Sidebar
            if (_mapEditMode && mgr != null)
            {
                var sideRect = new Rect(canvasOuter.xMax + 10f, canvasY, sidebarW, canvasH);
                DrawMapEditSidebar(sideRect, mgr, roomW, roomD);
            }

            // Bottom legend + hover status bar
            float footerY = canvasOuter.yMax + 8f;
            DrawMapLegend(new Rect(14f, footerY, winW - 28f, 24f));
            string footerMsg = (Time.unscaledTime < _mapOverlapNoticeUntil && !string.IsNullOrEmpty(_mapOverlapNotice))
                ? "⚠  " + _mapOverlapNotice
                : _mapHoverInfo;
            GUI.Label(new Rect(14f, footerY + 26f, winW - 28f, 22f), footerMsg);

            GUILayout.EndArea();
        }

        private void DrawMapEditSidebar(Rect sideRect, RoomDeviceManager mgr, float roomW, float roomD)
        {
            GUILayout.BeginArea(sideRect, GUI.skin.box);

            // 1. Room Size controls
            GUILayout.Label("Room Size (Expand / Contract)", _subHeaderStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Width: {roomW:0.#}m", GUILayout.Width(90));
            if (GUILayout.Button("-", GUILayout.Width(32), GUILayout.Height(22)))
                mgr.SetCustomRoomSize(Mathf.Max(16f, roomW - 2f), roomD);
            if (GUILayout.Button("+", GUILayout.Width(32), GUILayout.Height(22)))
                mgr.SetCustomRoomSize(Mathf.Min(44f, roomW + 2f), roomD);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Depth: {roomD:0.#}m", GUILayout.Width(90));
            if (GUILayout.Button("-", GUILayout.Width(32), GUILayout.Height(22)))
                mgr.SetCustomRoomSize(roomW, Mathf.Max(14f, roomD - 2f));
            if (GUILayout.Button("+", GUILayout.Width(32), GUILayout.Height(22)))
                mgr.SetCustomRoomSize(roomW, Mathf.Min(38f, roomD + 2f));
            if (GUILayout.Button("Auto", GUILayout.Width(48), GUILayout.Height(22)))
                mgr.SetCustomRoomSize(0f, 0f);
            GUILayout.EndHorizontal();

            // 1b. Grid Snap selector (Bullpen-style)
            GUILayout.BeginHorizontal();
            GUILayout.Label("Grid Snap:", GUILayout.Width(72));
            DrawSnapChip("0.5m", 0.50f);
            DrawSnapChip("0.25m", 0.25f);
            DrawSnapChip("0.1m", 0.10f);
            GUILayout.EndHorizontal();

            GUILayout.Space(6);

            // 2. Selected Item Inspector
            GUILayout.Label("Selected Item", _subHeaderStyle);
            if (_mapSelKind == MapSelectionKind.None)
            {
                GUILayout.Label("Click or drag any unit/prop on the map.");
            }
            else
            {
                GUILayout.Label(_mapSelLabel);
                if (_mapSelGo != null)
                {
                    var sp = _mapSelGo.transform.position;
                    float syaw = Mathf.Repeat(Mathf.Round(_mapSelGo.transform.eulerAngles.y), 360f);
                    GUILayout.Label($"X: {sp.x:0.00}m  Z: {sp.z:0.00}m  •  Yaw {syaw:0}°" + (_mapSelOverlapping ? "  [OVERLAP]" : ""));
                }
                GUILayout.BeginHorizontal();
                if (_mapSelKind != MapSelectionKind.WallProp)
                {
                    if (GUILayout.Button("Rotate 90° (R)", GUILayout.Height(24)))
                        RotateSelectedMapItem(mgr);
                }
                else
                {
                    GUILayout.Label("Auto-faces room on wall", GUILayout.Height(24));
                }
                if (_mapSelKind == MapSelectionKind.CustomProp)
                {
                    GUI.backgroundColor = new Color(0.84f, 0.28f, 0.24f);
                    if (GUILayout.Button("Remove", GUILayout.Width(72), GUILayout.Height(24)))
                    {
                        mgr.RemoveCustomCatalogProp(_mapSelKey);
                        ClearMapSelection();
                    }
                    GUI.backgroundColor = Color.white;
                }
                else if ((_mapSelKind == MapSelectionKind.BuiltInProp || _mapSelKind == MapSelectionKind.WallProp) && !string.IsNullOrEmpty(_mapSelPropObjName))
                {
                    GUI.backgroundColor = new Color(0.76f, 0.44f, 0.22f);
                    if (GUILayout.Button("Hide", GUILayout.Width(60), GUILayout.Height(24)))
                    {
                        mgr.SetBuiltInPropHidden(_mapSelPropObjName, true);
                        ClearMapSelection();
                    }
                    GUI.backgroundColor = Color.white;
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6);

            // 3. Add Atmospheric IBM Prop Catalog
            GUILayout.Label("Add Atmospheric IBM Prop", _subHeaderStyle);
            for (int i = 0; i < CustomRoomPropCatalog.Entries.Length; i++)
            {
                var entry = CustomRoomPropCatalog.Entries[i];
                if (GUILayout.Button($"+ {entry.DisplayName}", GUILayout.Height(23)))
                {
                    float desiredX = _fpsController != null ? _fpsController.transform.position.x : 0f;
                    float desiredZ = _fpsController != null ? _fpsController.transform.position.z + 1.5f : 0f;
                    Vector2 clearSpot = mgr.FindNearestNonOverlappingFloorSpot(desiredX, desiredZ, entry.WidthMeters, entry.DepthMeters, 0f, roomW * 0.5f, roomD * 0.5f);
                    var spawned = mgr.AddCustomCatalogProp(entry.PropType, clearSpot.x, clearSpot.y, 0f);
                    if (spawned != null)
                    {
                        _mapSelKind = MapSelectionKind.CustomProp;
                        _mapSelKey = spawned.PlacementId;
                        _mapSelLabel = spawned.DisplayName;
                        _mapSelGo = spawned.gameObject;
                        _mapSelPropObjName = "";
                        _mapSelWidth = spawned.WidthMeters;
                        _mapSelDepth = spawned.DepthMeters;
                    }
                }
            }

            GUILayout.Space(6);

            // 4. Built-in Room Props Show/Hide Checklist
            GUILayout.Label("Built-in Props (Show / Hide)", _subHeaderStyle);
            _mapPropsScroll = GUILayout.BeginScrollView(_mapPropsScroll, false, false, GUILayout.ExpandHeight(true));
            for (int i = 0; i < RoomDeviceManager.BuiltInRoomProps.Length; i++)
            {
                var pInfo = RoomDeviceManager.BuiltInRoomProps[i];
                bool hidden = mgr.IsBuiltInPropHidden(pInfo.ObjectName);
                bool shown = GUILayout.Toggle(!hidden, " " + pInfo.DisplayName);
                if (shown == hidden)
                    mgr.SetBuiltInPropHidden(pInfo.ObjectName, !shown);
            }
            GUILayout.EndScrollView();

            GUILayout.Space(4);

            // 5. Reset Layout with 2-click confirmation
            if (_mapConfirmReset)
            {
                GUILayout.BeginHorizontal();
                GUI.backgroundColor = new Color(0.88f, 0.25f, 0.22f);
                if (GUILayout.Button("Confirm Reset", GUILayout.Height(24)))
                {
                    mgr.ResetCustomFloorPlan();
                    ClearMapSelection();
                    _mapConfirmReset = false;
                }
                GUI.backgroundColor = Color.white;
                if (GUILayout.Button("Cancel", GUILayout.Width(64), GUILayout.Height(24)))
                    _mapConfirmReset = false;
                GUILayout.EndHorizontal();
            }
            else
            {
                if (GUILayout.Button("Reset to Default Layout", GUILayout.Height(24)))
                    _mapConfirmReset = true;
            }

            GUILayout.EndArea();
        }

        private void DrawSnapChip(string label, float snapVal)
        {
            bool active = Mathf.Abs(_mapGridSnapMeters - snapVal) < 0.01f;
            GUI.backgroundColor = active ? new Color(0.24f, 0.62f, 0.90f) : Color.white;
            if (GUILayout.Button(label, GUILayout.Height(20)))
                _mapGridSnapMeters = snapVal;
            GUI.backgroundColor = Color.white;
        }

        private static void ClampMapWorldPosition(ref float wx, ref float wz, float wMeters, float dMeters, float yawDeg, float halfW, float halfD)
        {
            float yaw = Mathf.Repeat(yawDeg, 360f);
            bool sideways = (yaw > 45f && yaw < 135f) || (yaw > 225f && yaw < 315f);
            float marginX = Mathf.Max(0.45f, (sideways ? dMeters : wMeters) * 0.5f + 0.10f);
            float marginZ = Mathf.Max(0.45f, (sideways ? wMeters : dMeters) * 0.5f + 0.10f);
            wx = Mathf.Clamp(wx, -halfW + marginX, halfW - marginX);
            wz = Mathf.Clamp(wz, -halfD + marginZ, halfD - marginZ);
        }

        private void RotateSelectedMapItem(RoomDeviceManager mgr)
        {
            if (_mapSelKind == MapSelectionKind.CustomProp)
                mgr.RotateCustomCatalogProp90(_mapSelKey);
            else if ((_mapSelKind == MapSelectionKind.Device || _mapSelKind == MapSelectionKind.BuiltInProp) && _mapSelGo != null)
                mgr.RotateLayoutItem90(_mapSelKey, _mapSelGo);

            if (_mapSelGo != null && _mapSelKind != MapSelectionKind.WallProp)
            {
                var p = _mapSelGo.transform.position;
                float curYaw = _mapSelGo.transform.eulerAngles.y;
                _mapSelOverlapping = mgr.WouldOverlapAnyFloorItem(_mapSelKey, p.x, p.z, _mapSelWidth, _mapSelDepth, curYaw);
                if (_mapSelOverlapping)
                {
                    _mapOverlapNotice = "Rotated — currently overlapping a neighbor (flagged red); drag or use Arrow keys to adjust.";
                    _mapOverlapNoticeUntil = Time.unscaledTime + 1.8f;
                }
            }
        }

        private static float WorldToMapX(float worldX, float halfW, Rect roomRect)
        {
            float t = Mathf.Clamp01((worldX + halfW) / (halfW * 2f));
            return roomRect.x + t * roomRect.width;
        }

        private static float WorldToMapY(float worldZ, float halfD, Rect roomRect)
        {
            // North (+Z) is at top of map, South (-Z) is at bottom
            float t = Mathf.Clamp01((halfD - worldZ) / (halfD * 2f));
            return roomRect.y + t * roomRect.height;
        }

        private static float MapToWorldX(float mapX, float halfW, Rect roomRect)
        {
            float t = Mathf.Clamp01((mapX - roomRect.x) / Mathf.Max(1f, roomRect.width));
            return -halfW + t * (halfW * 2f);
        }

        private static float MapToWorldZ(float mapY, float halfD, Rect roomRect)
        {
            float t = Mathf.Clamp01((mapY - roomRect.y) / Mathf.Max(1f, roomRect.height));
            return halfD - t * (halfD * 2f);
        }

        private void DrawMapLandmark(string label, float worldX, float worldZ, float wMeters, float dMeters,
            float halfW, float halfD, Rect roomRect, float scale, Color color)
        {
            float cx = WorldToMapX(worldX, halfW, roomRect);
            float cy = WorldToMapY(worldZ, halfD, roomRect);
            float rw = Mathf.Max(28f, wMeters * scale);
            float rh = Mathf.Max(16f, dMeters * scale);
            var r = new Rect(cx - rw * 0.5f, cy - rh * 0.5f, rw, rh);
            DrawMapSolidRect(r, color);
            GUI.Label(r, label, _mapSmallLabelStyle);
        }

        private void DrawMapBuiltInFloorProp(RoomDeviceManager mgr, BuiltInRoomPropInfo info, GameObject go,
            float halfW, float halfD, Rect roomRect, float scale)
        {
            string key = "PROP:" + info.ObjectName;
            Color fill = _mapEditMode ? new Color(0.32f, 0.48f, 0.62f, 0.92f) : new Color(0.24f, 0.38f, 0.52f, 0.72f);
            Rect r = ComputeMapFootprintRect(go.transform, info.WidthMeters, info.DepthMeters, halfW, halfD, roomRect, scale);
            bool selected = _mapEditMode && _mapSelKind == MapSelectionKind.BuiltInProp && string.Equals(_mapSelKey, key, StringComparison.OrdinalIgnoreCase);
            bool hovered = r.Contains(Event.current.mousePosition);

            if (selected)
                DrawMapSolidRect(new Rect(r.x - 2.5f, r.y - 2.5f, r.width + 5f, r.height + 5f),
                    _mapSelOverlapping ? new Color(0.96f, 0.20f, 0.20f, 1.0f) : new Color(1.0f, 0.78f, 0.18f, 1.0f));
            else if (hovered && _mapEditMode)
                DrawMapSolidRect(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), new Color(1f, 1f, 1f, 0.85f));

            DrawMapSolidRect(r, fill);
            DrawMapBorder(r, 1f, new Color(0.05f, 0.09f, 0.14f, 0.90f));
            if (_mapEditMode)
                DrawMapFrontMarker(r, go.transform, selected);
            GUI.Label(r, info.ShortLabel, _mapSmallLabelStyle);

            if (hovered && _mapEditMode)
            {
                _mapHoverInfo = $"{info.DisplayName} (Built-in Prop)  —  Drag to move • Arrows nudge • Wheel/Right-click/R rotate • Delete to hide";
                HandleEditItemPointer(mgr, MapSelectionKind.BuiltInProp, key, info.DisplayName, info.ObjectName, go, info.WidthMeters, info.DepthMeters, halfW, halfD, roomRect);
            }
        }

        private void DrawMapWallProp(RoomDeviceManager mgr, BuiltInRoomPropInfo info, GameObject go,
            float halfW, float halfD, Rect roomRect, float scale)
        {
            string key = "PROP:" + info.ObjectName;
            Color fill = new Color(0.16f, 0.56f, 0.64f, 0.95f);
            Rect r = ComputeMapFootprintRect(go.transform, info.WidthMeters, info.DepthMeters, halfW, halfD, roomRect, scale);
            bool selected = _mapSelKind == MapSelectionKind.WallProp && string.Equals(_mapSelKey, key, StringComparison.OrdinalIgnoreCase);
            bool hovered = r.Contains(Event.current.mousePosition);

            if (selected)
                DrawMapSolidRect(new Rect(r.x - 2.5f, r.y - 2.5f, r.width + 5f, r.height + 5f), new Color(1.0f, 0.78f, 0.18f, 1.0f));
            else if (hovered)
                DrawMapSolidRect(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), new Color(1f, 1f, 1f, 0.85f));

            DrawMapSolidRect(r, fill);
            DrawMapBorder(r, 1f, new Color(0.05f, 0.09f, 0.14f, 0.95f));
            GUI.Label(r, info.ShortLabel, _mapSmallLabelStyle);

            if (hovered)
            {
                _mapHoverInfo = $"{info.DisplayName} (Wall Prop)  —  Drag along North, West, or East wall (auto-snaps) • Delete to hide";
                var e = Event.current;
                if (e != null && e.type == EventType.MouseDown && e.button == 0)
                {
                    _mapSelKind = MapSelectionKind.WallProp;
                    _mapSelKey = key;
                    _mapSelLabel = info.DisplayName;
                    _mapSelPropObjName = info.ObjectName;
                    _mapSelWallPropInfo = info;
                    _mapSelGo = go;
                    _mapDragging = true;
                    e.Use();
                }
            }
        }

        private void DrawMapCustomCatalogProp(RoomDeviceManager mgr, CustomPlacedPropTag tag,
            float halfW, float halfD, Rect roomRect, float scale)
        {
            Color fill = new Color(0.42f, 0.54f, 0.68f, 0.95f);
            Rect r = ComputeMapFootprintRect(tag.transform, tag.WidthMeters, tag.DepthMeters, halfW, halfD, roomRect, scale);
            bool selected = _mapEditMode && _mapSelKind == MapSelectionKind.CustomProp && string.Equals(_mapSelKey, tag.PlacementId, StringComparison.OrdinalIgnoreCase);
            bool hovered = r.Contains(Event.current.mousePosition);

            if (selected)
                DrawMapSolidRect(new Rect(r.x - 2.5f, r.y - 2.5f, r.width + 5f, r.height + 5f), new Color(1.0f, 0.78f, 0.18f, 1.0f));
            else if (hovered)
                DrawMapSolidRect(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), new Color(1f, 1f, 1f, 0.90f));

            DrawMapSolidRect(r, fill);
            DrawMapBorder(r, 1f, new Color(0.05f, 0.09f, 0.14f, 0.95f));
            if (_mapEditMode)
                DrawMapFrontMarker(r, tag.transform, selected);
            GUI.Label(r, tag.ShortLabel, _mapLabelStyle);

            if (hovered)
            {
                if (_mapEditMode)
                {
                    _mapHoverInfo = $"{tag.DisplayName} (Added Prop)  —  Drag to move • Arrows nudge • Wheel/Right-click/R rotate • Delete to remove";
                    HandleEditItemPointer(mgr, MapSelectionKind.CustomProp, tag.PlacementId, tag.DisplayName, "", tag.gameObject, tag.WidthMeters, tag.DepthMeters, halfW, halfD, roomRect);
                }
                else
                {
                    _mapHoverInfo = $"{tag.DisplayName} (Atmospheric Prop)";
                }
            }
        }

        private void DrawMapDevice(RoomDeviceManager mgr, BaseDeviceUnit unit, string shortLabel, float wMeters, float dMeters,
            Color fillColor, float halfW, float halfD, Rect roomRect, float scale, float teleportStandOff)
        {
            string key = RoomDeviceManager.GetDeviceLayoutKey(unit);
            Rect r = ComputeMapFootprintRect(unit.transform, wMeters, dMeters, halfW, halfD, roomRect, scale);
            bool selected = _mapEditMode && _mapSelKind == MapSelectionKind.Device && string.Equals(_mapSelKey, key, StringComparison.OrdinalIgnoreCase);
            bool hovered = r.Contains(Event.current.mousePosition);

            if (selected)
                DrawMapSolidRect(new Rect(r.x - 2.5f, r.y - 2.5f, r.width + 5f, r.height + 5f),
                    _mapSelOverlapping ? new Color(0.96f, 0.20f, 0.20f, 1.0f) : new Color(1.0f, 0.78f, 0.18f, 1.0f));
            else if (hovered)
                DrawMapSolidRect(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), new Color(1f, 1f, 1f, 0.92f));

            DrawMapSolidRect(r, fillColor);
            DrawMapBorder(r, 1f, new Color(0.05f, 0.09f, 0.14f, 0.95f));
            if (_mapEditMode)
                DrawMapFrontMarker(r, unit.transform, selected);

            // Dark text on bright silver printer blocks for crisp contrast
            bool lightFill = (fillColor.r * 0.3f + fillColor.g * 0.6f + fillColor.b * 0.1f) > 0.65f;
            Color prevText = _mapLabelStyle.normal.textColor;
            _mapLabelStyle.normal.textColor = lightFill ? new Color(0.08f, 0.10f, 0.14f) : Color.white;
            GUI.Label(r, shortLabel, _mapLabelStyle);
            _mapLabelStyle.normal.textColor = prevText;

            if (hovered)
            {
                if (_mapEditMode)
                {
                    if (mgr.IsAnchoredToS370Counter(unit))
                    {
                        _mapHoverInfo = $"{unit.DisplayName} (Anchored to S/370 Counter)  —  Move or rotate the S/370 CPU to move together";
                        var e = Event.current;
                        if (e != null && e.type == EventType.MouseDown)
                        {
                            _mapOverlapNotice = "Anchored to S/370 Formica counter — move or rotate the S/370 CPU to move the counters & terminals together.";
                            _mapOverlapNoticeUntil = Time.unscaledTime + 2.5f;
                            e.Use();
                        }
                    }
                    else
                    {
                        _mapHoverInfo = $"{unit.DisplayName}  —  Drag to move • Arrows nudge • Wheel/Right-click/R rotate 90°";
                        HandleEditItemPointer(mgr, MapSelectionKind.Device, key, unit.DisplayName, "", unit.gameObject, wMeters, dMeters, halfW, halfD, roomRect);
                    }
                }
                else
                {
                    _mapHoverInfo = $"{unit.DisplayName}  —  {unit.StatusSummary}   (Click to teleport here)";
                    if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
                    {
                        Event.current.Use();
                        TeleportInFrontOfDevice(unit, teleportStandOff, halfW, halfD);
                        CloseAllPanels();
                    }
                }
            }
        }

        private void HandleEditItemPointer(RoomDeviceManager mgr, MapSelectionKind kind, string key, string label, string propObjName, GameObject go, float widthMeters, float depthMeters, float halfW, float halfD, Rect roomRect)
        {
            var e = Event.current;
            if (e == null || e.type != EventType.MouseDown)
                return;

            _mapSelKind = kind;
            _mapSelKey = key;
            _mapSelLabel = label;
            _mapSelPropObjName = propObjName;
            _mapSelWidth = widthMeters;
            _mapSelDepth = depthMeters;
            _mapSelGo = go;
            _mapSelOverlapping = go != null && mgr.WouldOverlapAnyFloorItem(key, go.transform.position.x, go.transform.position.z, widthMeters, depthMeters, go.transform.eulerAngles.y);

            if (e.button == 0)
            {
                if (go != null)
                {
                    float mouseWx = MapToWorldX(e.mousePosition.x, halfW, roomRect);
                    float mouseWz = MapToWorldZ(e.mousePosition.y, halfD, roomRect);
                    _mapDragOffsetX = go.transform.position.x - mouseWx;
                    _mapDragOffsetZ = go.transform.position.z - mouseWz;
                }
                else
                {
                    _mapDragOffsetX = 0f;
                    _mapDragOffsetZ = 0f;
                }
                _mapDragging = true;
                e.Use();
            }
            else if (e.button == 1)
            {
                RotateSelectedMapItem(mgr);
                e.Use();
            }
        }

        private static Rect ComputeMapFootprintRect(Transform t, float wMeters, float dMeters,
            float halfW, float halfD, Rect roomRect, float scale)
        {
            Vector3 wp = t.position;
            float cx = WorldToMapX(wp.x, halfW, roomRect);
            float cy = WorldToMapY(wp.z, halfD, roomRect);

            float yaw = Mathf.Repeat(t.eulerAngles.y, 360f);
            bool sideways = (yaw > 45f && yaw < 135f) || (yaw > 225f && yaw < 315f);
            float mapMetersW = sideways ? dMeters : wMeters;
            float mapMetersD = sideways ? wMeters : dMeters;

            float rw = Mathf.Max(32f, mapMetersW * scale);
            float rh = Mathf.Max(18f, mapMetersD * scale);
            return new Rect(cx - rw * 0.5f, cy - rh * 0.5f, rw, rh);
        }

        private void TeleportInFrontOfDevice(BaseDeviceUnit unit, float standOff, float halfW, float halfD)
        {
            if (unit == null)
                return;
            if (_fpsController == null)
                _fpsController = FindAnyObjectByType<FirstPersonController>();
            if (_fpsController == null)
                return;

            Vector3 fwd = unit.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.back;
            fwd.Normalize();

            Vector3 targetPos = unit.transform.position + fwd * standOff;
            targetPos.x = Mathf.Clamp(targetPos.x, -halfW + 0.8f, halfW - 0.8f);
            targetPos.z = Mathf.Clamp(targetPos.z, -halfD + 0.8f, halfD - 0.8f);
            targetPos.y = 0.05f;

            Vector3 lookDir = unit.transform.position - targetPos;
            lookDir.y = 0f;
            float yaw = lookDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(lookDir.normalized, Vector3.up).eulerAngles.y : 0f;
            _fpsController.TeleportToWorld(targetPos, yaw, 4f);
        }

        private void DrawMapLegend(Rect rect)
        {
            float x = rect.x;
            x = DrawLegendChip(x, rect.y, new Color(0.12f, 0.44f, 0.86f), "CPU");
            x = DrawLegendChip(x, rect.y, new Color(0.10f, 0.68f, 0.72f), "Consoles");
            x = DrawLegendChip(x, rect.y, new Color(0.18f, 0.66f, 0.36f), "3279/3472");
            x = DrawLegendChip(x, rect.y, new Color(0.84f, 0.60f, 0.14f), "DASD");
            x = DrawLegendChip(x, rect.y, new Color(0.86f, 0.36f, 0.24f), "Tapes");
            x = DrawLegendChip(x, rect.y, new Color(0.78f, 0.82f, 0.86f), "Printers");
            x = DrawLegendChip(x, rect.y, new Color(0.58f, 0.34f, 0.80f), "Card");
            x = DrawLegendChip(x, rect.y, new Color(0.24f, 0.56f, 0.92f), "3540");
            x = DrawLegendChip(x, rect.y, new Color(0.42f, 0.54f, 0.68f), "Props");
            x = DrawLegendChip(x, rect.y, new Color(0.20f, 1.0f, 0.45f), "You");
            DrawLegendChip(x, rect.y, new Color(1.0f, 0.92f, 0.55f), "Patch");
        }

        private float DrawLegendChip(float x, float y, Color c, string label)
        {
            DrawMapSolidRect(new Rect(x, y + 4f, 12f, 12f), c);
            DrawMapBorder(new Rect(x, y + 4f, 12f, 12f), 1f, new Color(0f, 0f, 0f, 0.7f));
            GUI.Label(new Rect(x + 16f, y, 76f, 20f), label);
            return x + 16f + Mathf.Max(46f, label.Length * 7.2f + 12f);
        }

        private void DrawMapSolidRect(Rect r, Color c)
        {
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = prev;
        }

        private void DrawMapFrontMarker(Rect r, Transform t, bool selected)
        {
            if (t == null)
                return;

            Vector3 fwd = t.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f)
                return;
            fwd.Normalize();

            Color barCol = selected
                ? new Color(1.0f, 0.88f, 0.22f, 1.0f)
                : new Color(0.22f, 0.96f, 1.0f, 0.95f);

            const float thick = 3.5f;
            const float nub = 4.5f;
            if (Mathf.Abs(fwd.z) >= Mathf.Abs(fwd.x))
            {
                if (fwd.z >= 0f)
                {
                    // Facing North (top edge of map rect)
                    DrawMapSolidRect(new Rect(r.x + 1f, r.y, r.width - 2f, thick), barCol);
                    DrawMapSolidRect(new Rect(r.center.x - 3f, r.y - nub, 6f, nub), barCol);
                }
                else
                {
                    // Facing South (bottom edge of map rect)
                    DrawMapSolidRect(new Rect(r.x + 1f, r.yMax - thick, r.width - 2f, thick), barCol);
                    DrawMapSolidRect(new Rect(r.center.x - 3f, r.yMax, 6f, nub), barCol);
                }
            }
            else
            {
                if (fwd.x >= 0f)
                {
                    // Facing East (right edge of map rect)
                    DrawMapSolidRect(new Rect(r.xMax - thick, r.y + 1f, thick, r.height - 2f), barCol);
                    DrawMapSolidRect(new Rect(r.xMax, r.center.y - 3f, nub, 6f), barCol);
                }
                else
                {
                    // Facing West (left edge of map rect)
                    DrawMapSolidRect(new Rect(r.x, r.y + 1f, thick, r.height - 2f), barCol);
                    DrawMapSolidRect(new Rect(r.x - nub, r.center.y - 3f, nub, 6f), barCol);
                }
            }
        }

        private void DrawMapBorder(Rect r, float thickness, Color c)
        {
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, thickness), _whiteTex);
            GUI.DrawTexture(new Rect(r.x, r.yMax - thickness, r.width, thickness), _whiteTex);
            GUI.DrawTexture(new Rect(r.x, r.y, thickness, r.height), _whiteTex);
            GUI.DrawTexture(new Rect(r.xMax - thickness, r.y, thickness, r.height), _whiteTex);
            GUI.color = prev;
        }
    }
}
