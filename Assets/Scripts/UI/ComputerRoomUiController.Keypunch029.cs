using System;
using System.Collections.Generic;
using System.IO;
using ComputerRoom.Devices;
using UnityEngine;

namespace ComputerRoom.UI
{
    public partial class ComputerRoomUiController
    {
        private GUIStyle _kpCardCharStyle;
        private GUIStyle _kpCardTinyStyle;
        private GUIStyle _kpRowLblStyle;
        private GUIStyle _kpMonoListStyle;

        private string _kpFileNameInput = "myjob.jcl";
        private bool _kpTrimTrailing = true;
        private string _kpFeedback = "";
        private int _kpSelectedStackerIdx = -1;
        private Vector2 _kpStackerScroll;
        private Vector2 _kpLoadListScroll;
        private List<string> _kpSavedFiles = new List<string>();
        private bool _kpFilesScanned;

        private void EnsureKeypunchStyles()
        {
            if (_kpCardCharStyle != null)
                return;

            _kpCardCharStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = 11,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            _kpCardCharStyle.normal.textColor = new Color(0.10f, 0.10f, 0.12f);

            _kpCardTinyStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 8,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };
            _kpCardTinyStyle.normal.textColor = new Color(0.46f, 0.41f, 0.32f, 0.70f);

            _kpRowLblStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleRight,
                fontSize = 9,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(0, 2, 0, 0)
            };
            _kpRowLblStyle.normal.textColor = new Color(0.42f, 0.37f, 0.28f, 0.90f);

