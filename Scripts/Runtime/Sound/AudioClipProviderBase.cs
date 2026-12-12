using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Sound
{
    /// <summary>音频提供者基类</summary>
    public abstract class AudioClipProviderBase : MonoBehaviour, IAudioClipProvider
    {
        public abstract bool TryGetAudio(string id, out AudioClip audioClip);
    }
}
