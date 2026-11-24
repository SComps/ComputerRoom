using System.Collections.Generic;
using UnityEngine;

namespace ComputerRoom.Devices
{
    public enum CardUnitRole
    {
        Combined,
        Reader3505,
        Punch3525
    }

    public class CardReaderPunchUnit : BaseDeviceUnit
    {
        [Header("3505 Card Reader / 3525 Card Punch")]
        public CardUnitRole Role = CardUnitRole.Combined;
        public string ReaderCuu = "000C";
        public string PunchCuu = "000D";
        public List<Core.HerculesDeviceInfo> BoundReaders = new List<Core.HerculesDeviceInfo>();
        public List<Core.HerculesDeviceInfo> BoundPunches = new List<Core.HerculesDeviceInfo>();

        protected override Vector3 DymoLabelLocalPosition => new Vector3(-0.44f, 0.675f, 0.405f);

        protected override string DymoLabelText => Role switch
        {
            CardUnitRole.Reader3505 => $"{ReaderCuu}  3505 RDR",
            CardUnitRole.Punch3525 => $"{PunchCuu}  3525 PCH",
            _ => $"RDR {ReaderCuu} / PCH {PunchCuu}"
        };

        public override string DisplayName => Role switch
        {
            CardUnitRole.Reader3505 => $"{UnitDisplayName} [{ReaderCuu}]",
            CardUnitRole.Punch3525 => $"{UnitDisplayName} [{PunchCuu}]",
            _ => $"{UnitDisplayName} [RDR:{ReaderCuu} / PCH:{PunchCuu}]"
        };

        public override string StatusSummary => Role switch
        {
            CardUnitRole.Reader3505 => $"Readers: {BoundReaders.Count} ({ReaderCuu}) • Click to load & submit 80-column card decks",
            CardUnitRole.Punch3525 => $"Punches: {BoundPunches.Count} ({PunchCuu}) • Click to inspect punched card output",
            _ => $"Readers: {BoundReaders.Count} • Punches: {BoundPunches.Count} • Click to load or inspect card decks"
        };

        private AudioSource _cardSource;

        private void Awake()
        {
            _cardSource = gameObject.AddComponent<AudioSource>();
            _cardSource.clip = MainframeAudioSynth.CardFeed;
            _cardSource.spatialBlend = 0.9f;
            _cardSource.volume = 0.30f;
            _cardSource.minDistance = 1.2f;
            _cardSource.maxDistance = 9f;
            _cardSource.playOnAwake = false;
        }

        public void PlayCardFeedSound()
        {
            if (_cardSource != null)
                _cardSource.Play();
            ComputerRoomCat.StartleIfNappingOn("CARD_2540");
        }
    }
}
