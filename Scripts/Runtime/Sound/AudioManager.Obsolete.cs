using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Framework.Extend;

namespace Framework
{
    partial class AudioManager
    {
        [Header("过时的音效列表，使用 \"AudioClipProvider\" 替代")]
        [Obsolete("使用 \"AudioClipProviderBase\" 替代", true)]
        public List<AudioClip> _bgmClips = new List<AudioClip>();
        [Header("过时的音效列表，使用 \"AudioClipProvider\" 替代")]
        [Obsolete("使用 \"AudioClipProviderBase\" 替代", true)]
        public List<AudioClip> _clips = new List<AudioClip>();

        /// <summary>使用通用音源播放音效</summary>
        [Obsolete("此方法不再支持", true)]
        public void Play(int index)
        {
            if (!soundSwitch) return;

            var clip = _clips[index];
            Play(clip);
        }

        /// <summary>通过索引播放背景音乐</summary>
        [Obsolete("此方法不再支持", true)]
        public void PlayBGM(int index)
        {
            if (!_bgmClips.TryIndex(index, out var a))
            {
                _bgmClips.TryIndex(0, out a);
            }

            PlayBGM(a);
        }

        /// <summary>使用通用音源指定物体播放 3d 音效
        /// <para></para>2d、全局音效用 <see cref="Play(AudioClip)"/>
        /// </summary>
        [Obsolete("使用 Play(id, source) 替代")]
        public void Play(GameObject source, string name)
        {
            Play(name, source);
        }

        /// <summary>使用通用音源指定物体播放 3d 音效
        /// <para></para>2d、全局音效用 <see cref="Play(AudioClip)"/>
        /// </summary>
        [Obsolete("使用 Play(clip, source) 替代")]
        public void Play(GameObject source, AudioClip clip)
        {
            Play(clip, source);
        }

        /// <summary>使用通用音源指定物体播放 3d 音效
        /// <para></para>2d、全局音效用 <see cref="Play(AudioClip)"/>
        /// </summary>
        [Obsolete("使用 Play(id, position) 替代")]
        public void Play(Vector3 position, string name)
        {
            Play(name, position);
        }

        /// <summary>使用通用音源指定物体播放 3d 音效
        /// <para></para>2d、全局音效用 <see cref="Play(AudioClip)"/>
        /// </summary>
        [Obsolete("使用 Play(clip, position) 替代")]
        public void Play(Vector3 position, AudioClip clip)
        {
            Play(clip, position);
        }

    }
}
