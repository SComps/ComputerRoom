using System.Collections.Generic;
using System.IO;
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

            // 2. Clean-room Procedural Panel/Form Textures + URP PBR Materials (zero reference photos copied)
            EnsureFolderPath("Assets/Art/Textures");
            SaveProceduralPng($"{TexturesDir}/proc_1403_ctrl.png", ProceduralDeviceArt.Get1403ControlPanelTexture());
            SaveProceduralPng($"{TexturesDir}/proc_3505_ctrl.png", ProceduralDeviceArt.Get3505OperatorPanelTexture());
            SaveProceduralPng($"{TexturesDir}/proc_3525_ctrl.png", ProceduralDeviceArt.Get3525OperatorPanelTexture());
            SaveProceduralPng($"{TexturesDir}/proc_3287_pod.png", ProceduralDeviceArt.Get3287ControlPodTexture());
            SaveProceduralPng($"{TexturesDir}/proc_3287_chart.png", ProceduralDeviceArt.Get3287StatusChartTexture());
            SaveProceduralPng($"{TexturesDir}/proc_3278_status.png", ProceduralDeviceArt.Get3278StatusStripTexture());
            SaveProceduralPng($"{TexturesDir}/proc_3278_kbd.png", ProceduralDeviceArt.Get3278BeamSpringKeycapTexture());
            SaveProceduralPng($"{TexturesDir}/proc_3279_blank.png", ProceduralDeviceArt.GetBlank3279ScreenTexture());
            SaveProceduralPng($"{TexturesDir}/proc_s370_arch_chart.png", ProceduralDeviceArt.GetS370ArchitectureChartTexture());
            SaveProceduralPng($"{TexturesDir}/proc_s370_panel.png", ProceduralDeviceArt.GetS370ControlPanelTexture());
            SaveProceduralPng($"{TexturesDir}/proc_greenbar_form.png", ProceduralDeviceArt.GetGreenbarFormTexture());
            SaveProceduralPng($"{TexturesDir}/proc_badge_1403.png", ProceduralDeviceArt.GetModelBadgeTexture("1403"));
            SaveProceduralPng($"{TexturesDir}/proc_badge_3505.png", ProceduralDeviceArt.GetModelBadgeTexture("3505"));
            SaveProceduralPng($"{TexturesDir}/proc_badge_3525.png", ProceduralDeviceArt.GetModelBadgeTexture("3525"));
            SaveProceduralPng($"{TexturesDir}/proc_badge_3287.png", ProceduralDeviceArt.GetModelBadgeTexture("3287"));
            SaveProceduralPng($"{TexturesDir}/proc_blinkenlichten_sign.png", ProceduralDeviceArt.GetBlinkenlichtenSignTexture());
            SaveProceduralPng($"{TexturesDir}/proc_sysprog_sign.png", ProceduralDeviceArt.GetSysprogSignTexture());
            SaveProceduralPng($"{TexturesDir}/proc_greenbar_pinup.png", ProceduralDeviceArt.GetGreenbarPinupPosterTexture());
            SaveProceduralPng($"{TexturesDir}/proc_029_switches.png", ProceduralDeviceArt.Get029SwitchPanelTexture());
            SaveProceduralPng($"{TexturesDir}/proc_punchcard_manila.png", ProceduralDeviceArt.GetPunchCardTexture(false));
            SaveProceduralPng($"{TexturesDir}/proc_punchcard_blue.png", ProceduralDeviceArt.GetPunchCardTexture(true));
            SaveProceduralPng($"{TexturesDir}/proc_badge_029.png", ProceduralDeviceArt.GetModelBadgeTexture("029"));
            SaveProceduralPng($"{TexturesDir}/proc_selectric_memo.png", ProceduralDeviceArt.GetSelectricMemoTexture());
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureNormalMap("Assets/Art/Textures/raised_floor_normal.png");
            var matFloor = CreateLitMaterial($"{MaterialsDir}/RaisedFloor.mat", Color.white, $"{TexturesDir}/raised_floor_tile.png", new Vector2(9f, 8f), 0.14f, 0.48f);
            AssignNormalMap(matFloor, $"{TexturesDir}/raised_floor_normal.png", new Vector2(9f, 8f), 0.7f);
            var matVentGrille = CreateLitMaterial($"{MaterialsDir}/VentGrille.mat", Color.white, $"{TexturesDir}/vent_grille.png", new Vector2(4f, 1f), 0.55f, 0.45f);
            var matCeiling = CreateLitMaterial($"{MaterialsDir}/AcousticCeiling.mat", Color.white, $"{TexturesDir}/acoustic_ceiling_tile.png", new Vector2(18f, 16f), 0f, 0.10f);
            var matWall = CreateLitMaterial($"{MaterialsDir}/RoomWall.mat", new Color(0.76f, 0.78f, 0.76f), null, Vector2.one, 0f, 0.18f);
            var matIbmBlue = CreateLitMaterial($"{MaterialsDir}/IbmClassicBlue.mat", new Color(0.095f, 0.34f, 0.58f), null, Vector2.one, 0.28f, 0.58f);
            var matOffWhite = CreateLitMaterial($"{MaterialsDir}/IbmOffWhite.mat", new Color(0.79f, 0.78f, 0.74f), null, Vector2.one, 0.10f, 0.42f);
            var matPebbleGrey = CreateLitMaterial($"{MaterialsDir}/IbmPebbleGrey.mat", new Color(0.46f, 0.48f, 0.50f), null, Vector2.one, 0.18f, 0.40f);
            var matCharcoal = CreateLitMaterial($"{MaterialsDir}/IbmCharcoal.mat", new Color(0.12f, 0.13f, 0.15f), null, Vector2.one, 0.38f, 0.45f);
            var matMatteBlack = CreateLitMaterial($"{MaterialsDir}/IbmMatteBlack.mat", new Color(0.10f, 0.105f, 0.115f), null, Vector2.one, 0.14f, 0.24f);
            var matAluminum = CreateLitMaterial($"{MaterialsDir}/BrushedAluminum.mat", new Color(0.72f, 0.74f, 0.77f), null, Vector2.one, 0.85f, 0.72f);
            var matSteelFrame = CreateLitMaterial($"{MaterialsDir}/SteelFrame.mat", new Color(0.53f, 0.52f, 0.49f), null, Vector2.one, 0.72f, 0.56f);
            var matClearAcrylic = CreateGlassMaterial($"{MaterialsDir}/ClearAcrylic.mat", new Color(0.72f, 0.78f, 0.82f, 0.30f));
            var matDesk = CreateLitMaterial($"{MaterialsDir}/OperatorDesk.mat", new Color(0.55f, 0.50f, 0.42f), null, Vector2.one, 0.05f, 0.30f);
            var matGlass = CreateGlassMaterial($"{MaterialsDir}/ObservationGlass.mat", new Color(0.45f, 0.68f, 0.82f, 0.24f));
            var matTroffer = CreateEmissiveMaterial($"{MaterialsDir}/FluorescentTroffer.mat", new Color(0.96f, 0.98f, 1f), new Color(1.5f, 1.58f, 1.70f));
            var matRedEpo = CreateEmissiveMaterial($"{MaterialsDir}/EpoRed.mat", new Color(0.85f, 0.12f, 0.12f), new Color(0.6f, 0.05f, 0.05f));
            var matYellowHazard = CreateLitMaterial($"{MaterialsDir}/YellowHazard.mat", new Color(0.92f, 0.74f, 0.08f), null, Vector2.one, 0.1f, 0.45f);

            var matS370Panel = CreateLitMaterial($"{MaterialsDir}/S370FrontPanel.mat", Color.white, $"{TexturesDir}/proc_s370_panel.png", Vector2.one, 0.12f, 0.28f, true, 0.24f);
            var mat3420Front = CreateLitMaterial($"{MaterialsDir}/Ibm3420Front.mat", Color.white, $"{TexturesDir}/ibm3420_tape_front.jpg", Vector2.one, 0.22f, 0.52f, true, 0.12f);
            var mat3350Front = CreateLitMaterial($"{MaterialsDir}/Ibm3350DasdFront.mat", Color.white, $"{TexturesDir}/ibm3350_dasd_front.png", Vector2.one, 0.18f, 0.46f, true, 0.14f);
            var mat3380Front = CreateLitMaterial($"{MaterialsDir}/Ibm3380DasdFront.mat", Color.white, $"{TexturesDir}/ibm3380_dasd_front.png", Vector2.one, 0.16f, 0.46f, true, 0.14f);
            var mat3390Front = CreateLitMaterial($"{MaterialsDir}/Ibm3390DasdFront.mat", Color.white, $"{TexturesDir}/ibm3390_dasd_front.png", Vector2.one, 0.18f, 0.48f, true, 0.14f);
            var mat2314Front = CreateLitMaterial($"{MaterialsDir}/Ibm2314DasdFront.mat", Color.white, $"{TexturesDir}/ibm2314_dasd_front.png", Vector2.one, 0.18f, 0.46f, true, 0.14f);
            var matExitSign = CreateLitMaterial($"{MaterialsDir}/ExitSign.mat", Color.white, $"{TexturesDir}/exit_sign.png", Vector2.one, 0.1f, 0.5f, true, 1.35f);
            var matGreenbar = CreateLitMaterial($"{MaterialsDir}/GreenbarPaper.mat", Color.white, $"{TexturesDir}/proc_greenbar_form.png", Vector2.one, 0f, 0.16f);
            var matManilaCard = CreateLitMaterial($"{MaterialsDir}/PunchCardManila.mat", new Color(0.88f, 0.82f, 0.66f), null, Vector2.one, 0.02f, 0.20f);
            var mat3279Screen = CreateLitMaterial($"{MaterialsDir}/Ibm3279Screen.mat", Color.white, $"{TexturesDir}/proc_3279_blank.png", Vector2.one, 0.0f, 0.05f, true, 0.25f);
            var matKeyboardTop = CreateLitMaterial($"{MaterialsDir}/Ibm3270Keyboard.mat", Color.white, $"{TexturesDir}/proc_3278_kbd.png", Vector2.one, 0.05f, 0.34f);
            var matReel = CreateLitMaterial($"{MaterialsDir}/TapeReel.mat", new Color(0.18f, 0.16f, 0.15f), null, Vector2.one, 0.4f, 0.6f);
            var matLed = CreateEmissiveMaterial($"{MaterialsDir}/StatusLed.mat", new Color(0.95f, 0.65f, 0.1f), new Color(1.8f, 1.2f, 0.2f));
            var matBtnBlue = CreateLitMaterial($"{MaterialsDir}/S370BtnBlue.mat", new Color(0.18f, 0.62f, 0.88f), null, Vector2.one, 0.05f, 0.45f);
            var matBtnRed = CreateLitMaterial($"{MaterialsDir}/S370BtnRed.mat", new Color(0.84f, 0.22f, 0.18f), null, Vector2.one, 0.05f, 0.45f);
            var matBtnGreen = CreateLitMaterial($"{MaterialsDir}/S370BtnGreen.mat", new Color(0.14f, 0.62f, 0.34f), null, Vector2.one, 0.05f, 0.45f);
            var matBtnGrey = CreateLitMaterial($"{MaterialsDir}/S370BtnGrey.mat", new Color(0.68f, 0.70f, 0.72f), null, Vector2.one, 0.05f, 0.40f);

            var matCtrl1403 = CreateLitMaterial($"{MaterialsDir}/Ibm1403CtrlPanel.mat", Color.white, $"{TexturesDir}/proc_1403_ctrl.png", Vector2.one, 0.12f, 0.46f, true, 0.15f);
            var matCtrl3505 = CreateLitMaterial($"{MaterialsDir}/Ibm3505CtrlPanel.mat", Color.white, $"{TexturesDir}/proc_3505_ctrl.png", Vector2.one, 0.15f, 0.48f, true, 0.28f);
            var matCtrl3525 = CreateLitMaterial($"{MaterialsDir}/Ibm3525CtrlPanel.mat", Color.white, $"{TexturesDir}/proc_3525_ctrl.png", Vector2.one, 0.15f, 0.48f, true, 0.28f);
            var matPod3287 = CreateLitMaterial($"{MaterialsDir}/Ibm3287CtrlPod.mat", Color.white, $"{TexturesDir}/proc_3287_pod.png", Vector2.one, 0.12f, 0.44f, true, 0.24f);
            var matChart3287 = CreateLitMaterial($"{MaterialsDir}/Ibm3287Chart.mat", Color.white, $"{TexturesDir}/proc_3287_chart.png", Vector2.one, 0.04f, 0.32f);
            var matStatus3278 = CreateLitMaterial($"{MaterialsDir}/Ibm3278StatusStrip.mat", Color.white, $"{TexturesDir}/proc_3278_status.png", Vector2.one, 0.08f, 0.38f);
            var matBadge1403 = CreateLitMaterial($"{MaterialsDir}/Badge1403.mat", Color.white, $"{TexturesDir}/proc_badge_1403.png", Vector2.one, 0.65f, 0.68f);
            var matBadge3505 = CreateLitMaterial($"{MaterialsDir}/Badge3505.mat", Color.white, $"{TexturesDir}/proc_badge_3505.png", Vector2.one, 0.65f, 0.68f);
            var matBadge3525 = CreateLitMaterial($"{MaterialsDir}/Badge3525.mat", Color.white, $"{TexturesDir}/proc_badge_3525.png", Vector2.one, 0.65f, 0.68f);
            var matBadge3287 = CreateLitMaterial($"{MaterialsDir}/Badge3287.mat", Color.white, $"{TexturesDir}/proc_badge_3287.png", Vector2.one, 0.65f, 0.68f);
            var matBlinkenlichten = CreateLitMaterial($"{MaterialsDir}/BlinkenlichtenSign.mat", Color.white, $"{TexturesDir}/proc_blinkenlichten_sign.png", Vector2.one, 0.04f, 0.24f);
            var matSysprogSign = CreateLitMaterial($"{MaterialsDir}/SysprogSign.mat", Color.white, $"{TexturesDir}/proc_sysprog_sign.png", Vector2.one, 0.02f, 0.16f);
            var matGreenbarPinup = CreateLitMaterial($"{MaterialsDir}/GreenbarPinupPoster.mat", Color.white, $"{TexturesDir}/proc_greenbar_pinup.png", Vector2.one, 0.02f, 0.14f);
            var matBadge029 = CreateLitMaterial($"{MaterialsDir}/Badge029.mat", Color.white, $"{TexturesDir}/proc_badge_029.png", Vector2.one, 0.65f, 0.68f);
            var matSwitch029 = CreateLitMaterial($"{MaterialsDir}/Ibm029SwitchPanel.mat", Color.white, $"{TexturesDir}/proc_029_switches.png", Vector2.one, 0.55f, 0.62f);
            var matCardFaceManila = CreateLitMaterial($"{MaterialsDir}/PunchCardFaceManila.mat", Color.white, $"{TexturesDir}/proc_punchcard_manila.png", Vector2.one, 0.02f, 0.20f);
            var matCardFaceBlue = CreateLitMaterial($"{MaterialsDir}/PunchCardFaceBlue.mat", Color.white, $"{TexturesDir}/proc_punchcard_blue.png", Vector2.one, 0.02f, 0.20f);
            var matSelectricMemo = CreateLitMaterial($"{MaterialsDir}/SelectricMemo.mat", Color.white, $"{TexturesDir}/proc_selectric_memo.png", Vector2.one, 0.02f, 0.16f);
            var matTerracotta = CreateLitMaterial($"{MaterialsDir}/TerracottaPot.mat", new Color(0.68f, 0.34f, 0.22f), null, Vector2.one, 0.04f, 0.28f);
            var matPlantDark = CreateLitMaterial($"{MaterialsDir}/PlantLeafDark.mat", new Color(0.14f, 0.36f, 0.18f), null, Vector2.one, 0.02f, 0.34f);
            var matPlantLight = CreateLitMaterial($"{MaterialsDir}/PlantLeafLight.mat", new Color(0.28f, 0.52f, 0.26f), null, Vector2.one, 0.02f, 0.36f);
            var matS370ArchChart = CreateLitMaterial($"{MaterialsDir}/S370ArchChart.mat", Color.white, $"{TexturesDir}/proc_s370_arch_chart.png", Vector2.one, 0.02f, 0.22f);
            var matHallwayWalnut = CreateLitMaterial($"{MaterialsDir}/HallwayWalnut.mat", new Color(0.30f, 0.20f, 0.13f), null, Vector2.one, 0.06f, 0.34f);
            var matHallwayCarpet = CreateLitMaterial($"{MaterialsDir}/HallwayCarpet.mat", new Color(0.20f, 0.22f, 0.21f), null, Vector2.one, 0.0f, 0.08f);

            var palette = new DeviceMaterialPalette
            {
                IbmBlue = matIbmBlue,
                OffWhite = matOffWhite,
                PebbleGrey = matPebbleGrey,
                Charcoal = matCharcoal,
                MatteBlack = matMatteBlack,
                Aluminum = matAluminum,
                SteelFrame = matSteelFrame,
                ClearAcrylic = matClearAcrylic,
                Desk = matDesk,
                Greenbar = matGreenbar,
                ManilaCard = matManilaCard,
                Led = matLed,
                Screen3279 = mat3279Screen,
                KeyboardTop = matKeyboardTop,
                Ctrl1403 = matCtrl1403,
                Ctrl3505 = matCtrl3505,
                Ctrl3525 = matCtrl3525,
                Pod3287 = matPod3287,
                Chart3287 = matChart3287,
                Status3278 = matStatus3278,
                S370Panel = matS370Panel,
                ButtonBlue = matBtnBlue,
                ButtonRed = matBtnRed,
                ButtonGreen = matBtnGreen,
                ButtonGrey = matBtnGrey,
                Badge1403 = matBadge1403,
                Badge3505 = matBadge3505,
                Badge3525 = matBadge3525,
                Badge3287 = matBadge3287,
                Badge029 = matBadge029,
                BlinkenlichtenSign = matBlinkenlichten,
                SysprogSign = matSysprogSign,
                GreenbarPinupPoster = matGreenbarPinup,
                Switch029 = matSwitch029,
                PunchCardFaceManila = matCardFaceManila,
                PunchCardFaceBlue = matCardFaceBlue,
                SelectricMemo = matSelectricMemo,
                Terracotta = matTerracotta,
                PlantLeafDark = matPlantDark,
                PlantLeafLight = matPlantLight
            };

            // 3. Build Modular Device Prefabs
            var s370Prefab = BuildMainframePrefab(s370Era, palette);
            var consolePrefab = BuildConsolePrefab(palette);
            var tapePrefab = BuildTapeDrivePrefab(matIbmBlue, matCharcoal, matAluminum, mat3420Front, matReel, matLed);
            var reader3505Prefab = BuildCardReader3505Prefab(palette);
            var punch3525Prefab = BuildCardPunch3525Prefab(palette);
            var printerPrefab = BuildPrinter1403Prefab(palette);
            var printer3287Prefab = BuildPrinter3287Prefab(palette);
            var dasdPrefab = BuildDasd3350Prefab(matIbmBlue, matOffWhite, matCharcoal, matAluminum, mat3350Front, mat3380Front, mat3390Front, mat2314Front, matLed);
            var termPrefab = BuildTerminal3279Prefab(palette);
            AssetDatabase.SaveAssets();

            // 4. Create & Populate Scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.36f, 0.42f);
            RenderSettings.ambientEquatorColor = new Color(0.20f, 0.22f, 0.26f);
            RenderSettings.ambientGroundColor = new Color(0.09f, 0.10f, 0.12f);

            BuildPostProcessingVolume();

            var roomScaler = BuildArchitecture(matFloor, matVentGrille, matCeiling, matWall, matIbmBlue, matOffWhite, matCharcoal, matAluminum, matGlass, matTroffer, matExitSign, matRedEpo, matYellowHazard, matLed, matS370ArchChart, matHallwayWalnut, matHallwayCarpet);

            // Place iconic 1970s "ACHTUNG! ... BLINKENLICHTEN" visitor easel near the spawn point
            DeviceModelBuilder.BuildBlinkenlichtenEasel(roomScaler.transform, new Vector3(2.35f, 0f, -6.45f), 210f, palette);

            // Tape classic 1403 greenbar ASCII overstrike pin-up printout to the West wall behind the 3279 user terminals
            DeviceModelBuilder.BuildGreenbarPinupPoster(roomScaler.transform, new Vector3(-10.985f, 1.72f, 1.15f), 90f, palette);

            // Place detailed non-functional IBM 029 Keypunch prop against the South wall near the 3505/3525 card units
            DeviceModelBuilder.BuildIbm029KeypunchProp(roomScaler.transform, new Vector3(2.65f, 0f, -8.55f), 0f, palette);

            // Managers root
            var managersGo = new GameObject("ComputerRoomManagers");
            var deviceMgr = managersGo.AddComponent<RoomDeviceManager>();
            deviceMgr.RoomScaler = roomScaler;
            deviceMgr.DasdCabinetPrefab = dasdPrefab;
            var uiController = managersGo.AddComponent<ComputerRoomUiController>();

            // Place Mainframe (North Center, facing South toward player)
            var mfGo = (GameObject)PrefabUtility.InstantiatePrefab(s370Prefab, scene);
            mfGo.name = "IBM_System370_Mainframe";
            mfGo.transform.position = new Vector3(0f, 0f, 4.25f);
            mfGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            deviceMgr.Mainframe = mfGo.GetComponent<MainframeUnit>();

            // Place Operator Console (docked on the attached L-shaped S/370 Formica peninsula — Hercules Console 0009)
            var conGo = (GameObject)PrefabUtility.InstantiatePrefab(consolePrefab, scene);
            conGo.name = "IBM_HerculesConsole_0009";
            conGo.transform.position = new Vector3(-1.48f, 0f, 2.45f);
            conGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            var conUnit = conGo.GetComponent<OperatorConsoleUnit>();
            conUnit.UnitDisplayName = "Hercules Operator Console";
            conUnit.CuuAddress = "0009";
            deviceMgr.OperatorConsole = conUnit;

            // Populate all 1970s working computer-room props (live clock, Halon, binder rack, carts, Green Card runbook, etc.)
            RoomPropsBuilder.BuildAllWorkingRoomProps(roomScaler.transform, conGo.transform, roomScaler.CurrentWidth, roomScaler.CurrentDepth, palette);

            // Place Dedicated MVS Master Console 3279 (docked on right S/370 Formica peninsula — operator faces East tape drives)
            var mvsConGo = (GameObject)PrefabUtility.InstantiatePrefab(termPrefab, scene);
            mvsConGo.name = "IBM_3279_MVS_Console_0010";
            mvsConGo.transform.position = new Vector3(1.48f, 0f, 2.45f);
            mvsConGo.transform.rotation = Quaternion.Euler(0f, 270f, 0f);
            var mvsConUnit = mvsConGo.GetComponent<Terminal3279Unit>();
            mvsConUnit.UnitId = "MVS-CONSOLE-0010";
            mvsConUnit.UnitDisplayName = "MVS Master Console (3279)";
            mvsConUnit.CuuAddress = "0010";
            mvsConUnit.DeviceModel = "3279";
            mvsConUnit.TerminalGroup = "CONSOLE";
            mvsConUnit.LuName = "CONSOLE";
            mvsConUnit.IsMvsConsole = true;
            deviceMgr.MvsConsoleTerminal = mvsConUnit;

            // Pre-build the fallback desk (vintage IBM Selectric + potted plant) shown when 0010 is not defined in Hercules
            var fallbackDesk = DeviceModelBuilder.BuildSelectricFallbackDesk(
                null,
                mvsConGo.transform.position,
                mvsConGo.transform.rotation,
                palette);
            fallbackDesk.SetActive(false);
            deviceMgr.MvsConsoleFallbackDesk = fallbackDesk;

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

            // Place side-by-side IBM 3505 Card Reader + IBM 3525 Card Punch (South-Center-Right island)
            var cardReaderGo = (GameObject)PrefabUtility.InstantiatePrefab(reader3505Prefab, scene);
            cardReaderGo.name = "IBM_3505_CardReader";
            cardReaderGo.transform.position = new Vector3(1.22f, 0f, -1.6f);
            cardReaderGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            deviceMgr.CardUnit = cardReaderGo.GetComponent<CardReaderPunchUnit>();

            var cardPunchGo = (GameObject)PrefabUtility.InstantiatePrefab(punch3525Prefab, scene);
            cardPunchGo.name = "IBM_3525_CardPunch";
            cardPunchGo.transform.position = new Vector3(2.58f, 0f, -1.6f);
            cardPunchGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            deviceMgr.CardPunchUnit = cardPunchGo.GetComponent<CardReaderPunchUnit>();

            // Place IBM 1403 Line Printer (South-Center-Left island)
            var prtGo = (GameObject)PrefabUtility.InstantiatePrefab(printerPrefab, scene);
            prtGo.name = "IBM_1403_LinePrinter";
            prtGo.transform.position = new Vector3(-1.6f, 0f, -1.7f);
            prtGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            deviceMgr.Printer1403 = prtGo.GetComponent<Printer1403Unit>();

            // Place 3x IBM 3279 Color Display Terminal Workstations + 1x IBM 3287 Cluster Printer along West wall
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

            var prt3287Go = (GameObject)PrefabUtility.InstantiatePrefab(printer3287Prefab, scene);
            prt3287Go.name = "IBM_3287_Printer_00C7";
            prt3287Go.transform.SetParent(termParent.transform, false);
            prt3287Go.transform.position = new Vector3(-5.2f, 0f, -3.65f);
            prt3287Go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            deviceMgr.Printer3287 = prt3287Go.GetComponent<Printer1403Unit>();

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
                new StationBookmark { StationName = "1: IBM Mainframe", Position = new Vector3(0f, 0.05f, 1.65f), YawDegrees = 0f, PitchDegrees = 4f },
                new StationBookmark { StationName = "2: Operator Console", Position = new Vector3(-1.65f, 0.05f, -0.55f), YawDegrees = -15f, PitchDegrees = 12f },
                new StationBookmark { StationName = "3: 3420 Tape Drives", Position = new Vector3(2.9f, 0.05f, 0.4f), YawDegrees = 90f, PitchDegrees = 4f },
                new StationBookmark { StationName = "4: 3505 Reader & 3525 Punch", Position = new Vector3(1.9f, 0.05f, -3.5f), YawDegrees = 0f, PitchDegrees = 10f },
                new StationBookmark { StationName = "5: 3279 Terminals", Position = new Vector3(-2.8f, 0.05f, 0.1f), YawDegrees = -90f, PitchDegrees = 8f },
                new StationBookmark { StationName = "6: 1403 Line Printer", Position = new Vector3(-1.6f, 0.05f, -3.6f), YawDegrees = 0f, PitchDegrees = 8f },
                new StationBookmark { StationName = "7: DASD Storage Wing", Position = new Vector3(-1.8f, 0.05f, 4.9f), YawDegrees = 0f, PitchDegrees = 6f },
                new StationBookmark { StationName = "8: MVS Master Console (0010)", Position = new Vector3(1.65f, 0.05f, -0.55f), YawDegrees = 15f, PitchDegrees = 12f }
            };

            var interact = player.AddComponent<InteractionController>();
            interact.RayOrigin = camGo.transform;

            return player;
        }

        private static RoomArchitectureScaler BuildArchitecture(
            Material matFloor, Material matVentGrille, Material matCeiling, Material matWall, Material matBlue,
            Material matOffWhite, Material matCharcoal, Material matAluminum, Material matGlass, Material matTroffer,
            Material matExitSign, Material matRedEpo, Material matYellowHazard, Material matLed,
            Material matS370ArchChart, Material matHallwayWalnut, Material matHallwayCarpet)
        {
            var root = new GameObject("RaisedFloorComputerCenter");
            var scaler = root.AddComponent<RoomArchitectureScaler>();
            float width = 22f;
            float depth = 19f;
            float height = 3.4f;
            scaler.CurrentWidth = width;
            scaler.CurrentDepth = depth;
            scaler.RoomHeight = height;

            // Raised Floor Deck
            var floor = CreateBox("RaisedFloorDeck", root.transform, new Vector3(0f, -0.15f, 0f), new Vector3(width, 0.3f, depth), matFloor);
            scaler.FloorDeck = floor.transform;

            // Acoustic Ceiling + Suspended Aluminum T-Bar Drop-Ceiling Grid
            var ceiling = CreateBox("AcousticCeiling", root.transform, new Vector3(0f, height + 0.1f, 0f), new Vector3(width, 0.2f, depth), matCeiling);
            scaler.CeilingDeck = ceiling.transform;

            var gridRoot = new GameObject("CeilingTBarGrid").transform;
            gridRoot.SetParent(root.transform, false);
            for (float gx = -width * 0.5f + 1.2f; gx < width * 0.5f - 0.5f; gx += 1.2f)
            {
                var bar = CreateBox($"TBarX_{gx:0.0}", gridRoot, new Vector3(gx, height - 0.004f, 0f), new Vector3(0.028f, 0.008f, depth), matAluminum, false);
                bar.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            for (float gz = -depth * 0.5f + 1.2f; gz < depth * 0.5f - 0.5f; gz += 1.2f)
            {
                var bar = CreateBox($"TBarZ_{gz:0.0}", gridRoot, new Vector3(0f, height - 0.004f, gz), new Vector3(width, 0.008f, 0.028f), matAluminum, false);
                bar.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // Framed IBM System/370 Architecture Wall Chart (North wall, right of clock)
            var chartRoot = new GameObject("S370ArchitectureWallChart").transform;
            chartRoot.SetParent(root.transform, false);
            chartRoot.position = new Vector3(5.6f, 2.02f, depth * 0.5f - 0.025f);
            CreateBox("ChartFrame", chartRoot, Vector3.zero, new Vector3(1.62f, 1.03f, 0.03f), matAluminum, false);
            CreateBox("ChartBacking", chartRoot, new Vector3(0f, 0f, -0.012f), new Vector3(1.54f, 0.95f, 0.014f), matCharcoal, false);
            var chartFace = GameObject.CreatePrimitive(PrimitiveType.Quad);
            chartFace.name = "ChartFace";
            chartFace.transform.SetParent(chartRoot, false);
            chartFace.transform.localPosition = new Vector3(0f, 0f, -0.022f);
            chartFace.transform.localScale = new Vector3(1.52f, 0.93f, 1f);
            chartFace.GetComponent<Renderer>().sharedMaterial = matS370ArchChart;
            Object.DestroyImmediate(chartFace.GetComponent<Collider>());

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
            CreateBox("South_WindowSill", southRoot.transform, new Vector3(0f, 1.01f, -0.08f), new Vector3(width, 0.04f, 0.26f), matAluminum, false);
            CreateBox("South_UpperHeader", southRoot.transform, new Vector3(0f, height - 0.25f, -0.1f), new Vector3(width, 0.5f, 0.2f), matWall);
            CreateBox("South_GlassWindow", southRoot.transform, new Vector3(0f, 1.95f, -0.08f), new Vector3(width - 0.4f, 1.9f, 0.04f), matGlass);
            CreateBox("South_DoorPierRight", southRoot.transform, new Vector3(-1.11f, 1.95f, -0.06f), new Vector3(0.90f, 1.90f, 0.22f), matWall);
            CreateBox("South_DoorPierRightTrim", southRoot.transform, new Vector3(-1.56f, 1.95f, -0.04f), new Vector3(0.05f, 1.92f, 0.24f), matAluminum, false);
            CreateBox("South_DoorPierLeft", southRoot.transform, new Vector3(1.21f, 1.95f, -0.06f), new Vector3(1.10f, 1.90f, 0.22f), matWall);
            CreateBox("South_DoorPierLeftTrim", southRoot.transform, new Vector3(1.76f, 1.95f, -0.04f), new Vector3(0.05f, 1.92f, 0.24f), matAluminum, false);
            for (float x = -8f; x <= 8f; x += 2f)
                CreateBox($"South_Mullion_{x}", southRoot.transform, new Vector3(x, 1.95f, -0.06f), new Vector3(0.06f, 1.95f, 0.08f), matAluminum);

            // Warm 1970s Outer Observation Corridor behind the South Glass (eliminates exterior skybox void)
            var hallRoot = new GameObject("OuterObservationHallway").transform;
            hallRoot.SetParent(southRoot.transform, false);
            const float hallDepth = 3.2f;
            CreateBox("Hall_Floor", hallRoot, new Vector3(0f, -0.05f, -0.2f - hallDepth * 0.5f), new Vector3(width + 0.4f, 0.1f, hallDepth), matHallwayCarpet, false);
            CreateBox("Hall_Ceiling", hallRoot, new Vector3(0f, height - 0.15f, -0.2f - hallDepth * 0.5f), new Vector3(width + 0.4f, 0.12f, hallDepth), matCeiling, false);
            CreateBox("Hall_BackWall", hallRoot, new Vector3(0f, height * 0.5f, -0.2f - hallDepth), new Vector3(width + 0.4f, height, 0.16f), matHallwayWalnut, false);
            CreateBox("Hall_Baseboard", hallRoot, new Vector3(0f, 0.08f, -0.12f - hallDepth), new Vector3(width, 0.16f, 0.03f), matCharcoal, false);
            CreateBox("Hall_EastEnd", hallRoot, new Vector3(width * 0.5f + 0.1f, height * 0.5f, -0.2f - hallDepth * 0.5f), new Vector3(0.2f, height, hallDepth), matWall, false);
            CreateBox("Hall_WestEnd", hallRoot, new Vector3(-width * 0.5f - 0.1f, height * 0.5f, -0.2f - hallDepth * 0.5f), new Vector3(0.2f, height, hallDepth), matWall, false);
            for (float rx = -9f; rx <= 9f; rx += 3f)
                CreateBox($"Hall_PanelReveal_{rx}", hallRoot, new Vector3(rx, height * 0.5f, -0.11f - hallDepth), new Vector3(0.03f, height - 0.3f, 0.02f), matAluminum, false);
            // Visitor observation bench & warm tungsten corridor sconces
            CreateBox("Hall_BenchSeat", hallRoot, new Vector3(-4.2f, 0.44f, -2.65f), new Vector3(2.2f, 0.08f, 0.50f), matCharcoal, false);
            CreateBox("Hall_BenchLegL", hallRoot, new Vector3(-5.1f, 0.22f, -2.65f), new Vector3(0.06f, 0.44f, 0.44f), matAluminum, false);
            CreateBox("Hall_BenchLegR", hallRoot, new Vector3(-3.3f, 0.22f, -2.65f), new Vector3(0.06f, 0.44f, 0.44f), matAluminum, false);
            float[] sconceXs = { -6.5f, 0f, 6.5f };
            foreach (float sx in sconceXs)
            {
                CreateBox($"Hall_Sconce_{sx}", hallRoot, new Vector3(sx, 2.25f, -0.10f - hallDepth), new Vector3(0.24f, 0.16f, 0.09f), matTroffer, false);
                var hlGo = new GameObject($"Hall_WarmLight_{sx}");
                hlGo.transform.SetParent(hallRoot, false);
                hlGo.transform.localPosition = new Vector3(sx, 2.45f, -1.75f);
                var hl = hlGo.AddComponent<Light>();
                hl.type = LightType.Point;
                hl.color = new Color(1.0f, 0.86f, 0.66f); // Warm 1970s tungsten corridor glow
                hl.intensity = 3.6f;
                hl.range = 8.5f;
                hl.shadows = LightShadows.None;
            }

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
                    bool isShadowKey = (Mathf.Approximately(x, -2.0f) || Mathf.Approximately(x, 2.0f)) &&
                                       (Mathf.Approximately(z, -5.0f) || Mathf.Approximately(z, 5.0f));
                    if (isShadowKey)
                    {
                        // Downward Spot light uses 1 shadow map instead of 6 (cubemap), giving 6x sharper shadows & zero atlas warning
                        l.type = LightType.Spot;
                        lightGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                        l.spotAngle = 132f;
                        l.innerSpotAngle = 62f;
                        l.color = new Color(0.95f, 0.98f, 1.0f);
                        l.intensity = 10.5f;
                        l.range = 12.0f;
                        l.shadows = LightShadows.Soft;
                        l.shadowStrength = 0.65f;
                    }
                    else
                    {
                        l.type = LightType.Point;
                        l.color = new Color(0.90f, 0.95f, 1.0f);
                        l.intensity = 3.2f;
                        l.range = 8.5f;
                        l.shadows = LightShadows.None;
                    }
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

        private static GameObject BuildMainframePrefab(MainframeEraProfile era, in DeviceMaterialPalette palette)
        {
            var root = new GameObject("IBM_S370_Mainframe");
            root.AddComponent<BoxCollider>();
            var unit = root.AddComponent<MainframeUnit>();
            unit.UnitId = "MAINFRAME-S370";
            unit.UnitDisplayName = "IBM System/370 Model 158";
            unit.CuuAddress = "CPU0";
            unit.DeviceModel = "S/370";
            unit.EraProfile = era;

            var vis = new GameObject("VisualRoot");
            vis.transform.SetParent(root.transform, false);
            unit.VisualRoot = vis.transform;

            DeviceModelBuilder.PopulateS370MainframeVisuals(unit, vis.transform, palette);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/IBM_S370_Mainframe.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildConsolePrefab(in DeviceMaterialPalette palette)
        {
            var root = new GameObject("IBM_OperatorConsole");
            root.AddComponent<BoxCollider>();
            var unit = root.AddComponent<OperatorConsoleUnit>();
            unit.UnitId = "CONSOLE-0009";
            unit.UnitDisplayName = "System Operator Console";
            unit.CuuAddress = "0009";
            unit.DeviceModel = "3215-C";

            var vis = new GameObject("VisualRoot");
            vis.transform.SetParent(root.transform, false);
            unit.VisualRoot = vis.transform;

            DeviceModelBuilder.PopulateOperatorConsoleVisuals(unit, vis.transform, palette);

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

            // Photorealistic IBM 3420 front panel (includes crisp tape reels behind the glass window)
            CreateBox("FrontFacade", vis.transform, new Vector3(0f, 0.96f, 0.386f), new Vector3(0.72f, 1.62f, 0.015f), matFront, false);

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

        private static GameObject BuildCardReader3505Prefab(in DeviceMaterialPalette palette)
        {
            var root = new GameObject("IBM_3505_CardReader");
            root.AddComponent<BoxCollider>();
            var unit = root.AddComponent<CardReaderPunchUnit>();
            unit.UnitId = "CARD-3505-000C";
            unit.UnitDisplayName = "IBM 3505 Card Reader";
            unit.Role = CardUnitRole.Reader3505;
            unit.ReaderCuu = "000C";
            unit.PunchCuu = "000D";

            var vis = new GameObject("VisualRoot");
            vis.transform.SetParent(root.transform, false);
            unit.VisualRoot = vis.transform;

            DeviceModelBuilder.Populate3505ReaderVisuals(unit, vis.transform, palette);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/IBM_3505_CardReader.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildCardPunch3525Prefab(in DeviceMaterialPalette palette)
        {
            var root = new GameObject("IBM_3525_CardPunch");
            root.AddComponent<BoxCollider>();
            var unit = root.AddComponent<CardReaderPunchUnit>();
            unit.UnitId = "CARD-3525-000D";
            unit.UnitDisplayName = "IBM 3525 Card Punch";
            unit.Role = CardUnitRole.Punch3525;
            unit.ReaderCuu = "000C";
            unit.PunchCuu = "000D";

            var vis = new GameObject("VisualRoot");
            vis.transform.SetParent(root.transform, false);
            unit.VisualRoot = vis.transform;

            DeviceModelBuilder.Populate3525PunchVisuals(unit, vis.transform, palette);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/IBM_3525_CardPunch.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildPrinter1403Prefab(in DeviceMaterialPalette palette)
        {
            var root = new GameObject("IBM_1403_Printer");
            root.AddComponent<BoxCollider>();
            var unit = root.AddComponent<Printer1403Unit>();
            unit.IsClusterPrinter3287 = false;
            unit.UnitId = "PRINTER-000E";
            unit.UnitDisplayName = "IBM 1403 Line Printer";
            unit.CuuAddress = "000E";
            unit.DeviceModel = "1403";

            var vis = new GameObject("VisualRoot");
            vis.transform.SetParent(root.transform, false);
            unit.VisualRoot = vis.transform;

            DeviceModelBuilder.Populate1403PrinterVisuals(unit, vis.transform, palette);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/IBM_1403_Printer.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildPrinter3287Prefab(in DeviceMaterialPalette palette)
        {
            var root = new GameObject("IBM_3287_Printer");
            root.AddComponent<BoxCollider>();
            var unit = root.AddComponent<Printer1403Unit>();
            unit.IsClusterPrinter3287 = true;
            unit.UnitId = "PRINTER-00C7";
            unit.UnitDisplayName = "IBM 3287 Cluster Printer";
            unit.CuuAddress = "00C7";
            unit.DeviceModel = "3287";

            var vis = new GameObject("VisualRoot");
            vis.transform.SetParent(root.transform, false);
            unit.VisualRoot = vis.transform;

            DeviceModelBuilder.Populate3287PrinterVisuals(unit, vis.transform, palette);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/IBM_3287_Printer.prefab");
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

        private static GameObject BuildTerminal3279Prefab(in DeviceMaterialPalette palette)
        {
            var root = new GameObject("IBM_3279_Terminal");
            root.AddComponent<BoxCollider>();
            var unit = root.AddComponent<Terminal3279Unit>();
            unit.UnitId = "TERM-0400";
            unit.UnitDisplayName = "IBM 3279 Color Display Terminal";
            unit.CuuAddress = "0400";
            unit.DeviceModel = "3279";

            var vis = new GameObject("VisualRoot");
            vis.transform.SetParent(root.transform, false);
            unit.VisualRoot = vis.transform;

            DeviceModelBuilder.Populate3278TerminalVisuals(unit, vis.transform, palette);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsDir}/IBM_3279_Terminal.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void SaveProceduralPng(string assetPath, Texture2D tex)
        {
            if (tex == null) return;
            byte[] png = ImageConversion.EncodeToPNG(tex);
            if (png != null && png.Length > 0)
                File.WriteAllBytes(assetPath, png);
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
            bloom.threshold.value = 0.88f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.42f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.68f;

            if (!profile.TryGet<ColorAdjustments>(out var colorAdj))
                colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = -0.08f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 14f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 9f;

            if (!profile.TryGet<Vignette>(out var vig))
                vig = profile.Add<Vignette>(true);
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.20f;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.38f;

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
            crac.position = new Vector3(9.4f, 0f, 6.2f);
            crac.rotation = Quaternion.Euler(0f, -90f, 0f);
            CreateBox("CracPlinth", crac, new Vector3(0f, 0.08f, 0f), new Vector3(1.8f, 0.16f, 0.95f), matCharcoal);
            CreateBox("CracBody", crac, new Vector3(0f, 1.15f, 0f), new Vector3(1.85f, 2.0f, 0.96f), matOffWhite);
            CreateBox("CracIntake", crac, new Vector3(0f, 1.65f, 0.49f), new Vector3(1.55f, 0.65f, 0.03f), matVentGrille, false);
            CreateBox("CracStripe", crac, new Vector3(0f, 1.15f, 0.49f), new Vector3(1.85f, 0.10f, 0.02f), matBlue, false);
            CreateBox("CracStatusLed", crac, new Vector3(0.65f, 1.15f, 0.505f), new Vector3(0.08f, 0.03f, 0.015f), matLed, false);

            // 2. Magnetic Tape Reel Storage Rack (South-East wall beside the 3420 tape bank)
            var rack = new GameObject("MagneticTapeStorageRack").transform;
            rack.SetParent(props, false);
            rack.position = new Vector3(9.9f, 0f, -5.6f);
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
