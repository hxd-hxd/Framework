using System;
using System.Collections;
using System.Collections.Generic;
using Framework.InputTool;
using UnityEngine;

namespace Framework
{
    /// <summary>UI 输入开关控制器</summary>
    public class UIInputSwitchControler : MonoBehaviour
    {
        [Header("UI 置顶加入调度器，覆盖移除调度器")]
        public InputSwitchComp _inputSwitch;
        public UIBase _ui;

        protected virtual void Awake()
        {
            if (!_inputSwitch)
            {
                TryGetComponent(out _inputSwitch);
            }

            if (_inputSwitch && _ui)
            {
                _inputSwitch.isEnableInput = _ui.isEnable;
            }

            if (Application.isPlaying)
            {
                EventUIOnTopmost.AddListener(OnSwitchEnable);
                EventUIOnCovered.AddListener(OnSwitchDisable);
            }
        }

        protected virtual void Start()
        {
            
        }

        private void OnDestroy()
        {
            EventUIOnTopmost.RemoveListener(OnSwitchEnable);
            EventUIOnCovered.RemoveListener(OnSwitchDisable);
        }

        protected virtual void OnSwitchEnable(EventUIOnTopmost msg)
        {
            if (msg != null)
            {
                if(_inputSwitch && Equals(msg.ui, _ui))
                {
                    InputScheduler.Instance.AddInputTop(_inputSwitch);
                }
            }
        }

        protected virtual void OnSwitchDisable(EventUIOnCovered msg)
        {
            if (msg != null)
            {
                if (_inputSwitch && Equals(msg.ui, _ui))
                {
                    InputScheduler.Instance.RemoveInputTop(_inputSwitch);
                }
            }
        }

    }
}
