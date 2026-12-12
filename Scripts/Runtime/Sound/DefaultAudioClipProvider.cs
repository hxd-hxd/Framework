using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Sound
{
    /// <summary>默认音频提供者</summary>
    public class DefaultAudioClipProvider : AudioClipProviderBase
    {
        [SerializeField]
        private DictionarySerializable<string, AudioClip> _audioClips = new DictionarySerializable<string, AudioClip>();

        public override bool TryGetAudio(string id, out AudioClip audioClip)
        {
            return _audioClips.TryGetValue(id, out audioClip);
        }
    }
}
