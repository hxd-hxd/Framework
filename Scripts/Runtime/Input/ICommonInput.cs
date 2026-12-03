
using System;

namespace Framework.InputTool
{
    /// <summary>通用输入接口</summary>
    public interface ICommonInput
    {
        /// <summary>该通道缓存的输入值类型。</summary>
        Type valueType { get; }

        /// <summary>当前缓存对应的帧号（-1 表示尚未写入）。</summary>
        int cacheFrame { get; }

        /// <summary>当前缓存条目数。帧号与当前帧不一致时是上一帧残留。</summary>
        int count { get; }

        /// <summary>是否存在输入</summary>
        bool isHasInput { get; }

        /// <summary>获取输入源之一是否有指定输入</summary>
        bool GetInput<T>(T inputType);

        /// <summary>获取输入源之一是否有指定输入的指定的状态</summary>
        bool GetInput<T>(T inputType, InputStateType inputState);

        /// <summary>获取输入</summary>
        bool GetInput<T>(T inputType, int id);

        /// <summary>获取输入是否指定的状态</summary>
        bool GetInput<T>(T inputType, int id, InputStateType inputState);

        /// <summary>设置输入</summary>
        bool SetInput<T>(T inputType, int id);

        /// <summary>设置输入</summary>
        bool SetInput<T>(T inputType, int id, InputStateType inputState);

        /// <summary>迭代</summary>
        void ForEach(Action<object, int> callback);

        /// <summary>迭代</summary>
        void ForEach<T>(Action<T, int> callback);

        /// <summary>迭代</summary>
        void ForEach(Action<object, int, InputStateType> callback);

        /// <summary>迭代</summary>
        void ForEach<T>(Action<T, int, InputStateType> callback);

        /// <summary>清除输入</summary>
        void Clear();
    }
}
