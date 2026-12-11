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
        }

        protected virtual void Start()
        {
            
        }

    }
}
