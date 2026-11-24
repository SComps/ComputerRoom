// Ported from j3270 / lib3270j (haus.nightmare.lib3270j.datastream.DataStreamProcessor & QueryReplyBuilder)
// Original work released into the public domain under the Unlicense (see LICENSE).

using System;
using System.Collections.Generic;

namespace j3270
{
    /// <summary>
    /// Processes outbound IBM 3270 Data Stream commands and orders into ScreenBuffer3270,
    /// and generates IBM 3279 7-color Query Replies for WSF Read Partition Query.
    /// </summary>
    public class DataStreamProcessor3270
    {
        private readonly ScreenBuffer3270 _screen;
        private readonly Action<byte[]> _sendOutbound;

        public DataStreamProcessor3270(ScreenBuffer3270 screen, Action<byte[]> sendOutbound)
        {
            _screen = screen;
            _sendOutbound = sendOutbound;
        }

        public void ProcessRecord(byte[] data, int offset, int length)
        {
            if (data == null || length <= 0 || offset >= data.Length)
                return;

            byte cmd = data[offset];
            int pos = offset + 1;
            int end = Math.Min(data.Length, offset + length);

            switch (cmd)
            {
                case DS3270Constants.CMD_EW:
                case DS3270Constants.SNA_CMD_EW:
                case DS3270Constants.CMD_EWA:
                case DS3270Constants.SNA_CMD_EWA:
                    _screen.Clear();
                    ProcessWrite(data, pos, end);
                    break;

                case DS3270Constants.CMD_W:
                case DS3270Constants.SNA_CMD_W:
                    ProcessWrite(data, pos, end);
                    break;

                case DS3270Constants.CMD_EAU:
                case DS3270Constants.SNA_CMD_EAU:
                    _screen.EraseAllUnprotected();
                    _screen.KeyboardLocked = false;
                    break;

                case DS3270Constants.CMD_RB:
                case DS3270Constants.SNA_CMD_RB:
                    {
                        byte aid = _screen.LastAid != 0 ? _screen.LastAid : DS3270Constants.AID_NO;
                        _screen.LastAid = DS3270Constants.AID_NO;
                        _sendOutbound?.Invoke(_screen.BuildReadBuffer(aid));
                    }
                    break;

                case DS3270Constants.CMD_RM:
                case DS3270Constants.SNA_CMD_RM:
                case DS3270Constants.CMD_RMA:
                case DS3270Constants.SNA_CMD_RMA:
                    {
                        byte aid = _screen.LastAid != 0 ? _screen.LastAid : DS3270Constants.AID_NO;
                        _screen.LastAid = DS3270Constants.AID_NO;
                        _sendOutbound?.Invoke(_screen.BuildReadModified(aid));
                    }
                    break;

                case DS3270Constants.CMD_WSF:
                case DS3270Constants.SNA_CMD_WSF:
                    ProcessWriteStructuredField(data, pos, end);
                    break;

                case DS3270Constants.CMD_NOP:
                    break;
            }
        }

