using System.Collections.Generic;
using ComputerRoom.Devices;
using ComputerRoom.Player;
using ComputerRoom.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ComputerRoom.Editor
{
    /// <summary>
    /// Deterministically builds all PBR materials, modular device prefabs, era profiles,
    /// and the playable raised-floor ComputerRoom.unity scene.
    /// Can be run from Tools -> Computer Room -> Rebuild All Prefabs & Scene, or via batchmode.
    /// </summary>
    public static class ComputerRoomSceneBuilder
    {
        private const string MaterialsDir = "Assets/Art/Materials";
        private const string TexturesDir = "Assets/Art/Textures";
        private const string PrefabsDir = "Assets/Prefabs/Devices";
        private const string ErasDir = "Assets/Config/Eras";
        private const string ScenePath = "Assets/Scenes/ComputerRoom.unity";

        [MenuItem("Tools/Computer Room/Rebuild All Prefabs & Scene")]
        public static void BuildAll()
        {
            Debug.Log("[ComputerRoomSceneBuilder] Starting full Computer Room build...");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            EnsureFolderPath("Assets/Art/Materials");
            EnsureFolderPath("Assets/Prefabs/Devices");
            EnsureFolderPath("Assets/Config/Eras");
            EnsureFolderPath("Assets/Scenes");

            // 1. Era Profiles (S/370 active + IBM Z future option)
            var s370Era = CreateOrLoadEraProfile(
                $"{ErasDir}/System370EraProfile.asset",
                "System370",
                "IBM System/370 Model 158",
                "S/370",
                new Color(0.106f, 0.369f, 0.620f),
                new Color(0.91f, 0.90f, 0.87f),
                new Color(0.14f, 0.15f, 0.17f),
                "Classic 1970s IBM System/370 raised-floor mainframe processor.");

            CreateOrLoadEraProfile(
                $"{ErasDir}/ZSystemEraProfile.asset",
                "ZSystem",
                "IBM z16 Enterprise Server",
                "z/Arch",
                new Color(0.08f, 0.09f, 0.11f),
                new Color(0.07f, 0.32f, 0.78f),
                new Color(0.04f, 0.05f, 0.06f),
                "Modern IBM Z enterprise mainframe cabinet profile (future phase swap option).");

            // 2. URP PBR Materials (balanced albedo & normal maps for ACES tonemapping)
            ConfigureNormalMap("Assets/Art/Textures/raised_floor_normal.png");
            var matFloor = CreateLitMaterial($"{MaterialsDir}/RaisedFloor.mat", Color.white, $"{TexturesDir}/raised_floor_tile.png", new Vector2(9f, 8f), 0.14f, 0.48f);
            AssignNormalMap(matFloor, $"{TexturesDir}/raised_floor_normal.png", new Vector2(9f, 8f), 0.7f);
            var matVentGrille = CreateLitMaterial($"{MaterialsDir}/VentGrille.mat", Color.white, $"{TexturesDir}/vent_grille.png", new Vector2(4f, 1f), 0.55f, 0.45f);
            var matCeiling = CreateLitMaterial($"{MaterialsDir}/AcousticCeiling.mat", Color.white, $"{TexturesDir}/acoustic_ceiling_tile.png", new Vector2(18f, 16f), 0f, 0.10f);
            var matWall = CreateLitMaterial($"{MaterialsDir}/RoomWall.mat", new Color(0.76f, 0.78f, 0.76f), null, Vector2.one, 0f, 0.18f);
            var matIbmBlue = CreateLitMaterial($"{MaterialsDir}/IbmClassicBlue.mat", new Color(0.095f, 0.34f, 0.58f), null, Vector2.one, 0.28f, 0.58f);
            var matOffWhite = CreateLitMaterial($"{MaterialsDir}/IbmOffWhite.mat", new Color(0.79f, 0.78f, 0.74f), null, Vector2.one, 0.10f, 0.42f);
            var matCharcoal = CreateLitMaterial($"{MaterialsDir}/IbmCharcoal.mat", new Color(0.12f, 0.13f, 0.15f), null, Vector2.one, 0.38f, 0.45f);
            var matAluminum = CreateLitMaterial($"{MaterialsDir}/BrushedAluminum.mat", new Color(0.72f, 0.74f, 0.77f), null, Vector2.one, 0.85f, 0.72f);
            var matDesk = CreateLitMaterial($"{MaterialsDir}/OperatorDesk.mat", new Color(0.55f, 0.50f, 0.42f), null, Vector2.one, 0.05f, 0.30f);
            var matGlass = CreateGlassMaterial($"{MaterialsDir}/ObservationGlass.mat", new Color(0.45f, 0.68f, 0.82f, 0.24f));
            var matTroffer = CreateEmissiveMaterial($"{MaterialsDir}/FluorescentTroffer.mat", new Color(0.96f, 0.98f, 1f), new Color(1.5f, 1.58f, 1.70f));
            var matRedEpo = CreateEmissiveMaterial($"{MaterialsDir}/EpoRed.mat", new Color(0.85f, 0.12f, 0.12f), new Color(0.6f, 0.05f, 0.05f));
            var matYellowHazard = CreateLitMaterial($"{MaterialsDir}/YellowHazard.mat", new Color(0.92f, 0.74f, 0.08f), null, Vector2.one, 0.1f, 0.45f);

            var matS370Panel = CreateLitMaterial($"{MaterialsDir}/S370FrontPanel.mat", Color.white, $"{TexturesDir}/s370_front_panel.jpg", Vector2.one, 0.18f, 0.45f, true, 0.28f);
            var mat3420Front = CreateLitMaterial($"{MaterialsDir}/Ibm3420Front.mat", Color.white, $"{TexturesDir}/ibm3420_tape_front.jpg", Vector2.one, 0.22f, 0.52f, true, 0.12f);
            var mat2540Front = CreateLitMaterial($"{MaterialsDir}/Ibm2540Front.mat", Color.white, $"{TexturesDir}/ibm2540_card_front.jpg", Vector2.one, 0.16f, 0.45f, true, 0.08f);
            var mat1403Front = CreateLitMaterial($"{MaterialsDir}/Ibm1403Front.mat", Color.white, $"{TexturesDir}/ibm1403_printer_front.jpg", Vector2.one, 0.18f, 0.48f, true, 0.10f);
            var mat3350Front = CreateLitMaterial($"{MaterialsDir}/Ibm3350DasdFront.mat", Color.white, $"{TexturesDir}/ibm3350_dasd_front.png", Vector2.one, 0.18f, 0.46f, true, 0.14f);
            var mat3380Front = CreateLitMaterial($"{MaterialsDir}/Ibm3380DasdFront.mat", Color.white, $"{TexturesDir}/ibm3380_dasd_front.png", Vector2.one, 0.16f, 0.46f, true, 0.14f);
            var mat3390Front = CreateLitMaterial($"{MaterialsDir}/Ibm3390DasdFront.mat", Color.white, $"{TexturesDir}/ibm3390_dasd_front.png", Vector2.one, 0.18f, 0.48f, true, 0.14f);
            var mat2314Front = CreateLitMaterial($"{MaterialsDir}/Ibm2314DasdFront.mat", Color.white, $"{TexturesDir}/ibm2314_dasd_front.png", Vector2.one, 0.18f, 0.46f, true, 0.14f);
            var matExitSign = CreateLitMaterial($"{MaterialsDir}/ExitSign.mat", Color.white, $"{TexturesDir}/exit_sign.png", Vector2.one, 0.1f, 0.5f, true, 1.35f);
            var matGreenbar = CreateLitMaterial($"{MaterialsDir}/GreenbarPaper.mat", new Color(0.86f, 0.94f, 0.84f), null, Vector2.one, 0f, 0.15f);
            var mat3279Screen = CreateLitMaterial($"{MaterialsDir}/Ibm3279Screen.mat", Color.white, $"{TexturesDir}/ibm3279_screen.jpg", Vector2.one, 0.05f, 0.65f, true, 0.85f);
            var matKeyboardTop = CreateLitMaterial($"{MaterialsDir}/Ibm3270Keyboard.mat", Color.white, $"{TexturesDir}/ibm3270_keyboard.png", Vector2.one, 0.06f, 0.34f);
            var matReel = CreateLitMaterial($"{MaterialsDir}/TapeReel.mat", new Color(0.18f, 0.16f, 0.15f), null, Vector2.one, 0.4f, 0.6f);
            var matLed = CreateEmissiveMaterial($"{MaterialsDir}/StatusLed.mat", new Color(0.95f, 0.65f, 0.1f), new Color(1.8f, 1.2f, 0.2f));

            // 3. Build Modular Device Prefabs
            var s370Prefab = BuildMainframePrefab(s370Era, matIbmBlue, matOffWhite, matCharcoal, matAluminum, matS370Panel, matLed);
            var consolePrefab = BuildConsolePrefab(matDesk, matOffWhite, matCharcoal, matIbmBlue, matAluminum, mat3279Screen, matKeyboardTop, matLed);
            var tapePrefab = BuildTapeDrivePrefab(matIbmBlue, matCharcoal, matAluminum, mat3420Front, matReel, matLed);
            var cardPrefab = BuildCardUnitPrefab(matIbmBlue, matOffWhite, matCharcoal, matAluminum, mat2540Front, matLed);
            var printerPrefab = BuildPrinter1403Prefab(matIbmBlue, matOffWhite, matCharcoal, matAluminum, mat1403Front, matGreenbar, matLed);
            var dasdPrefab = BuildDasd3350Prefab(matIbmBlue, matOffWhite, matCharcoal, matAluminum, mat3350Front, mat3380Front, mat3390Front, mat2314Front, matLed);
            var termPrefab = BuildTerminal3279Prefab(matDesk, matOffWhite, matCharcoal, matAluminum, mat3279Screen, matKeyboardTop, matLed);
            AssetDatabase.SaveAssets();

            // 4. Create & Populate Scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.40f, 0.46f);
            RenderSettings.ambientEquatorColor = new Color(0.24f, 0.26f, 0.30f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.15f, 0.17f);

            BuildPostProcessingVolume();

            var roomScaler = BuildArchitecture(matFloor, matVentGrille, matCeiling, matWall, matIbmBlue, matOffWhite, matCharcoal, matAluminum, matGlass, matTroffer, matExitSign, matRedEpo, matYellowHazard, matLed);

            // Managers root
            var managersGo = new GameObject("ComputerRoomManagers");
            var deviceMgr = managersGo.AddComponent<RoomDeviceManager>();
            deviceMgr.RoomScaler = roomScaler;
            deviceMgr.DasdCabinetPrefab = dasdPrefab;
            var uiController = managersGo.AddComponent<ComputerRoomUiController>();

            // Place Mainframe (North Center, facing South toward player)
            var mfGo = (GameObject)PrefabUtility.InstantiatePrefab(s370Prefab, scene);
            mfGo.name = "IBM_System370_Mainframe";
            mfGo.transform.position = new Vector3(0f, 0f, 3.8f);
            mfGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            deviceMgr.Mainframe = mfGo.GetComponent<MainframeUnit>();

            // Place Operator Console (in front-left of Mainframe — Hercules Syslog Console 0009)
            var conGo = (GameObject)PrefabUtility.InstantiatePrefab(consolePrefab, scene);
            conGo.name = "IBM_HerculesConsole_0009";
            conGo.transform.position = new Vector3(-1.4f, 0f, 1.3f);
            conGo.transform.rotation = Quaternion.Euler(0f, 165f, 0f);
            var conUnit = conGo.GetComponent<OperatorConsoleUnit>();
            conUnit.UnitDisplayName = "Hercules Operator Console";
            conUnit.CuuAddress = "0009";
            deviceMgr.OperatorConsole = conUnit;

            // Place Dedicated MVS Master Console 3279 (in front-right of Mainframe — Device 0010, LU=CONSOLE)
            var mvsConGo = (GameObject)PrefabUtility.InstantiatePrefab(termPrefab, scene);
            mvsConGo.name = "IBM_3279_MVS_Console_0010";
            mvsConGo.transform.position = new Vector3(1.45f, 0f, 1.3f);
            mvsConGo.transform.rotation = Quaternion.Euler(0f, 195f, 0f);
            var mvsConUnit = mvsConGo.GetComponent<Terminal3279Unit>();
            mvsConUnit.UnitId = "MVS-CONSOLE-0010";
            mvsConUnit.UnitDisplayName = "MVS Master Console (3279)";
            mvsConUnit.CuuAddress = "0010";
            mvsConUnit.DeviceModel = "3279";
            mvsConUnit.TerminalGroup = "CONSOLE";
            mvsConUnit.LuName = "CONSOLE";
            mvsConUnit.IsMvsConsole = true;
            deviceMgr.MvsConsoleTerminal = mvsConUnit;

            // Place 8x IBM 3420 Tape Drives along East wall (0100-0103 & 0310-0313)
            var tapeParent = new GameObject("IBM_3420_TapeBank");
            string[] defaultTapeCuus = { "0100", "0101", "0102", "0103", "0310", "0311", "0312", "0313" };
            for (int i = 0; i < defaultTapeCuus.Length; i++)
            {
                var tdGo = (GameObject)PrefabUtility.InstantiatePrefab(tapePrefab, scene);
                tdGo.name = $"IBM_3420_TapeDrive_{defaultTapeCuus[i]}";
                tdGo.transform.SetParent(tapeParent.transform, false);
                float z = 3.4f - i * 0.96f;
                tdGo.transform.position = new Vector3(5.65f, 0f, z);
                tdGo.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                var tdUnit = tdGo.GetComponent<TapeDriveUnit>();
                tdUnit.UnitId = $"TAPE-{defaultTapeCuus[i]}";
                tdUnit.CuuAddress = defaultTapeCuus[i];
                tdUnit.DeviceModel = "3420";
                deviceMgr.TapeDrives.Add(tdUnit);
            }

            // Place IBM 2540 / 3505+3525 Card Reader/Punch (South-Center-Right island)
            var cardGo = (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab, scene);
            cardGo.name = "IBM_2540_CardReaderPunch";
            cardGo.transform.position = new Vector3(1.8f, 0f, -1.6f);
            cardGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            deviceMgr.CardUnit = cardGo.GetComponent<CardReaderPunchUnit>();

            // Place IBM 1403 Model N1 Line Printer (South-Center-Left island)
            var prtGo = (GameObject)PrefabUtility.InstantiatePrefab(printerPrefab, scene);
            prtGo.name = "IBM_1403_LinePrinter";
            prtGo.transform.position = new Vector3(-1.6f, 0f, -1.7f);
            prtGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            deviceMgr.Printer1403 = prtGo.GetComponent<Printer1403Unit>();

            // Place 3x IBM 3279 Color Display Terminal Workstations along West wall (0400-0402)
            var termParent = new GameObject("IBM_3279_Workstations");
            string[] defaultTermCuus = { "0400", "0401", "0402" };
            for (int i = 0; i < defaultTermCuus.Length; i++)
            {
                var tmGo = (GameObject)PrefabUtility.InstantiatePrefab(termPrefab, scene);
                tmGo.name = $"IBM_3279_Terminal_{defaultTermCuus[i]}";
                tmGo.transform.SetParent(termParent.transform, false);
                float z = 2.2f - i * 2.1f;
                tmGo.transform.position = new Vector3(-5.2f, 0f, z);
                tmGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                var tmUnit = tmGo.GetComponent<Terminal3279Unit>();
                tmUnit.UnitId = $"TERM-{defaultTermCuus[i]}";
                tmUnit.CuuAddress = defaultTermCuus[i];
                tmUnit.DeviceModel = "3279";
                deviceMgr.Terminals.Add(tmUnit);
            }

            // Place 6x IBM 3350/3380 DASD Cabinets in the North DASD Storage Wing (expandable dynamically)
            var dasdParent = new GameObject("IBM_DASD_StorageWing");
            deviceMgr.DasdBankParent = dasdParent.transform;
            string[] defaultDasdCuus = { "0150", "0152", "0180", "0190", "0220", "0250" };
            string[] defaultDasdModels = { "3350", "3350", "3380", "3390", "2314", "3350" };
            for (int i = 0; i < defaultDasdCuus.Length; i++)
            {
                var dGo = (GameObject)PrefabUtility.InstantiatePrefab(dasdPrefab, scene);
                dGo.name = $"IBM_{defaultDasdModels[i]}_DASD_{defaultDasdCuus[i]}";
                dGo.transform.SetParent(dasdParent.transform, false);
                float x = -5.5f + i * 1.45f;
                dGo.transform.position = new Vector3(x, 0f, 6.4f);
                dGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                var dUnit = dGo.GetComponent<DasdUnit>();
                dUnit.UnitId = $"DASD-{i + 1:00}";
                dUnit.CuuAddress = defaultDasdCuus[i];
                dUnit.DeviceModel = defaultDasdModels[i];
                dUnit.ApplyModelAppearance(defaultDasdModels[i]);
                deviceMgr.DasdUnits.Add(dUnit);
            }

            // Build PlayerRig with FirstPersonController, Camera, and Quick-Station Bookmarks
            var playerGo = BuildPlayerRig();
            uiController.Interaction = playerGo.GetComponent<InteractionController>();

            // Configure Splash Screen with "Many thanks to the Mainframe Enthusiasts Discord" above Made with Unity
            ConfigureSplashScreen();

            // Save Scene & Register in Build Settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[ComputerRoomSceneBuilder] Successfully built {ScenePath} and all modular prefabs!");
        }

        private static GameObject BuildPlayerRig()
        {
            var player = new GameObject("PlayerRig");
            player.transform.position = new Vector3(0f, 1.0f, -4.4f);

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.875f, 0f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);

            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 80f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urpCam.antialiasingQuality = AntialiasingQuality.High;

            var fps = player.AddComponent<FirstPersonController>();
            fps.CameraTransform = camGo.transform;
            fps.Stations = new List<StationBookmark>
            {
                new StationBookmark { StationName = "1: IBM System/370", Position = new Vector3(0f, 0.05f, 0.6f), YawDegrees = 0f, PitchDegrees = 4f },
                new StationBookmark { StationName = "2: Operator Console", Position = new Vector3(-1.1f, 0.05f, -0.35f), YawDegrees = -15f, PitchDegrees = 12f },
                new StationBookmark { StationName = "3: 3420 Tape Drives", Position = new Vector3(2.9f, 0.05f, 0.4f), YawDegrees = 90f, PitchDegrees = 4f },
                new StationBookmark { StationName = "4: 2540 Card Reader/Punch", Position = new Vector3(1.8f, 0.05f, -3.5f), YawDegrees = 0f, PitchDegrees = 10f },
                new StationBookmark { StationName = "5: 3279 Terminals", Position = new Vector3(-2.8f, 0.05f, 0.1f), YawDegrees = -90f, PitchDegrees = 8f },
                new StationBookmark { StationName = "6: 1403 Line Printer", Position = new Vector3(-1.6f, 0.05f, -3.6f), YawDegrees = 0f, PitchDegrees = 8f },
                new StationBookmark { StationName = "7: DASD Storage Wing", Position = new Vector3(-1.8f, 0.05f, 4.9f), YawDegrees = 0f, PitchDegrees = 6f },
                new StationBookmark { StationName = "8: MVS Master Console (0010)", Position = new Vector3(1.1f, 0.05f, -0.35f), YawDegrees = 15f, PitchDegrees = 12f }
            };

            var interact = player.AddComponent<InteractionController>();
            interact.RayOrigin = camGo.transform;

            return player;
        }

        private static RoomArchitectureScaler BuildArchitecture(
            Material matFloor, Material matVentGrille, Material matCeiling, Material matWall, Material matBlue,
            Material matOffWhite, Material matCharcoal, Material matAluminum, Material matGlass, Material matTroffer,
            Material matExitSign, Material matRedEpo, Material matYellowHazard, Material matLed)
        {
            var root = new GameObject("RaisedFloorComputerCenter");
            var scaler = root.AddComponent<RoomArchitectureScaler>();
            float width = 18f;
            float depth = 16f;
            float height = 3.4f;
            scaler.CurrentWidth = width;
            scaler.CurrentDepth = depth;
            scaler.RoomHeight = height;

            // Raised Floor Deck
            var floor = CreateBox("RaisedFloorDeck", root.transform, new Vector3(0f, -0.15f, 0f), new Vector3(width, 0.3f, depth), matFloor);
            scaler.FloorDeck = floor.transform;

            // Acoustic Ceiling
            var ceiling = CreateBox("AcousticCeiling", root.transform, new Vector3(0f, height + 0.1f, 0f), new Vector3(width, 0.2f, depth), matCeiling);
            scaler.CeilingDeck = ceiling.transform;

            // Perimeter Walls (North, East, West, South with Glass Observation Window)
            scaler.WallNorth = CreateBox("Wall_North", root.transform, new Vector3(0f, height * 0.5f, depth * 0.5f + 0.1f), new Vector3(width + 0.4f, height, 0.2f), matWall).transform;
            scaler.WallEast = CreateBox("Wall_East", root.transform, new Vector3(width * 0.5f + 0.1f, height * 0.5f, 0f), new Vector3(0.2f, height, depth), matWall).transform;
            scaler.WallWest = CreateBox("Wall_West", root.transform, new Vector3(-width * 0.5f - 0.1f, height * 0.5f, 0f), new Vector3(0.2f, height, depth), matWall).transform;

            // IBM Blue Wall Accent Stripes & Dark Rubber Cove Baseboard Trim
            scaler.StripeNorth = CreateBox("BlueStripe_North", root.transform, new Vector3(0f, 1.05f, depth * 0.5f - 0.01f), new Vector3(width, 0.12f, 0.02f), matBlue).transform;
            scaler.StripeEast = CreateBox("BlueStripe_East", root.transform, new Vector3(width * 0.5f - 0.01f, 1.05f, 0f), new Vector3(0.02f, 0.12f, depth), matBlue).transform;
            scaler.StripeWest = CreateBox("BlueStripe_West", root.transform, new Vector3(-width * 0.5f + 0.01f, 1.05f, 0f), new Vector3(0.02f, 0.12f, depth), matBlue).transform;

            CreateBox("Baseboard_North", root.transform, new Vector3(0f, 0.07f, depth * 0.5f - 0.01f), new Vector3(width, 0.14f, 0.03f), matCharcoal, false);
            CreateBox("Baseboard_East", root.transform, new Vector3(width * 0.5f - 0.01f, 0.07f, 0f), new Vector3(0.03f, 0.14f, depth), matCharcoal, false);
            CreateBox("Baseboard_West", root.transform, new Vector3(-width * 0.5f + 0.01f, 0.07f, 0f), new Vector3(0.03f, 0.14f, depth), matCharcoal, false);

            // South Observation Glass Wall (lower pony wall + header + glass panes + aluminum mullions)
            var southRoot = new GameObject("SouthObservationWall");
            southRoot.transform.SetParent(root.transform, false);
            southRoot.transform.position = new Vector3(0f, 0f, -depth * 0.5f);
            scaler.SouthWallRoot = southRoot.transform;

            CreateBox("South_LowerWall", southRoot.transform, new Vector3(0f, 0.5f, -0.1f), new Vector3(width, 1.0f, 0.2f), matWall);
            CreateBox("South_UpperHeader", southRoot.transform, new Vector3(0f, height - 0.25f, -0.1f), new Vector3(width, 0.5f, 0.2f), matWall);
            CreateBox("South_GlassWindow", southRoot.transform, new Vector3(0f, 1.95f, -0.08f), new Vector3(width - 0.4f, 1.9f, 0.04f), matGlass);
            for (float x = -8f; x <= 8f; x += 2f)
                CreateBox($"South_Mullion_{x}", southRoot.transform, new Vector3(x, 1.95f, -0.06f), new Vector3(0.06f, 1.95f, 0.08f), matAluminum);

            // Computer Room Entry / Exit Security Door (centered on South wall behind spawn)
            var doorRoot = new GameObject("ComputerRoom_ExitDoor");
            doorRoot.transform.SetParent(southRoot.transform, false);
            doorRoot.transform.localPosition = new Vector3(0f, 0f, 0.06f);
            var doorUnit = doorRoot.AddComponent<ExitDoorUnit>();
            doorUnit.UnitId = "EXIT-DOOR";
            doorUnit.UnitDisplayName = "Computer Room Entry / Exit Door";
            doorUnit.CuuAddress = "EXIT";

            var doorVis = new GameObject("VisualRoot");
            doorVis.transform.SetParent(doorRoot.transform, false);
            doorUnit.VisualRoot = doorVis.transform;

            // Brushed aluminum door frame & steel-blue security door leaf
            CreateBox("DoorFrameLeft", doorVis.transform, new Vector3(-0.62f, 1.12f, 0f), new Vector3(0.09f, 2.24f, 0.14f), matAluminum);
            CreateBox("DoorFrameRight", doorVis.transform, new Vector3(0.62f, 1.12f, 0f), new Vector3(0.09f, 2.24f, 0.14f), matAluminum);
            CreateBox("DoorFrameTop", doorVis.transform, new Vector3(0f, 2.26f, 0f), new Vector3(1.33f, 0.10f, 0.14f), matAluminum);
            CreateBox("DoorLeaf", doorVis.transform, new Vector3(0f, 1.10f, -0.02f), new Vector3(1.14f, 2.18f, 0.06f), matCharcoal);
            CreateBox("DoorWindowPane", doorVis.transform, new Vector3(0f, 1.56f, 0.015f), new Vector3(0.72f, 0.82f, 0.02f), matGlass, false);
            CreateBox("PushBar", doorVis.transform, new Vector3(0f, 0.96f, 0.06f), new Vector3(0.92f, 0.08f, 0.06f), matAluminum, false);
            CreateBox("BadgeReader", doorVis.transform, new Vector3(0.84f, 1.18f, 0.04f), new Vector3(0.14f, 0.22f, 0.05f), matCharcoal, false);
            CreateBox("BadgeLed", doorVis.transform, new Vector3(0.84f, 1.24f, 0.07f), new Vector3(0.05f, 0.025f, 0.015f), matLed, false);
            // Glowing red EXIT sign above doorframe
            CreateBox("ExitSignBox", doorVis.transform, new Vector3(0f, 2.52f, 0.04f), new Vector3(0.56f, 0.22f, 0.07f), matCharcoal, false);
            CreateBox("ExitSignFace", doorVis.transform, new Vector3(0f, 2.52f, 0.08f), new Vector3(0.52f, 0.19f, 0.01f), matExitSign, false);
            doorUnit.HighlightIndicator = CreateBox("HighlightBar", doorVis.transform, new Vector3(0f, 2.26f, 0.08f), new Vector3(1.24f, 0.04f, 0.02f), matAluminum, false).GetComponent<Renderer>();

            var doorCol = doorRoot.AddComponent<BoxCollider>();
            doorCol.center = new Vector3(0f, 1.15f, 0.02f);
            doorCol.size = new Vector3(1.36f, 2.32f, 0.22f);

            // Emergency Power Off (EPO) Big Red Mushroom Switch beside the Exit Door
            var epoRoot = new GameObject("EPO_WallSwitch");
            epoRoot.transform.SetParent(southRoot.transform, false);
            epoRoot.transform.localPosition = new Vector3(-1.15f, 1.25f, 0.06f);
            CreateBox("EpoBackplate", epoRoot.transform, Vector3.zero, new Vector3(0.24f, 0.28f, 0.03f), matYellowHazard, false);
            var epoBtn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            epoBtn.name = "EpoRedButton";
            epoBtn.transform.SetParent(epoRoot.transform, false);
            epoBtn.transform.localPosition = new Vector3(0f, 0f, 0.04f);
            epoBtn.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            epoBtn.transform.localScale = new Vector3(0.11f, 0.035f, 0.11f);
            epoBtn.GetComponent<Renderer>().sharedMaterial = matRedEpo;
            Object.DestroyImmediate(epoBtn.GetComponent<Collider>());

            // Data Center Realism Props: CRAC Air Conditioning Unit & Magnetic Tape Reel Storage Rack
            BuildDataCenterProps(root.transform, matBlue, matOffWhite, matCharcoal, matAluminum, matVentGrille, matRedEpo, matYellowHazard, matLed);

            // Perforated Airflow Vent Tiles in front of Mainframe, Tape Drives, & DASD Wing
            CreateBox("VentGrille_Mainframe", root.transform, new Vector3(0f, 0.005f, 2.3f), new Vector3(3.2f, 0.01f, 0.6f), matVentGrille, false);
            CreateBox("VentGrille_Tapes", root.transform, new Vector3(4.5f, 0.005f, 0.0f), new Vector3(0.6f, 0.01f, 7.2f), matVentGrille, false);
            CreateBox("VentGrille_Dasd", root.transform, new Vector3(-1.8f, 0.005f, 5.4f), new Vector3(8.5f, 0.01f, 0.6f), matVentGrille, false);

            // Recessed Fluorescent Troffers + Balanced Enterprise Ceiling Lights (4x3 grid)
            var lightsRoot = new GameObject("CeilingLighting");
            lightsRoot.transform.SetParent(root.transform, false);
            float[] xs = { -6.0f, -2.0f, 2.0f, 6.0f };
            float[] zs = { -5.0f, 0f, 5.0f };

            foreach (float x in xs)
            {
                foreach (float z in zs)
                {
                    CreateBox($"TrofferFrame_{x}_{z}", lightsRoot.transform, new Vector3(x, height - 0.01f, z), new Vector3(1.28f, 0.03f, 0.68f), matAluminum, false);
                    CreateBox($"Troffer_{x}_{z}", lightsRoot.transform, new Vector3(x, height - 0.025f, z), new Vector3(1.2f, 0.03f, 0.6f), matTroffer, false);
                    var lightGo = new GameObject($"CeilingLight_{x}_{z}");
                    lightGo.transform.SetParent(lightsRoot.transform, false);
                    lightGo.transform.position = new Vector3(x, height - 0.28f, z);
                    var l = lightGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(0.93f, 0.97f, 1.0f);
                    l.intensity = 5.2f;
                    l.range = 10.0f;
                    l.shadows = (Mathf.Approximately(x, -2.0f) && Mathf.Approximately(z, 0f)) ? LightShadows.Soft : LightShadows.None;
                }
            }

            // Reflection Probe for realistic metallic/glass sheen
            var probeGo = new GameObject("RoomReflectionProbe");
            probeGo.transform.SetParent(root.transform, false);
            probeGo.transform.position = new Vector3(0f, 1.8f, 0f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.size = new Vector3(width, height, depth);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            scaler.RoomProbe = probe;

            return scaler;
        }

        private static GameObject BuildMainframePrefab(
            MainframeEraProfile era, Material matBlue, Material matOffWhite, Material matCharcoal,
            Material matAluminum, Material matFrontPanel, Material matLed)
        {
            var root = new GameObject("IBM_S370_Mainframe");
            var unit = root.AddComponent<MainframeUnit>();
            unit.UnitId = "MAINFRAME-S370";
            unit.UnitDisplayName = "IBM System/370 Model 158";
            unit.CuuAddress = "CPU0";
            unit.DeviceModel = "S/370";
            unit.EraProfile = era;

            var vis = new GameObject("VisualRoot");
            vis.transform.SetParent(root.transform, false);
            unit.VisualRoot = vis.transform;

            // Plinth base
            CreateBox("BasePlinth", vis.transform, new Vector3(0f, 0.08f, 0f), new Vector3(3.6f, 0.16f, 1.05f), matCharcoal);
            // Left & Right Processor Bays (Classic IBM Blue)
            CreateBox("LeftBay", vis.transform, new Vector3(-1.22f, 1.0f, 0f), new Vector3(1.12f, 1.72f, 1.0f), matBlue);
            CreateBox("RightBay", vis.transform, new Vector3(1.22f, 1.0f, 0f), new Vector3(1.12f, 1.72f, 1.0f), matBlue);
            // Center Operator Bay (Off-white + Charcoal frame)
            CreateBox("CenterBay", vis.transform, new Vector3(0f, 1.0f, 0f), new Vector3(1.30f, 1.72f, 1.0f), matOffWhite);
            // Top trim bezel
            CreateBox("TopTrim", vis.transform, new Vector3(0f, 1.89f, 0f), new Vector3(3.64f, 0.06f, 1.04f), matAluminum);

            // Photorealistic S/370 Front Operator Panel Quad (facing +Z of prefab)
            var panel = CreateBox("FrontOperatorPanel", vis.transform, new Vector3(0f, 1.18f, 0.506f), new Vector3(1.22f, 1.08f, 0.015f), matFrontPanel, false);
            unit.HighlightIndicator = CreateBox("HighlightBar", vis.transform, new Vector3(0f, 1.82f, 0.51f), new Vector3(3.52f, 0.04f, 0.02f), matAluminum, false).GetComponent<Renderer>();

            // Animated 3D Blinkenlights strip above panel
            for (int i = 0; i < 12; i++)
            {
                float lx = -0.52f + i * 0.095f;
                var led = CreateBox($"BlinkenLight_{i}", vis.transform, new Vector3(lx, 1.74f, 0.512f), new Vector3(0.045f, 0.028f, 0.015f), matLed, false);
                unit.BlinkenLights.Add(led.GetComponent<Renderer>());
            }

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.95f, 0f);
            col.size = new Vector3(3.65f, 1.92f, 1.1f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/IBM_S370_Mainframe.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildConsolePrefab(
            Material matDesk, Material matOffWhite, Material matCharcoal, Material matBlue,
            Material matAluminum, Material matScreen, Material matKeyboardTop, Material matLed)
        {
            var root = new GameObject("IBM_OperatorConsole");
            var unit = root.AddComponent<OperatorConsoleUnit>();
            unit.UnitId = "CONSOLE-0009";
            unit.UnitDisplayName = "System Operator Console";
            unit.CuuAddress = "0009";
            unit.DeviceModel = "3215-C";

            var vis = new GameObject("VisualRoot");
            vis.transform.SetParent(root.transform, false);
            unit.VisualRoot = vis.transform;

            CreateBox("DeskTop", vis.transform, new Vector3(0f, 0.74f, 0f), new Vector3(1.35f, 0.06f, 0.80f), matDesk);
            CreateBox("LegLeft", vis.transform, new Vector3(-0.60f, 0.36f, 0f), new Vector3(0.08f, 0.72f, 0.72f), matCharcoal);
            CreateBox("LegRight", vis.transform, new Vector3(0.60f, 0.36f, 0f), new Vector3(0.08f, 0.72f, 0.72f), matCharcoal);
            CreateBox("ConsoleHousing", vis.transform, new Vector3(0f, 1.02f, -0.10f), new Vector3(0.66f, 0.48f, 0.46f), matBlue);
            CreateBox("ConsoleScreen", vis.transform, new Vector3(0f, 1.04f, 0.135f), new Vector3(0.54f, 0.36f, 0.015f), matScreen, false);
            BuildDetailed3270Keyboard(vis.transform, new Vector3(0f, 0.775f, 0.23f), matOffWhite, matCharcoal, matAluminum, matKeyboardTop);
            unit.HighlightIndicator = CreateBox("StatusLed", vis.transform, new Vector3(0.26f, 1.22f, 0.135f), new Vector3(0.06f, 0.025f, 0.015f), matLed, false).GetComponent<Renderer>();

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.65f, 0f);
            col.size = new Vector3(1.4f, 1.3f, 0.85f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/IBM_OperatorConsole.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildTapeDrivePrefab(Material matBlue, Material matCharcoal, Material matAluminum, Material matFront, Material matReel, Material matLed)
        {
            var root = new GameObject("IBM_3420_TapeDrive");
            var unit = root.AddComponent<TapeDriveUnit>();
            unit.UnitId = "TAPE-0100";
            unit.UnitDisplayName = "IBM 3420 Magnetic Tape Drive";
            unit.CuuAddress = "0100";
            unit.DeviceModel = "3420";

            var vis = new GameObject("VisualRoot");
            vis.transform.SetParent(root.transform, false);
            unit.VisualRoot = vis.transform;

            CreateBox("Plinth", vis.transform, new Vector3(0f, 0.06f, 0f), new Vector3(0.76f, 0.12f, 0.78f), matCharcoal);
            CreateBox("CabinetBody", vis.transform, new Vector3(0f, 0.96f, 0f), new Vector3(0.76f, 1.68f, 0.76f), matBlue);
            CreateBox("TopTrim", vis.transform, new Vector3(0f, 1.82f, 0f), new Vector3(0.78f, 0.04f, 0.78f), matAluminum);

            // Photorealistic IBM 3420 front panel
            CreateBox("FrontFacade", vis.transform, new Vector3(0f, 0.96f, 0.386f), new Vector3(0.72f, 1.62f, 0.015f), matFront, false);

            // 3D Rotatable Upper & Lower Tape Reels (subtle depth over upper bay)
            var upperReel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            upperReel.name = "UpperTapeReel";
            upperReel.transform.SetParent(vis.transform, false);
            upperReel.transform.localPosition = new Vector3(-0.15f, 1.38f, 0.402f);
            upperReel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            upperReel.transform.localScale = new Vector3(0.23f, 0.012f, 0.23f);
            upperReel.GetComponent<Renderer>().sharedMaterial = matReel;
            Object.DestroyImmediate(upperReel.GetComponent<Collider>());
            unit.UpperReel = upperReel.transform;

            var lowerReel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lowerReel.name = "LowerTapeReel";
            lowerReel.transform.SetParent(vis.transform, false);
            lowerReel.transform.localPosition = new Vector3(0.15f, 1.38f, 0.402f);
            lowerReel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lowerReel.transform.localScale = new Vector3(0.23f, 0.012f, 0.23f);
            lowerReel.GetComponent<Renderer>().sharedMaterial = matReel;
            Object.DestroyImmediate(lowerReel.GetComponent<Collider>());
            unit.LowerReel = lowerReel.transform;

            var ledObj = CreateBox("ReadyLed", vis.transform, new Vector3(0.25f, 1.72f, 0.398f), new Vector3(0.08f, 0.03f, 0.018f), matLed, false);
            unit.ReadyLedRenderer = ledObj.GetComponent<Renderer>();
            unit.HighlightIndicator = CreateBox("HighlightTrim", vis.transform, new Vector3(0f, 1.82f, 0.395f), new Vector3(0.74f, 0.03f, 0.02f), matAluminum, false).GetComponent<Renderer>();

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.92f, 0f);
            col.size = new Vector3(0.80f, 1.86f, 0.84f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/IBM_3420_TapeDrive.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildCardUnitPrefab(Material matBlue, Material matOffWhite, Material matCharcoal, Material matAluminum, Material matFront, Material matLed)
        {
            var root = new GameObject("IBM_2540_CardReaderPunch");
            var unit = root.AddComponent<CardReaderPunchUnit>();
            unit.UnitId = "CARD-000C-000D";
            unit.UnitDisplayName = "IBM 2540 / 3505 Card Reader-Punch";
            unit.ReaderCuu = "000C";
            unit.PunchCuu = "000D";

            var vis = new GameObject("VisualRoot");
            vis.transform.SetParent(root.transform, false);
            unit.VisualRoot = vis.transform;

            CreateBox("Plinth", vis.transform, new Vector3(0f, 0.06f, 0f), new Vector3(1.52f, 0.12f, 0.84f), matCharcoal);
            CreateBox("MainCabinet", vis.transform, new Vector3(0f, 0.62f, 0f), new Vector3(1.56f, 1.00f, 0.86f), matBlue);
            CreateBox("TopDeck", vis.transform, new Vector3(0f, 1.14f, 0f), new Vector3(1.58f, 0.05f, 0.88f), matOffWhite);
            CreateBox("ReadHopper", vis.transform, new Vector3(-0.46f, 1.26f, 0.08f), new Vector3(0.28f, 0.22f, 0.32f), matAluminum);
            CreateBox("PunchHopper", vis.transform, new Vector3(0.46f, 1.26f, 0.08f), new Vector3(0.28f, 0.22f, 0.32f), matAluminum);
            CreateBox("FrontPanel", vis.transform, new Vector3(0f, 0.64f, 0.436f), new Vector3(1.48f, 0.92f, 0.015f), matFront, false);
            unit.HighlightIndicator = CreateBox("HighlightBar", vis.transform, new Vector3(0f, 1.14f, 0.445f), new Vector3(1.50f, 0.035f, 0.02f), matLed, false).GetComponent<Renderer>();

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.70f, 0f);
            col.size = new Vector3(1.62f, 1.40f, 0.92f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/IBM_2540_CardReaderPunch.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildPrinter1403Prefab(
            Material matBlue, Material matOffWhite, Material matCharcoal,
            Material matAluminum, Material matFront, Material matGreenbar, Material matLed)
        {
            var root = new GameObject("IBM_1403_Printer");
            var unit = root.AddComponent<Printer1403Unit>();
            unit.UnitId = "PRINTER-000E";
            unit.UnitDisplayName = "IBM 1403 Model N1 Line Printer";
            unit.CuuAddress = "000E";
            unit.DeviceModel = "1403";

            var vis = new GameObject("VisualRoot");
            vis.transform.SetParent(root.transform, false);
            unit.VisualRoot = vis.transform;

            CreateBox("Plinth", vis.transform, new Vector3(0f, 0.06f, 0f), new Vector3(1.42f, 0.12f, 0.86f), matCharcoal);
            CreateBox("LowerBody", vis.transform, new Vector3(0f, 0.56f, 0f), new Vector3(1.46f, 0.88f, 0.88f), matBlue);
            CreateBox("AcousticHood", vis.transform, new Vector3(0f, 1.18f, -0.02f), new Vector3(1.44f, 0.38f, 0.82f), matOffWhite);
            CreateBox("HoodTrim", vis.transform, new Vector3(0f, 1.38f, -0.02f), new Vector3(1.46f, 0.03f, 0.84f), matAluminum);
            CreateBox("FrontPanel", vis.transform, new Vector3(0f, 0.74f, 0.446f), new Vector3(1.38f, 1.24f, 0.015f), matFront, false);

            // Rear/Top Continuous-Form Greenbar Paper Stack
            CreateBox("PaperTray", vis.transform, new Vector3(0f, 0.78f, -0.58f), new Vector3(0.54f, 0.04f, 0.38f), matCharcoal);
            CreateBox("GreenbarStack", vis.transform, new Vector3(0f, 0.88f, -0.58f), new Vector3(0.46f, 0.16f, 0.30f), matGreenbar);

            var ledObj = CreateBox("ReadyLed", vis.transform, new Vector3(0.56f, 1.30f, 0.456f), new Vector3(0.08f, 0.03f, 0.015f), matLed, false);
            unit.ReadyLedRenderer = ledObj.GetComponent<Renderer>();
            unit.HighlightIndicator = CreateBox("HighlightBar", vis.transform, new Vector3(0f, 1.38f, 0.41f), new Vector3(1.42f, 0.03f, 0.02f), matAluminum, false).GetComponent<Renderer>();

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.70f, -0.05f);
            col.size = new Vector3(1.52f, 1.44f, 1.20f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/IBM_1403_Printer.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildDasd3350Prefab(
            Material matBlue, Material matOffWhite, Material matCharcoal,
            Material matAluminum, Material mat3350, Material mat3380, Material mat3390, Material mat2314, Material matLed)
        {
            var root = new GameObject("IBM_3350_DASD");
            var unit = root.AddComponent<DasdUnit>();
            unit.UnitId = "DASD-01";
            unit.UnitDisplayName = "IBM 3350 Direct Access Storage";
            unit.CuuAddress = "0150";
            unit.DeviceModel = "3350";
            unit.Mat3350 = mat3350;
            unit.Mat3380 = mat3380;
            unit.Mat3390 = mat3390;
            unit.Mat2314 = mat2314;

            var vis = new GameObject("VisualRoot");
            vis.transform.SetParent(root.transform, false);
            unit.VisualRoot = vis.transform;

            CreateBox("Plinth", vis.transform, new Vector3(0f, 0.06f, 0f), new Vector3(1.22f, 0.12f, 0.88f), matCharcoal);
            CreateBox("CabinetBody", vis.transform, new Vector3(0f, 0.72f, 0f), new Vector3(1.26f, 1.20f, 0.90f), matOffWhite);
            CreateBox("SideTrimLeft", vis.transform, new Vector3(-0.64f, 0.72f, 0f), new Vector3(0.03f, 1.20f, 0.88f), matBlue, false);
            CreateBox("SideTrimRight", vis.transform, new Vector3(0.64f, 0.72f, 0f), new Vector3(0.03f, 1.20f, 0.88f), matBlue, false);
            CreateBox("TopTrim", vis.transform, new Vector3(0f, 1.34f, 0f), new Vector3(1.28f, 0.04f, 0.92f), matAluminum);
            var facade = CreateBox("FrontFacade", vis.transform, new Vector3(0f, 0.72f, 0.456f), new Vector3(1.20f, 1.16f, 0.015f), mat3350, false);
            unit.FrontFacadeRenderer = facade.GetComponent<Renderer>();

            var ledObj = CreateBox("ActivityLed", vis.transform, new Vector3(-0.46f, 1.24f, 0.468f), new Vector3(0.10f, 0.035f, 0.015f), matLed, false);
            unit.ActivityLedRenderer = ledObj.GetComponent<Renderer>();
            unit.HighlightIndicator = CreateBox("HighlightBar", vis.transform, new Vector3(0f, 1.34f, 0.465f), new Vector3(1.22f, 0.03f, 0.02f), matAluminum, false).GetComponent<Renderer>();

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.68f, 0f);
            col.size = new Vector3(1.30f, 1.38f, 0.96f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/IBM_3350_DASD.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildTerminal3279Prefab(
            Material matDesk, Material matOffWhite, Material matCharcoal,
            Material matAluminum, Material matScreen, Material matKeyboardTop, Material matLed)
        {
            var root = new GameObject("IBM_3279_Terminal");
            var unit = root.AddComponent<Terminal3279Unit>();
            unit.UnitId = "TERM-0400";
            unit.UnitDisplayName = "IBM 3279 Color Display Terminal";
            unit.CuuAddress = "0400";
            unit.DeviceModel = "3279";

            var vis = new GameObject("VisualRoot");
            vis.transform.SetParent(root.transform, false);
            unit.VisualRoot = vis.transform;

            CreateBox("DeskTop", vis.transform, new Vector3(0f, 0.74f, 0f), new Vector3(1.25f, 0.05f, 0.76f), matDesk);
            CreateBox("LegLeft", vis.transform, new Vector3(-0.56f, 0.36f, 0f), new Vector3(0.06f, 0.72f, 0.68f), matCharcoal);
            CreateBox("LegRight", vis.transform, new Vector3(0.56f, 0.36f, 0f), new Vector3(0.06f, 0.72f, 0.68f), matCharcoal);

            // Chunky IBM 3279 CRT Monitor
            CreateBox("CrtPedestal", vis.transform, new Vector3(0f, 0.80f, -0.06f), new Vector3(0.42f, 0.08f, 0.36f), matCharcoal);
            CreateBox("CrtHousing", vis.transform, new Vector3(0f, 1.06f, -0.08f), new Vector3(0.54f, 0.44f, 0.46f), matOffWhite);
            CreateBox("CrtBezel", vis.transform, new Vector3(0f, 1.06f, 0.152f), new Vector3(0.48f, 0.38f, 0.02f), matCharcoal);
            CreateBox("CrtScreen", vis.transform, new Vector3(0f, 1.06f, 0.164f), new Vector3(0.42f, 0.32f, 0.01f), matScreen, false);
            BuildDetailed3270Keyboard(vis.transform, new Vector3(0f, 0.770f, 0.22f), matOffWhite, matCharcoal, matAluminum, matKeyboardTop);
            // Operator Swivel Chair tucked cleanly in front of desk
            BuildOperatorChair(vis.transform, new Vector3(0f, 0f, 0.66f), matCharcoal, matOffWhite);
            unit.HighlightIndicator = CreateBox("PowerLed", vis.transform, new Vector3(0.20f, 0.89f, 0.165f), new Vector3(0.04f, 0.02f, 0.01f), matLed, false).GetComponent<Renderer>();

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.65f, 0f);
            col.size = new Vector3(1.30f, 1.32f, 0.82f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/IBM_3279_Terminal.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void BuildDetailed3270Keyboard(
            Transform parent, Vector3 localPos, Material matOffWhite,
            Material matCharcoal, Material matAluminum, Material matKeyboardTop)
        {
            var kbRoot = new GameObject("Keyboard3270_Detailed");
            kbRoot.transform.SetParent(parent, false);
            kbRoot.transform.localPosition = localPos;
            // Classic ergonomic 7-degree slope facing the operator (+Z)
            kbRoot.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);

            // Heavy wedge base + lower charcoal plinth
            CreateBox("KbdPlinth", kbRoot.transform, new Vector3(0f, 0.008f, 0f), new Vector3(0.55f, 0.016f, 0.235f), matCharcoal, false);
            CreateBox("KbdBody", kbRoot.transform, new Vector3(0f, 0.026f, 0f), new Vector3(0.56f, 0.028f, 0.245f), matOffWhite, false);

            // Chunky raised rear forehead bezel (authentic IBM 3270 / Model F silhouette)
            CreateBox("KbdForehead", kbRoot.transform, new Vector3(0f, 0.044f, -0.105f), new Vector3(0.56f, 0.018f, 0.036f), matOffWhite, false);
            CreateBox("KbdLeftRim", kbRoot.transform, new Vector3(-0.273f, 0.042f, 0.008f), new Vector3(0.014f, 0.012f, 0.228f), matOffWhite, false);
            CreateBox("KbdRightRim", kbRoot.transform, new Vector3(0.273f, 0.042f, 0.008f), new Vector3(0.014f, 0.012f, 0.228f), matOffWhite, false);
            CreateBox("KbdFrontLip", kbRoot.transform, new Vector3(0f, 0.037f, 0.118f), new Vector3(0.56f, 0.010f, 0.012f), matOffWhite, false);

            // High-resolution IBM 3270 122-key top keycap deck (PF1-PF24, ATTN/CLEAR, QWERTY, ENTER, Numpad)
            var topQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            topQuad.name = "KbdKeycapDeck";
            topQuad.transform.SetParent(kbRoot.transform, false);
            topQuad.transform.localPosition = new Vector3(0f, 0.0425f, 0.002f);
            // Facing +Y with top edge (PF13-PF24) toward -Z (monitor) and right side (numpad) toward -X (operator's right)
            topQuad.transform.localRotation = Quaternion.Euler(90f, 180f, 0f);
            topQuad.transform.localScale = new Vector3(0.535f, 0.228f, 1f);
            topQuad.GetComponent<Renderer>().sharedMaterial = matKeyboardTop;
            Object.DestroyImmediate(topQuad.GetComponent<Collider>());

            // Metallic IBM trim bar on rear forehead (operator's top-right)
            CreateBox("KbdIbmBadge", kbRoot.transform, new Vector3(-0.205f, 0.054f, -0.105f), new Vector3(0.062f, 0.003f, 0.016f), matAluminum, false);

            // Coiled cord curling back toward the CRT pedestal
            for (int c = 0; c < 6; c++)
            {
                var coil = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                coil.name = $"KbdCordCoil_{c}";
                coil.transform.SetParent(kbRoot.transform, false);
                coil.transform.localPosition = new Vector3(-0.04f + c * 0.006f, 0.022f, -0.135f - c * 0.012f);
                coil.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                coil.transform.localScale = new Vector3(0.011f, 0.009f, 0.011f);
                coil.GetComponent<Renderer>().sharedMaterial = matCharcoal;
                Object.DestroyImmediate(coil.GetComponent<Collider>());
            }
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (mat != null)
                go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static MainframeEraProfile CreateOrLoadEraProfile(
            string path, string id, string displayName, string arch,
            Color primary, Color secondary, Color accent, string desc)
        {
            var asset = AssetDatabase.LoadAssetAtPath<MainframeEraProfile>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<MainframeEraProfile>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.EraId = id;
            asset.DisplayName = displayName;
            asset.DefaultArchMode = arch;
            asset.PrimaryCabinetColor = primary;
            asset.SecondaryPanelColor = secondary;
            asset.AccentTrimColor = accent;
            asset.Description = desc;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static Material CreateLitMaterial(
            string path, Color color, string texturePath, Vector2 tiling,
            float metallic, float smoothness, bool emissive = false, float emissionIntensity = 0f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);

            if (!string.IsNullOrEmpty(texturePath))
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                if (tex != null)
                {
                    mat.SetTexture("_BaseMap", tex);
                    mat.SetTextureScale("_BaseMap", tiling);
                    if (emissive && emissionIntensity > 0f)
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetTexture("_EmissionMap", tex);
                        mat.SetColor("_EmissionColor", Color.white * emissionIntensity);
                    }
                }
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateEmissiveMaterial(string path, Color baseColor, Color emissionColor)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", baseColor);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateGlassMaterial(string path, Color tint)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3000;
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", 0.92f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildPostProcessingVolume()
        {
            const string profilePath = "Assets/Config/ComputerRoomVolumeProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            if (!profile.TryGet<Tonemapping>(out var tone))
                tone = profile.Add<Tonemapping>(true);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            if (!profile.TryGet<Bloom>(out var bloom))
                bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.95f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.32f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.65f;

            if (!profile.TryGet<ColorAdjustments>(out var colorAdj))
                colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = -0.10f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 10f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 6f;

            if (!profile.TryGet<Vignette>(out var vig))
                vig = profile.Add<Vignette>(true);
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.16f;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.35f;

            EditorUtility.SetDirty(profile);

            var volGo = new GameObject("GlobalPostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        private static void BuildDataCenterProps(
            Transform parent, Material matBlue, Material matOffWhite, Material matCharcoal,
            Material matAluminum, Material matVentGrille, Material matRed, Material matYellow, Material matLed)
        {
            var props = new GameObject("DataCenterProps").transform;
            props.SetParent(parent, false);

            // 1. CRAC (Computer Room Air Conditioning) Unit in North-East corner
            var crac = new GameObject("CRAC_AirConditioner").transform;
            crac.SetParent(props, false);
            crac.position = new Vector3(7.4f, 0f, 6.2f);
            crac.rotation = Quaternion.Euler(0f, -90f, 0f);
            CreateBox("CracPlinth", crac, new Vector3(0f, 0.08f, 0f), new Vector3(1.8f, 0.16f, 0.95f), matCharcoal);
            CreateBox("CracBody", crac, new Vector3(0f, 1.15f, 0f), new Vector3(1.85f, 2.0f, 0.96f), matOffWhite);
            CreateBox("CracIntake", crac, new Vector3(0f, 1.65f, 0.49f), new Vector3(1.55f, 0.65f, 0.03f), matVentGrille, false);
            CreateBox("CracStripe", crac, new Vector3(0f, 1.15f, 0.49f), new Vector3(1.85f, 0.10f, 0.02f), matBlue, false);
            CreateBox("CracStatusLed", crac, new Vector3(0.65f, 1.15f, 0.505f), new Vector3(0.08f, 0.03f, 0.015f), matLed, false);

            // 2. Magnetic Tape Reel Storage Rack (South-East wall beside the 3420 tape bank)
            var rack = new GameObject("MagneticTapeStorageRack").transform;
            rack.SetParent(props, false);
            rack.position = new Vector3(7.9f, 0f, -5.6f);
            rack.rotation = Quaternion.Euler(0f, -90f, 0f);
            CreateBox("RackPostL", rack, new Vector3(-0.95f, 0.95f, 0f), new Vector3(0.06f, 1.9f, 0.38f), matCharcoal);
            CreateBox("RackPostR", rack, new Vector3( 0.95f, 0.95f, 0f), new Vector3(0.06f, 1.9f, 0.38f), matCharcoal);
            Material[] reelMats = { matBlue, matRed, matYellow, matOffWhite, matCharcoal };
            for (int shelf = 0; shelf < 4; shelf++)
            {
                float sy = 0.35f + shelf * 0.42f;
                CreateBox($"Shelf_{shelf}", rack, new Vector3(0f, sy, 0f), new Vector3(1.9f, 0.03f, 0.36f), matAluminum, false);
                for (int r = 0; r < 14; r++)
                {
                    float rx = -0.82f + r * 0.125f;
                    var canister = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    canister.name = $"TapeCanister_{shelf}_{r}";
                    canister.transform.SetParent(rack, false);
                    canister.transform.localPosition = new Vector3(rx, sy + 0.16f, 0.02f);
                    canister.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    canister.transform.localScale = new Vector3(0.28f, 0.022f, 0.28f);
                    canister.GetComponent<Renderer>().sharedMaterial = reelMats[(shelf * 3 + r) % reelMats.Length];
                    Object.DestroyImmediate(canister.GetComponent<Collider>());
                }
            }
        }

        private static void BuildOperatorChair(Transform parent, Vector3 localPos, Material matVinyl, Material matFrame)
        {
            var chair = new GameObject("OperatorChair").transform;
            chair.SetParent(parent, false);
            chair.localPosition = localPos;
            CreateBox("ChairBaseX", chair, new Vector3(0f, 0.04f, 0f), new Vector3(0.48f, 0.04f, 0.06f), matFrame, false);
            CreateBox("ChairBaseZ", chair, new Vector3(0f, 0.04f, 0f), new Vector3(0.06f, 0.04f, 0.48f), matFrame, false);
            CreateBox("ChairPost", chair, new Vector3(0f, 0.24f, 0f), new Vector3(0.06f, 0.38f, 0.06f), matFrame, false);
            CreateBox("ChairSeat", chair, new Vector3(0f, 0.46f, 0f), new Vector3(0.46f, 0.07f, 0.44f), matVinyl, false);
            CreateBox("ChairBack", chair, new Vector3(0f, 0.72f, 0.20f), new Vector3(0.44f, 0.42f, 0.06f), matVinyl, false);
        }

        private static void ConfigureNormalMap(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        private static void AssignNormalMap(Material mat, string normalPath, Vector2 tiling, float bumpScale)
        {
            if (mat == null) return;
            var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (normalTex != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normalTex);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                EditorUtility.SetDirty(mat);
            }
        }

        private static void ConfigureSplashScreen()
        {
            const string splashPath = "Assets/Art/Textures/splash_thanks.png";
            var importer = AssetImporter.GetAtPath(splashPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(splashPath);
            if (sprite != null)
            {
                PlayerSettings.SplashScreen.show = true;
                PlayerSettings.SplashScreen.showUnityLogo = true;
                PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.UnityLogoBelow;
                PlayerSettings.SplashScreen.logos = new[]
                {
                    PlayerSettings.SplashScreenLogo.Create(3.5f, sprite)
                };
            }
        }

        private static void EnsureFolderPath(string fullPath)
        {
            var parts = fullPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                var next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
