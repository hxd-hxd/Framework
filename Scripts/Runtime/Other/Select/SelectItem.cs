using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Framework
{
    /// <summary>选择项</summary>
    public class SelectItem : SelectItemBase
    {
        [SerializeField]
        private bool _isSelect;
        [SerializeField]
        private bool _canSelect = true;

        private Action<bool> _onSelectChanged;
        [Header("选中变化事件")]
        [SerializeField]
        private UnityEvent<bool> _onSelectChangedEvent;
        [Header("选中事件，会和选中变化事件同时触发")]
        [SerializeField]
        private UnityEvent _onSelectedEvent;
        [Header("取消选中事件，会和选中变化事件同时触发")]
        [SerializeField]
        private UnityEvent _onUnselectEvent;

        [Header("可选变化事件")]
        [SerializeField]
        private UnityEvent<bool> _onCanSelectChangedEvent;
        [Header("可选事件，会和可选中变化事件同时触发")]
        [SerializeField]
        private UnityEvent _onCanSelectedEvent;
        [Header("不可选事件，会和可选中变化事件同时触发")]
        [SerializeField]
        private UnityEvent _onCannotSelectEvent;

        [Header("执行事件")]
        [SerializeField]
        private UnityEvent _onExecuteEvent;

        private bool _isSelectWithoutNotify;
        private bool _isSelectWithoutNotifyInternal;

        public override bool isSelect
        {
            get => _isSelect;
            set
            {
                //if (_isSelect == value) return;
                _isSelect = value;
                RefreshSelect();
            }
        }
        public override bool canSelect
        {
            get => _canSelect;
            set
            {
                //if (_canSelect == value) return;
                _canSelect = value;
                RefreshCanSelect();
            }
        }
        public override Action<bool> onSelectChanged
        {
            get => _onSelectChanged;
            set => _onSelectChanged = value;
        }
        public override UnityEvent<bool> onSelectChangedUnityEvent
        {
            get => _onSelectChangedEvent;
            set => _onSelectChangedEvent = value;
        }
        public override UnityEvent<bool> onCanSelectChangedEvent
        {
            get => _onCanSelectChangedEvent;
            set => _onCanSelectChangedEvent = value;
        }
        public override UnityEvent onExecuteEvent
        {
            get => _onExecuteEvent;
            set => _onExecuteEvent = value;
        }

        protected virtual void OnEnable()
        {
            OnRefresh();
        }

        public override void Execute()
        {
            _onExecuteEvent?.Invoke();
        }

        public override void SetIsSelectWithoutNotify(bool value)
        {
            _isSelectWithoutNotify = true;
            isSelect = value;
            _isSelectWithoutNotify = false;
        }

        protected internal override void SetIsSelectWithoutNotifyInternal(bool value)
        {
            _isSelectWithoutNotifyInternal = true;
            isSelect = value;
            _isSelectWithoutNotifyInternal = false;
        }

        protected virtual void OnRefresh()
        {
            SetIsSelectWithoutNotifyInternal(isSelect);
            RefreshCanSelect();
        }

        protected virtual void RefreshSelect()
        {
            var value = _isSelect;
            if (!_isSelectWithoutNotify)
            {
                _onSelectChanged?.Invoke(value);
                _onSelectChangedEvent?.Invoke(value);
                if (value) _onSelectedEvent?.Invoke();
                if (!value) _onUnselectEvent?.Invoke();
            }
            if (!_isSelectWithoutNotifyInternal)
            {
                onSelectChangedInternal?.Invoke(this, value);
            }
        }

        protected virtual void RefreshCanSelect()
        {
            var value = _canSelect;
            onCanSelectChangedInternal?.Invoke(this, value);
            _onCanSelectChangedEvent?.Invoke(value);
            if (value) _onCanSelectedEvent?.Invoke();
            if (!value) _onCannotSelectEvent?.Invoke();
        }
    }
}
