using System.Collections.Generic;
using UnityEngine;

namespace Gallop.Live
{
    public partial class Director
    {
        public float VocalVolumeMultiplier = 1.5f;

        private readonly Dictionary<int, int> _vocalTrackMap = new Dictionary<int, int>();
        public IReadOnlyDictionary<int, int> VocalTrackMap => _vocalTrackMap;

        private const float VocalVolumeMin = 0f;
        private const float VocalVolumeMax = 2f;
        private const float VocalVolumeStep = 0.05f;

        public void SetVocalTrackMap(IReadOnlyDictionary<int, int> map)
        {
            _vocalTrackMap.Clear();
            if (map != null)
            {
                foreach (KeyValuePair<int, int> pair in map)
                {
                    if (pair.Key > 0 && pair.Value > 0)
                        _vocalTrackMap[pair.Key] = pair.Value;
                }
            }

            ApplyVocalVolumeMultiplier();
        }

        public void SetVocalVolumeMultiplier(float multiplier)
        {
            VocalVolumeMultiplier = Mathf.Clamp(multiplier, VocalVolumeMin, VocalVolumeMax);
            ApplyVocalVolumeMultiplier();
        }

        internal void HandleVocalVolumeHotkeys()
        {
            if (Input.GetKeyDown(KeyCode.LeftBracket))
                SetVocalVolumeMultiplier(VocalVolumeMultiplier - VocalVolumeStep);
            else if (Input.GetKeyDown(KeyCode.RightBracket))
                SetVocalVolumeMultiplier(VocalVolumeMultiplier + VocalVolumeStep);
        }

        internal void ApplyVocalVolumeMultiplier()
        {
            if (liveVocal == null)
                return;

            foreach (UmaViewerAudio.CuteAudioSource vocal in liveVocal)
                if (vocal != null)
                    vocal.SetVolumeScale(VocalVolumeMultiplier);
        }
    }
}
