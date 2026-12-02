using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.InputTool
{
    /// <summary>通用输入</summary>
    public class CommonInput<T> : Singleton<CommonInput<T>>, ICommonInput
    {
        /// <summary>haveKey 按帧缓存：同帧、同一玩家与方向只写入/读取一次，换帧后自动失效。</summary>
        protected int _inputCacheFrame = -1;
        internal readonly Dictionary<CommonInputData<T>, bool> _inputDatas = new Dictionary<CommonInputData<T>, bool>(8);
        internal readonly HashSet<int> _inputIds = new HashSet<int>(8);

        public CommonInput()
        {
            CommonInput.Register(this);
        }

        public Type valueType => typeof(T);

        public int cacheFrame => _inputCacheFrame;

        public int count => _inputDatas.Count;

        /// <summary>产生输入的 id</summary>
        public ICollection<int> inputIds => _inputIds;

        /// <summary>检查玩家之一是否有指定的输入。</summary>
        public bool GetInput(T inputType)
        {
            return GetInput(inputType, InputStateType.Enter);
        }

        /// <summary>是否存在指定玩家的输入（从 0 开始）。
        /// 仅读取本帧缓存；未写入则视为未命中。换帧后缓存自动失效。
        /// </summary>
        public bool GetInput(T inputType, int id)
        {
            return GetInput(inputType, id, InputStateType.Enter); ;
        }

        public bool GetInput(T inputType, InputStateType inputState)
        {
            bool result = false;
            foreach (var id in _inputIds)
            {
                result = result || GetInput(inputType, id, inputState);
            }
            return result;
        }

        public bool GetInput(T inputType, int id, InputStateType inputState)
        {
            RefreshInputFrameCache();
            if (_inputDatas.TryGetValue(new CommonInputData<T>(id, inputType, inputState), out var result)) return result;
            return default;
        }

        /// <summary>写入本帧输入结果。</summary>
        /// <returns>true：设置，false：添加</returns>
        public bool SetInput(T inputType, int id)
        {
            return SetInput(inputType, id, InputStateType.Enter);
        }

        /// <summary>写入本帧输入结果。</summary>
        /// <returns>true：设置，false：添加</returns>
        public bool SetInput(T inputType, int id, InputStateType inputState)
        {
            RefreshInputFrameCache();
            var key = new CommonInputData<T>(id, inputType, inputState);
            bool set = _inputDatas.ContainsKey(key);
            _inputDatas[key] = true;
            _inputIds.Add(id);
            return set;
        }

        public void ForEach(Action<object, int> callback)
        {
            if (callback == null) return;
            foreach (var item in _inputDatas)
            {
                callback(item.Key.inputType, item.Key.id);
            }
        }

        public void ForEach(Action<object, int, InputStateType> callback)
        {
            if (callback == null) return;
            foreach (var item in _inputDatas)
            {
                callback(item.Key.inputType, item.Key.id, item.Key.inputState);
            }
        }

        public void ForEach(Action<T, int> callback)
        {
            if (callback == null) return;
            foreach (var item in _inputDatas)
            {
                callback(item.Key.inputType, item.Key.id);
            }
        }

        public void ForEach(Action<T, int, InputStateType> callback)
        {
            if (callback == null) return;
            foreach (var item in _inputDatas)
            {
                callback(item.Key.inputType, item.Key.id, item.Key.inputState);
            }
        }

        public void Clear()
        {
            RefreshInputFrameCache();
        }

        /// <summary>刷新帧缓存，换帧后缓存自动失效。</summary>
        protected void RefreshInputFrameCache()
        {
            int f = Time.frameCount;
            if (_inputCacheFrame != f)
            {
                _inputDatas.Clear();
                _inputIds.Clear();
                _inputCacheFrame = f;
            }
        }

        #region 显示实现
        bool ICommonInput.GetInput<T1>(T1 inputType)
        {
            if (inputType is T t)
            {
                return GetInput(t);
            }
            return false;
        }

        bool ICommonInput.GetInput<T1>(T1 inputType, int id)
        {
            if (inputType is T t)
            {
                return GetInput(t, id);
            }
            return false;
        }

        bool ICommonInput.SetInput<T1>(T1 inputType, int id)
        {
            if (inputType is T t)
            {
                return SetInput(t, id);
            }
            return false;
        }

        bool ICommonInput.GetInput<T1>(T1 inputType, InputStateType inputState)
        {
            if (inputType is T t)
            {
                return GetInput(t, inputState);
            }
            return false;
        }

        bool ICommonInput.GetInput<T1>(T1 inputType, int id, InputStateType inputState)
        {
            if (inputType is T t)
            {
                return GetInput(t, id, inputState);
            }
            return false;
        }

        bool ICommonInput.SetInput<T1>(T1 inputType, int id, InputStateType inputState)
        {
            if (inputType is T t)
            {
                return SetInput(t, id, inputState);
            }
            return false;
        }

        void ICommonInput.ForEach<T1>(Action<T1, int> callback)
        {
            if (typeof(T1) == typeof(T))
            {
                if (callback == null) return;
                foreach (var item in _inputDatas)
                {
                    if (item.Key.inputType is T1 t)
                    {
                        callback(t, item.Key.id);
                    }
                }
            }
        }

        void ICommonInput.ForEach<T1>(Action<T1, int, InputStateType> callback)
        {
            if (typeof(T1) == typeof(T))
            {
                if (callback == null) return;
                foreach (var item in _inputDatas)
                {
                    if (item.Key.inputType is T1 t)
                    {
                        callback(t, item.Key.id, item.Key.inputState);
                    }
                }
            }
        }
        #endregion
    }
}
