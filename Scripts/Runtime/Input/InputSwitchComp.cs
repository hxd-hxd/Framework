using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Framework.InputTool
{
    /// <summary>输入开关组件</summary>
    public class InputSwitchComp : MonoBehaviour, IInputSwitch
    {
        [Header("是否启用输入")]
        [SerializeField]
        private bool _isEnableInput = true;

        /// <summary>开关变化时的事件</summary>
        public UnityEvent<bool> onChangeEvent;

        public bool isEnableInput
        {
            get => _isEnableInput;
            set
            {
                bool old = _isEnableInput;
                _isEnableInput = value;
                if (value != old)
                {
                    //Debug.Log($"{name} 调整开关状态 {value}");
                    onChangeEvent?.Invoke(value);
                }
            }
        }

        public void OnAddInputTop()
        {
            InputScheduler.Instance.AddInputTop(this);
        }

        public void OnRemoveInputTop()
        {
            InputScheduler.Instance.RemoveInputTop(this);
        }
    }
}
