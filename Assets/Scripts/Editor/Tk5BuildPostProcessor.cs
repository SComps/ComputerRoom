using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ComputerRoom.Editor
{
    /// <summary>
    /// Automatically copies the bundled MVS 3.8j TK5 installation (mvs-tk5/) and USER_GUIDE.md
    /// into the build output directory so standalone builds are a complete, ready-to-run package.
    /// Uses incremental copy (skips unchanged files by size & timestamp) for fast rebuilds.
    /// </summary>
    public class Tk5BuildPostProcessor : IPostprocessBuildWithReport
    {
        private const string PrefKey = "ComputerRoom_IncludeBundledTk5InBuilds";
        private const string MenuPath = "Tools/Computer Room/Include Bundled MVS TK5 in Builds";

        public int callbackOrder => 100;

        public static bool IncludeTk5InBuilds
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        [MenuItem(MenuPath, false, 40)]
        private static void ToggleIncludeTk5InBuilds()
        {
            IncludeTk5InBuilds = !IncludeTk5InBuilds;
            Debug.Log($"[Tk5BuildPostProcessor] Include Bundled MVS TK5 in Builds = {IncludeTk5InBuilds}");
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleIncludeTk5InBuildsValidate()
        {
            Menu.SetChecked(MenuPath, IncludeTk5InBuilds);
            return true;
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.result != BuildResult.Succeeded)
                return;

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            if (string.IsNullOrEmpty(projectRoot))
                return;

            string buildDir = Path.GetDirectoryName(report.summary.outputPath);
            if (string.IsNullOrEmpty(buildDir))
                return;

            // Always include USER_GUIDE.md alongside the executable
            string userGuideSrc = Path.Combine(projectRoot, "USER_GUIDE.md");
            if (File.Exists(userGuideSrc))
            {
                try
                {
                    File.Copy(userGuideSrc, Path.Combine(buildDir, "USER_GUIDE.md"), overwrite: true);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[Tk5BuildPostProcessor] Could not copy USER_GUIDE.md: {ex.Message}");
                }
            }

            if (!IncludeTk5InBuilds)
            {
                Debug.Log("[Tk5BuildPostProcessor] Skipping mvs-tk5 copy (disabled via Tools -> Computer Room menu).");
                return;
            }

            string tk5Src = Path.Combine(projectRoot, "mvs-tk5");
            if (!Directory.Exists(tk5Src))
            {
                Debug.LogWarning($"[Tk5BuildPostProcessor] Bundled mvs-tk5 folder not found at '{tk5Src}'. Skipping.");
                return;
            }

            string tk5Dst = Path.Combine(buildDir, "mvs-tk5");
            Debug.Log($"[Tk5BuildPostProcessor] Packaging bundled MVS TK5 into '{tk5Dst}'...");

            int copied = 0;
            int skippedUnchanged = 0;
            int skippedLocked = 0;

            CopyDirectoryIncremental(tk5Src, tk5Dst, ref copied, ref skippedUnchanged, ref skippedLocked);

            Debug.Log(
                $"[Tk5BuildPostProcessor] Complete! Copied {copied} file(s), " +
                $"kept {skippedUnchanged} unchanged file(s)" +
                (skippedLocked > 0 ? $", skipped {skippedLocked} locked/in-use file(s)." : "."));
        }

        private static readonly System.Collections.Generic.HashSet<string> RuntimeSpoolDirs =
            new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "prt", "pch", "log", "rdr"
            };

        private static void CopyDirectoryIncremental(
            string sourceDir,
            string destDir,
            ref int copied,
            ref int skippedUnchanged,
            ref int skippedLocked)
        {
            Directory.CreateDirectory(destDir);

            string dirName = Path.GetFileName(destDir);
            bool isRuntimeSpoolDir = RuntimeSpoolDirs.Contains(dirName);

            foreach (var filePath in Directory.GetFiles(sourceDir))
            {
                string fileName = Path.GetFileName(filePath);
                string destFile = Path.Combine(destDir, fileName);

                try
                {
                    var srcInfo = new FileInfo(filePath);
                    if (File.Exists(destFile))
                    {
                        // Active runtime output directories (prt, pch, log) in the build should be preserved,
                        // never overwritten by source templates or collided with while Hercules runs.
                        if (isRuntimeSpoolDir)
                        {
                            skippedUnchanged++;
                            continue;
                        }

                        var dstInfo = new FileInfo(destFile);
                        if (dstInfo.Length == srcInfo.Length &&
                            Math.Abs((dstInfo.LastWriteTimeUtc - srcInfo.LastWriteTimeUtc).TotalSeconds) < 2.0)
                        {
                            skippedUnchanged++;
                            continue;
                        }
                    }

                    // Use FileShare.ReadWrite so even if Hercules has a file open for reading/writing, we can still copy it cleanly.
                    using (var inStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var outStream = new FileStream(destFile, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        inStream.CopyTo(outStream);
                    }
                    File.SetLastWriteTimeUtc(destFile, srcInfo.LastWriteTimeUtc);
                    copied++;
                }
                catch (IOException ex)
                {
                    skippedLocked++;
                    // Running Hercules processes lock active DASD volumes, spool files, and logs.
                    // Preserving existing running files is normal and expected during rebuilds.
                    Debug.Log($"[Tk5BuildPostProcessor] Preserved running file '{fileName}' (in-use: {ex.Message})");
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[Tk5BuildPostProcessor] Failed to copy '{filePath}': {ex.Message}");
                }
            }

            foreach (var subDir in Directory.GetDirectories(sourceDir))
            {
                string subName = Path.GetFileName(subDir);
                CopyDirectoryIncremental(
                    subDir,
                    Path.Combine(destDir, subName),
                    ref copied,
                    ref skippedUnchanged,
                    ref skippedLocked);
            }
        }
    }

    /// <summary>
    /// CLI entrypoint for automated headless Windows x64 builds via PowerShell packaging script:
    /// Unity.exe -batchmode -quit -projectPath E:\ComputerRoom -executeMethod ComputerRoom.Editor.ComputerRoomBuildCli.BuildWindows64
    /// </summary>
    public static class ComputerRoomBuildCli
    {
        private const string IconAssetPath = "Assets/Art/Icons/ComputerRoomIcon.png";

        [MenuItem("Tools/Computer Room/Apply 9-Track Tape Reel App Icon", false, 45)]
        public static void ApplyAppIcon()
        {
            var importer = AssetImporter.GetAtPath(IconAssetPath) as TextureImporter;
            if (importer != null)
            {
                bool changed = false;
                if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
                if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
                if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
                if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }
                if (changed) importer.SaveAndReimport();
            }

            var iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(IconAssetPath);
            if (iconTex == null)
            {
                Debug.LogWarning($"[ComputerRoomBuildCli] App icon not found at '{IconAssetPath}'.");
                return;
            }

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Any);
            int[] standaloneSizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Any);
            if (standaloneSizes != null && standaloneSizes.Length > 0)
            {
                var standaloneIcons = new Texture2D[standaloneSizes.Length];
                for (int i = 0; i < standaloneIcons.Length; i++)
                    standaloneIcons[i] = iconTex;
                PlayerSettings.SetIcons(NamedBuildTarget.Standalone, standaloneIcons, IconKind.Any);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[ComputerRoomBuildCli] Applied 9-track tape reel icon ({IconAssetPath}) to PlayerSettings.");
        }

        public static void BuildWindows64()
        {
            ApplyAppIcon();

            // Prefer Direct3D 11 first on Windows (with Direct3D 12 as automatic fallback) to avoid
            // D3D12 / d3d11on12 swapchain hangs on certain Windows 11 GPU drivers.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(
                BuildTarget.StandaloneWindows64,
                new[]
                {
                    UnityEngine.Rendering.GraphicsDeviceType.Direct3D11,
                    UnityEngine.Rendering.GraphicsDeviceType.Direct3D12
                });

            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? ".";
            string outputDir = Path.Combine(projectRoot, "Builds", "Windows");
            Directory.CreateDirectory(outputDir);
            string exePath = Path.Combine(outputDir, "ComputerRoom.exe");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/ComputerRoom.unity" },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            Debug.Log($"[ComputerRoomBuildCli] Starting StandaloneWindows64 build -> {exePath}");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[ComputerRoomBuildCli] Build failed: {report.summary.result} ({report.summary.totalErrors} error(s))");
                EditorApplication.Exit(1);
                return;
            }

            Debug.Log($"[ComputerRoomBuildCli] Build succeeded ({report.summary.totalSize / (1024f * 1024f):F1} MB) -> {exePath}");
        }

        public static void BuildLinux64()
        {
            ApplyAppIcon();
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? ".";
            string outputDir = Path.Combine(projectRoot, "Builds", "Linux");
            Directory.CreateDirectory(outputDir);
            string binPath = Path.Combine(outputDir, "ComputerRoom.x86_64");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/ComputerRoom.unity" },
                locationPathName = binPath,
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None
            };

            Debug.Log($"[ComputerRoomBuildCli] Starting StandaloneLinux64 build -> {binPath}");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[ComputerRoomBuildCli] Linux build failed: {report.summary.result} ({report.summary.totalErrors} error(s))");
                EditorApplication.Exit(1);
                return;
            }

            Debug.Log($"[ComputerRoomBuildCli] Linux build succeeded ({report.summary.totalSize / (1024f * 1024f):F1} MB) -> {binPath}");
#if UNITY_EDITOR_WIN
            // Restore Windows x64 as the active editor build target so opening Unity IDE stays on Windows
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
#endif
        }

        [MenuItem("Tools/Computer Room/Switch Build Target to Windows x64", false, 45)]
        public static void SwitchTargetToWindows64()
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            Debug.Log("[ComputerRoomBuildCli] Switched active build target to StandaloneWindows64.");
        }
    }
}
