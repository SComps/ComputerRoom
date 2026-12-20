using System;
using System.Collections.Generic;

namespace ComputerRoom.Core
{
    public enum HerculesDeviceCategory
    {
        Console,
        CardReader,
        CardPunch,
        DisketteDrive,
        TapeDrive,
        Terminal3270,
        Printer,
        Dasd,
        Network,
        Other
    }

    [Serializable]
    public class HerculesDeviceInfo
    {
        public string Subchannel = "0";
        public string CuuAddress = "";
        public string DeviceType = "";
        public HerculesDeviceCategory Category = HerculesDeviceCategory.Other;
        public string AttachedResource = "*";
        public string ControlUnit = "";
        public string StatusNote = "";
        public string RawLine = "";
        public bool IsOpen;
        public bool IsSockDev;
        public int SockDevPort;
        public int TerminalPort;
        public string TerminalGroup = "";
        public string CardEncodingMode = "ascii";
        public int IoCount;
        public int TxPackets;
        public int RxPackets;

        public bool HasMediaMounted =>
            !string.IsNullOrWhiteSpace(AttachedResource) &&
            AttachedResource != "*" &&
            !IsSockDev;

        public string DisplayLabel => $"{CuuAddress} ({DeviceType})";
    }

    [Serializable]
    public class HerculesSystemSnapshot
    {
        public bool Connected;
        public bool IsSimulated;
        public string SourceUrl = "";
        public int Tn3270Port = 3270;
        public string ArchMode = "S/370";
        public string VersionText = "";
        public bool SupportsJsonApiV1;
        public string ErrorMessage = "";
        public string TimestampUtc = "";
        public List<HerculesDeviceInfo> Devices = new List<HerculesDeviceInfo>();

        public List<HerculesDeviceInfo> GetByCategory(HerculesDeviceCategory category)
        {
            var result = new List<HerculesDeviceInfo>();
            foreach (var d in Devices)
            {
                if (d.Category == category)
                    result.Add(d);
            }
            return result;
        }
    }

    [Serializable]
    public class HerculesCommandResult
    {
        public bool Success;
        public string Command = "";
        public string Output = "";
        public string ErrorMessage = "";
    }

    [Serializable]
    public class HerculesSilentDeviceState
    {
        public string CuuAddress = "";
        public string DeviceClass = "";
        public string DeviceType = "";
        public string StatusFlags = "";
        public string AssignmentText = "";
        public bool IsOpen;
        public bool IsBusy;
        public bool IsPending;
        public bool InterventionRequired;
        public bool IsReadOnly;
        public int IoCount = -1;
        public long TapeBlockPos = -1;
        public long NetPackets = -1;
    }

    [Serializable]
    public class HerculesSilentTelemetry
    {
        public bool Success;
        public string PswText = "";
        public bool IsCpuWait;
        public ulong PswBits;
        public bool HasRates;
        public float MipsRate;
        public int SiosRate;
        public int CpuPercent;
        public int OnlineCpuCount;
        public List<HerculesSilentDeviceState> Devices = new List<HerculesSilentDeviceState>();
    }

    [Serializable]
    public class HerculesCpuRegisterSnapshot
    {
        public bool Success;
        public string PswText = "";
        public ulong PswBits;
        public bool IsCpuWait;
        public bool IsProblemState;
        public bool IsZArchPsw;
        public int CpuPercent;
        public int OnlineCpuCount;
        public string ArchMode = "";
        public uint[] GeneralRegisters = new uint[16];
        public uint[] ControlRegisters = new uint[16];
    }
}
