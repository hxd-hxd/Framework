using System;
using System.Collections;
using System.Collections.Generic;
using Google.Protobuf.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace Framework
{
    /// <summary>键盘监听器</summary>
    [Serializable]
    public class KeyboardListener : MonoBehaviour
    {
        public List<KeyCode> _keys;

        /// <summary>按下事件</summary>
        public UnityEvent<KeyCode> onDownEvent;
        /// <summary>抬起事件</summary>
        public UnityEvent<KeyCode> onUpEvent;
        /// <summary>按住事件</summary>
        public UnityEvent<KeyCode> onPressEvent;

        void Update()
        {
            foreach (var item in _keys)
            {
                UpdateInput(item);
            }
        }

        void UpdateInput(KeyCode key)
        {
            if (Input.GetKeyDown(key))
            {
                onDownEvent?.Invoke(key);
            }
            if (Input.GetKeyUp(key))
            {
                onUpEvent?.Invoke(key);
            }
            if (Input.GetKey(key))
            {
                onPressEvent?.Invoke(key);
            }
        }
    }
}
