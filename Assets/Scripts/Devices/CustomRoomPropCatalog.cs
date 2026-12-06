using System;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    public sealed class CustomPlacedPropTag : MonoBehaviour
    {
        public string PlacementId;
        public string PropType;
        public string DisplayName;
        public string ShortLabel;
        public float WidthMeters = 0.8f;
        public float DepthMeters = 0.8f;
    }

    public readonly struct PropCatalogEntry
    {
        public readonly string PropType;
        public readonly string DisplayName;
        public readonly string ShortLabel;
        public readonly float WidthMeters;
        public readonly float DepthMeters;

        public PropCatalogEntry(string propType, string displayName, string shortLabel, float widthMeters, float depthMeters)
        {
            PropType = propType;
            DisplayName = displayName;
            ShortLabel = shortLabel;
            WidthMeters = widthMeters;
            DepthMeters = depthMeters;
        }
    }

    /// <summary>
    /// Procedural 3D catalog of atmospheric IBM mainframe room props (3272, 3174, 3803, 3705)
    /// that users can spawn, move, rotate, and remove via the Floor Plan Editor (M key).
    /// </summary>
    public static class CustomRoomPropCatalog
    {
        public static readonly PropCatalogEntry[] Entries =
        {
            new PropCatalogEntry("IBM_3272", "IBM 3272 Control Unit", "3272", 0.78f, 0.72f),
            new PropCatalogEntry("IBM_3174", "IBM 3174 Establishment Controller", "3174", 0.54f, 0.76f),
            new PropCatalogEntry("IBM_3803", "IBM 3803 Tape Control Unit", "3803", 0.84f, 0.78f),
            new PropCatalogEntry("IBM_3705", "IBM 3705 Comm Controller", "3705", 1.42f, 0.82f),
        };

        public static bool TryGetEntry(string propType, out PropCatalogEntry entry)
        {
            for (int i = 0; i < Entries.Length; i++)
            {
                if (string.Equals(Entries[i].PropType, propType, StringComparison.OrdinalIgnoreCase))
                {
                    entry = Entries[i];
                    return true;
                }
            }
            entry = default;
            return false;
        }

        public static GameObject SpawnProp(CustomRoomPropPlacement placement, Transform parent, in DeviceMaterialPalette p)
        {
            if (placement == null || !TryGetEntry(placement.PropType, out var entry))
                return null;

            var root = new GameObject($"CustomProp_{entry.PropType}_{placement.Id}");
            if (parent != null)
                root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(placement.PosX, 0f, placement.PosZ);
            root.transform.rotation = Quaternion.Euler(0f, placement.Yaw, 0f);

            var tag = root.AddComponent<CustomPlacedPropTag>();
            tag.PlacementId = placement.Id;
            tag.PropType = entry.PropType;
            tag.DisplayName = entry.DisplayName;
            tag.ShortLabel = entry.ShortLabel;
            tag.WidthMeters = entry.WidthMeters;
            tag.DepthMeters = entry.DepthMeters;

            switch (entry.PropType)
            {
                case "IBM_3272":
                    BuildIbm3272(root.transform, p);
                    break;
                case "IBM_3174":
                    BuildIbm3174(root.transform, p);
                    break;
                case "IBM_3803":
                    BuildIbm3803(root.transform, p);
                    break;
                case "IBM_3705":
                    BuildIbm3705(root.transform, p);
                    break;
            }

            return root;
        }

        private static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (mat != null)
                go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider)
                UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        private static Material MakeMat(Color c, float metallic, float smoothness, bool emissive = false)
        {
            var m = new Material(SafeShaderCache.LitShader);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * 2.2f);
            }
            return m;
        }

        /// <summary>
        /// IBM 3272 Terminal Control Unit — dark charcoal cabinet with overhanging off-white lid,
        /// horizontal upper intake louvers, recessed left power switch bay, and IBM 3272 badge.
        /// </summary>
        private static void BuildIbm3272(Transform root, in DeviceMaterialPalette p)
        {
            var matBody = MakeMat(new Color(0.28f, 0.30f, 0.32f), 0.12f, 0.38f);
            var matLouver = MakeMat(new Color(0.16f, 0.17f, 0.19f), 0.15f, 0.30f);
            var matRedSw = MakeMat(new Color(0.84f, 0.18f, 0.14f), 0.05f, 0.55f);
            var matGreenLed = MakeMat(new Color(0.18f, 0.90f, 0.32f), 0.05f, 0.65f, emissive: true);

            // Base plinth + main dark-grey chassis
            Box("Plinth", root, new Vector3(0f, 0.03f, 0f), new Vector3(0.74f, 0.06f, 0.68f), p.Charcoal);
            Box("Chassis", root, new Vector3(0f, 0.46f, 0f), new Vector3(0.78f, 0.80f, 0.72f), matBody, collider: true);

            // Signature off-white overhanging top lid
            Box("TopLid", root, new Vector3(0f, 0.90f, 0.005f), new Vector3(0.80f, 0.085f, 0.74f), p.OffWhite);
            Box("TopFrontBadge", root, new Vector3(0.28f, 0.895f, 0.376f), new Vector3(0.11f, 0.022f, 0.008f), p.Charcoal);

            // Five horizontal louver slats across upper front
            for (int i = 0; i < 5; i++)
            {
                float ly = 0.825f - i * 0.024f;
                Box($"Louver_{i}", root, new Vector3(0f, ly, 0.362f), new Vector3(0.75f, 0.012f, 0.010f), matLouver);
            }

            // Recessed left switch pocket + toggle switches + power indicator
            Box("SwitchPocket", root, new Vector3(-0.24f, 0.61f, 0.358f), new Vector3(0.14f, 0.14f, 0.016f), p.MatteBlack);
            Box("SwitchBar", root, new Vector3(-0.24f, 0.625f, 0.368f), new Vector3(0.08f, 0.012f, 0.008f), p.Aluminum);
            Box("ToggleWhite", root, new Vector3(-0.265f, 0.585f, 0.370f), new Vector3(0.016f, 0.028f, 0.014f), p.OffWhite);
            Box("ToggleRed", root, new Vector3(-0.215f, 0.585f, 0.370f), new Vector3(0.016f, 0.028f, 0.014f), matRedSw);
            Box("PowerLed", root, new Vector3(-0.24f, 0.655f, 0.369f), new Vector3(0.014f, 0.010f, 0.006f), matGreenLed);

            // IBM 3272 silver-and-black badge plate on upper right
            Box("BadgePlate", root, new Vector3(0.22f, 0.56f, 0.363f), new Vector3(0.15f, 0.032f, 0.006f), p.MatteBlack);
            Box("BadgeTrim", root, new Vector3(0.18f, 0.56f, 0.367f), new Vector3(0.055f, 0.020f, 0.004f), p.Aluminum);
            Box("BadgeModel", root, new Vector3(0.255f, 0.56f, 0.367f), new Vector3(0.058f, 0.020f, 0.004f), p.OffWhite);

            // Rear bus-and-tag + coaxial connector plate
            Box("RearCoaxPlate", root, new Vector3(0f, 0.42f, -0.363f), new Vector3(0.56f, 0.24f, 0.010f), p.Charcoal);
        }

        /// <summary>
        /// IBM 3174 Establishment Controller — compact pebble-grey / pearl-white floor tower
        /// with dark top control band, diskette drive slots, and status LED strip.
        /// </summary>
        private static void BuildIbm3174(Transform root, in DeviceMaterialPalette p)
        {
            var matGreenLed = MakeMat(new Color(0.18f, 0.92f, 0.34f), 0.05f, 0.65f, emissive: true);
            var matAmberLed = MakeMat(new Color(0.95f, 0.72f, 0.14f), 0.05f, 0.65f, emissive: true);

            Box("Plinth", root, new Vector3(0f, 0.03f, 0f), new Vector3(0.50f, 0.06f, 0.72f), p.Charcoal);
            Box("TowerBody", root, new Vector3(0f, 0.44f, 0f), new Vector3(0.54f, 0.78f, 0.76f), p.PebbleGrey, collider: true);
            Box("TopCap", root, new Vector3(0f, 0.845f, 0f), new Vector3(0.55f, 0.035f, 0.77f), p.OffWhite);

            // Dark charcoal front control & diskette bay
            Box("ControlBand", root, new Vector3(0f, 0.67f, 0.382f), new Vector3(0.48f, 0.22f, 0.014f), p.Charcoal);
            Box("DiskSlot1", root, new Vector3(-0.08f, 0.71f, 0.391f), new Vector3(0.16f, 0.014f, 0.008f), p.MatteBlack);
            Box("DiskSlot2", root, new Vector3(-0.08f, 0.64f, 0.391f), new Vector3(0.16f, 0.014f, 0.008f), p.MatteBlack);
            Box("LedPower", root, new Vector3(0.14f, 0.72f, 0.391f), new Vector3(0.020f, 0.012f, 0.006f), matGreenLed);
            Box("LedReady", root, new Vector3(0.18f, 0.72f, 0.391f), new Vector3(0.020f, 0.012f, 0.006f), matAmberLed);

            // Lower intake grille + IBM badge
            Box("LowerGrille", root, new Vector3(0f, 0.26f, 0.382f), new Vector3(0.46f, 0.34f, 0.010f), p.MatteBlack);
            Box("Badge3174", root, new Vector3(0.14f, 0.80f, 0.384f), new Vector3(0.11f, 0.024f, 0.006f), p.Aluminum);
        }

        /// <summary>
        /// IBM 3803 Tape Control Unit — full-height IBM Blue companion cabinet to the 3420 tape drives,
        /// with brushed aluminum top trim and illuminated upper control & diagnostic panel.
        /// </summary>
        private static void BuildIbm3803(Transform root, in DeviceMaterialPalette p)
        {
            var matAmberLed = MakeMat(new Color(0.96f, 0.72f, 0.16f), 0.05f, 0.65f, emissive: true);
            var matGreenLed = MakeMat(new Color(0.20f, 0.90f, 0.35f), 0.05f, 0.65f, emissive: true);
            var matRedBtn = MakeMat(new Color(0.86f, 0.18f, 0.14f), 0.05f, 0.55f);

            Box("Plinth", root, new Vector3(0f, 0.06f, 0f), new Vector3(0.80f, 0.12f, 0.74f), p.Charcoal);
            Box("CabinetBody", root, new Vector3(0f, 0.92f, 0f), new Vector3(0.84f, 1.62f, 0.78f), p.IbmBlue, collider: true);
            Box("TopTrim", root, new Vector3(0f, 1.75f, 0f), new Vector3(0.86f, 0.04f, 0.80f), p.Aluminum);

            // Upper diagnostic / operator control panel
            Box("ControlPanel", root, new Vector3(0f, 1.48f, 0.394f), new Vector3(0.76f, 0.34f, 0.016f), p.Charcoal);
            Box("PanelBezel", root, new Vector3(0f, 1.66f, 0.396f), new Vector3(0.76f, 0.024f, 0.012f), p.OffWhite);
            for (int i = 0; i < 6; i++)
            {
                float lx = -0.24f + i * 0.075f;
                Box($"Lamp_{i}", root, new Vector3(lx, 1.52f, 0.404f), new Vector3(0.032f, 0.018f, 0.008f), i % 2 == 0 ? matGreenLed : matAmberLed);
            }
            Box("PowerOffBtn", root, new Vector3(0.28f, 1.44f, 0.406f), new Vector3(0.045f, 0.045f, 0.014f), matRedBtn);
            Box("FrontDoorSeam", root, new Vector3(0f, 0.72f, 0.392f), new Vector3(0.76f, 1.08f, 0.008f), p.OffWhite);
            Box("DoorHandle", root, new Vector3(0.32f, 0.96f, 0.400f), new Vector3(0.026f, 0.12f, 0.014f), p.Aluminum);
            Box("Badge3803", root, new Vector3(-0.26f, 1.66f, 0.404f), new Vector3(0.14f, 0.024f, 0.006f), p.Aluminum);
        }

        /// <summary>
        /// IBM 3705 Communications Controller — wide two-bay IBM Blue & Off-White mainframe
        /// communications processor with iconic upper CE indicator/switch panel.
        /// </summary>
        private static void BuildIbm3705(Transform root, in DeviceMaterialPalette p)
        {
            var matAmberLed = MakeMat(new Color(0.96f, 0.74f, 0.16f), 0.05f, 0.65f, emissive: true);
            var matRedLed = MakeMat(new Color(0.94f, 0.22f, 0.18f), 0.05f, 0.65f, emissive: true);
            var matGreenLed = MakeMat(new Color(0.18f, 0.92f, 0.34f), 0.05f, 0.65f, emissive: true);

            Box("Plinth", root, new Vector3(0f, 0.06f, 0f), new Vector3(1.38f, 0.12f, 0.78f), p.Charcoal);
            Box("MainFrame", root, new Vector3(0f, 0.88f, 0f), new Vector3(1.42f, 1.54f, 0.82f), p.IbmBlue, collider: true);
            Box("TopTrim", root, new Vector3(0f, 1.67f, 0f), new Vector3(1.44f, 0.045f, 0.84f), p.OffWhite);

            // Two front service doors
            Box("LeftDoor", root, new Vector3(-0.34f, 0.64f, 0.413f), new Vector3(0.64f, 0.98f, 0.012f), p.OffWhite);
            Box("RightDoor", root, new Vector3(0.34f, 0.64f, 0.413f), new Vector3(0.64f, 0.98f, 0.012f), p.OffWhite);
            Box("DoorDivider", root, new Vector3(0f, 0.64f, 0.416f), new Vector3(0.025f, 0.98f, 0.014f), p.Charcoal);

            // Signature upper 3705 operator & CE indicator panel (two rows of status lamps + rotary switches)
            Box("CePanel", root, new Vector3(0f, 1.38f, 0.415f), new Vector3(1.32f, 0.36f, 0.018f), p.Charcoal);
            for (int i = 0; i < 12; i++)
            {
                float lx = -0.52f + i * 0.09f;
                Material ledMat = (i % 5 == 0) ? matRedLed : ((i % 2 == 0) ? matAmberLed : matGreenLed);
                Box($"LedTop_{i}", root, new Vector3(lx, 1.46f, 0.426f), new Vector3(0.026f, 0.016f, 0.008f), ledMat);
                Box($"LedBot_{i}", root, new Vector3(lx, 1.41f, 0.426f), new Vector3(0.026f, 0.016f, 0.008f), (i % 3 == 0) ? matGreenLed : matAmberLed);
            }
            for (int d = 0; d < 4; d++)
            {
                float dx = -0.36f + d * 0.24f;
                Box($"Dial_{d}", root, new Vector3(dx, 1.29f, 0.428f), new Vector3(0.055f, 0.055f, 0.018f), p.Aluminum);
            }
            Box("Badge3705", root, new Vector3(-0.54f, 1.60f, 0.418f), new Vector3(0.18f, 0.028f, 0.008f), p.Aluminum);
        }
    }
}