        private void ProcessWrite(byte[] data, int pos, int end)
        {
            if (pos >= end)
                return;

            byte wcc = data[pos++];

            lock (_screen.SyncRoot)
            {
                if ((wcc & DS3270Constants.WCC_RESET_MDT) != 0)
                    _screen.ResetAllMdt();

                byte curFg = 0;
                byte curBg = 0;
                byte curHl = 0;
                byte curCs = 0;
                byte curOl = 0;
                byte curTr = 0;

                while (pos < end)
                {
                    byte b = data[pos++];
                    switch (b)
                    {
                        case DS3270Constants.ORDER_SBA:
                            if (pos + 1 < end)
                            {
                                _screen.BufferPos = DS3270Constants.DecodeBufferAddress(data[pos], data[pos + 1], _screen.Length);
                                pos += 2;
                            }
                            break;

                        case DS3270Constants.ORDER_SF:
                            if (pos < end)
                            {
                                byte fa = data[pos++];
                                _screen.SetFieldStart(_screen.BufferPos, fa, 0, 0, 0, 0, 0, 0);
                                _screen.BufferPos = _screen.Wrap(_screen.BufferPos + 1);
                                curFg = 0; curBg = 0; curHl = 0; curCs = 0; curOl = 0; curTr = 0;
                            }
                            break;

                        case DS3270Constants.ORDER_SFE:
                            if (pos < end)
                            {
                                int pairCount = data[pos++];
                                byte fa = 0, fg = 0, bg = 0, hl = 0, cs = 0, ol = 0, tr = 0;
                                for (int i = 0; i < pairCount && pos + 1 < end; i++)
                                {
                                    byte type = data[pos++];
                                    byte val = data[pos++];
                                    if (type == DS3270Constants.XA_3270) fa = val;
                                    else if (type == DS3270Constants.XA_FOREGROUND) fg = val;
                                    else if (type == DS3270Constants.XA_BACKGROUND) bg = val;
                                    else if (type == DS3270Constants.XA_HIGHLIGHTING) hl = MapHighlightValue(val);
                                    else if (type == DS3270Constants.XA_CHARSET) cs = val;
                                    else if (type == DS3270Constants.XA_OUTLINING) ol = val;
                                    else if (type == DS3270Constants.XA_TRANSPARENCY) tr = val;
                                }
                                _screen.SetFieldStart(_screen.BufferPos, fa, fg, bg, hl, cs, ol, tr);
                                _screen.BufferPos = _screen.Wrap(_screen.BufferPos + 1);
                                curFg = 0; curBg = 0; curHl = 0; curCs = 0; curOl = 0; curTr = 0;
                            }
                            break;

                        case DS3270Constants.ORDER_SA:
                            if (pos + 1 < end)
                            {
                                byte type = data[pos++];
                                byte val = data[pos++];
                                if (type == DS3270Constants.XA_ALL) { curFg = 0; curBg = 0; curHl = 0; curCs = 0; curOl = 0; curTr = 0; }
                                else if (type == DS3270Constants.XA_FOREGROUND) curFg = val;
                                else if (type == DS3270Constants.XA_BACKGROUND) curBg = val;
                                else if (type == DS3270Constants.XA_HIGHLIGHTING) curHl = MapHighlightValue(val);
                                else if (type == DS3270Constants.XA_CHARSET) curCs = val;
                                else if (type == DS3270Constants.XA_OUTLINING) curOl = val;
                                else if (type == DS3270Constants.XA_TRANSPARENCY) curTr = val;
                            }
                            break;

                        case DS3270Constants.ORDER_MF:
                            if (pos < end)
                            {
                                int pairCount = data[pos++];
                                var existing = _screen.GetCellUnsafe(_screen.BufferPos);
                                byte fa = existing.FieldAttribute;
                                byte fg = existing.ForegroundColor;
                                byte bg = existing.BackgroundColor;
                                byte hl = existing.Highlighting;
                                byte cs = existing.CharSet;
                                byte ol = existing.Outlining;
                                byte tr = existing.Transparency;
                                for (int i = 0; i < pairCount && pos + 1 < end; i++)
                                {
                                    byte type = data[pos++];
                                    byte val = data[pos++];
                                    if (type == DS3270Constants.XA_3270) fa = val;
                                    else if (type == DS3270Constants.XA_FOREGROUND) fg = val;
                                    else if (type == DS3270Constants.XA_BACKGROUND) bg = val;
                                    else if (type == DS3270Constants.XA_HIGHLIGHTING) hl = MapHighlightValue(val);
                                    else if (type == DS3270Constants.XA_CHARSET) cs = val;
                                    else if (type == DS3270Constants.XA_OUTLINING) ol = val;
                                    else if (type == DS3270Constants.XA_TRANSPARENCY) tr = val;
                                }
                                if (existing.IsFieldStart)
                                    _screen.SetFieldStart(_screen.BufferPos, fa, fg, bg, hl, cs, ol, tr);
                                _screen.BufferPos = _screen.Wrap(_screen.BufferPos + 1);
                            }
                            break;

                        case DS3270Constants.ORDER_IC:
                            _screen.CursorPos = _screen.BufferPos;
                            break;

                        case DS3270Constants.ORDER_PT:
                            {
                                int next = _screen.FindNextUnprotectedUnsafe(_screen.BufferPos);
                                if (next >= 0) _screen.BufferPos = next;
                            }
                            break;

                        case DS3270Constants.ORDER_RA:
                            if (pos + 2 < end)
                            {
                                int target = DS3270Constants.DecodeBufferAddress(data[pos], data[pos + 1], _screen.Length);
                                pos += 2;
                                byte repChar = data[pos++];
                                byte repCs = curCs;
                                if (repChar == DS3270Constants.ORDER_GE && pos < end)
                                {
                                    repChar = data[pos++];
                                    repCs = DS3270Constants.CS_APL_GE;
                                }

                                int safety = _screen.Length;
                                do
                                {
                                    _screen.SetChar(_screen.BufferPos, repChar, curFg, curBg, curHl, repCs, curOl, curTr);
                                    _screen.BufferPos = _screen.Wrap(_screen.BufferPos + 1);
                                }
                                while (_screen.BufferPos != target && --safety > 0);
                            }
                            break;

                        case DS3270Constants.ORDER_EUA:
                            if (pos + 1 < end)
                            {
                                int target = DS3270Constants.DecodeBufferAddress(data[pos], data[pos + 1], _screen.Length);
                                pos += 2;
                                int safety = _screen.Length;
                                do
                                {
                                    if (!_screen.IsProtectedUnsafe(_screen.BufferPos))
                                        _screen.SetChar(_screen.BufferPos, 0x00, 0, 0, 0, 0, 0, 0);
                                    _screen.BufferPos = _screen.Wrap(_screen.BufferPos + 1);
                                }
                                while (_screen.BufferPos != target && --safety > 0);
                            }
                            break;

                        case DS3270Constants.ORDER_GE:
                            if (pos < end)
                            {
                                byte gc = data[pos++];
                                _screen.SetChar(_screen.BufferPos, gc, curFg, curBg, curHl, DS3270Constants.CS_APL_GE, curOl, curTr);
                                _screen.BufferPos = _screen.Wrap(_screen.BufferPos + 1);
                            }
                            break;

                        default:
                            _screen.SetChar(_screen.BufferPos, b, curFg, curBg, curHl, curCs, curOl, curTr);
                            _screen.BufferPos = _screen.Wrap(_screen.BufferPos + 1);
                            break;
                    }
                }

                if ((wcc & DS3270Constants.WCC_KEYBOARD_RESTORE) != 0)
                    _screen.KeyboardLocked = false;

                _screen.Touch();
            }
        }

