using System;
using System.Collections.Generic;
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
            _panelOpenedAt = Time.unscaledTime;
            ComputerRoomUiState.SetPanelOpen(true);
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
                fontSize = 13
            };
            _mapCompassStyle.normal.textColor = new Color(0.55f, 0.80f, 1.0f);
        }

        private void DrawFloorPlanMapWindow()
        {
            EnsureMapStyles();

            // Press M again (after the frame it opened) to close the floor plan
            var ev = Event.current;
            if (ev != null && ev.type == EventType.KeyDown && ev.keyCode == KeyCode.M && (Time.unscaledTime - _panelOpenedAt) > 0.12f)
            {
                ev.Use();
                CloseAllPanels();
                return;
            }

            var mgr = RoomDeviceManager.Instance;
            float roomW = (mgr != null && mgr.RoomScaler != null) ? Mathf.Max(14f, mgr.RoomScaler.CurrentWidth) : 22f;
            float roomD = (mgr != null && mgr.RoomScaler != null) ? Mathf.Max(12f, mgr.RoomScaler.CurrentDepth) : 19f;
            float halfW = roomW * 0.5f;
            float halfD = roomD * 0.5f;

            float winW = Mathf.Min(980f, UiWidth - 40f);
            float winH = Mathf.Min(680f, UiHeight - 50f);
            var winRect = new Rect((UiWidth - winW) * 0.5f, (UiHeight - winH) * 0.5f, winW, winH);

            GUILayout.BeginArea(winRect, _boxStyle);

            // Header bar
            GUILayout.BeginHorizontal();
            string eraTag = (mgr != null && mgr.IsModernZMode) ? "IBM Z Enterprise" : "IBM System/370";
            GUILayout.Label($"IBM COMPUTER CENTER — FLOOR PLAN ({eraTag}  •  {roomW:0.#}m × {roomD:0.#}m)", _headerStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close (M / Esc)", GUILayout.Width(120), GUILayout.Height(26)))
            {
                CloseAllPanels();
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                return;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4);

            // Reserve blueprint canvas area inside the window
            float canvasX = 14f;
            float canvasY = 44f;
            float canvasW = winW - 28f;
            float canvasH = winH - 122f;
            var canvasOuter = new Rect(canvasX, canvasY, canvasW, canvasH);

            // Blueprint navy backdrop
            DrawMapSolidRect(canvasOuter, new Color(0.04f, 0.10f, 0.19f, 0.98f));
            DrawMapBorder(canvasOuter, 1.5f, new Color(0.28f, 0.56f, 0.85f, 0.85f));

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

            // Subtle architectural landmarks (Exit Door, CRAC, Tape Storage Rack)
            DrawMapLandmark("EXIT", 0f, -halfD + 0.35f, 1.4f, 0.5f, halfW, halfD, roomRect, scale, new Color(0.75f, 0.22f, 0.22f, 0.85f));
            DrawMapLandmark("CRAC", halfW - 1.6f, 6.2f, 1.0f, 1.8f, halfW, halfD, roomRect, scale, new Color(0.26f, 0.42f, 0.56f, 0.65f));
            DrawMapLandmark("RACK", halfW - 1.1f, -5.6f, 0.6f, 1.8f, halfW, halfD, roomRect, scale, new Color(0.26f, 0.42f, 0.56f, 0.65f));

            // Plot all live devices from RoomDeviceManager
            _mapHoverInfo = "Click any device on the floor plan to teleport directly in front of it.";
            if (mgr != null)
            {
                // 1. Mainframe CPU
                if (mgr.Mainframe != null && mgr.Mainframe.gameObject.activeInHierarchy)
                {
                    string mfLabel = mgr.IsModernZMode ? "IBM Z CPU" : "S/370 CPU";
                    DrawMapDevice(mgr.Mainframe, mfLabel, 3.6f, 1.8f, new Color(0.12f, 0.44f, 0.86f, 0.95f), halfW, halfD, roomRect, scale, 2.6f);
                }

                // 2. Operator Console 0009
                if (mgr.OperatorConsole != null && mgr.OperatorConsole.gameObject.activeInHierarchy)
                {
                    string cLabel = string.IsNullOrEmpty(mgr.OperatorConsole.CuuAddress) ? "0009" : mgr.OperatorConsole.CuuAddress;
                    DrawMapDevice(mgr.OperatorConsole, $"CON {cLabel}", 1.1f, 0.9f, new Color(0.10f, 0.68f, 0.72f, 0.95f), halfW, halfD, roomRect, scale, 1.35f);
                }

                // 3. Master Console (MVS/VM)
                if (mgr.MvsConsoleTerminal != null && mgr.MvsConsoleTerminal.gameObject.activeInHierarchy)
                {
                    string mLabel = string.IsNullOrEmpty(mgr.MvsConsoleTerminal.CuuAddress) ? "MSTR" : mgr.MvsConsoleTerminal.CuuAddress;
                    DrawMapDevice(mgr.MvsConsoleTerminal, $"MSTR {mLabel}", 1.1f, 0.9f, new Color(0.14f, 0.76f, 0.66f, 0.95f), halfW, halfD, roomRect, scale, 1.35f);
                }

                // 4. DASD Units
                if (mgr.DasdUnits != null)
                {
                    for (int i = 0; i < mgr.DasdUnits.Count; i++)
                    {
                        var d = mgr.DasdUnits[i];
                        if (d == null || !d.gameObject.activeInHierarchy) continue;
                        string dLabel = !string.IsNullOrEmpty(d.CuuAddress) ? d.CuuAddress : "DASD";
                        DrawMapDevice(d, dLabel, 1.35f, 0.95f, new Color(0.84f, 0.60f, 0.14f, 0.95f), halfW, halfD, roomRect, scale, 1.45f);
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
                        DrawMapDevice(t, tLabel, 0.85f, 0.85f, new Color(0.86f, 0.36f, 0.24f, 0.95f), halfW, halfD, roomRect, scale, 1.4f);
                    }
                }

                // 6. IBM 3494 Automated Tape Library (IBM Z mode)
                if (mgr.TapeLibrary3494 != null && mgr.TapeLibrary3494.gameObject.activeInHierarchy)
                {
                    DrawMapDevice(mgr.TapeLibrary3494, "3494 ATL", 1.2f, 4.2f, new Color(0.86f, 0.36f, 0.24f, 0.95f), halfW, halfD, roomRect, scale, 1.8f);
                }

                // 7. System Line Printers (1403 / 3211)
                if (mgr.Printers != null)
                {
                    for (int i = 0; i < mgr.Printers.Count; i++)
                    {
                        var p = mgr.Printers[i];
                        if (p == null || !p.gameObject.activeInHierarchy) continue;
                        string pLabel = !string.IsNullOrEmpty(p.CuuAddress) ? p.CuuAddress : "PRT";
                        DrawMapDevice(p, pLabel, 1.25f, 0.85f, new Color(0.78f, 0.82f, 0.86f, 0.95f), halfW, halfD, roomRect, scale, 1.4f);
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
                        DrawMapDevice(cp, cpLabel, 0.85f, 0.75f, new Color(0.72f, 0.80f, 0.90f, 0.95f), halfW, halfD, roomRect, scale, 1.3f);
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
                        DrawMapDevice(term, tmLabel, 1.05f, 0.80f, new Color(0.18f, 0.66f, 0.36f, 0.95f), halfW, halfD, roomRect, scale, 1.35f);
                    }
                }

                // 10. 3505 Card Reader & 3525 Card Punch
                if (mgr.CardUnit != null && mgr.CardUnit.gameObject.activeInHierarchy)
                {
                    string rLabel = !string.IsNullOrEmpty(mgr.CardUnit.ReaderCuu) ? mgr.CardUnit.ReaderCuu : "000C";
                    DrawMapDevice(mgr.CardUnit, $"RDR {rLabel}", 1.15f, 0.80f, new Color(0.58f, 0.34f, 0.80f, 0.95f), halfW, halfD, roomRect, scale, 1.4f);
                }
                if (mgr.CardPunchUnit != null && mgr.CardPunchUnit.gameObject.activeInHierarchy)
                {
                    string puLabel = !string.IsNullOrEmpty(mgr.CardPunchUnit.PunchCuu) ? mgr.CardPunchUnit.PunchCuu : "000D";
                    DrawMapDevice(mgr.CardPunchUnit, $"PCH {puLabel}", 1.15f, 0.80f, new Color(0.58f, 0.34f, 0.80f, 0.95f), halfW, halfD, roomRect, scale, 1.4f);
                }

                // 11. IBM Z Network Racks (when active)
                if (mgr.FiconDirectorRack != null && mgr.FiconDirectorRack.gameObject.activeInHierarchy)
                    DrawMapDevice(mgr.FiconDirectorRack, "FICON", 0.95f, 1.0f, new Color(0.32f, 0.50f, 0.72f, 0.95f), halfW, halfD, roomRect, scale, 1.4f);
                if (mgr.EthernetSwitchRack != null && mgr.EthernetSwitchRack.gameObject.activeInHierarchy)
                    DrawMapDevice(mgr.EthernetSwitchRack, "OSA", 0.95f, 1.0f, new Color(0.32f, 0.50f, 0.72f, 0.95f), halfW, halfD, roomRect, scale, 1.4f);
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

                // Facing pointer tick
                float dirX = px + pf.x * 12f;
                float dirY = py - pf.z * 12f;
                DrawMapSolidRect(new Rect(dirX - 3f, dirY - 3f, 6f, 6f), new Color(0.35f, 1.0f, 0.95f, 1.0f));

                // Player dot
                DrawMapSolidRect(new Rect(px - 6f, py - 6f, 12f, 12f), new Color(0.20f, 1.0f, 0.45f, 1.0f));
                DrawMapBorder(new Rect(px - 6f, py - 6f, 12f, 12f), 1.5f, Color.black);
                GUI.Label(new Rect(px - 20f, py + 7f, 40f, 14f), "YOU", _mapLabelStyle);
            }

            // Bottom legend + hover status bar
            float footerY = canvasOuter.yMax + 8f;
            DrawMapLegend(new Rect(14f, footerY, winW - 28f, 24f));
            GUI.Label(new Rect(14f, footerY + 26f, winW - 28f, 22f), _mapHoverInfo);

            GUILayout.EndArea();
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

        private void DrawMapDevice(BaseDeviceUnit unit, string shortLabel, float wMeters, float dMeters,
            Color fillColor, float halfW, float halfD, Rect roomRect, float scale, float teleportStandOff)
        {
            Vector3 wp = unit.transform.position;
            float cx = WorldToMapX(wp.x, halfW, roomRect);
            float cy = WorldToMapY(wp.z, halfD, roomRect);

            // Account for 90° / 270° cabinet yaw when sizing the 2D footprint
            float yaw = Mathf.Repeat(unit.transform.eulerAngles.y, 360f);
            bool sideways = (yaw > 45f && yaw < 135f) || (yaw > 225f && yaw < 315f);
            float mapMetersW = sideways ? dMeters : wMeters;
            float mapMetersD = sideways ? wMeters : dMeters;

            float rw = Mathf.Max(34f, mapMetersW * scale);
            float rh = Mathf.Max(20f, mapMetersD * scale);
            var r = new Rect(cx - rw * 0.5f, cy - rh * 0.5f, rw, rh);

            bool hovered = r.Contains(Event.current.mousePosition);
            if (hovered)
            {
                _mapHoverInfo = $"{unit.DisplayName}  —  {unit.StatusSummary}   (Click to teleport here)";
                DrawMapSolidRect(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), new Color(1f, 1f, 1f, 0.92f));
            }

            DrawMapSolidRect(r, fillColor);
            DrawMapBorder(r, 1f, new Color(0.05f, 0.09f, 0.14f, 0.95f));

            // Dark text on bright silver printer blocks for crisp contrast
            bool lightFill = (fillColor.r * 0.3f + fillColor.g * 0.6f + fillColor.b * 0.1f) > 0.65f;
            Color prevText = _mapLabelStyle.normal.textColor;
            _mapLabelStyle.normal.textColor = lightFill ? new Color(0.08f, 0.10f, 0.14f) : Color.white;
            GUI.Label(r, shortLabel, _mapLabelStyle);
            _mapLabelStyle.normal.textColor = prevText;

            if (hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                Event.current.Use();
                TeleportInFrontOfDevice(unit, teleportStandOff, halfW, halfD);
                CloseAllPanels();
            }
        }

        private void TeleportInFrontOfDevice(BaseDeviceUnit unit, float standOff, float halfW, float halfD)
        {
            if (unit == null)
                return;
            if (_fpsController == null)
                _fpsController = FindAnyObjectByType<FirstPersonController>();
            if (_fpsController == null)
                return;

            // Stand in front of the device's forward face (fallback toward room center if close to wall)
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
            x = DrawLegendChip(x, rect.y, new Color(0.58f, 0.34f, 0.80f), "Card Rdr/Pch");
            x = DrawLegendChip(x, rect.y, new Color(0.20f, 1.0f, 0.45f), "You");
            DrawLegendChip(x, rect.y, new Color(1.0f, 0.92f, 0.55f), "Patch");
        }

        private float DrawLegendChip(float x, float y, Color c, string label)
        {
            DrawMapSolidRect(new Rect(x, y + 4f, 12f, 12f), c);
            DrawMapBorder(new Rect(x, y + 4f, 12f, 12f), 1f, new Color(0f, 0f, 0f, 0.7f));
            GUI.Label(new Rect(x + 16f, y, 76f, 20f), label);
            return x + 16f + Mathf.Max(54f, label.Length * 7.2f + 14f);
        }

        private void DrawMapSolidRect(Rect r, Color c)
        {
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = prev;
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
