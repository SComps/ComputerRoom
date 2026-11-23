using System.Collections.Generic;
using UnityEngine;

namespace ComputerRoom.Devices
{
    public class CardReaderPunchUnit : BaseDeviceUnit
    {
        [Header("2540 / 3505 / 3525 Card Unit")]
        public string ReaderCuu = "000C";
        public string PunchCuu = "000D";
        public List<Core.HerculesDeviceInfo> BoundReaders = new List<Core.HerculesDeviceInfo>();
        public List<Core.HerculesDeviceInfo> BoundPunches = new List<Core.HerculesDeviceInfo>();

        protected override Vector3 DymoLabelLocalPosition => new Vector3(-0.52f, 1.142f, 0.446f);
        protected override string DymoLabelText => $"RDR {ReaderCuu} / PCH {PunchCuu}";

        public override string DisplayName => $"{UnitDisplayName} [RDR:{ReaderCuu} / PCH:{PunchCuu}]";

        public override string StatusSummary =>
            $"Readers: {BoundReaders.Count} • Punches: {BoundPunches.Count} • Click to load or inspect card decks";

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
