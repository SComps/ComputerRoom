using System.Collections.Generic;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Compact printed labeler-tape strip rendered as a normal depth-tested Lit mesh
    /// (no TextMesh / GUI shader, so labels never show through other cabinets).
    /// Renders anti-aliased sans-serif monospace black lettering on white vinyl tape.
    /// </summary>
    public sealed class DymoLabel : MonoBehaviour
    {
        private const int TexHeight = 48;         // high-res vertical pixels for crisp sans-serif strokes
        private const int CharAdvancePx = 26;     // fixed monospace advance per character
        private const int PadXPx = 14;
        private const float StripHeight = 0.021f; // compact ~21 mm labeler tape height

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");

        private Transform _backing;
        private Transform _face;
        private Material _backingMat;
        private Material _faceMat;
        private Texture2D _texture;
        private string _lastText;
        private Color _lastColor;

        public static DymoLabel Create(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var label = go.AddComponent<DymoLabel>();
            label.EnsureBuilt();
            return label;
        }

        private void EnsureBuilt()
        {
            if (_backing != null && _face != null && _backingMat != null && _faceMat != null)
                return;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            _backing = transform.Find("DymoTapeBody");
            if (_backing == null)
            {
                var backingGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                backingGo.name = "DymoTapeBody";
                backingGo.transform.SetParent(transform, false);
                Destroy(backingGo.GetComponent<Collider>());
                _backing = backingGo.transform;
            }
            if (_backingMat == null)
            {
                _backingMat = new Material(shader);
                if (_backingMat.HasProperty(SmoothnessId)) _backingMat.SetFloat(SmoothnessId, 0.45f);
            }
            _backing.GetComponent<Renderer>().sharedMaterial = _backingMat;

            _face = transform.Find("DymoTapeFace");
            if (_face == null)
            {
                var faceGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                faceGo.name = "DymoTapeFace";
                faceGo.transform.SetParent(transform, false);
                faceGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                Destroy(faceGo.GetComponent<Collider>());
                _face = faceGo.transform;
            }
            if (_faceMat == null)
            {
                _faceMat = new Material(shader);
                if (_faceMat.HasProperty(SmoothnessId)) _faceMat.SetFloat(SmoothnessId, 0.40f);
                if (_faceMat.HasProperty(MetallicId)) _faceMat.SetFloat(MetallicId, 0.0f);
                if (_faceMat.HasProperty(BaseColorId)) _faceMat.SetColor(BaseColorId, Color.white);
            }
            var faceRenderer = _face.GetComponent<Renderer>();
            faceRenderer.sharedMaterial = _faceMat;
            faceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void SetLabel(string text, Color tapeColor)
        {
            EnsureBuilt();
            text = string.IsNullOrEmpty(text) ? " " : text.ToUpperInvariant();
            if (text == _lastText && tapeColor == _lastColor && _texture != null)
                return;
            _lastText = text;
            _lastColor = tapeColor;

            int texW = PadXPx * 2 + text.Length * CharAdvancePx;
            int texH = TexHeight;

            if (_texture == null || _texture.width != texW || _texture.height != texH)
            {
                if (_texture != null) Destroy(_texture);
                _texture = new Texture2D(texW, texH, TextureFormat.RGBA32, true)
                {
                    name = "DymoLabelTex",
                    filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    anisoLevel = 4
                };
            }

            var pixels = new Color32[texW * texH];
            Color32 tape = tapeColor;
            var border = new Color32(
                (byte)Mathf.Max(0, tape.r - 48),
                (byte)Mathf.Max(0, tape.g - 48),
                (byte)Mathf.Max(0, tape.b - 48), 255);

            // Clean white vinyl tape with subtle border so it stays crisp even on light cabinets
            for (int y = 0; y < texH; y++)
            {
                bool isEdgeY = y < 2 || y >= texH - 2;
                int off = y * texW;
                for (int x = 0; x < texW; x++)
                {
                    bool isEdge = isEdgeY || x < 2 || x >= texW - 2;
                    pixels[off + x] = isEdge ? border : tape;
                }
            }

            // Crisp black sans-serif monospace lettering
            var ink = new Color32(18, 18, 22, 255);
            const float glyphW = 16.5f;
            const float glyphH = 28.0f;
            const float yBottom = (TexHeight - glyphH) * 0.5f;
            const float strokeRadius = 2.05f;

            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == ' ') continue;
                if (!SansMonoGlyphs.TryGetValue(ch, out var strokes)) continue;

                float x0 = PadXPx + i * CharAdvancePx + (CharAdvancePx - glyphW) * 0.5f;
                for (int s = 0; s < strokes.Length; s += 4)
                {
                    float ax = x0 + strokes[s] * glyphW;
                    float ay = yBottom + strokes[s + 1] * glyphH;
                    float bx = x0 + strokes[s + 2] * glyphW;
                    float by = yBottom + strokes[s + 3] * glyphH;
                    DrawCapsule(pixels, texW, texH, ax, ay, bx, by, strokeRadius, ink);
                }
            }

            _texture.SetPixels32(pixels);
            _texture.Apply(true, false);

            if (_faceMat.HasProperty(BaseMapId)) _faceMat.SetTexture(BaseMapId, _texture);
            else _faceMat.mainTexture = _texture;
            if (_backingMat.HasProperty(BaseColorId)) _backingMat.SetColor(BaseColorId, tapeColor * 0.90f);
            else _backingMat.color = tapeColor * 0.90f;

            float width = StripHeight * texW / texH;
            const float thickness = 0.0020f;
            _backing.localScale = new Vector3(width, StripHeight, thickness);
            _backing.localPosition = new Vector3(0f, 0f, thickness * 0.5f);
            _face.localScale = new Vector3(width, StripHeight, 1f);
            _face.localPosition = new Vector3(0f, 0f, thickness + 0.0004f);
        }

        private static void DrawCapsule(Color32[] px, int w, int h, float ax, float ay, float bx, float by, float r, Color32 ink)
        {
            int minX = Mathf.Max(2, Mathf.FloorToInt(Mathf.Min(ax, bx) - r - 1.5f));
            int maxX = Mathf.Min(w - 3, Mathf.CeilToInt(Mathf.Max(ax, bx) + r + 1.5f));
            int minY = Mathf.Max(2, Mathf.FloorToInt(Mathf.Min(ay, by) - r - 1.5f));
            int maxY = Mathf.Min(h - 3, Mathf.CeilToInt(Mathf.Max(ay, by) + r + 1.5f));

            float vx = bx - ax;
            float vy = by - ay;
            float lenSq = vx * vx + vy * vy;

            for (int y = minY; y <= maxY; y++)
            {
                int rowOff = y * w;
                for (int x = minX; x <= maxX; x++)
                {
                    float wx = x - ax;
                    float wy = y - ay;
                    float t = lenSq > 1e-4f ? Mathf.Clamp01((wx * vx + wy * vy) / lenSq) : 0f;
                    float dx = wx - vx * t;
                    float dy = wy - vy * t;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((r + 0.6f - dist) / 1.2f);
                    if (alpha <= 0f) continue;

                    int idx = rowOff + x;
                    Color32 bg = px[idx];
                    px[idx] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Lerp(bg.r, ink.r, alpha)),
                        (byte)Mathf.RoundToInt(Mathf.Lerp(bg.g, ink.g, alpha)),
                        (byte)Mathf.RoundToInt(Mathf.Lerp(bg.b, ink.b, alpha)),
                        255);
                }
            }
        }

        // Clean geometric sans-serif monospace stroke definitions in normalized [0..1] glyph space (y=0 bottom, y=1 top)
        private static readonly Dictionary<char, float[]> SansMonoGlyphs = new Dictionary<char, float[]>
        {
            ['0'] = new[] { 0.15f,0.82f, 0.30f,1f,  0.30f,1f, 0.70f,1f,  0.70f,1f, 0.85f,0.82f,  0.85f,0.82f, 0.85f,0.18f,  0.85f,0.18f, 0.70f,0f,  0.70f,0f, 0.30f,0f,  0.30f,0f, 0.15f,0.18f,  0.15f,0.18f, 0.15f,0.82f,  0.22f,0.22f, 0.78f,0.78f },
            ['1'] = new[] { 0.25f,0.78f, 0.55f,1f,  0.55f,1f, 0.55f,0f },
            ['2'] = new[] { 0.15f,0.82f, 0.32f,1f,  0.32f,1f, 0.70f,1f,  0.70f,1f, 0.85f,0.82f,  0.85f,0.82f, 0.85f,0.62f,  0.85f,0.62f, 0.15f,0f,  0.15f,0f, 0.88f,0f },
            ['3'] = new[] { 0.18f,0.86f, 0.32f,1f,  0.32f,1f, 0.70f,1f,  0.70f,1f, 0.85f,0.84f,  0.85f,0.84f, 0.85f,0.64f,  0.85f,0.64f, 0.65f,0.52f,  0.40f,0.52f, 0.65f,0.52f,  0.65f,0.52f, 0.86f,0.38f,  0.86f,0.38f, 0.86f,0.16f,  0.86f,0.16f, 0.70f,0f,  0.70f,0f, 0.30f,0f,  0.30f,0f, 0.15f,0.16f },
            ['4'] = new[] { 0.70f,0f, 0.70f,1f,  0.70f,1f, 0.12f,0.32f,  0.12f,0.32f, 0.90f,0.32f },
            ['5'] = new[] { 0.84f,1f, 0.20f,1f,  0.20f,1f, 0.18f,0.54f,  0.18f,0.54f, 0.68f,0.54f,  0.68f,0.54f, 0.86f,0.38f,  0.86f,0.38f, 0.86f,0.16f,  0.86f,0.16f, 0.68f,0f,  0.68f,0f, 0.28f,0f,  0.28f,0f, 0.14f,0.14f },
            ['6'] = new[] { 0.80f,0.88f, 0.66f,1f,  0.66f,1f, 0.32f,1f,  0.32f,1f, 0.15f,0.80f,  0.15f,0.80f, 0.15f,0.18f,  0.15f,0.18f, 0.32f,0f,  0.32f,0f, 0.70f,0f,  0.70f,0f, 0.86f,0.18f,  0.86f,0.18f, 0.86f,0.42f,  0.86f,0.42f, 0.70f,0.58f,  0.70f,0.58f, 0.28f,0.58f,  0.28f,0.58f, 0.15f,0.44f },
            ['7'] = new[] { 0.14f,1f, 0.88f,1f,  0.88f,1f, 0.36f,0f },
            ['8'] = new[] { 0.30f,1f, 0.70f,1f,  0.70f,1f, 0.84f,0.84f,  0.84f,0.84f, 0.84f,0.66f,  0.84f,0.66f, 0.70f,0.52f,  0.70f,0.52f, 0.30f,0.52f,  0.30f,0.52f, 0.16f,0.66f,  0.16f,0.66f, 0.16f,0.84f,  0.16f,0.84f, 0.30f,1f,  0.30f,0.52f, 0.14f,0.36f,  0.14f,0.36f, 0.14f,0.16f,  0.14f,0.16f, 0.30f,0f,  0.30f,0f, 0.70f,0f,  0.70f,0f, 0.86f,0.16f,  0.86f,0.16f, 0.86f,0.36f,  0.86f,0.36f, 0.70f,0.52f },
            ['9'] = new[] { 0.20f,0.12f, 0.34f,0f,  0.34f,0f, 0.68f,0f,  0.68f,0f, 0.85f,0.20f,  0.85f,0.20f, 0.85f,0.82f,  0.85f,0.82f, 0.68f,1f,  0.68f,1f, 0.30f,1f,  0.30f,1f, 0.14f,0.82f,  0.14f,0.82f, 0.14f,0.58f,  0.14f,0.58f, 0.30f,0.42f,  0.30f,0.42f, 0.72f,0.42f,  0.72f,0.42f, 0.85f,0.56f },

            ['A'] = new[] { 0.10f,0f, 0.50f,1f,  0.50f,1f, 0.90f,0f,  0.24f,0.34f, 0.76f,0.34f },
            ['B'] = new[] { 0.16f,0f, 0.16f,1f,  0.16f,1f, 0.66f,1f,  0.66f,1f, 0.82f,0.86f,  0.82f,0.86f, 0.82f,0.66f,  0.82f,0.66f, 0.66f,0.52f,  0.16f,0.52f, 0.68f,0.52f,  0.68f,0.52f, 0.86f,0.36f,  0.86f,0.36f, 0.86f,0.16f,  0.86f,0.16f, 0.68f,0f,  0.68f,0f, 0.16f,0f },
            ['C'] = new[] { 0.86f,0.82f, 0.70f,1f,  0.70f,1f, 0.32f,1f,  0.32f,1f, 0.15f,0.80f,  0.15f,0.80f, 0.15f,0.20f,  0.15f,0.20f, 0.32f,0f,  0.32f,0f, 0.70f,0f,  0.70f,0f, 0.86f,0.18f },
            ['D'] = new[] { 0.16f,0f, 0.16f,1f,  0.16f,1f, 0.60f,1f,  0.60f,1f, 0.85f,0.78f,  0.85f,0.78f, 0.85f,0.22f,  0.85f,0.22f, 0.60f,0f,  0.60f,0f, 0.16f,0f },
            ['E'] = new[] { 0.84f,1f, 0.16f,1f,  0.16f,1f, 0.16f,0f,  0.16f,0f, 0.86f,0f,  0.16f,0.52f, 0.72f,0.52f },
            ['F'] = new[] { 0.84f,1f, 0.16f,1f,  0.16f,1f, 0.16f,0f,  0.16f,0.52f, 0.72f,0.52f },
            ['G'] = new[] { 0.84f,0.84f, 0.68f,1f,  0.68f,1f, 0.32f,1f,  0.32f,1f, 0.15f,0.80f,  0.15f,0.80f, 0.15f,0.20f,  0.15f,0.20f, 0.32f,0f,  0.32f,0f, 0.70f,0f,  0.70f,0f, 0.86f,0.18f,  0.86f,0.18f, 0.86f,0.46f,  0.86f,0.46f, 0.54f,0.46f },
            ['H'] = new[] { 0.16f,0f, 0.16f,1f,  0.84f,0f, 0.84f,1f,  0.16f,0.52f, 0.84f,0.52f },
            ['I'] = new[] { 0.50f,0f, 0.50f,1f },
            ['J'] = new[] { 0.76f,1f, 0.76f,0.20f,  0.76f,0.20f, 0.58f,0f,  0.58f,0f, 0.32f,0f,  0.32f,0f, 0.16f,0.18f },
            ['K'] = new[] { 0.16f,0f, 0.16f,1f,  0.84f,1f, 0.18f,0.44f,  0.36f,0.58f, 0.86f,0f },
            ['L'] = new[] { 0.18f,1f, 0.18f,0f,  0.18f,0f, 0.86f,0f },
            ['M'] = new[] { 0.12f,0f, 0.12f,1f,  0.12f,1f, 0.50f,0.34f,  0.50f,0.34f, 0.88f,1f,  0.88f,1f, 0.88f,0f },
            ['N'] = new[] { 0.16f,0f, 0.16f,1f,  0.16f,1f, 0.84f,0f,  0.84f,0f, 0.84f,1f },
            ['O'] = new[] { 0.30f,1f, 0.70f,1f,  0.70f,1f, 0.86f,0.80f,  0.86f,0.80f, 0.86f,0.20f,  0.86f,0.20f, 0.70f,0f,  0.70f,0f, 0.30f,0f,  0.30f,0f, 0.14f,0.20f,  0.14f,0.20f, 0.14f,0.80f,  0.14f,0.80f, 0.30f,1f },
            ['P'] = new[] { 0.16f,0f, 0.16f,1f,  0.16f,1f, 0.68f,1f,  0.68f,1f, 0.85f,0.84f,  0.85f,0.84f, 0.85f,0.62f,  0.85f,0.62f, 0.68f,0.46f,  0.68f,0.46f, 0.16f,0.46f },
            ['Q'] = new[] { 0.30f,1f, 0.70f,1f,  0.70f,1f, 0.86f,0.80f,  0.86f,0.80f, 0.86f,0.20f,  0.86f,0.20f, 0.70f,0f,  0.70f,0f, 0.30f,0f,  0.30f,0f, 0.14f,0.20f,  0.14f,0.20f, 0.14f,0.80f,  0.14f,0.80f, 0.30f,1f,  0.58f,0.24f, 0.90f,-0.04f },
            ['R'] = new[] { 0.16f,0f, 0.16f,1f,  0.16f,1f, 0.68f,1f,  0.68f,1f, 0.85f,0.84f,  0.85f,0.84f, 0.85f,0.62f,  0.85f,0.62f, 0.68f,0.48f,  0.68f,0.48f, 0.16f,0.48f,  0.54f,0.48f, 0.86f,0f },
            ['S'] = new[] { 0.84f,0.84f, 0.68f,1f,  0.68f,1f, 0.32f,1f,  0.32f,1f, 0.16f,0.84f,  0.16f,0.84f, 0.16f,0.66f,  0.16f,0.66f, 0.32f,0.54f,  0.32f,0.54f, 0.70f,0.46f,  0.70f,0.46f, 0.86f,0.34f,  0.86f,0.34f, 0.86f,0.16f,  0.86f,0.16f, 0.70f,0f,  0.70f,0f, 0.30f,0f,  0.30f,0f, 0.14f,0.16f },
            ['T'] = new[] { 0.10f,1f, 0.90f,1f,  0.50f,1f, 0.50f,0f },
            ['U'] = new[] { 0.16f,1f, 0.16f,0.20f,  0.16f,0.20f, 0.32f,0f,  0.32f,0f, 0.68f,0f,  0.68f,0f, 0.84f,0.20f,  0.84f,0.20f, 0.84f,1f },
            ['V'] = new[] { 0.12f,1f, 0.50f,0f,  0.50f,0f, 0.88f,1f },
            ['W'] = new[] { 0.08f,1f, 0.28f,0f,  0.28f,0f, 0.50f,0.64f,  0.50f,0.64f, 0.72f,0f,  0.72f,0f, 0.92f,1f },
            ['X'] = new[] { 0.14f,1f, 0.86f,0f,  0.86f,1f, 0.14f,0f },
            ['Y'] = new[] { 0.12f,1f, 0.50f,0.46f,  0.88f,1f, 0.50f,0.46f,  0.50f,0.46f, 0.50f,0f },
            ['Z'] = new[] { 0.14f,1f, 0.86f,1f,  0.86f,1f, 0.14f,0f,  0.14f,0f, 0.86f,0f },

            ['/'] = new[] { 0.20f,0f, 0.80f,1f },
            ['-'] = new[] { 0.18f,0.50f, 0.82f,0.50f },
            ['.'] = new[] { 0.48f,0.06f, 0.52f,0.06f },
            [':'] = new[] { 0.48f,0.70f, 0.52f,0.70f,  0.48f,0.22f, 0.52f,0.22f }
        };

        private void OnDestroy()
        {
            if (_texture != null) Destroy(_texture);
            if (_faceMat != null) Destroy(_faceMat);
            if (_backingMat != null) Destroy(_backingMat);
        }
    }
}
