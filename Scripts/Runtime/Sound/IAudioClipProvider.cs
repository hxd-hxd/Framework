using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Sound
{
    /// <summary>音频提供者接口</summary>
    public interface IAudioClipProvider
    {
        /// <summary>尝试获取对应 id 的音频</summary>
        bool TryGetAudio(string id, out AudioClip audioClip);
    }
}
