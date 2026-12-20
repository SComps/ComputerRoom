using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Interactive IBM 029 Card Punch (Keypunch) unit attached to IBM_029_Keypunch_Prop:
    /// - 80-column card buffer with authentic IBM 029 12-row Hollerith punch encoding
    /// - Authentic Program Drum (&, -, 0, 1, A, J, /) with JCL, COBOL, FORTRAN presets & Mount Current Card on Drum
    /// - Output Stacker deck management (pull to edit, reorder, delete, clear)
    /// - Save / Load .jcl / .txt / .crd decks directly to the active Card Reader folder
    /// - Live 3D animation of CardInPunchTrack, ProgramDrumCyl, and OutputStackerDeck + keypunch audio
    /// </summary>
    public class Keypunch029Unit : BaseDeviceUnit
    {
        public const int CardColumns = 80;

        // 029 Front-Panel Toggle Switches
        public bool AutoSkipDupEnabled { get; set; } = true;
        public bool ProgramControlEnabled { get; set; } = false;
        public bool AutoFeedEnabled { get; set; } = true;
        public bool PrintEnabled { get; set; } = true;

        private readonly char[] _currentCard = new char[CardColumns];
        private readonly char[] _programCard = new char[CardColumns];
        private string _previousCard = new string(' ', CardColumns);

        public int CurrentCol { get; private set; }
        public bool CardRegistered { get; private set; } = true;
        public int EditingDeckIndex { get; private set; } = -1;
        public string ActiveProgramPreset { get; private set; } = "Free (Drum Off)";
        public string LastSavedPath { get; private set; } = "";
        public string StatusText { get; private set; } = "Ready — Col 01 • 0 cards in stacker";
        public int StateVersion { get; private set; }

        public List<string> StackerDeck { get; } = new List<string>();

        private Transform _cardInTrack;
        private Vector3 _cardBasePos;
        private Transform _programDrum;
        private Transform _stackerDeckMesh;
        private Vector3 _stackerBaseScale = Vector3.one;
        private AudioSource _punchAudio;

        public override string DisplayName => "IBM 029 Card Punch (Keypunch)";

        public override string StatusSummary =>
            $"{StatusText} • Click to punch 80-column IBM 5081 cards";

        protected override bool ShowDymoLabel => false;

        private void Awake()
        {
            UnitDisplayName = "IBM 029 Card Punch (Keypunch)";
            DeviceModel = "029";
            UnitId = "KEYPUNCH-029";

            ClearBuffer(_currentCard);
            ClearBuffer(_programCard);
            CardRegistered = true;
            CurrentCol = 0;
            UpdateStatus();

            _punchAudio = gameObject.AddComponent<AudioSource>();
            _punchAudio.spatialBlend = 0.85f;
            _punchAudio.rolloffMode = AudioRolloffMode.Logarithmic;
            _punchAudio.minDistance = 1.0f;
            _punchAudio.maxDistance = 8.0f;
            _punchAudio.playOnAwake = false;

            Bind3DVisualParts();
        }

        public void Bind3DVisualParts()
        {
            var mech = transform.Find("Mechanism029");
            Transform root = mech != null ? mech : transform;

            _cardInTrack = root.Find("CardInPunchTrack");
            if (_cardInTrack != null) _cardBasePos = _cardInTrack.localPosition;

            _programDrum = root.Find("ProgramDrumCyl");
            _stackerDeckMesh = root.Find("OutputStackerDeck");
            if (_stackerDeckMesh != null) _stackerBaseScale = _stackerDeckMesh.localScale;
        }

        private void Update()
        {
            if (_cardInTrack != null)
            {
                float frac = CardRegistered ? (CurrentCol / (float)CardColumns) : 0f;
                Vector3 targetPos = _cardBasePos + new Vector3(-frac * 0.16f, 0f, 0f);
                _cardInTrack.localPosition = Vector3.Lerp(_cardInTrack.localPosition, targetPos, Mathf.Clamp01(Time.deltaTime * 16f));
                if (_cardInTrack.gameObject.activeSelf != CardRegistered)
                    _cardInTrack.gameObject.SetActive(CardRegistered);
            }

            if (_programDrum != null)
            {
                float targetAngle = -(CurrentCol / (float)CardColumns) * 360f;
                _programDrum.localRotation = Quaternion.Euler(0f, targetAngle, 0f);
            }

            if (_stackerDeckMesh != null)
            {
                float stackFactor = Mathf.Clamp(0.40f + StackerDeck.Count * 0.06f, 0.40f, 2.2f);
                _stackerDeckMesh.localScale = new Vector3(_stackerBaseScale.x, _stackerBaseScale.y * stackFactor, _stackerBaseScale.z);
            }
        }

        private void PlayPunchClick(bool isCardRelease = false)
        {
            if (_punchAudio == null || RoomAudioMix.Muted)
                return;
            float vol = (isCardRelease ? 0.24f : 0.36f) * RoomAudioMix.PrintersVolume;
            if (vol <= 0.001f)
                return;

            var clip = isCardRelease ? MainframeAudioSynth.CardFeed : MainframeAudioSynth.BeamSpringKeyClick;
            if (clip != null)
            {
                _punchAudio.pitch = isCardRelease ? UnityEngine.Random.Range(1.05f, 1.15f) : UnityEngine.Random.Range(0.84f, 0.96f);
                _punchAudio.PlayOneShot(clip, vol);
            }
        }

        public string GetCurrentCardText() => new string(_currentCard);
        public string GetProgramCardText() => new string(_programCard);
        public string GetPreviousCardText() => _previousCard;

        public void TypeChar(char raw)
        {
            if (!CardRegistered)
                FeedAndRegisterCard();

            char ch = char.ToUpperInvariant(raw);
            if (ch < 32 || ch > 126) return;

            if (CurrentCol >= CardColumns)
                ReleaseCard();

            _currentCard[CurrentCol] = ch;
            CurrentCol++;
            PlayPunchClick(isCardRelease: false);

            if (CurrentCol >= CardColumns)
                ReleaseCard();
            else
                ExecuteProgramDrumAutoActions();

            Touch();
        }

        public void Backspace()
        {
            if (!CardRegistered) return;
            if (CurrentCol > 0)
            {
                CurrentCol--;
                _currentCard[CurrentCol] = ' ';
                PlayPunchClick(isCardRelease: false);
                Touch();
            }
        }

        public void MoveColumn(int delta)
        {
            if (!CardRegistered) return;
            CurrentCol = Mathf.Clamp(CurrentCol + delta, 0, CardColumns - 1);
            Touch();
        }

        public void SetColumn(int colZeroBased)
        {
            if (!CardRegistered) return;
            CurrentCol = Mathf.Clamp(colZeroBased, 0, CardColumns - 1);
            Touch();
        }

        public void FeedAndRegisterCard()
        {
            if (CardRegistered && HasAnyNonSpace(_currentCard))
                ReleaseCard(autoFeedOverride: false);

            ClearBuffer(_currentCard);
            CardRegistered = true;
            CurrentCol = 0;
            ExecuteProgramDrumAutoActions();
            PlayPunchClick(isCardRelease: true);
            Touch();
        }

        public void ReleaseCard(bool? autoFeedOverride = null)
        {
            if (!CardRegistered)
            {
                if (autoFeedOverride ?? AutoFeedEnabled)
                    FeedAndRegisterCard();
                return;
            }

            string card = new string(_currentCard);
            if (EditingDeckIndex >= 0 && EditingDeckIndex <= StackerDeck.Count)
            {
                StackerDeck.Insert(EditingDeckIndex, card);
                EditingDeckIndex = -1;
            }
            else
            {
                StackerDeck.Add(card);
            }
            _previousCard = card;

            ClearBuffer(_currentCard);
            CurrentCol = 0;
            bool feedNext = autoFeedOverride ?? AutoFeedEnabled;
            CardRegistered = feedNext;
            if (CardRegistered)
                ExecuteProgramDrumAutoActions();

            PlayPunchClick(isCardRelease: true);
            Touch();
        }

        public void ClearCurrentCard()
        {
            ClearBuffer(_currentCard);
            CurrentCol = 0;
            CardRegistered = true;
            EditingDeckIndex = -1;
            Touch();
        }

        public void SkipField()
        {
            if (!CardRegistered)
            {
                FeedAndRegisterCard();
                return;
            }

            if (ProgramControlEnabled)
            {
                CurrentCol++;
                while (CurrentCol < CardColumns && IsFieldContinuation(_programCard[CurrentCol]))
                    CurrentCol++;

                if (CurrentCol >= CardColumns)
                    ReleaseCard();
                else
                    ExecuteProgramDrumAutoActions();
            }
            else
            {
                int[] stops = { 2, 11, 16, 24, 32, 40, 48, 56, 64, 71, 72 };
                int next = CardColumns;
                foreach (int s in stops)
                {
                    if (s > CurrentCol) { next = s; break; }
                }
                if (next >= CardColumns)
                    ReleaseCard();
                else
                    CurrentCol = next;
            }
            PlayPunchClick(isCardRelease: false);
            Touch();
        }

        public void DuplicateKey()
        {
            if (!CardRegistered)
                FeedAndRegisterCard();

            if (ProgramControlEnabled)
            {
                do
                {
                    _currentCard[CurrentCol] = _previousCard[CurrentCol];
                    CurrentCol++;
                }
                while (CurrentCol < CardColumns && IsFieldContinuation(_programCard[CurrentCol]));

                if (CurrentCol >= CardColumns)
                    ReleaseCard();
                else
                    ExecuteProgramDrumAutoActions();
            }
            else
            {
                if (CurrentCol < CardColumns)
                {
                    _currentCard[CurrentCol] = _previousCard[CurrentCol];
                    CurrentCol++;
                    if (CurrentCol >= CardColumns)
                        ReleaseCard();
                }
            }
            PlayPunchClick(isCardRelease: false);
            Touch();
        }

        public void ExecuteProgramDrumAutoActions()
        {
            if (!CardRegistered || !ProgramControlEnabled || !AutoSkipDupEnabled)
                return;

            int guard = 0;
            while (CurrentCol < CardColumns && guard++ < CardColumns)
            {
                char code = _programCard[CurrentCol];
                if (code == '-' || code == 'J')
                {
                    do
                    {
                        _currentCard[CurrentCol] = ' ';
                        CurrentCol++;
                    }
                    while (CurrentCol < CardColumns && IsFieldContinuation(_programCard[CurrentCol]));
                }
                else if (code == '0' || code == '/')
                {
                    do
                    {
                        _currentCard[CurrentCol] = _previousCard[CurrentCol];
                        CurrentCol++;
                    }
                    while (CurrentCol < CardColumns && IsFieldContinuation(_programCard[CurrentCol]));
                }
                else
                {
                    break;
                }
            }

            if (CurrentCol >= CardColumns)
            {
                string card = new string(_currentCard);
                if (EditingDeckIndex >= 0 && EditingDeckIndex <= StackerDeck.Count)
                {
                    StackerDeck.Insert(EditingDeckIndex, card);
                    EditingDeckIndex = -1;
                }
                else
                {
                    StackerDeck.Add(card);
                }
                _previousCard = card;
                ClearBuffer(_currentCard);
                CurrentCol = 0;
                CardRegistered = AutoFeedEnabled;
            }
        }

        private static bool IsFieldContinuation(char code) => code == '&' || code == 'A';

        public void SetProgramCard(string raw80, string presetName, bool enableProgramControl)
        {
            ClearBuffer(_programCard);
            if (!string.IsNullOrEmpty(raw80))
            {
                int len = Math.Min(CardColumns, raw80.Length);
                for (int i = 0; i < len; i++)
                    _programCard[i] = char.ToUpperInvariant(raw80[i]);
            }
            ActiveProgramPreset = string.IsNullOrWhiteSpace(presetName) ? "Custom" : presetName;
            ProgramControlEnabled = enableProgramControl;
            Touch();
        }

        public void MountCurrentCardOnDrum()
        {
            SetProgramCard(GetCurrentCardText(), "Mounted Card", enableProgramControl: true);
            ClearCurrentCard();
        }

        public void LoadProgramPreset(string presetKey)
        {
            switch ((presetKey ?? "").Trim().ToUpperInvariant())
            {
                case "JCL":
                    SetProgramCard(BuildJclProgramCard(), "JCL Standard", enableProgramControl: true);
                    break;
                case "COBOL":
                    SetProgramCard(BuildCobolProgramCard(), "COBOL 80-Col", enableProgramControl: true);
                    break;
                case "FORTRAN":
                    SetProgramCard(BuildFortranProgramCard(), "FORTRAN IV", enableProgramControl: true);
                    break;
                default:
                    SetProgramCard(new string(' ', CardColumns), "Free (Drum Off)", enableProgramControl: false);
                    break;
            }
        }

        private static string BuildJclProgramCard()
        {
            var c = new char[CardColumns];
            for (int i = 0; i < CardColumns; i++) c[i] = ' ';
            c[0] = '0'; c[1] = '&';
            c[2] = '1'; for (int i = 3; i <= 9; i++) c[i] = 'A';
            c[10] = '-';
            c[11] = '1'; for (int i = 12; i <= 14; i++) c[i] = 'A';
            c[15] = '-';
            c[16] = '1'; for (int i = 17; i <= 70; i++) c[i] = 'A';
            c[71] = '1';
            c[72] = ' '; for (int i = 73; i <= 79; i++) c[i] = '&';
            return new string(c);
        }

        private static string BuildCobolProgramCard()
        {
            var c = new char[CardColumns];
            for (int i = 0; i < CardColumns; i++) c[i] = ' ';
            c[0] = ' '; for (int i = 1; i <= 5; i++) c[i] = '&';
            c[6] = '1';
            c[7] = '1'; for (int i = 8; i <= 10; i++) c[i] = 'A';
            c[11] = '1'; for (int i = 12; i <= 71; i++) c[i] = 'A';
            c[72] = '0'; for (int i = 73; i <= 79; i++) c[i] = '&';
            return new string(c);
        }

        private static string BuildFortranProgramCard()
        {
            var c = new char[CardColumns];
            for (int i = 0; i < CardColumns; i++) c[i] = ' ';
            c[0] = ' '; for (int i = 1; i <= 4; i++) c[i] = '&';
            c[5] = '1';
            c[6] = '1'; for (int i = 7; i <= 71; i++) c[i] = 'A';
            c[72] = ' '; for (int i = 73; i <= 79; i++) c[i] = '&';
            return new string(c);
        }

        public void PullCardFromStackerToEdit(int index)
        {
            if (index < 0 || index >= StackerDeck.Count) return;
            if (EditingDeckIndex >= 0 && HasAnyNonSpace(_currentCard))
            {
                int restoreIdx = Math.Clamp(EditingDeckIndex, 0, StackerDeck.Count);
                StackerDeck.Insert(restoreIdx, new string(_currentCard));
                if (restoreIdx <= index) index++;
            }
            string card = StackerDeck[index].PadRight(CardColumns).Substring(0, CardColumns);
            StackerDeck.RemoveAt(index);
            EditingDeckIndex = index;
            for (int i = 0; i < CardColumns; i++) _currentCard[i] = card[i];
            CardRegistered = true;
            CurrentCol = 0;
            Touch();
        }

        public void DeleteStackerCard(int index)
        {
            if (index < 0 || index >= StackerDeck.Count) return;
            StackerDeck.RemoveAt(index);
            if (EditingDeckIndex > index) EditingDeckIndex--;
            Touch();
        }

        public void MoveStackerCard(int index, int delta)
        {
            int target = index + delta;
            if (index < 0 || index >= StackerDeck.Count || target < 0 || target >= StackerDeck.Count) return;
            string item = StackerDeck[index];
            StackerDeck.RemoveAt(index);
            StackerDeck.Insert(target, item);
            Touch();
        }

        public void ClearDeck()
        {
            StackerDeck.Clear();
            ClearBuffer(_currentCard);
            _previousCard = new string(' ', CardColumns);
            CurrentCol = 0;
            CardRegistered = true;
            EditingDeckIndex = -1;
            Touch();
        }

        public static string GetCardDecksDirectory()
        {
            string dir = RoomDeviceManager.Instance?.Config?.CardReaderDirectory;
            if (string.IsNullOrWhiteSpace(dir))
                dir = Path.Combine(Application.persistentDataPath, "CardDecks");
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            return dir;
        }

        public static List<string> ListSavedDeckFiles()
        {
            var result = new List<string>();
            string dir = GetCardDecksDirectory();
            if (!Directory.Exists(dir)) return result;
            foreach (string f in Directory.GetFiles(dir))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".jcl" || ext == ".txt" || ext == ".crd" || ext == ".deck" || ext == ".job")
                    result.Add(Path.GetFileName(f));
            }
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        public bool SaveDeckToFile(string rawFileName, bool trimTrailingSpaces, bool includeCurrentCardIfNonEmpty, out string pathOrError)
        {
            var lines = new List<string>(StackerDeck);
            if (includeCurrentCardIfNonEmpty && CardRegistered && HasAnyNonSpace(_currentCard))
                lines.Add(new string(_currentCard));

            if (lines.Count == 0)
            {
                pathOrError = "Deck is empty — punch at least one card first.";
                return false;
            }

            try
            {
                string dir = GetCardDecksDirectory();
                string baseName = string.IsNullOrWhiteSpace(rawFileName)
                    ? $"deck_{DateTime.Now:yyyyMMdd_HHmmss}.jcl"
                    : rawFileName.Trim();
                foreach (char bad in Path.GetInvalidFileNameChars())
                    baseName = baseName.Replace(bad, '_');
                if (string.IsNullOrEmpty(Path.GetExtension(baseName)))
                    baseName += ".jcl";

                string fullPath = Path.Combine(dir, baseName);
                var sb = new StringBuilder(lines.Count * 82);
                foreach (string card in lines)
                {
                    string fixed80 = (card ?? "").PadRight(CardColumns).Substring(0, CardColumns);
                    sb.AppendLine(trimTrailingSpaces ? fixed80.TrimEnd() : fixed80);
                }

                File.WriteAllText(fullPath, sb.ToString(), Encoding.ASCII);
                LastSavedPath = fullPath;
                pathOrError = fullPath;
                UpdateStatus();
                return true;
            }
            catch (Exception ex)
            {
                pathOrError = ex.Message;
                return false;
            }
        }

        public bool LoadDeckFromFile(string fileNameOrFullPath, bool append, out string statusMsg)
        {
            try
            {
                string fullPath = Path.IsPathRooted(fileNameOrFullPath)
                    ? fileNameOrFullPath
                    : Path.Combine(GetCardDecksDirectory(), fileNameOrFullPath);
                if (!File.Exists(fullPath))
                {
                    statusMsg = $"File not found: {fullPath}";
                    return false;
                }

                string[] rawLines = File.ReadAllLines(fullPath);
                if (!append) StackerDeck.Clear();
                foreach (string line in rawLines)
                {
                    string upper = (line ?? "").ToUpperInvariant();
                    string fixed80 = upper.Length >= CardColumns ? upper.Substring(0, CardColumns) : upper.PadRight(CardColumns);
                    StackerDeck.Add(fixed80);
                }
                if (StackerDeck.Count > 0)
                    _previousCard = StackerDeck[StackerDeck.Count - 1];

                LastSavedPath = fullPath;
                statusMsg = $"Loaded {rawLines.Length} card(s) from {Path.GetFileName(fullPath)}.";
                Touch();
                return true;
            }
            catch (Exception ex)
            {
                statusMsg = ex.Message;
                return false;
            }
        }

        // Authentic IBM 029 12-Row Hollerith Encoding (bit 0=Row 12, bit 1=Row 11, bit 2=Row 0, bits 3..11=Rows 1..9)
        public static int GetHollerithMask(char raw)
        {
            char c = char.ToUpperInvariant(raw);
            if (c == ' ') return 0;

            const int R12 = 1 << 0;
            const int R11 = 1 << 1;
            const int R0  = 1 << 2;
            static int Digit(int d) => 1 << (2 + d);

            if (c >= '0' && c <= '9')
                return c == '0' ? R0 : Digit(c - '0');
            if (c >= 'A' && c <= 'I')
                return R12 | Digit(c - 'A' + 1);
            if (c >= 'J' && c <= 'R')
                return R11 | Digit(c - 'J' + 1);
            if (c >= 'S' && c <= 'Z')
                return R0 | Digit(c - 'S' + 2);

            return c switch
            {
                '&' => R12,
                '-' => R11,
                '/' => R0 | Digit(1),
                '+' => R12 | Digit(6) | Digit(8),
                '.' => R12 | Digit(3) | Digit(8),
                '<' => R12 | Digit(4) | Digit(8),
                '(' => R12 | Digit(5) | Digit(8),
                '|' => R12 | Digit(7) | Digit(8),
                '$' => R11 | Digit(3) | Digit(8),
                '*' => R11 | Digit(4) | Digit(8),
                ')' => R11 | Digit(5) | Digit(8),
                ';' => R11 | Digit(6) | Digit(8),
                '!' => R11 | Digit(2) | Digit(8),
                ',' => R0 | Digit(3) | Digit(8),
                '%' => R0 | Digit(4) | Digit(8),
                '_' => R0 | Digit(5) | Digit(8),
                '>' => R0 | Digit(6) | Digit(8),
                '?' => R0 | Digit(7) | Digit(8),
                ':' => Digit(2) | Digit(8),
                '#' => Digit(3) | Digit(8),
                '@' => Digit(4) | Digit(8),
                '\'' => Digit(5) | Digit(8),
                '=' => Digit(6) | Digit(8),
                '"' => Digit(7) | Digit(8),
                _ => R12 | R11 | R0
            };
        }

        private static void ClearBuffer(char[] buf)
        {
            for (int i = 0; i < buf.Length; i++) buf[i] = ' ';
        }

        private static bool HasAnyNonSpace(char[] buf)
        {
            for (int i = 0; i < buf.Length; i++)
                if (buf[i] != ' ') return true;
            return false;
        }

        private void Touch()
        {
            StateVersion++;
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            string prog = ProgramControlEnabled ? $"Drum: {ActiveProgramPreset}" : "Drum: Off";
            StatusText = $"Col {CurrentCol + 1:00} • {StackerDeck.Count} card(s) • {prog}";
        }
    }
}
