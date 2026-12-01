using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Framework.InputTool
{
    /// <summary>输入开关 <see cref="GameObject"/> 控制器</summary>
    public class InputSwitchGOControler : MonoBehaviour
    {
        public InputSwitchComp _inputSwitch;

        public List<GameObject> _gos;

        [ExecuteInEditMode]
        private void Awake()
        {
            if (!_inputSwitch)
            {
                TryGetComponent(out _inputSwitch);
            }

            if (_inputSwitch)
            {
                _inputSwitch.onChangeEvent.AddListener(OnChange);
            }
        }

        private void OnChange(bool enable)
        {
            foreach (var item in _gos)
            {
                if (item)
                {
                    item.SetActive(enable);
                }
            }
        }
    }
}
