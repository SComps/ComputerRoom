using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Wall-mounted data-center digital LED marquee displaying Hercules uptime
    /// with caption "SINCE LAST IPL". Synced once on startup from Hercules `uptime`
    /// and ticked locally every second thereafter with zero network overhead.
    /// </summary>
    public class IplUptimeSign : MonoBehaviour
    {
        private const int TexW = 512;
        private const int TexH = 144;

        private Texture2D _displayTex;
        private Material _casingMat;
        private Material _trimMat;
        private Material _faceMat;
        private Color32[] _pixels;
        private TimeSpan _baseUptime = TimeSpan.Zero;
        private float _syncRealtime;
        private int _lastRenderedSecond = -1;

        public static IplUptimeSign CreateOnWall(Transform parent, Vector3 position, float yawDegrees)
        {
            var go = new GameObject("IplUptimeDigitalSign");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            var sign = go.AddComponent<IplUptimeSign>();
            sign.BuildHousing();
            return sign;
        }

        private void BuildHousing()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            _casingMat = new Material(shader);
            _casingMat.SetColor("_BaseColor", new Color(0.08f, 0.085f, 0.095f));
            _casingMat.SetFloat("_Metallic", 0.35f);
            _casingMat.SetFloat("_Smoothness", 0.42f);

            _trimMat = new Material(shader);
            _trimMat.SetColor("_BaseColor", new Color(0.68f, 0.70f, 0.73f));
            _trimMat.SetFloat("_Metallic", 0.80f);
            _trimMat.SetFloat("_Smoothness", 0.65f);

            // Outer black aluminum marquee housing (1.64m W x 0.46m H x 0.08m D)
            MakeBox("Housing", transform, Vector3.zero, new Vector3(1.64f, 0.46f, 0.08f), _casingMat);
            MakeBox("TrimTop", transform, new Vector3(0f,  0.235f, 0.005f), new Vector3(1.66f, 0.016f, 0.09f), _trimMat);
            MakeBox("TrimBot", transform, new Vector3(0f, -0.235f, 0.005f), new Vector3(1.66f, 0.016f, 0.09f), _trimMat);

            _displayTex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false);
            _displayTex.filterMode = FilterMode.Bilinear;
            _displayTex.wrapMode = TextureWrapMode.Clamp;
            _pixels = new Color32[TexW * TexH];

            _faceMat = new Material(shader);
            _faceMat.SetColor("_BaseColor", Color.white);
            _faceMat.SetTexture("_BaseMap", _displayTex);
            _faceMat.mainTexture = _displayTex;
            _faceMat.SetFloat("_Metallic", 0.05f);
            _faceMat.SetFloat("_Smoothness", 0.55f);
            _faceMat.EnableKeyword("_EMISSION");
            _faceMat.SetTexture("_EmissionMap", _displayTex);
            _faceMat.SetColor("_EmissionColor", new Color(1.35f, 1.35f, 1.35f));

            var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.name = "LedFace";
            face.transform.SetParent(transform, false);
            // Quad faces -Z in Unity, so rotate 180° around Y to face +Z (matching housing front)
            face.transform.localPosition = new Vector3(0f, 0f, 0.043f);
            face.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            face.transform.localScale = new Vector3(1.56f, 0.40f, 1f);
            var col = face.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var r = face.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = _faceMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            _syncRealtime = Time.realtimeSinceStartup;
            RenderDisplay(TimeSpan.Zero);
        }

        private static void MakeBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }

        public void SetSyncedUptime(TimeSpan uptime)
        {
            _baseUptime = uptime < TimeSpan.Zero ? TimeSpan.Zero : uptime;
            _syncRealtime = Time.realtimeSinceStartup;
            _lastRenderedSecond = -1;
            RenderDisplay(_baseUptime);
        }

        public void ResetForIpl()
        {
            SetSyncedUptime(TimeSpan.Zero);
        }

        private void OnDestroy()
        {
            if (_displayTex != null) Destroy(_displayTex);
            if (_casingMat != null) Destroy(_casingMat);
            if (_trimMat != null) Destroy(_trimMat);
            if (_faceMat != null) Destroy(_faceMat);
        }

        private void Update()
        {
            if (_displayTex == null) return;
            double elapsed = Math.Max(0.0, Time.realtimeSinceStartup - _syncRealtime);
            var current = _baseUptime + TimeSpan.FromSeconds(elapsed);
            int wholeSec = (int)current.TotalSeconds;
            if (wholeSec != _lastRenderedSecond)
            {
                _lastRenderedSecond = wholeSec;
                RenderDisplay(current);
            }
        }

        private void RenderDisplay(TimeSpan ts)
        {
            var bg = new Color32(10, 11, 13, 255);
            var border = new Color32(28, 30, 35, 255);
            for (int y = 0; y < TexH; y++)
            {
                bool isBorder = y < 3 || y >= TexH - 3;
                for (int x = 0; x < TexW; x++)
                {
                    _pixels[y * TexW + x] = (isBorder || x < 3 || x >= TexW - 3) ? border : bg;
                }
            }

            // Header caption: "SINCE LAST IPL" in warm amber LED dot-matrix
            DrawText5x7("SINCE LAST IPL", 122, TexH - 34, 3, new Color32(255, 196, 64, 255));

            // Subtle divider line
            for (int x = 22; x < TexW - 22; x++)
                _pixels[(TexH - 44) * TexW + x] = new Color32(55, 26, 18, 255);

            // 7-Segment LED Readout: "023D 23:35:07" (days + HH:MM:SS)
            int totalDays = Math.Max(0, (int)ts.TotalDays);
            string daysStr = totalDays > 999 ? totalDays.ToString() : totalDays.ToString("000");
            string timeStr = $"{daysStr}D {ts.Hours:00}:{ts.Minutes:00}:{ts.Seconds:00}";

            var ledLit   = new Color32(255, 58, 34, 255);
            var ledGhost = new Color32(34, 12, 10, 255);

            int curX = 24;
            int baseY = 18;
            foreach (char ch in timeStr)
            {
                if (ch == ' ')
                {
                    curX += 18;
                }
                else if (ch == ':')
                {
                    bool blink = (ts.Seconds % 2) == 0;
                    var dotCol = blink ? ledLit : new Color32(120, 24, 16, 255);
                    FillRect(curX + 4, baseY + 18, 8, 8, dotCol);
                    FillRect(curX + 4, baseY + 46, 8, 8, dotCol);
                    curX += 20;
                }
                else if (ch == 'D')
                {
                    DrawText5x7("D", curX + 2, baseY + 12, 5, new Color32(255, 145, 42, 255));
                    curX += 32;
                }
                else
                {
                    DrawSevenSegment(ch, curX, baseY, 34, 68, 6, ledLit, ledGhost);
                    curX += 42;
                }
            }

            _displayTex.SetPixels32(_pixels);
            _displayTex.Apply(false);
        }

        private void DrawSevenSegment(char digit, int x, int y, int w, int h, int t, Color32 lit, Color32 ghost)
        {
            // Bitmask: bit0=top(A), bit1=topRight(B), bit2=botRight(C), bit3=bot(D), bit4=botLeft(E), bit5=topLeft(F), bit6=mid(G)
            int mask;
            switch (digit)
            {
                case '0': mask = 0b0111111; break;
                case '1': mask = 0b0000110; break;
                case '2': mask = 0b1011011; break;
                case '3': mask = 0b1001111; break;
                case '4': mask = 0b1100110; break;
                case '5': mask = 0b1101101; break;
                case '6': mask = 0b1111101; break;
                case '7': mask = 0b0000111; break;
                case '8': mask = 0b1111111; break;
                case '9': mask = 0b1101111; break;
                default:  mask = 0; break;
            }

            int halfH = h / 2;
            // A (top)
            FillRect(x + t, y + h - t, w - 2 * t, t, (mask & 1) != 0 ? lit : ghost);
            // B (top-right)
            FillRect(x + w - t, y + halfH + 1, t, halfH - t - 1, (mask & 2) != 0 ? lit : ghost);
            // C (bot-right)
            FillRect(x + w - t, y + t, t, halfH - t - 1, (mask & 4) != 0 ? lit : ghost);
            // D (bottom)
            FillRect(x + t, y, w - 2 * t, t, (mask & 8) != 0 ? lit : ghost);
            // E (bot-left)
            FillRect(x, y + t, t, halfH - t - 1, (mask & 16) != 0 ? lit : ghost);
            // F (top-left)
            FillRect(x, y + halfH + 1, t, halfH - t - 1, (mask & 32) != 0 ? lit : ghost);
            // G (middle)
            FillRect(x + t, y + halfH - t / 2, w - 2 * t, t, (mask & 64) != 0 ? lit : ghost);
        }

        private void FillRect(int rx, int ry, int rw, int rh, Color32 col)
        {
            int x0 = Mathf.Clamp(rx, 0, TexW);
            int x1 = Mathf.Clamp(rx + rw, 0, TexW);
            int y0 = Mathf.Clamp(ry, 0, TexH);
            int y1 = Mathf.Clamp(ry + rh, 0, TexH);
            for (int y = y0; y < y1; y++)
            {
                int row = y * TexW;
                for (int x = x0; x < x1; x++)
                    _pixels[row + x] = col;
            }
        }

        private void DrawText5x7(string text, int startX, int startY, int scale, Color32 col)
        {
            int cx = startX;
            foreach (char ch in text)
            {
                string[] g = GetGlyph(ch);
                for (int row = 0; row < 7; row++)
                {
                    for (int c = 0; c < 5; c++)
                    {
                        if (g[row][c] == '#')
                            FillRect(cx + c * scale, startY + (6 - row) * scale, scale, scale, col);
                    }
                }
                cx += 6 * scale;
            }
        }

        private static string[] GetGlyph(char ch)
        {
            switch (char.ToUpperInvariant(ch))
            {
                case 'S': return new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." };
                case 'I': return new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "#####" };
                case 'N': return new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" };
                case 'C': return new[] { ".####", "#....", "#....", "#....", "#....", "#....", ".####" };
                case 'E': return new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" };
                case 'L': return new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" };
                case 'A': return new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
                case 'T': return new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." };
                case 'P': return new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." };
                case 'D': return new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." };
                default:  return new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." };
            }
        }
    }
}
