using UnityEngine;
using UnityEngine.Rendering;

namespace ComputerRoom.Core
{
    /// <summary>
    /// Cached, strip-safe shader lookup for procedural runtime materials.
    /// Avoids repeated Shader.Find() string scans and prevents null-shader crashes in standalone player builds.
    /// </summary>
    public static class SafeShaderCache
    {
        private static Shader _litShader;
        private static Shader _unlitTransparentShader;

        public static Shader LitShader
        {
            get
            {
                if (_litShader == null)
                {
                    _litShader = Shader.Find("Universal Render Pipeline/Lit")
                        ?? GraphicsSettings.currentRenderPipeline?.defaultShader
                        ?? Shader.Find("Standard")
                        ?? Shader.Find("Sprites/Default");
                }
                return _litShader;
            }
        }

        public static Shader UnlitTransparentShader
        {
            get
            {
                if (_unlitTransparentShader == null)
                {
                    _unlitTransparentShader = Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Sprites/Default")
                        ?? LitShader;
                }
                return _unlitTransparentShader;
            }
        }

        public static Material CreateLitMaterial() => new Material(LitShader);
        public static Material CreateUnlitTransparentMaterial() => new Material(UnlitTransparentShader);
    }
}