            _kpMonoListStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = false,
                alignment = TextAnchor.MiddleLeft
            };
            if (_printerMonoStyle != null && _printerMonoStyle.font != null)
                _kpMonoListStyle.font = _printerMonoStyle.font;
        }

        private void DrawKeypunch029Body(Keypunch029Unit kp)
        {
            EnsureKeypunchStyles();
            if (!_kpFilesScanned)
            {
                _kpSavedFiles = Keypunch029Unit.ListSavedDeckFiles();
                _kpFilesScanned = true;
            }

            // Capture direct keypunch typing whenever the filename input field is NOT focused
            HandleKeypunchKeyboardInput(kp);

            // Header status strip
            GUILayout.BeginHorizontal(GUI.skin.box);
            GUILayout.Label($"IBM 029 CARD PUNCH  •  {kp.StatusText}", _subHeaderStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label("Type directly to punch • Enter=REL • Tab=SKIP • F2=DUP • Arrows/Click=Col");
            GUILayout.EndHorizontal();

            GUILayout.Space(4);

            // Live 80-Column IBM 5081 Manila Punch Card Visual
            Rect cardOuter = GUILayoutUtility.GetRect(820f, 214f, GUILayout.ExpandWidth(true), GUILayout.Height(214f));
            DrawPunchCard5081Canvas(cardOuter, kp);

            GUILayout.Space(4);

            // Row 1: Physical 029 Toggle Switches + Function Keys
            GUILayout.BeginHorizontal(GUI.skin.box);
            kp.AutoSkipDupEnabled = GUILayout.Toggle(kp.AutoSkipDupEnabled, " AUTO SKIP/DUP", GUILayout.Width(124));
            bool nextProg = GUILayout.Toggle(kp.ProgramControlEnabled, " PROG DRUM", GUILayout.Width(104));
            if (nextProg != kp.ProgramControlEnabled)
            {
                kp.ProgramControlEnabled = nextProg;
                if (nextProg) kp.ExecuteProgramDrumAutoActions();
            }
            kp.AutoFeedEnabled = GUILayout.Toggle(kp.AutoFeedEnabled, " AUTO FEED", GUILayout.Width(96));
            kp.PrintEnabled = GUILayout.Toggle(kp.PrintEnabled, " PRINT", GUILayout.Width(68));

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("FEED / REG", GUILayout.Height(24), GUILayout.Width(86)))
            {
                GUI.FocusControl(null);
                kp.FeedAndRegisterCard();
            }
            GUI.backgroundColor = new Color(0.24f, 0.62f, 0.90f);
            if (GUILayout.Button("REL (Enter)", GUILayout.Height(24), GUILayout.Width(92)))
            {
                GUI.FocusControl(null);
                kp.ReleaseCard();
            }
            GUI.backgroundColor = Color.white;
            if (GUILayout.Button("DUP (F2)", GUILayout.Height(24), GUILayout.Width(76)))
            {
                GUI.FocusControl(null);
                kp.DuplicateKey();
            }
            if (GUILayout.Button("SKIP (Tab)", GUILayout.Height(24), GUILayout.Width(82)))
            {
                GUI.FocusControl(null);
                kp.SkipField();
            }
            if (GUILayout.Button("Clear Card", GUILayout.Height(24), GUILayout.Width(82)))
            {
                GUI.FocusControl(null);
                kp.ClearCurrentCard();
            }
            GUILayout.EndHorizontal();

            // Row 2: Program Drum Card Presets
            GUILayout.BeginHorizontal(GUI.skin.box);
            GUILayout.Label($"Program Drum ({kp.ActiveProgramPreset}):", GUILayout.Width(215));
            if (GUILayout.Button("Free (Off)", GUILayout.Height(22), GUILayout.Width(76))) { GUI.FocusControl(null); kp.LoadProgramPreset("FREE"); }
            if (GUILayout.Button("JCL", GUILayout.Height(22), GUILayout.Width(58))) { GUI.FocusControl(null); kp.LoadProgramPreset("JCL"); }
            if (GUILayout.Button("COBOL", GUILayout.Height(22), GUILayout.Width(68))) { GUI.FocusControl(null); kp.LoadProgramPreset("COBOL"); }
            if (GUILayout.Button("FORTRAN", GUILayout.Height(22), GUILayout.Width(78))) { GUI.FocusControl(null); kp.LoadProgramPreset("FORTRAN"); }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Mount Current Card on Drum", GUILayout.Height(22), GUILayout.Width(190)))
            {
                GUI.FocusControl(null);
                kp.MountCurrentCardOnDrum();
                _kpFeedback = "Mounted current card onto the 029 Program Drum.";
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4);

            // Row 3: Split Output Stacker Deck (left) + Save/Load Card Reader Folder (right)
            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));

            // Left: Output Stacker Deck
            GUILayout.BeginVertical(GUI.skin.box, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Output Stacker ({kp.StackerDeck.Count} cards)", _subHeaderStyle);
            GUILayout.FlexibleSpace();
            bool hasSel = _kpSelectedStackerIdx >= 0 && _kpSelectedStackerIdx < kp.StackerDeck.Count;
            GUI.enabled = hasSel;
            if (GUILayout.Button("Edit", GUILayout.Width(48), GUILayout.Height(21)))
            {
                GUI.FocusControl(null);
                kp.PullCardFromStackerToEdit(_kpSelectedStackerIdx);
                _kpSelectedStackerIdx = -1;
            }
            if (GUILayout.Button("↑", GUILayout.Width(26), GUILayout.Height(21)))
            {
                kp.MoveStackerCard(_kpSelectedStackerIdx, -1);
                _kpSelectedStackerIdx = Mathf.Max(0, _kpSelectedStackerIdx - 1);
            }
            if (GUILayout.Button("↓", GUILayout.Width(26), GUILayout.Height(21)))
            {
                kp.MoveStackerCard(_kpSelectedStackerIdx, 1);
                _kpSelectedStackerIdx = Mathf.Min(kp.StackerDeck.Count - 1, _kpSelectedStackerIdx + 1);
            }
            if (GUILayout.Button("Del", GUILayout.Width(40), GUILayout.Height(21)))
            {
                kp.DeleteStackerCard(_kpSelectedStackerIdx);
                _kpSelectedStackerIdx = Mathf.Clamp(_kpSelectedStackerIdx, -1, kp.StackerDeck.Count - 1);
            }
            GUI.enabled = kp.StackerDeck.Count > 0;
            if (GUILayout.Button("Clear", GUILayout.Width(50), GUILayout.Height(21)))
            {
                kp.ClearDeck();
                _kpSelectedStackerIdx = -1;
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            _kpStackerScroll = GUILayout.BeginScrollView(_kpStackerScroll, GUILayout.ExpandHeight(true));
            if (kp.StackerDeck.Count == 0)
            {
                GUILayout.Label("(Stacker empty — type on the 5081 card above and press Enter / REL to stack cards.)");
            }
            else
            {
                for (int i = 0; i < kp.StackerDeck.Count; i++)
                {
                    bool sel = i == _kpSelectedStackerIdx;
                    string preview = kp.StackerDeck[i].TrimEnd();
                    string rowText = $"{(sel ? "▶ " : "  ")}{i + 1:000}: {preview}";
                    if (GUILayout.Button(rowText, _kpMonoListStyle))
                    {
                        GUI.FocusControl(null);
                        _kpSelectedStackerIdx = i;
                    }
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            // Right: Save / Load Deck (.jcl / .txt in Card Reader Folder)
            GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(310f), GUILayout.ExpandHeight(true));
            GUILayout.Label("Card Reader Deck Save / Load", _subHeaderStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("File:", GUILayout.Width(34));
            GUI.SetNextControlName("KP029_FileName");
            _kpFileNameInput = GUILayout.TextField(_kpFileNameInput ?? "");
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            _kpTrimTrailing = GUILayout.Toggle(_kpTrimTrailing, " Trim trailing spaces", GUILayout.Width(150));
            GUI.backgroundColor = new Color(0.22f, 0.70f, 0.36f);
            if (GUILayout.Button("Save Deck", GUILayout.Height(24)))
            {
                GUI.FocusControl(null);
                if (kp.SaveDeckToFile(_kpFileNameInput, _kpTrimTrailing, includeCurrentCardIfNonEmpty: true, out string res))
                {
                    _kpFeedback = $"Saved: {Path.GetFileName(res)} (ready in 3505 Card Reader!)";
                    _kpSavedFiles = Keypunch029Unit.ListSavedDeckFiles();
                }
                else
                {
                    _kpFeedback = $"Save failed: {res}";
                }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_kpFeedback))
                GUILayout.Label(_kpFeedback);

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Saved Decks ({_kpSavedFiles.Count}):");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Refresh", GUILayout.Width(64), GUILayout.Height(20)))
                _kpSavedFiles = Keypunch029Unit.ListSavedDeckFiles();
            GUILayout.EndHorizontal();

            _kpLoadListScroll = GUILayout.BeginScrollView(_kpLoadListScroll, GUILayout.ExpandHeight(true));
            for (int i = 0; i < _kpSavedFiles.Count; i++)
            {
                string fname = _kpSavedFiles[i];
                if (GUILayout.Button("  " + fname, GUI.skin.label))
                {
                    GUI.FocusControl(null);
                    _kpFileNameInput = fname;
                    if (kp.LoadDeckFromFile(fname, append: false, out string msg))
                        _kpFeedback = msg;
                    else
                        _kpFeedback = $"Load failed: {msg}";
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
        }

        private void HandleKeypunchKeyboardInput(Keypunch029Unit kp)
        {
            var ev = Event.current;
            if (ev == null || ev.type != EventType.KeyDown)
                return;

            // Let filename TextField handle typing when focused
            if (GUI.GetNameOfFocusedControl() == "KP029_FileName")
                return;

            if (ev.keyCode == KeyCode.Escape)
                return; // Let global Esc close modal

            if (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter)
            {
                kp.ReleaseCard();
                ev.Use();
                return;
            }
            if (ev.keyCode == KeyCode.Tab)
            {
                kp.SkipField();
                ev.Use();
                return;
            }
            if (ev.keyCode == KeyCode.F2)
            {
                kp.DuplicateKey();
                ev.Use();
                return;
            }
            if (ev.keyCode == KeyCode.Backspace)
            {
                kp.Backspace();
                ev.Use();
                return;
            }
            if (ev.keyCode == KeyCode.LeftArrow)
            {
                kp.MoveColumn(-1);
                ev.Use();
                return;
            }
            if (ev.keyCode == KeyCode.RightArrow)
            {
                kp.MoveColumn(1);
                ev.Use();
                return;
            }
            if (ev.keyCode == KeyCode.Home)
            {
                kp.SetColumn(0);
                ev.Use();
                return;
            }

            char ch = ev.character;
            if (ch >= 32 && ch <= 126 && !ev.control && !ev.alt)
            {
                kp.TypeChar(ch);
                ev.Use();
            }
        }

        private void DrawPunchCard5081Canvas(Rect outer, Keypunch029Unit kp)
        {
            // Dark desk backdrop
            DrawMapSolidRect(outer, new Color(0.07f, 0.09f, 0.12f, 1f));

            const float pad = 8f;
            Rect r = new Rect(outer.x + pad, outer.y + pad, Mathf.Max(120f, outer.width - pad * 2f), Mathf.Max(120f, outer.height - pad * 2f));

            // Classic IBM 5081 manila card stock + top stripe band + clipped top-left corner accent
            Color manila = new Color(0.92f, 0.86f, 0.71f, 1f);
            Color stripe = new Color(0.84f, 0.77f, 0.60f, 1f);
            Color borderCol = new Color(0.42f, 0.37f, 0.28f, 1f);
            Color holeCol = new Color(0.09f, 0.10f, 0.12f, 1f);

            DrawMapSolidRect(r, manila);
            // Clipped top-left corner visual notch
            DrawMapSolidRect(new Rect(r.x, r.y, 16f, 16f), new Color(0.07f, 0.09f, 0.12f, 1f));
            DrawMapSolidRect(new Rect(r.x + 16f, r.y + 2f, r.width - 18f, 20f), stripe);
            DrawMapBorder(r, 1.5f, borderCol);

            float leftPad = 32f;
            float rightPad = 12f;
            float colsW = Mathf.Max(80f, r.width - leftPad - rightPad);
            float colW = colsW / Keypunch029Unit.CardColumns;
            float topTextY = r.y + 2f;
            float gridTop = r.y + 34f;
            float gridH = Mathf.Max(60f, r.height - 42f);
            float rowH = gridH / 12f;

            // Click on card to move column cursor
            var ev = Event.current;
            if (ev != null && ev.type == EventType.MouseDown && ev.button == 0 && r.Contains(ev.mousePosition))
            {
                GUI.FocusControl(null);
                float relX = ev.mousePosition.x - (r.x + leftPad);
                if (relX >= 0f && relX <= colsW)
                {
                    int clickedCol = Mathf.Clamp((int)((relX / colsW) * Keypunch029Unit.CardColumns), 0, Keypunch029Unit.CardColumns - 1);
                    kp.SetColumn(clickedCol);
                    ev.Use();
                }
            }

            // Subtle JCL col 72 (continuation) & cols 73..80 (sequence) highlights
            float x72 = r.x + leftPad + 71 * colW;
            DrawMapSolidRect(new Rect(x72, gridTop - 8f, colW, gridH + 10f), new Color(0.85f, 0.55f, 0.20f, 0.16f));
            DrawMapSolidRect(new Rect(x72 + colW, gridTop - 8f, colW * 8f, gridH + 10f), new Color(0.25f, 0.52f, 0.85f, 0.12f));

            // Active column red indicator band
            if (kp.CardRegistered)
            {
                float curX = r.x + leftPad + kp.CurrentCol * colW;
                DrawMapSolidRect(new Rect(curX, r.y + 2f, colW, r.height - 4f), new Color(0.95f, 0.26f, 0.20f, 0.22f));
                DrawMapSolidRect(new Rect(curX, r.y + 2f, 1.5f, r.height - 4f), new Color(0.92f, 0.22f, 0.18f, 0.92f));
            }

            // Left-side 12-row labels (12, 11, 0, 1..9)
            string[] rowNames = { "12", "11", "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
            for (int row = 0; row < 12; row++)
            {
                float ry = gridTop + row * rowH;
                GUI.Label(new Rect(r.x + 2f, ry, leftPad - 6f, rowH), rowNames[row], _kpRowLblStyle);
            }

            string cardText = kp.GetCurrentCardText();
            string progText = kp.GetProgramCardText();
            float holeW = Mathf.Clamp(colW * 0.62f, 3f, 8f);
            float holeH = Mathf.Clamp(rowH * 0.68f, 4f, 10f);

            for (int c = 0; c < Keypunch029Unit.CardColumns; c++)
            {
                float cx = r.x + leftPad + c * colW;
                char ch = cardText[c];

                // Column number ticks (1, 10, 20 .. 80)
                if ((c + 1) % 10 == 0 || c == 0)
                    GUI.Label(new Rect(cx - 5f, gridTop - 12f, colW + 10f, 11f), (c + 1).ToString(), _kpCardTinyStyle);

                // Program Drum field marker along bottom edge when PROG DRUM is ON
                if (kp.ProgramControlEnabled && progText[c] != ' ')
                {
                    char pc = progText[c];
                    Color pCol = (pc == '-' || pc == 'J') ? new Color(0.85f, 0.25f, 0.20f, 0.85f)
                        : ((pc == '0' || pc == '/') ? new Color(0.16f, 0.52f, 0.85f, 0.85f)
                        : new Color(0.22f, 0.58f, 0.30f, 0.70f));
                    DrawMapSolidRect(new Rect(cx + 1f, r.yMax - 6f, Mathf.Max(2f, colW - 2f), 4f), pCol);
                }

                // Top-edge interpreted character (when PRINT switch is ON)
                if (kp.PrintEnabled && ch != ' ')
                    GUI.Label(new Rect(cx - 1f, topTextY, colW + 2f, 20f), ch.ToString(), _kpCardCharStyle);

                // 12-row Hollerith punch holes
                int mask = Keypunch029Unit.GetHollerithMask(ch);
                if (mask != 0)
                {
                    float hx = cx + (colW - holeW) * 0.5f;
                    for (int row = 0; row < 12; row++)
                    {
                        if ((mask & (1 << row)) != 0)
                        {
                            float ry = gridTop + row * rowH;
                            DrawMapSolidRect(new Rect(hx, ry + (rowH - holeH) * 0.5f, holeW, holeH), holeCol);
                        }
                    }
                }
            }
        }
    }
}
