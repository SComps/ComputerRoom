using System;
using System.IO;
using UnityEngine;

namespace ComputerRoom.Core
{
    [Serializable]
    public class RoomConfig
    {
        public bool FirstRunCompleted = false;
        public string HerculesBaseUrl = "http://127.0.0.1:8038";
        public string BasicAuthUsername = "";
        public string BasicAuthPassword = "";
        public bool UseOfflineSimulation = false;
        public bool AutoSyncHerculesOnStart = true;
        public bool KeepShowcaseLayoutWhenSynced = false;
        public string MainframeEra = "System370";
        public string BundledHerculesDirectory = "";
        public string TapeDirectory = "";
        public string CardReaderDirectory = "";
        public string CardPunchDirectory = "";
        public string PrinterOutputDirectory = "";
        public string FlashbackPrinterUrl = "";
        public bool AutoConnectJ3270OnStart = true;
        public string ExternalTerminalPath = "";
        public string ExternalTerminalArgs = "{host}:{port}";
        public int Tn3270Port = 3270;
        public int HttpTimeoutSeconds = 5;

        public static RoomConfig CreateFactoryDefaults(bool firstRunCompleted = false)
        {
            var cfg = new RoomConfig
            {
                FirstRunCompleted = firstRunCompleted
            };
            string tk5Dir = BundledTk5Launcher.DetectBundledTk5Directory();
            if (!string.IsNullOrEmpty(tk5Dir))
                BundledTk5Launcher.ApplyTk5ConfigDefaults(cfg, tk5Dir);
            cfg.EnsurePlatformDefaults();
            return cfg;
        }

        public void EnsurePlatformDefaults()
        {
            string tk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(BundledHerculesDirectory);
            if (!string.IsNullOrEmpty(tk5Dir))
            {
                if (string.IsNullOrWhiteSpace(BundledHerculesDirectory))
                    BundledHerculesDirectory = tk5Dir;
                if (string.IsNullOrWhiteSpace(TapeDirectory))
                    TapeDirectory = Path.Combine(tk5Dir, "tape");
                if (string.IsNullOrWhiteSpace(CardReaderDirectory))
                {
                    string jclDir = Path.Combine(tk5Dir, "jcl");
                    CardReaderDirectory = Directory.Exists(jclDir) ? jclDir : Path.Combine(tk5Dir, "rdr");
                }
                if (string.IsNullOrWhiteSpace(CardPunchDirectory))
                    CardPunchDirectory = Path.Combine(tk5Dir, "pch");
                if (string.IsNullOrWhiteSpace(PrinterOutputDirectory))
                    PrinterOutputDirectory = Path.Combine(tk5Dir, "prt");
            }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            const string defaultBase = @"E:\ComputerRoom\ExternalData";
#else
            string defaultBase = Path.Combine(Application.persistentDataPath, "ExternalData");
#endif
            if (string.IsNullOrWhiteSpace(TapeDirectory))
                TapeDirectory = Path.Combine(defaultBase, "Tapes");
            if (string.IsNullOrWhiteSpace(CardReaderDirectory))
                CardReaderDirectory = Path.Combine(defaultBase, "Cards", "Reader");
            if (string.IsNullOrWhiteSpace(CardPunchDirectory))
                CardPunchDirectory = Path.Combine(defaultBase, "Cards", "Punch");
            if (string.IsNullOrWhiteSpace(PrinterOutputDirectory))
                PrinterOutputDirectory = Path.Combine(defaultBase, "Printers");

            TryEnsureDir(TapeDirectory);
            TryEnsureDir(CardReaderDirectory);
            TryEnsureDir(CardPunchDirectory);
            TryEnsureDir(PrinterOutputDirectory);
        }

        private static void TryEnsureDir(string dir)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
            }
            catch { }
        }

        public string GetHerculesHost()
        {
            if (Uri.TryCreate(HerculesBaseUrl, UriKind.Absolute, out var uri))
                return uri.Host;
            return "127.0.0.1";
        }

        public int GetHerculesPort()
        {
            if (Uri.TryCreate(HerculesBaseUrl, UriKind.Absolute, out var uri) && uri.Port > 0)
                return uri.Port;
            return 8038;
        }
    }

    public static class RoomConfigService
    {
        private const string ConfigFileName = "computer_room_config.json";

        public static string ConfigFilePath =>
            Path.Combine(Application.persistentDataPath, ConfigFileName);

        public static RoomConfig Load()
        {
            try
            {
                if (File.Exists(ConfigFilePath))
                {
                    var json = File.ReadAllText(ConfigFilePath);
                    var loaded = JsonUtility.FromJson<RoomConfig>(json);
                    if (loaded != null)
                    {
                        loaded.EnsurePlatformDefaults();
                        return loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RoomConfigService] Failed to load config: {ex.Message}. Using defaults.");
            }

            return RoomConfig.CreateFactoryDefaults(firstRunCompleted: false);
        }

        public static void Save(RoomConfig config)
        {
            try
            {
                var dir = Path.GetDirectoryName(ConfigFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var json = JsonUtility.ToJson(config, true);
                File.WriteAllText(ConfigFilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RoomConfigService] Failed to save config: {ex.Message}");
            }
        }
    }
}
