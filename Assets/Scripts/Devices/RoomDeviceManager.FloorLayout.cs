using System;
using System.Collections.Generic;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    public readonly struct BuiltInRoomPropInfo
    {
        public readonly string ObjectName;
        public readonly string DisplayName;
        public readonly string ShortLabel;
        public readonly bool IsFloorMovable;
        public readonly float WidthMeters;
        public readonly float DepthMeters;
        public readonly float WallOffset;
        public readonly bool FacesNegativeZ;

        public BuiltInRoomPropInfo(string objectName, string displayName, string shortLabel, bool isFloorMovable, float w, float d, float wallOffset = 0.04f, bool facesNegativeZ = false)
        {
            ObjectName = objectName;
            DisplayName = displayName;
            ShortLabel = shortLabel;
            IsFloorMovable = isFloorMovable;
            WidthMeters = w;
            DepthMeters = d;
            WallOffset = wallOffset;
            FacesNegativeZ = facesNegativeZ;
        }
    }

    public partial class RoomDeviceManager
    {
        public static readonly BuiltInRoomPropInfo[] BuiltInRoomProps =
        {
            // Floor-standing props (movable, rotatable, and hideable)
            new BuiltInRoomPropInfo("CRAC_AirConditioner",         "CRAC Air Conditioner",    "CRAC",   true,  1.85f, 0.96f),
            new BuiltInRoomPropInfo("MagneticTapeStorageRack",     "Magnetic Tape Rack",      "RACK",   true,  1.90f, 0.45f),
            new BuiltInRoomPropInfo("IBM_029_Keypunch_Prop",       "IBM 029 Keypunch",        "029",    true,  1.35f, 0.85f),
            new BuiltInRoomPropInfo("TabCardFileCabinet",          "Tab Card File Cabinet",   "TABS",   true,  0.65f, 0.72f),
            new BuiltInRoomPropInfo("PrintoutBurstingCartAndPaper","Printout Bursting Cart",  "CART",   true,  1.25f, 0.85f),
            new BuiltInRoomPropInfo("RollingTapeReelTruck",        "Rolling Tape Truck",      "TRUCK",  true,  1.05f, 0.60f),
            new BuiltInRoomPropInfo("IBM_ReferenceManualRack",     "IBM Manual Binder Rack",  "DOCS",   true,  1.15f, 0.48f),

            // Wall-mounted decorative props (snap-draggable across North/East/West walls & hideable)
            new BuiltInRoomPropInfo("GreenbarPinupPoster",         "Greenbar Pin-up Poster",  "PINUP",  false, 0.65f, 0.25f, 0.015f, false),
            new BuiltInRoomPropInfo("MainframeShopDartboard",      "Shop Dartboard",          "DARTS",  false, 0.55f, 0.25f, 0.030f, false),
            new BuiltInRoomPropInfo("ShiftScheduleBoard",          "Shift Schedule Board",    "SCHED",  false, 1.25f, 0.25f, 0.040f, false),
            new BuiltInRoomPropInfo("NoSmokingSign",               "No Smoking Sign",         "SIGN",   false, 0.50f, 0.25f, 0.040f, false),
            new BuiltInRoomPropInfo("S370ArchitectureWallChart",   "S/370 Architecture Chart","CHART",  false, 1.62f, 0.25f, 0.025f, true),
            new BuiltInRoomPropInfo("TempHumidityRecorder",        "Temp/Humidity Recorder",  "TEMP",   false, 0.50f, 0.25f, 0.050f, false),
            new BuiltInRoomPropInfo("RaisedFloorTilePuller",       "Raised Floor Tile Puller","PULLER", false, 0.45f, 0.25f, 0.070f, false),
        };

        private struct DefaultLayoutPose
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public bool WasActive;
        }

        private readonly Dictionary<string, DefaultLayoutPose> _defaultPoses = new Dictionary<string, DefaultLayoutPose>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, GameObject> _propCache = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        private readonly List<CustomPlacedPropTag> _spawnedCustomProps = new List<CustomPlacedPropTag>();
        private Transform _customPropsRoot;

        public IReadOnlyList<CustomPlacedPropTag> SpawnedCustomProps => _spawnedCustomProps;

        public static string GetDeviceLayoutKey(BaseDeviceUnit unit)
        {
            if (unit == null) return "";
            if (!string.IsNullOrWhiteSpace(unit.UnitId))
                return "DEV:" + unit.UnitId.Trim();
            if (!string.IsNullOrWhiteSpace(unit.CuuAddress))
                return "DEV:" + unit.CuuAddress.Trim();
            return "DEV:" + unit.gameObject.name;
        }

        public GameObject FindBuiltInPropObject(string propName)
        {
            if (string.IsNullOrWhiteSpace(propName))
                return null;
            if (_propCache.TryGetValue(propName, out var cached) && cached != null)
                return cached;

            // Search under RoomScaler hierarchy first (finds inactive props too!)
            if (RoomScaler != null)
            {
                var found = FindChildRecursive(RoomScaler.transform, propName);
                if (found != null)
                {
                    _propCache[propName] = found.gameObject;
                    return found.gameObject;
                }
            }

            var active = GameObject.Find(propName);
            if (active != null)
                _propCache[propName] = active;
            return active;
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            if (string.Equals(root.name, targetName, StringComparison.Ordinal))
                return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var hit = FindChildRecursive(root.GetChild(i), targetName);
                if (hit != null) return hit;
            }
            return null;
        }

        private void RecordDefaultPoseIfNeeded(string key, GameObject go)
        {
            if (string.IsNullOrEmpty(key) || go == null || _defaultPoses.ContainsKey(key))
                return;
            _defaultPoses[key] = new DefaultLayoutPose
            {
                Position = go.transform.position,
                Rotation = go.transform.rotation,
                WasActive = go.activeSelf
            };
        }

        private void CollectActiveDevicesForLayout(List<BaseDeviceUnit> list)
        {
            list.Clear();
            if (Mainframe != null) list.Add(Mainframe);
            if (OperatorConsole != null) list.Add(OperatorConsole);
            if (MvsConsoleTerminal != null) list.Add(MvsConsoleTerminal);
            if (CardUnit != null) list.Add(CardUnit);
            if (CardPunchUnit != null) list.Add(CardPunchUnit);
            if (TapeLibrary3494 != null) list.Add(TapeLibrary3494);
            if (FiconDirectorRack != null) list.Add(FiconDirectorRack);
            if (EthernetSwitchRack != null) list.Add(EthernetSwitchRack);
            if (DasdUnits != null) list.AddRange(DasdUnits);
            if (TapeDrives != null) list.AddRange(TapeDrives);
            if (Printers != null) list.AddRange(Printers);
            if (ClusterPrinters != null) list.AddRange(ClusterPrinters);
            if (DisketteDrives != null) list.AddRange(DisketteDrives);
            if (Terminals != null)
            {
                for (int i = 0; i < Terminals.Count; i++)
                {
                    if (Terminals[i] != null && Terminals[i] != MvsConsoleTerminal)
                        list.Add(Terminals[i]);
                }
            }
        }

        private readonly List<BaseDeviceUnit> _layoutDeviceScratch = new List<BaseDeviceUnit>(64);

        private bool _s370CounterAnchorsCaptured;
        private Vector3 _s370LeftConsoleLocalPos;
        private Quaternion _s370LeftConsoleLocalRot;
        private Vector3 _s370RightTerminalLocalPos;
        private Quaternion _s370RightTerminalLocalRot;

        public bool IsAnchoredToS370Counter(BaseDeviceUnit unit)
        {
            if (IsModernZMode || unit == null || Mainframe == null)
                return false;
            return unit == OperatorConsole || unit == MvsConsoleTerminal;
        }

        private void EnsureS370CounterAnchorsCaptured()
        {
            if (_s370CounterAnchorsCaptured || Mainframe == null)
                return;
            // Compute exact local offsets from the canonical S/370 default pose so they rotate & translate cleanly with Mainframe
            Vector3 mfPos = Mainframe.transform.position;
            Quaternion mfRot = Mainframe.transform.rotation;
            Vector3 leftWorldPos = new Vector3(-1.48f, 0f, 2.45f);
            Quaternion leftWorldRot = Quaternion.Euler(0f, 90f, 0f);
            Vector3 rightWorldPos = new Vector3(1.48f, 0f, 2.45f);
            Quaternion rightWorldRot = Quaternion.Euler(0f, 270f, 0f);

            // If Mainframe is already at its default (0,0,4.25), capture relative to it; otherwise use canonical default frame
            Vector3 canonMfPos = new Vector3(0f, 0f, 4.25f);
            Quaternion canonMfRot = _defaultPoses.TryGetValue(GetDeviceLayoutKey(Mainframe), out var dp) ? dp.Rotation : mfRot;
            Quaternion invCanon = Quaternion.Inverse(canonMfRot);

            _s370LeftConsoleLocalPos = invCanon * (leftWorldPos - canonMfPos);
            _s370LeftConsoleLocalRot = invCanon * leftWorldRot;
            _s370RightTerminalLocalPos = invCanon * (rightWorldPos - canonMfPos);
            _s370RightTerminalLocalRot = invCanon * rightWorldRot;
            _s370CounterAnchorsCaptured = true;
        }

        public void SyncAnchoredS370CounterTerminals()
        {
            if (IsModernZMode || Mainframe == null)
                return;
            EnsureS370CounterAnchorsCaptured();

            Transform mf = Mainframe.transform;
            if (OperatorConsole != null)
            {
                OperatorConsole.transform.position = mf.TransformPoint(_s370LeftConsoleLocalPos);
                OperatorConsole.transform.rotation = mf.rotation * _s370LeftConsoleLocalRot;
            }
            if (MvsConsoleTerminal != null)
            {
                MvsConsoleTerminal.DockedOnS370Counter = true;
                MvsConsoleTerminal.transform.position = mf.TransformPoint(_s370RightTerminalLocalPos);
                MvsConsoleTerminal.transform.rotation = mf.rotation * _s370RightTerminalLocalRot;
            }
        }

        public void ApplyCustomFloorPlan()
        {
            if (Config == null)
                return;

            // 1. Custom room dimensions (when user explicitly customized width/depth)
            if (RoomScaler != null && Config.CustomRoomWidth >= 14f && Config.CustomRoomDepth >= 12f)
            {
                RoomScaler.ApplyDimensions(
                    Mathf.Clamp(Config.CustomRoomWidth, 14f, 44f),
                    Mathf.Clamp(Config.CustomRoomDepth, 12f, 38f));
            }

            // 2. Apply overrides to live devices
            CollectActiveDevicesForLayout(_layoutDeviceScratch);
            for (int i = 0; i < _layoutDeviceScratch.Count; i++)
            {
                var unit = _layoutDeviceScratch[i];
                if (unit == null) continue;
                string key = GetDeviceLayoutKey(unit);
                RecordDefaultPoseIfNeeded(key, unit.gameObject);

                // In S/370 mode, docked counter terminals are anchored to Mainframe and cannot separate from it
                if (IsAnchoredToS370Counter(unit))
                    continue;

                if (Config.TryGetLayoutOverride(key, out var ov))
                {
                    if (ov.HasPosition)
                    {
                        var p = unit.transform.position;
                        unit.transform.position = new Vector3(ov.PosX, p.y, ov.PosZ);
                    }
                    if (ov.HasYaw)
                    {
                        var e = unit.transform.eulerAngles;
                        unit.transform.rotation = Quaternion.Euler(e.x, ov.Yaw, e.z);
                    }
                }
            }

            // Keep S/370 docked counter terminals tightly anchored to the Mainframe's left & right Formica peninsulas
            SyncAnchoredS370CounterTerminals();

            // 3. Apply overrides (position, yaw, visibility) to built-in room props.
            // Never overwrite non-overridden wall/perimeter props with pre-expansion default poses,
            // so RoomArchitectureScaler.RepositionWallFixtures keeps them flush against expanded walls.
            for (int i = 0; i < BuiltInRoomProps.Length; i++)
            {
                var info = BuiltInRoomProps[i];
                var go = FindBuiltInPropObject(info.ObjectName);
                if (go == null) continue;
                string key = "PROP:" + info.ObjectName;
                RecordDefaultPoseIfNeeded(key, go);

                if (Config.TryGetLayoutOverride(key, out var ov))
                {
                    if (ov.HasPosition)
                    {
                        var p = go.transform.position;
                        go.transform.position = new Vector3(ov.PosX, p.y, ov.PosZ);
                    }
                    if (ov.HasYaw)
                    {
                        var e = go.transform.eulerAngles;
                        go.transform.rotation = Quaternion.Euler(e.x, ov.Yaw, e.z);
                    }
                    if (go.activeSelf == ov.Hidden)
                        go.SetActive(!ov.Hidden);
                }
            }

            // 4. Synchronize user-added atmospheric catalog props (3272, 3174, 3803, 3705, etc.)
            SyncSpawnedCustomProps();
        }

        private void SyncSpawnedCustomProps()
        {
            if (_customPropsRoot == null)
            {
                var go = new GameObject("CustomPlacedProps");
                if (RoomScaler != null)
                    go.transform.SetParent(RoomScaler.transform, false);
                _customPropsRoot = go.transform;
            }

            var wanted = Config?.SavedCustomProps;
            // Remove any spawned props no longer in config
            for (int i = _spawnedCustomProps.Count - 1; i >= 0; i--)
            {
                var tag = _spawnedCustomProps[i];
                if (tag == null)
                {
                    _spawnedCustomProps.RemoveAt(i);
                    continue;
                }
                bool stillWanted = false;
                if (wanted != null)
                {
                    for (int j = 0; j < wanted.Count; j++)
                    {
                        if (wanted[j] != null && string.Equals(wanted[j].Id, tag.PlacementId, StringComparison.OrdinalIgnoreCase))
                        {
                            stillWanted = true;
                            tag.transform.position = new Vector3(wanted[j].PosX, 0f, wanted[j].PosZ);
                            tag.transform.rotation = Quaternion.Euler(0f, wanted[j].Yaw, 0f);
                            break;
                        }
                    }
                }
                if (!stillWanted)
                {
                    Destroy(tag.gameObject);
                    _spawnedCustomProps.RemoveAt(i);
                }
            }

            if (wanted == null || wanted.Count == 0)
                return;

            DeviceMaterialPalette? cachedPalette = null;
            for (int i = 0; i < wanted.Count; i++)
            {
                var item = wanted[i];
                if (item == null || string.IsNullOrWhiteSpace(item.Id))
                    continue;

                bool exists = false;
                for (int j = 0; j < _spawnedCustomProps.Count; j++)
                {
                    if (_spawnedCustomProps[j] != null &&
                        string.Equals(_spawnedCustomProps[j].PlacementId, item.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        exists = true;
                        break;
                    }
                }
                if (exists) continue;

                if (!cachedPalette.HasValue)
                    cachedPalette = DeviceMaterialPalette.CreateRuntimeFallback();

                var spawned = CustomRoomPropCatalog.SpawnProp(item, _customPropsRoot, cachedPalette.Value);
                var tag = spawned != null ? spawned.GetComponent<CustomPlacedPropTag>() : null;
                if (tag != null)
                    _spawnedCustomProps.Add(tag);
            }
        }

        public static void GetDeviceFootprintMeters(BaseDeviceUnit unit, out float w, out float d)
        {
            if (unit is MainframeUnit) { w = 3.6f; d = 1.8f; return; }
            if (unit is OperatorConsoleUnit) { w = 1.1f; d = 0.9f; return; }
            if (unit is Terminal3279Unit) { w = 1.05f; d = 0.80f; return; }
            if (unit is DasdUnit) { w = 1.35f; d = 0.95f; return; }
            if (unit is TapeDriveUnit) { w = 0.85f; d = 0.85f; return; }
            if (unit is TapeLibrary3494Unit) { w = 1.2f; d = 4.2f; return; }
            if (unit is Printer1403Unit prt)
            {
                if (prt.IsClusterPrinter3287) { w = 0.85f; d = 0.75f; return; }
                if (string.Equals(prt.VisualStyle, "3800", StringComparison.OrdinalIgnoreCase)) { w = 3.45f; d = 0.95f; return; }
                if (string.Equals(prt.VisualStyle, "3211", StringComparison.OrdinalIgnoreCase)) { w = 1.92f; d = 0.85f; return; }
                w = 1.25f; d = 0.85f; return;
            }
            if (unit is CardReaderPunchUnit) { w = 1.15f; d = 0.80f; return; }
            if (unit is Diskette3540Unit) { w = 1.28f; d = 0.82f; return; }
            if (unit is ModernNetworkRackUnit) { w = 0.95f; d = 1.0f; return; }
            w = 1.0f; d = 0.85f;
        }

        private static void ComputeWorldAabb2D(float cx, float cz, float w, float d, float yawDeg, out float minX, out float maxX, out float minZ, out float maxZ)
        {
            float yaw = Mathf.Repeat(yawDeg, 360f);
            bool sideways = (yaw > 45f && yaw < 135f) || (yaw > 225f && yaw < 315f);
            float hx = (sideways ? d : w) * 0.5f;
            float hz = (sideways ? w : d) * 0.5f;
            minX = cx - hx;
            maxX = cx + hx;
            minZ = cz - hz;
            maxZ = cz + hz;
        }

        private static bool Aabb2DOverlaps(float aMinX, float aMaxX, float aMinZ, float aMaxZ,
            float bMinX, float bMaxX, float bMinZ, float bMaxZ, float pad = 0.04f)
        {
            return (aMinX < bMaxX + pad) && (aMaxX > bMinX - pad) &&
                   (aMinZ < bMaxZ + pad) && (aMaxZ > bMinZ - pad);
        }

        /// <summary>
        /// Returns true if placing/rotating an object at (candidateX, candidateZ, yawDeg) with size (w, d)
        /// would overlap any other active device, movable floor prop, or custom placed catalog prop.
        /// </summary>
        public bool WouldOverlapAnyFloorItem(string excludeKey, float candidateX, float candidateZ, float w, float d, float yawDeg)
        {
            ComputeWorldAabb2D(candidateX, candidateZ, w, d, yawDeg, out float cMinX, out float cMaxX, out float cMinZ, out float cMaxZ);

            // 1. Check against all active devices
            bool movingS370Mainframe = !IsModernZMode && Mainframe != null &&
                                       string.Equals(GetDeviceLayoutKey(Mainframe), excludeKey, StringComparison.OrdinalIgnoreCase);

            CollectActiveDevicesForLayout(_layoutDeviceScratch);
            for (int i = 0; i < _layoutDeviceScratch.Count; i++)
            {
                var unit = _layoutDeviceScratch[i];
                if (unit == null || !unit.gameObject.activeInHierarchy) continue;
                string k = GetDeviceLayoutKey(unit);
                if (string.Equals(k, excludeKey, StringComparison.OrdinalIgnoreCase)) continue;
                if (movingS370Mainframe && IsAnchoredToS370Counter(unit)) continue;

                GetDeviceFootprintMeters(unit, out float uw, out float ud);
                var up = unit.transform.position;
                ComputeWorldAabb2D(up.x, up.z, uw, ud, unit.transform.eulerAngles.y, out float oMinX, out float oMaxX, out float oMinZ, out float oMaxZ);
                if (Aabb2DOverlaps(cMinX, cMaxX, cMinZ, cMaxZ, oMinX, oMaxX, oMinZ, oMaxZ))
                    return true;
            }

            // 2. Check against active movable built-in floor props
            for (int i = 0; i < BuiltInRoomProps.Length; i++)
            {
                var info = BuiltInRoomProps[i];
                if (!info.IsFloorMovable) continue;
                string k = "PROP:" + info.ObjectName;
                if (string.Equals(k, excludeKey, StringComparison.OrdinalIgnoreCase)) continue;
                var go = FindBuiltInPropObject(info.ObjectName);
                if (go == null || !go.activeInHierarchy) continue;

                var pp = go.transform.position;
                ComputeWorldAabb2D(pp.x, pp.z, info.WidthMeters, info.DepthMeters, go.transform.eulerAngles.y, out float oMinX, out float oMaxX, out float oMinZ, out float oMaxZ);
                if (Aabb2DOverlaps(cMinX, cMaxX, cMinZ, cMaxZ, oMinX, oMaxX, oMinZ, oMaxZ))
                    return true;
            }

            // 3. Check against active user-added catalog props
            for (int i = 0; i < _spawnedCustomProps.Count; i++)
            {
                var cp = _spawnedCustomProps[i];
                if (cp == null || !cp.gameObject.activeInHierarchy) continue;
                if (string.Equals(cp.PlacementId, excludeKey, StringComparison.OrdinalIgnoreCase)) continue;

                var cpPos = cp.transform.position;
                ComputeWorldAabb2D(cpPos.x, cpPos.z, cp.WidthMeters, cp.DepthMeters, cp.transform.eulerAngles.y, out float oMinX, out float oMaxX, out float oMinZ, out float oMaxZ);
                if (Aabb2DOverlaps(cMinX, cMaxX, cMinZ, cMaxZ, oMinX, oMaxX, oMinZ, oMaxZ))
                    return true;
            }

            return false;
        }

        public Vector2 FindNearestNonOverlappingFloorSpot(float desiredX, float desiredZ, float w, float d, float yawDeg, float halfW, float halfD)
        {
            float marginX = Mathf.Max(0.75f, w * 0.5f + 0.25f);
            float marginZ = Mathf.Max(0.75f, d * 0.5f + 0.25f);
            float cx = Mathf.Clamp(Mathf.Round(desiredX * 2f) * 0.5f, -halfW + marginX, halfW - marginX);
            float cz = Mathf.Clamp(Mathf.Round(desiredZ * 2f) * 0.5f, -halfD + marginZ, halfD - marginZ);

            if (!WouldOverlapAnyFloorItem("", cx, cz, w, d, yawDeg))
                return new Vector2(cx, cz);

            for (float rad = 1.0f; rad <= 10.0f; rad += 0.5f)
            {
                for (int a = 0; a < 16; a++)
                {
                    float ang = a * (Mathf.PI * 2f / 16f);
                    float tx = Mathf.Clamp(Mathf.Round((cx + Mathf.Cos(ang) * rad) * 2f) * 0.5f, -halfW + marginX, halfW - marginX);
                    float tz = Mathf.Clamp(Mathf.Round((cz + Mathf.Sin(ang) * rad) * 2f) * 0.5f, -halfD + marginZ, halfD - marginZ);
                    if (!WouldOverlapAnyFloorItem("", tx, tz, w, d, yawDeg))
                        return new Vector2(tx, tz);
                }
            }
            return new Vector2(cx, cz);
        }

        private void SaveFloorPlanToActiveProfile()
        {
            if (Config == null)
                return;
            RoomConfigService.Save(Config);
            string profileName = string.IsNullOrWhiteSpace(Config.ProfileName) ? "Default" : Config.ProfileName;
            RoomProfileService.SaveProfile(profileName, Config);
        }

        public void SetWallPropSnappedPosition(BuiltInRoomPropInfo info, GameObject go, float rawWorldX, float rawWorldZ, float halfW, float halfD, bool fineSnap, bool saveConfig = true)
        {
            if (Config == null || go == null)
                return;

            string key = "PROP:" + info.ObjectName;
            RecordDefaultPoseIfNeeded(key, go);

            float snap = fineSnap ? 0.1f : 0.5f;
            float margin = Mathf.Max(0.6f, info.WidthMeters * 0.5f + 0.2f);

            // Distance to the 3 solid walls (North +Z, West -X, East +X; South is observation glass)
            float dNorth = Mathf.Abs(halfD - rawWorldZ);
            float dWest  = Mathf.Abs(rawWorldX - (-halfW));
            float dEast  = Mathf.Abs(halfW - rawWorldX);

            float snappedX, snappedZ, yaw;
            if (dNorth <= dWest && dNorth <= dEast)
            {
                // North wall (+Z)
                snappedX = Mathf.Clamp(Mathf.Round(rawWorldX / snap) * snap, -halfW + margin, halfW - margin);
                snappedZ = halfD - info.WallOffset;
                yaw = info.FacesNegativeZ ? 0f : 180f;
            }
            else if (dWest <= dEast)
            {
                // West wall (-X)
                snappedX = -halfW + info.WallOffset;
                snappedZ = Mathf.Clamp(Mathf.Round(rawWorldZ / snap) * snap, -halfD + margin, halfD - margin);
                yaw = info.FacesNegativeZ ? 270f : 90f;
            }
            else
            {
                // East wall (+X)
                snappedX = halfW - info.WallOffset;
                snappedZ = Mathf.Clamp(Mathf.Round(rawWorldZ / snap) * snap, -halfD + margin, halfD - margin);
                yaw = info.FacesNegativeZ ? 90f : 270f;
            }

            var ov = Config.GetOrCreateLayoutOverride(key);
            ov.HasPosition = true;
            ov.PosX = snappedX;
            ov.PosZ = snappedZ;
            ov.HasYaw = true;
            ov.Yaw = yaw;

            go.transform.position = new Vector3(snappedX, go.transform.position.y, snappedZ);
            var e = go.transform.eulerAngles;
            go.transform.rotation = Quaternion.Euler(e.x, yaw, e.z);

            if (saveConfig)
                SaveFloorPlanToActiveProfile();
        }

        public void SetLayoutItemPosition(string key, GameObject go, float worldX, float worldZ, bool saveConfig = true)
        {
            if (Config == null || string.IsNullOrEmpty(key) || go == null)
                return;
            var devUnit = go.GetComponent<BaseDeviceUnit>();
            if (IsAnchoredToS370Counter(devUnit))
                return;

            RecordDefaultPoseIfNeeded(key, go);
            var ov = Config.GetOrCreateLayoutOverride(key);
            ov.HasPosition = true;
            ov.PosX = worldX;
            ov.PosZ = worldZ;
            go.transform.position = new Vector3(worldX, go.transform.position.y, worldZ);

            if (Mainframe != null && go == Mainframe.gameObject)
                SyncAnchoredS370CounterTerminals();

            if (saveConfig)
                SaveFloorPlanToActiveProfile();
        }

        public void RotateLayoutItem90(string key, GameObject go)
        {
            if (Config == null || string.IsNullOrEmpty(key) || go == null)
                return;
            var devUnit = go.GetComponent<BaseDeviceUnit>();
            if (IsAnchoredToS370Counter(devUnit))
                return;

            RecordDefaultPoseIfNeeded(key, go);
            float nextYaw = Mathf.Repeat(Mathf.Round(go.transform.eulerAngles.y / 90f) * 90f + 90f, 360f);
            var ov = Config.GetOrCreateLayoutOverride(key);
            ov.HasYaw = true;
            ov.Yaw = nextYaw;
            var e = go.transform.eulerAngles;
            go.transform.rotation = Quaternion.Euler(e.x, nextYaw, e.z);

            if (Mainframe != null && go == Mainframe.gameObject)
                SyncAnchoredS370CounterTerminals();

            SaveFloorPlanToActiveProfile();
        }

        public void SetBuiltInPropHidden(string propObjectName, bool hidden)
        {
            if (Config == null || string.IsNullOrEmpty(propObjectName))
                return;
            var go = FindBuiltInPropObject(propObjectName);
            string key = "PROP:" + propObjectName;
            if (go != null)
                RecordDefaultPoseIfNeeded(key, go);
            var ov = Config.GetOrCreateLayoutOverride(key);
            ov.Hidden = hidden;
            if (go != null)
                go.SetActive(!hidden);
            SaveFloorPlanToActiveProfile();
        }

        public bool IsBuiltInPropHidden(string propObjectName)
        {
            if (Config == null || string.IsNullOrEmpty(propObjectName))
                return false;
            return Config.TryGetLayoutOverride("PROP:" + propObjectName, out var ov) && ov.Hidden;
        }

        public CustomPlacedPropTag AddCustomCatalogProp(string propType, float worldX, float worldZ, float yaw = 0f)
        {
            if (Config == null || !CustomRoomPropCatalog.TryGetEntry(propType, out _))
                return null;
            if (Config.SavedCustomProps == null)
                Config.SavedCustomProps = new List<CustomRoomPropPlacement>();

            var item = new CustomRoomPropPlacement
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                PropType = propType,
                PosX = worldX,
                PosZ = worldZ,
                Yaw = yaw
            };
            Config.SavedCustomProps.Add(item);
            SyncSpawnedCustomProps();
            SaveFloorPlanToActiveProfile();

            for (int i = 0; i < _spawnedCustomProps.Count; i++)
            {
                if (_spawnedCustomProps[i] != null && _spawnedCustomProps[i].PlacementId == item.Id)
                    return _spawnedCustomProps[i];
            }
            return null;
        }

        public void MoveCustomCatalogProp(string placementId, float worldX, float worldZ, bool saveConfig = true)
        {
            if (Config?.SavedCustomProps == null || string.IsNullOrEmpty(placementId))
                return;
            for (int i = 0; i < Config.SavedCustomProps.Count; i++)
            {
                var item = Config.SavedCustomProps[i];
                if (item != null && string.Equals(item.Id, placementId, StringComparison.OrdinalIgnoreCase))
                {
                    item.PosX = worldX;
                    item.PosZ = worldZ;
                    break;
                }
            }
            for (int i = 0; i < _spawnedCustomProps.Count; i++)
            {
                if (_spawnedCustomProps[i] != null && string.Equals(_spawnedCustomProps[i].PlacementId, placementId, StringComparison.OrdinalIgnoreCase))
                {
                    _spawnedCustomProps[i].transform.position = new Vector3(worldX, 0f, worldZ);
                    break;
                }
            }
            if (saveConfig)
                SaveFloorPlanToActiveProfile();
        }

        public void RotateCustomCatalogProp90(string placementId)
        {
            if (Config?.SavedCustomProps == null || string.IsNullOrEmpty(placementId))
                return;
            float nextYaw = 0f;
            for (int i = 0; i < Config.SavedCustomProps.Count; i++)
            {
                var item = Config.SavedCustomProps[i];
                if (item != null && string.Equals(item.Id, placementId, StringComparison.OrdinalIgnoreCase))
                {
                    nextYaw = Mathf.Repeat(Mathf.Round(item.Yaw / 90f) * 90f + 90f, 360f);
                    item.Yaw = nextYaw;
                    break;
                }
            }
            for (int i = 0; i < _spawnedCustomProps.Count; i++)
            {
                if (_spawnedCustomProps[i] != null && string.Equals(_spawnedCustomProps[i].PlacementId, placementId, StringComparison.OrdinalIgnoreCase))
                {
                    _spawnedCustomProps[i].transform.rotation = Quaternion.Euler(0f, nextYaw, 0f);
                    break;
                }
            }
            SaveFloorPlanToActiveProfile();
        }

        public void RemoveCustomCatalogProp(string placementId)
        {
            if (Config?.SavedCustomProps == null || string.IsNullOrEmpty(placementId))
                return;
            for (int i = Config.SavedCustomProps.Count - 1; i >= 0; i--)
            {
                if (Config.SavedCustomProps[i] != null &&
                    string.Equals(Config.SavedCustomProps[i].Id, placementId, StringComparison.OrdinalIgnoreCase))
                {
                    Config.SavedCustomProps.RemoveAt(i);
                }
            }
            SyncSpawnedCustomProps();
            SaveFloorPlanToActiveProfile();
        }

        public void SetCustomRoomSize(float width, float depth)
        {
            if (Config == null || RoomScaler == null)
                return;
            if (width <= 0f || depth <= 0f)
            {
                Config.CustomRoomWidth = 0f;
                Config.CustomRoomDepth = 0f;
                RoomScaler.ApplyDimensions(22f, 19f);
                if (LatestSnapshot != null)
                    ApplySnapshotToRoom(LatestSnapshot);
            }
            else
            {
                float w = Mathf.Clamp(width, 16f, 44f);
                float d = Mathf.Clamp(depth, 14f, 38f);
                Config.CustomRoomWidth = w;
                Config.CustomRoomDepth = d;
                RoomScaler.ApplyDimensions(w, d);
                // Re-apply any custom floor-prop positions so they stay where the user placed them
                ApplyCustomFloorPlan();
            }
            SaveFloorPlanToActiveProfile();
        }

        public void ResetLayoutBeforeProfileSwitch()
        {
            CollectActiveDevicesForLayout(_layoutDeviceScratch);
            for (int i = 0; i < _layoutDeviceScratch.Count; i++)
            {
                var unit = _layoutDeviceScratch[i];
                if (unit == null) continue;
                string key = GetDeviceLayoutKey(unit);
                if (_defaultPoses.TryGetValue(key, out var pose))
                {
                    unit.transform.position = pose.Position;
                    unit.transform.rotation = pose.Rotation;
                }
            }

            for (int i = 0; i < BuiltInRoomProps.Length; i++)
            {
                var info = BuiltInRoomProps[i];
                var go = FindBuiltInPropObject(info.ObjectName);
                if (go == null) continue;
                string key = "PROP:" + info.ObjectName;
                if (_defaultPoses.TryGetValue(key, out var pose))
                {
                    go.transform.position = pose.Position;
                    go.transform.rotation = pose.Rotation;
                    go.SetActive(pose.WasActive);
                }
            }

            if (RoomScaler != null)
                RoomScaler.ApplyDimensions(RoomScaler.CurrentWidth, RoomScaler.CurrentDepth);
        }

        public void ResetCustomFloorPlan()
        {
            if (Config == null)
                return;

            Config.ClearCustomFloorPlan();

            // Restore recorded default poses for all devices and built-in props
            CollectActiveDevicesForLayout(_layoutDeviceScratch);
            for (int i = 0; i < _layoutDeviceScratch.Count; i++)
            {
                var unit = _layoutDeviceScratch[i];
                if (unit == null) continue;
                string key = GetDeviceLayoutKey(unit);
                if (_defaultPoses.TryGetValue(key, out var pose))
                {
                    unit.transform.position = pose.Position;
                    unit.transform.rotation = pose.Rotation;
                }
            }

            for (int i = 0; i < BuiltInRoomProps.Length; i++)
            {
                var info = BuiltInRoomProps[i];
                var go = FindBuiltInPropObject(info.ObjectName);
                if (go == null) continue;
                string key = "PROP:" + info.ObjectName;
                if (_defaultPoses.TryGetValue(key, out var pose))
                {
                    go.transform.position = pose.Position;
                    go.transform.rotation = pose.Rotation;
                    go.SetActive(pose.WasActive);
                }
            }

            SyncSpawnedCustomProps();

            if (RoomScaler != null)
                RoomScaler.ApplyDimensions(22f, 19f);
            if (LatestSnapshot != null)
                ApplySnapshotToRoom(LatestSnapshot);

            SaveFloorPlanToActiveProfile();
        }
    }
}
