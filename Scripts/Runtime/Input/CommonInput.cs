using System;
using System.Collections.Generic;

namespace Framework.InputTool
{
    /// <summary>通用输入</summary>
    public partial class CommonInput : Singleton<CommonInput>
    {
        #region 输入类型管理
        internal static readonly List<ICommonInput> _inputs = new List<ICommonInput>();

        public static void Register(ICommonInput input)
        {
            if (input == null) return;
            if (_inputs.Contains(input)) return;
            _inputs.Add(input);
        }

        public static void UnRegister(ICommonInput input)
        {
            _inputs.Remove(input);
        }
        #endregion

        static int _keyCacheFrame = -1;

        /// <summary>当前键缓存对应的帧号（-1 表示尚未写入）。</summary>
        public static int keyCacheFrame => _keyCacheFrame;

        /// <summary>已注册的输入通道（只读，供检视/调试）。</summary>
        public static IReadOnlyList<ICommonInput> inputs => _inputs;

        /// <summary>是否存在输入</summary>
        public static bool IsHasInput()
        {
            foreach (var item in _inputs)
            {
                if (item.isHasInput) return true;
            }
            return false;
        }

        /// <summary>是否存在输入</summary>
        public static bool IsHasInput<T>()
        {
            return CommonInput<T>.Instance.isHasInput;
        }

        /// <summary>产生输入的 id</summary>
        public static ICollection<int> GetInputIds<T>()
        {
            return CommonInput<T>.Instance.inputIds;
        }

        /// <summary>检查输入之一是否有指定的输入。</summary>
        public static bool GetInput<T>(T inputType)
        {
            return CommonInput<T>.Instance.GetInput(inputType);
        }

        /// <summary>是否存在指定的输入（从 0 开始）。
        /// 仅读取本帧缓存；未写入则视为未命中。换帧后缓存自动失效。
        /// </summary>
        public static bool GetInput<T>(T inputType, int id)
        {
            return CommonInput<T>.Instance.GetInput(inputType, id);
        }

        /// <summary>写入本帧输入结果。</summary>
        /// <returns>true：设置，false：添加</returns>
        public static bool SetInput<T>(T inputType, int id)
        {
            _keyCacheFrame = CommonInput<T>.Instance.cacheFrame;
            return CommonInput<T>.Instance.SetInput(inputType, id);
        }

        /// <summary>检查输入之一是否有指定的输入。</summary>
        public static bool GetInput<T>(T inputType, InputStateType inputState)
        {
            return CommonInput<T>.Instance.GetInput(inputType, inputState);
        }

        /// <summary>是否存在指定的输入（从 0 开始）。
        /// 仅读取本帧缓存；未写入则视为未命中。换帧后缓存自动失效。
        /// </summary>
        public static bool GetInput<T>(T inputType, int id, InputStateType inputState)
        {
            return CommonInput<T>.Instance.GetInput(inputType, id, inputState);
        }

        /// <summary>写入本帧输入结果。</summary>
        /// <returns>true：设置，false：添加</returns>
        public static bool SetInput<T>(T inputType, int id, InputStateType inputState)
        {
            _keyCacheFrame = CommonInput<T>.Instance.cacheFrame;
            return CommonInput<T>.Instance.SetInput(inputType, id, inputState);
        }
    }
}
