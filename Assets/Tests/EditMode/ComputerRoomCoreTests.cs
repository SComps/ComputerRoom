using System.IO;
using System.Text;
using ComputerRoom.Core;
using j3270;
using NUnit.Framework;

namespace ComputerRoom.Tests.EditMode
{
    public class ComputerRoomCoreTests
    {
        [Test]
        public void DevlistParser_ParsesRealMvsCeHerculesOutput()
        {
            const string sampleHtml = @"<html><head><title>Hercules</title></head><body><PRE>
HHC01603I devlist
HHC02279I 0:0009 3215-C *syscons cmdpref '/' prompt IO[135] open
HHC02279I 0:000C 3505 3505 sockdev ascii autopad trunc eof IO[3]
HHC02279I      (no one currently connected)
HHC02279I 0:000D 3525 punchcards/pch00d.txt ebcdic IO[2] open
HHC02279I 0:0010 3270 GROUP=CONSOLE IO[3]
HHC02279I 0:0100 3420 * IO[6] maxsize=0 eotmargin=128K deonirq=N
HHC02279I 0:0150 3350 DASD/mvsres.3350 [cu 3830] [560 cyls] IO[2612] open
HHC02279I 0:0400 3270 * IO[6]
</PRE></body></html>";

            var devices = HerculesDevlistParser.ParseDevlist(sampleHtml);
            Assert.AreEqual(7, devices.Count);

            Assert.AreEqual("0009", devices[0].CuuAddress);
            Assert.AreEqual(HerculesDeviceCategory.Console, devices[0].Category);
            Assert.IsTrue(devices[0].IsOpen);

            Assert.AreEqual("000C", devices[1].CuuAddress);
            Assert.AreEqual(HerculesDeviceCategory.CardReader, devices[1].Category);
            Assert.IsTrue(devices[1].IsSockDev);
            Assert.AreEqual(3505, devices[1].SockDevPort);
            Assert.AreEqual("ascii", devices[1].CardEncodingMode);
            StringAssert.Contains("no one currently connected", devices[1].StatusNote);

            Assert.AreEqual("000D", devices[2].CuuAddress);
            Assert.AreEqual(HerculesDeviceCategory.CardPunch, devices[2].Category);
            Assert.AreEqual("ebcdic", devices[2].CardEncodingMode);

            Assert.AreEqual(HerculesDeviceCategory.Console, devices[3].Category);
            Assert.AreEqual(HerculesDeviceCategory.TapeDrive, devices[4].Category);
            Assert.AreEqual(HerculesDeviceCategory.Dasd, devices[5].Category);
            Assert.AreEqual(HerculesDeviceCategory.Terminal3270, devices[6].Category);
        }

        [Test]
        public void EbcdicConverter_RoundTripsAsciiToCp037AndBack()
        {
            const string original = "//HELLO JOB (ACCT),'MVS/CE',CLASS=A";
            var ebcdic = EbcdicConverter.AsciiToEbcdic(original);
            Assert.IsTrue(EbcdicConverter.AutoDetectIsEbcdic(ebcdic));

            var restored = EbcdicConverter.EbcdicToAscii(ebcdic);
            Assert.AreEqual(original, restored);
        }

        [Test]
        public void TapeLibraryService_DiscoversAwsAndReadsVol1Label()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "ComputerRoomTestTapes_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                var awsPath = Path.Combine(tempDir, "test_vol.aws");
                var hdr = new byte[] { 0x50, 0x00, 0x00, 0x00, 0xA0, 0x00 };
                var payload = Encoding.ASCII.GetBytes("VOL1MVS001" + new string(' ', 70));
                var all = new byte[hdr.Length + payload.Length];
                hdr.CopyTo(all, 0);
                payload.CopyTo(all, hdr.Length);
                File.WriteAllBytes(awsPath, all);

                var svc = new TapeLibraryService(tempDir);
                var tapes = svc.ListTapes();
                Assert.AreEqual(1, tapes.Count);
                Assert.AreEqual("AWS", tapes[0].Format);
                Assert.AreEqual("MVS001", tapes[0].VolumeLabel);
            }
            finally
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void HerculesParser_ParsesCnslPortResponse()
        {
            const string html = "<PRE>\nHHC01603I cnslport\nHHC17016I 3270 console server port set to port 3270\n</PRE>";
            Assert.AreEqual(3270, HerculesDevlistParser.ParseCnslPort(html, 9999));
        }

        [Test]
        public void J3270_ProcessesEraseWriteAndBuildsReadModified()
        {
            var screen = new ScreenBuffer3270(24, 80);
            var proc = new DataStreamProcessor3270(screen, _ => { });

            // EW + WCC(unlock) + SBA(0) + SF(Protected) + "MVS" + SF(Unprotected) + IC
            var ebMvs = EbcdicConverter.AsciiToEbcdic("MVS");
            DS3270Constants.EncodeBufferAddress12(0, out byte a1, out byte a2);
            var record = new byte[]
            {
                DS3270Constants.CMD_EW, DS3270Constants.WCC_KEYBOARD_RESTORE,
                DS3270Constants.ORDER_SBA, a1, a2,
                DS3270Constants.ORDER_SF, DS3270Constants.FA_PROTECT,
                ebMvs[0], ebMvs[1], ebMvs[2],
                DS3270Constants.ORDER_SF, 0x00,
                DS3270Constants.ORDER_IC
            };

            proc.ProcessRecord(record, 0, record.Length);
            Assert.IsFalse(screen.KeyboardLocked);
            Assert.AreEqual(5, screen.CursorPos);

            Assert.IsTrue(screen.TypeAsciiChar('A'));
            var inbound = screen.BuildReadModified(DS3270Constants.AID_ENTER);
            Assert.AreEqual(DS3270Constants.AID_ENTER, inbound[0]);
            Assert.Greater(inbound.Length, 4);
        }
    }
}
