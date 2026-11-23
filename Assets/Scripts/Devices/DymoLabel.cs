using j3270;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Embossed Dymo labeler-tape strip rendered as a normal depth-tested Lit mesh
    /// (no TextMesh / GUI shader, so labels never show through other cabinets).
    /// Text is baked into a small texture using the same 5x7 font as the 3279 CRTs.
    /// </summary>
    public sealed class DymoLabel : MonoBehaviour
    {
        private const int PxPerDot = 4;          // texture pixels per font dot
        private const int CharAdvanceDots = 6;   // 5 glyph columns + 1 gap
        private const int PadXDots = 3;
        private const int PadYDots = 2;
        private const float StripHeight = 0.034f;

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
            label.Build();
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
                if (_backingMat.HasProperty(SmoothnessId)) _backingMat.SetFloat(SmoothnessId, 0.6f);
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
                if (_faceMat.HasProperty(SmoothnessId)) _faceMat.SetFloat(SmoothnessId, 0.55f);
                if (_faceMat.HasProperty(MetallicId)) _faceMat.SetFloat(MetallicId, 0.0f);
                if (_faceMat.HasProperty(BaseColorId)) _faceMat.SetColor(BaseColorId, Color.white);
            }
            var faceRenderer = _face.GetComponent<Renderer>();
            faceRenderer.sharedMaterial = _faceMat;
            faceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Build()
        {
            EnsureBuilt();
        }

        public void SetLabel(string text, Color tapeColor)
        {
            EnsureBuilt();
            text = string.IsNullOrEmpty(text) ? " " : text.ToUpperInvariant();
            if (text == _lastText && tapeColor == _lastColor && _texture != null)
                return;
            _lastText = text;
            _lastColor = tapeColor;

            int widthDots = PadXDots * 2 + text.Length * CharAdvanceDots - 1;
            int heightDots = PadYDots * 2 + 7;
            int texW = widthDots * PxPerDot;
            int texH = heightDots * PxPerDot;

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
            // Glossy vinyl sheen: slightly brighter band across the upper third
            for (int y = 0; y < texH; y++)
            {
                float t = (float)y / (texH - 1);
                float sheen = 1f + 0.18f * Mathf.Exp(-Mathf.Pow((t - 0.72f) / 0.16f, 2f));
                var row = new Color32(
                    (byte)Mathf.Min(255, tape.r * sheen + 4),
                    (byte)Mathf.Min(255, tape.g * sheen + 4),
                    (byte)Mathf.Min(255, tape.b * sheen + 4), 255);
                int off = y * texW;
                for (int x = 0; x < texW; x++)
                    pixels[off + x] = row;
            }

            // Embossed lettering: soft shadow offset down-right, then raised off-white letters with a top highlight
            var shadow = new Color32((byte)(tape.r * 0.45f), (byte)(tape.g * 0.45f), (byte)(tape.b * 0.45f), 255);
            var letter = new Color32(236, 236, 230, 255);
            var highlight = new Color32(255, 255, 252, 255);

            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < text.Length; i++)
                {
                    var cols = Crt3279TextureRenderer.GetGlyphColumns(text[i]);
                    if (cols == null) continue;
                    int baseXDots = PadXDots + i * CharAdvanceDots;

                    for (int cx = 0; cx < 5; cx++)
                    {
                        for (int cy = 0; cy < 7; cy++)
                        {
                            if ((cols[cx] & (1 << cy)) == 0) continue;

                            int px0 = (baseXDots + cx) * PxPerDot;
                            // Font rows are top-down; texture y=0 is bottom
                            int py0 = (heightDots - 1 - (PadYDots + cy)) * PxPerDot;

                            if (pass == 0)
                            {
                                FillBlock(pixels, texW, texH, px0 + 1, py0 - 1, shadow);
                            }
                            else
                            {
                                FillBlock(pixels, texW, texH, px0, py0, letter);
                                // Thin specular ridge along the top edge of each raised dot
                                for (int dx = 0; dx < PxPerDot; dx++)
                                    SetPx(pixels, texW, texH, px0 + dx, py0 + PxPerDot - 1, highlight);
                            }
                        }
                    }
                }
            }

            _texture.SetPixels32(pixels);
            _texture.Apply(true, false);

            if (_faceMat.HasProperty(BaseMapId)) _faceMat.SetTexture(BaseMapId, _texture);
            else _faceMat.mainTexture = _texture;
            if (_backingMat.HasProperty(BaseColorId)) _backingMat.SetColor(BaseColorId, tapeColor * 0.85f);
            else _backingMat.color = tapeColor * 0.85f;

            float width = StripHeight * texW / texH;
            const float thickness = 0.0025f;
            _backing.localScale = new Vector3(width, StripHeight, thickness);
            _backing.localPosition = new Vector3(0f, 0f, thickness * 0.5f);
            _face.localScale = new Vector3(width, StripHeight, 1f);
            _face.localPosition = new Vector3(0f, 0f, thickness + 0.0004f);
        }

        private static void FillBlock(Color32[] px, int w, int h, int x0, int y0, Color32 c)
        {
            for (int dy = 0; dy < PxPerDot; dy++)
                for (int dx = 0; dx < PxPerDot; dx++)
                    SetPx(px, w, h, x0 + dx, y0 + dy, c);
        }

        private static void SetPx(Color32[] px, int w, int h, int x, int y, Color32 c)
        {
            if (x >= 0 && x < w && y >= 0 && y < h)
                px[y * w + x] = c;
        }

        private void OnDestroy()
        {
            if (_texture != null) Destroy(_texture);
            if (_faceMat != null) Destroy(_faceMat);
            if (_backingMat != null) Destroy(_backingMat);
        }
    }
}
