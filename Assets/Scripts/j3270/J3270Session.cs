// Ported from j3270 / lib3270j (haus.nightmare.lib3270j.telnet.TelnetConnection & TelnetFSM)
// Original work released into the public domain under the Unlicense (see LICENSE).

using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace j3270
{
    /// <summary>
    /// Native .NET TN3270 / TN3270E client session ported from j3270 / lib3270j.
    /// Connects to Hercules' IP and configured 3270 port, negotiates IBM-3279-2-E,
    /// and drives ScreenBuffer3270.
    /// </summary>
    public sealed class J3270Session : IDisposable
    {
        public ScreenBuffer3270 Screen { get; }
        public ProgramSymbolManager ProgramSymbols { get; }
        public GraphicsPlane GraphicsPlane { get; }
        public GocaDecoder GocaDecoder { get; }
        public FileTransferCoordinator FileTransfer { get; }
        public string TerminalTypeName { get; private set; } = "IBM-3279-2-E";
        public bool IsConnected { get; private set; }
        public bool IsTn3270E { get; private set; }
        public bool HasReceivedFirst3270Record { get; private set; }
        public string ConnectedHost { get; private set; } = "";
        public int ConnectedPort { get; private set; }
        public string RequestedLuName { get; private set; } = "";
        public string StatusMessage { get; private set; } = "Disconnected";

        private readonly DataStreamProcessor3270 _processor;
        private readonly object _sendLock = new object();
        private TcpClient _tcp;
        private NetworkStream _stream;
        private CancellationTokenSource _cts;

        private enum TelnetState { Data, Iac, Will, Wont, Do, Dont, Sb, SbIac }
        private TelnetState _state = TelnetState.Data;
        private readonly List<byte> _recordBuf = new List<byte>(4096);
        private readonly List<byte> _sbBuf = new List<byte>(128);

        public J3270Session(int rows = 24, int cols = 80)
        {
            Screen = new ScreenBuffer3270(rows, cols);
            ProgramSymbols = new ProgramSymbolManager(QueryReplyBuilder3270.CharWidth, QueryReplyBuilder3270.CharHeight);
            GraphicsPlane = new GraphicsPlane(cols * QueryReplyBuilder3270.CharWidth, rows * QueryReplyBuilder3270.CharHeight)
            {
                ProgramSymbols = ProgramSymbols
            };
            GocaDecoder = new GocaDecoder(GraphicsPlane, ProgramSymbols);
            _processor = new DataStreamProcessor3270(Screen, Send3270Record, ProgramSymbols, GraphicsPlane, GocaDecoder);
            FileTransfer = new FileTransferCoordinator(this);
            _processor.FileTransfer = FileTransfer;
            SetTerminalModel(rows, cols);
        }

        public void SetTerminalModel(int altRows, int altCols, string modelOverride = null)
        {
            Screen.SetAlternateDimensions(altRows, altCols);
            if (!string.IsNullOrWhiteSpace(modelOverride))
            {
                TerminalTypeName = modelOverride.Trim();
            }
            else if (altRows == 32 && altCols == 80)
            {
                TerminalTypeName = "IBM-3279-3-E";
            }
            else if (altRows == 43 && altCols == 80)
            {
                TerminalTypeName = "IBM-3279-4-E";
            }
            else if (altRows == 27 && altCols == 132)
            {
                TerminalTypeName = "IBM-3279-5-E";
            }
            else if (altRows != 24 || altCols != 80)
            {
                TerminalTypeName = "IBM-DYNAMIC";
            }
            else
            {
                TerminalTypeName = "IBM-3279-2-E";
            }
        }

        public async Task<bool> ConnectAsync(string host, int port, string luName = "")
        {
            Disconnect();

            ConnectedHost = host;
            ConnectedPort = port;
            RequestedLuName = luName ?? "";
            StatusMessage = $"Connecting to {host}:{port}...";

            try
            {
                _cts = new CancellationTokenSource();
                _tcp = new TcpClient();
                var connectTask = _tcp.ConnectAsync(host, port);
                var timeout = Task.Delay(5000, _cts.Token);
                if (await Task.WhenAny(connectTask, timeout) != connectTask)
                    throw new TimeoutException($"Timed out connecting to {host}:{port}");
                await connectTask;

                _stream = _tcp.GetStream();
                IsConnected = true;
                IsTn3270E = false;
                HasReceivedFirst3270Record = false;
                _state = TelnetState.Data;
                _recordBuf.Clear();
                _sbBuf.Clear();
                ProgramSymbols.ClearAll();
                GraphicsPlane.Clear();
                GocaDecoder.ResetDefaults();
                Screen.SwitchSize(false);
                StatusMessage = $"Connected to {host}:{port}";

                _ = Task.Run(() => ReceiveLoopAsync(_cts.Token));
                return true;
            }
            catch (Exception ex)
            {
                StatusMessage = $"Connect failed: {ex.Message}";
                Disconnect();
                return false;
            }
        }

        public void Disconnect()
        {
            IsConnected = false;
            IsTn3270E = false;
            FileTransfer?.Dispose();
            try { _cts?.Cancel(); } catch { }
            try { _stream?.Close(); } catch { }
            try { _tcp?.Close(); } catch { }
            _cts = null;
            _stream = null;
            _tcp = null;
        }

        public void SendAid(byte aid)
        {
            if (!IsConnected) return;
            Screen.LastAid = aid;
            Screen.KeyboardLocked = true;
            Screen.Touch();

            if (GocaDecoder != null && GocaDecoder.IsGraphicsCursorActive)
            {
                var sf = GraphicInputBuilder.BuildGraphicInput(GocaDecoder.GraphicCursorX, GocaDecoder.GraphicCursorY, aid, false);
                var rma = Screen.BuildReadModified(aid);
                var combined = new byte[1 + sf.Length + rma.Length];
                combined[0] = DS3270Constants.AID_SF;
                Array.Copy(sf, 0, combined, 1, sf.Length);
                Array.Copy(rma, 0, combined, 1 + sf.Length, rma.Length);
                Send3270Record(combined);
                return;
            }

            var payload = Screen.BuildReadModified(aid);
            Send3270Record(payload);
        }

        /// <summary>
        /// Moves the 3270/GOCA cursor to normalized screen coordinates (0..1 across active screen rows, excluding OIA).
        /// When GOCA graphics cursor is active and transmitPick is true, transmits a 3179G graphic pick structured field.
        /// </summary>
        public void HandleScreenPointerClick(float normX, float normY, int mouseButton = 1, bool transmitGraphicPick = false, bool shift = false, bool ctrl = false)
        {
            normX = Math.Max(0f, Math.Min(1f, normX));
            normY = Math.Max(0f, Math.Min(1f, normY));

            lock (Screen.SyncRoot)
            {
                int col = Math.Min(Screen.Cols - 1, (int)(normX * Screen.Cols));
                int row = Math.Min(Screen.Rows - 1, (int)(normY * Screen.Rows));
                Screen.CursorPos = row * Screen.Cols + col;
                Screen.Touch();
            }

            if (GraphicsPlane != null && GocaDecoder != null && (GocaDecoder.IsGraphicsCursorActive || GraphicsPlane.HasContent))
            {
                int px = (int)Math.Round(normX * Math.Max(1, GraphicsPlane.CanvasWidth - 1));
                int py = (int)Math.Round(normY * Math.Max(1, GraphicsPlane.CanvasHeight - 1));
                int gx = GraphicsPlane.UnmapX(px);
                int gy = GraphicsPlane.UnmapY(py);
                GocaDecoder.SetGraphicCursorPosition(gx, gy);
                Screen.Touch();

                if (transmitGraphicPick && IsConnected && !Screen.KeyboardLocked && GocaDecoder.IsGraphicsCursorActive)
                {
                    Screen.KeyboardLocked = true;
                    var sf = GraphicInputBuilder.BuildGraphicInput(gx, gy, (byte)(mouseButton == 2 ? 2 : 1), true, shift, ctrl);
                    var rma = Screen.BuildReadModified(DS3270Constants.AID_ENTER);
                    var combined = new byte[1 + sf.Length + rma.Length];
                    combined[0] = DS3270Constants.AID_SF;
                    Array.Copy(sf, 0, combined, 1, sf.Length);
                    Array.Copy(rma, 0, combined, 1 + sf.Length, rma.Length);
                    Send3270Record(combined);
                }
            }
        }

        public void SendEnter() => SendAid(DS3270Constants.AID_ENTER);
        public void SendClear() => SendAid(DS3270Constants.AID_CLEAR);
        public void SendPf(int pfNumber)
        {
            if (pfNumber >= 1 && pfNumber <= 24)
                SendAid(DS3270Constants.PfAids[pfNumber - 1]);
        }

        public void SendPa(int paNumber)
        {
            if (paNumber == 1) SendAid(DS3270Constants.AID_PA1);
            else if (paNumber == 2) SendAid(DS3270Constants.AID_PA2);
            else if (paNumber == 3) SendAid(DS3270Constants.AID_PA3);
        }

        public void SendSysReq() => SendAid(DS3270Constants.AID_SYSREQ);

        public void SendAttn()
        {
            if (!IsConnected) return;
            // Telnet Interrupt Process (IAC IP = 255, 244) or PA1 fallback for TSO attention
            if (IsTn3270E)
                SendRaw(new byte[] { DS3270Constants.IAC, 244 });
            else
                SendAid(DS3270Constants.AID_PA1);
        }

        private async Task ReceiveLoopAsync(CancellationToken ct)
        {
            var buf = new byte[4096];
            try
            {
                while (!ct.IsCancellationRequested && _stream != null)
                {
                    int n = await _stream.ReadAsync(buf, 0, buf.Length, ct);
                    if (n <= 0)
                        break;
                    FeedBytes(buf, n);
                }
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    StatusMessage = $"Disconnected: {ex.Message}";
            }
            finally
            {
                IsConnected = false;
                if (!StatusMessage.StartsWith("Disconnected"))
                    StatusMessage = "Disconnected by host";
                Screen.Touch();
            }
        }

        private void FeedBytes(byte[] data, int count)
        {
            for (int i = 0; i < count; i++)
            {
                byte b = data[i];
                switch (_state)
                {
                    case TelnetState.Data:
                        if (b == DS3270Constants.IAC)
                            _state = TelnetState.Iac;
                        else
                            _recordBuf.Add(b);
                        break;

                    case TelnetState.Iac:
                        if (b == DS3270Constants.IAC)
                        {
                            _recordBuf.Add(DS3270Constants.IAC);
                            _state = TelnetState.Data;
                        }
                        else if (b == DS3270Constants.EOR)
                        {
                            DispatchCompleteRecord();
                            _state = TelnetState.Data;
                        }
                        else if (b == DS3270Constants.DO) _state = TelnetState.Do;
                        else if (b == DS3270Constants.DONT) _state = TelnetState.Dont;
                        else if (b == DS3270Constants.WILL) _state = TelnetState.Will;
                        else if (b == DS3270Constants.WONT) _state = TelnetState.Wont;
                        else if (b == DS3270Constants.SB)
                        {
                            _sbBuf.Clear();
                            _state = TelnetState.Sb;
                        }
                        else
                        {
                            _state = TelnetState.Data;
                        }
                        break;

                    case TelnetState.Do:
                        HandleDo(b);
                        _state = TelnetState.Data;
                        break;

                    case TelnetState.Dont:
                        SendTelnetCmd(DS3270Constants.WONT, b);
                        _state = TelnetState.Data;
                        break;

                    case TelnetState.Will:
                        HandleWill(b);
                        _state = TelnetState.Data;
                        break;

                    case TelnetState.Wont:
                        SendTelnetCmd(DS3270Constants.DONT, b);
                        _state = TelnetState.Data;
                        break;

                    case TelnetState.Sb:
                        if (b == DS3270Constants.IAC)
                            _state = TelnetState.SbIac;
                        else
                            _sbBuf.Add(b);
                        break;

                    case TelnetState.SbIac:
                        if (b == DS3270Constants.SE)
                        {
                            HandleSubnegotiation(_sbBuf.ToArray());
                            _state = TelnetState.Data;
                        }
                        else if (b == DS3270Constants.IAC)
                        {
                            _sbBuf.Add(DS3270Constants.IAC);
                            _state = TelnetState.Sb;
                        }
                        else
                        {
                            _state = TelnetState.Data;
                        }
                        break;
                }
            }
        }

        private void HandleDo(byte opt)
        {
            if (opt == DS3270Constants.TELOPT_TTYPE ||
                opt == DS3270Constants.TELOPT_EOR ||
                opt == DS3270Constants.TELOPT_BINARY ||
                opt == DS3270Constants.TELOPT_TN3270E)
            {
                SendTelnetCmd(DS3270Constants.WILL, opt);
                if (opt == DS3270Constants.TELOPT_TN3270E)
                    IsTn3270E = true;
            }
            else
            {
                SendTelnetCmd(DS3270Constants.WONT, opt);
            }
        }

        private void HandleWill(byte opt)
        {
            if (opt == DS3270Constants.TELOPT_EOR ||
                opt == DS3270Constants.TELOPT_BINARY ||
                opt == DS3270Constants.TELOPT_TN3270E)
            {
                SendTelnetCmd(DS3270Constants.DO, opt);
            }
            else
            {
                SendTelnetCmd(DS3270Constants.DONT, opt);
            }
        }

        private void HandleSubnegotiation(byte[] sb)
        {
            if (sb.Length < 2) return;

            if (sb[0] == DS3270Constants.TELOPT_TTYPE && sb[1] == DS3270Constants.TELQUAL_SEND)
            {
                var termType = string.IsNullOrWhiteSpace(RequestedLuName)
                    ? TerminalTypeName
                    : $"{TerminalTypeName}@{RequestedLuName.Trim()}";

                var reply = new List<byte>
                {
                    DS3270Constants.IAC, DS3270Constants.SB,
                    DS3270Constants.TELOPT_TTYPE, DS3270Constants.TELQUAL_IS
                };
                reply.AddRange(Encoding.ASCII.GetBytes(termType));
                reply.Add(DS3270Constants.IAC);
                reply.Add(DS3270Constants.SE);
                SendRaw(reply.ToArray());
            }
            else if (sb[0] == DS3270Constants.TELOPT_TN3270E)
            {
                if (sb[1] == DS3270Constants.TN3270E_OP_SEND && sb.Length >= 3 && sb[2] == DS3270Constants.TN3270E_OP_DEVICE_TYPE)
                {
                    var reply = new List<byte>
                    {
                        DS3270Constants.IAC, DS3270Constants.SB,
                        DS3270Constants.TELOPT_TN3270E,
                        DS3270Constants.TN3270E_OP_DEVICE_TYPE,
                        DS3270Constants.TN3270E_OP_REQUEST
                    };
                    reply.AddRange(Encoding.ASCII.GetBytes(TerminalTypeName));
                    if (!string.IsNullOrWhiteSpace(RequestedLuName))
                    {
                        reply.Add(DS3270Constants.TN3270E_OP_CONNECT);
                        reply.AddRange(Encoding.ASCII.GetBytes(RequestedLuName.Trim()));
                    }
                    reply.Add(DS3270Constants.IAC);
                    reply.Add(DS3270Constants.SE);
                    SendRaw(reply.ToArray());
                }
                else if (sb[1] == DS3270Constants.TN3270E_OP_DEVICE_TYPE && sb.Length >= 3 && sb[2] == DS3270Constants.TN3270E_OP_IS)
                {
                    // Accept basic TN3270E functions (empty list)
                    SendRaw(new byte[]
                    {
                        DS3270Constants.IAC, DS3270Constants.SB,
                        DS3270Constants.TELOPT_TN3270E,
                        DS3270Constants.TN3270E_OP_FUNCTIONS,
                        DS3270Constants.TN3270E_OP_REQUEST,
                        DS3270Constants.IAC, DS3270Constants.SE
                    });
                }
                else if (sb[1] == DS3270Constants.TN3270E_OP_FUNCTIONS && sb.Length >= 3 && sb[2] == DS3270Constants.TN3270E_OP_REQUEST)
                {
                    SendRaw(new byte[]
                    {
                        DS3270Constants.IAC, DS3270Constants.SB,
                        DS3270Constants.TELOPT_TN3270E,
                        DS3270Constants.TN3270E_OP_FUNCTIONS,
                        DS3270Constants.TN3270E_OP_IS,
                        DS3270Constants.IAC, DS3270Constants.SE
                    });
                }
            }
        }

        private void DispatchCompleteRecord()
        {
            if (_recordBuf.Count == 0)
                return;

            var record = _recordBuf.ToArray();
            _recordBuf.Clear();
            HasReceivedFirst3270Record = true;

            if (IsTn3270E && record.Length >= DS3270Constants.TN3270E_HEADER_SIZE)
            {
                byte dataType = record[0];
                if (dataType == DS3270Constants.TN3270E_DT_3270_DATA)
                {
                    _processor.ProcessRecord(record, DS3270Constants.TN3270E_HEADER_SIZE, record.Length - DS3270Constants.TN3270E_HEADER_SIZE);
                }
                else if (dataType == DS3270Constants.TN3270E_DT_NVT_DATA)
                {
                    WriteNvtText(record, DS3270Constants.TN3270E_HEADER_SIZE, record.Length - DS3270Constants.TN3270E_HEADER_SIZE);
                }
            }
            else
            {
                _processor.ProcessRecord(record, 0, record.Length);
            }
        }

        private void WriteNvtText(byte[] data, int offset, int length)
        {
            var text = Encoding.ASCII.GetString(data, offset, length);
            lock (Screen.SyncRoot)
            {
                foreach (char ch in text)
                {
                    if (ch == '\r' || ch == '\n')
                        Screen.BufferPos = Screen.Wrap(((Screen.BufferPos / Screen.Cols) + 1) * Screen.Cols);
                    else if (ch >= 0x20 && ch <= 0x7E)
                    {
                        var eb = ComputerRoom.Core.EbcdicConverter.AsciiToEbcdic(ch.ToString());
                        Screen.SetChar(Screen.BufferPos, eb.Length > 0 ? eb[0] : (byte)0x40, DS3270Constants.COLOR_GREEN);
                        Screen.BufferPos = Screen.Wrap(Screen.BufferPos + 1);
                    }
                }
                Screen.Touch();
            }
        }

        private void SendTelnetCmd(byte cmd, byte opt) =>
            SendRaw(new byte[] { DS3270Constants.IAC, cmd, opt });

        internal void Send3270RecordInternal(byte[] payload) => Send3270Record(payload);

        private void Send3270Record(byte[] payload)
        {
            if (payload == null || !IsConnected)
                return;

            int len = payload.Length;
            if (len >= 2 && payload[len - 2] == DS3270Constants.IAC && payload[len - 1] == DS3270Constants.EOR)
                len -= 2;

            var framed = new List<byte>(len + 16);
            if (IsTn3270E)
            {
                framed.Add(DS3270Constants.TN3270E_DT_3270_DATA);
                framed.Add(0x00);
                framed.Add(0x00);
                framed.Add(0x00);
                framed.Add(0x00);
            }

            for (int i = 0; i < len; i++)
            {
                byte b = payload[i];
                framed.Add(b);
                if (b == DS3270Constants.IAC)
                    framed.Add(DS3270Constants.IAC);
            }

            framed.Add(DS3270Constants.IAC);
            framed.Add(DS3270Constants.EOR);
            SendRaw(framed.ToArray());
        }

        private void SendRaw(byte[] bytes)
        {
            lock (_sendLock)
            {
                try
                {
                    if (_stream != null && _stream.CanWrite)
                    {
                        _stream.Write(bytes, 0, bytes.Length);
                        _stream.Flush();
                    }
                }
                catch { }
            }
        }

        public void Dispose() => Disconnect();
    }
}