        private static byte MapHighlightValue(byte val)
        {
            switch (val)
            {
                case DS3270Constants.XAH_BLINK: return DS3270Constants.GR_BLINK;
                case DS3270Constants.XAH_REVERSE: return DS3270Constants.GR_REVERSE;
                case DS3270Constants.XAH_UNDERSCORE: return DS3270Constants.GR_UNDERLINE;
                case DS3270Constants.XAH_INTENSIFY: return DS3270Constants.GR_INTENSIFY;
                default: return 0;
            }
        }

        private void ProcessWriteStructuredField(byte[] data, int pos, int end)
        {
            while (pos + 2 <= end)
            {
                int sfLen = (data[pos] << 8) | data[pos + 1];
                if (sfLen < 3 || pos + sfLen > end)
                    break;

                byte sfId = data[pos + 2];
                if (sfId == DS3270Constants.SF_READ_PARTITION && sfLen >= 5)
                {
                    byte op = data[pos + 4];
                    if (op == DS3270Constants.SF_RP_QUERY || op == DS3270Constants.SF_RP_QCodeList)
                        _sendOutbound?.Invoke(Build3279QueryReply());
                }
                pos += sfLen;
            }
        }

        /// <summary>
        /// Standard IBM 3279-2-E (24x80, 7-color, extended highlighting) Query Reply.
        /// </summary>
        private byte[] Build3279QueryReply()
        {
            var r = new List<byte> { DS3270Constants.AID_QREPLY };

            // Summary Query Reply (0x80)
            r.AddRange(new byte[] { 0x00, 0x09, 0x81, 0x80, 0x80, 0x81, 0x85, 0x86, 0x87 });

            // Usable Area (0x81) — 80x24
            r.AddRange(new byte[]
            {
                0x00, 0x17, 0x81, 0x81, 0x01, 0x00,
                0x00, (byte)_screen.Cols, 0x00, (byte)_screen.Rows,
                0x01, 0x00, 0x0A, 0x02, 0xE5, 0x00, 0x02, 0x00, 0x6F,
                0x09, 0x0C, 0x07, 0x80
            });

            // Color Query Reply (0x86) — 7 IBM 3279 colors
            r.AddRange(new byte[]
            {
                0x00, 0x16, 0x81, 0x86, 0x00, 0x08,
                0x00, 0xF4, 0xF1, 0xF1, 0xF2, 0xF2, 0xF3, 0xF3,
                0xF4, 0xF4, 0xF5, 0xF5, 0xF6, 0xF6, 0xF7, 0xF7
            });

            // Highlighting Query Reply (0x87)
            r.AddRange(new byte[]
            {
                0x00, 0x0F, 0x81, 0x87, 0x05,
                0x00, 0xF0, 0xF1, 0xF1, 0xF2, 0xF2, 0xF4, 0xF4, 0xF8, 0xF8
            });

            // Implicit Partition (0xA6)
            r.AddRange(new byte[]
            {
                0x00, 0x11, 0x81, 0xA6, 0x00, 0x00, 0x0B, 0x01, 0x00, 0x00,
                0x00, (byte)_screen.Cols, 0x00, (byte)_screen.Rows,
                0x00, (byte)_screen.Cols, 0x00, (byte)_screen.Rows
            });

            return r.ToArray();
        }
    }
}
