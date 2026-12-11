using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Framework.UI;

namespace Framework
{
    /// <summary>UI 事件侦听器</summary>
    public class UIEventListener : MonoBehaviour
    {
        public UIBase _ui;

        public UnityEvent<UIBase> onTopmostEvent;
        public UnityEvent<UIBase> onCoveredEvent;
        public UnityEvent<UIBase> onEnableEvent;
        public UnityEvent<UIBase> onRefreshEvent;

        protected virtual void Awake()
        {
            if (!_ui)
                TryGetComponent(out _ui);

            if (_ui && UIBase.Resolve(_ui) is UIBase resolved)
                _ui = resolved;

            if (Application.isPlaying)
            {
                EventUIOnTopmost.AddListener(UIOnTopmost);
                EventUIOnCovered.AddListener(UIOnCovered);
                EventUIOnEnable.AddListener(UIOnEnable);
                EventUIOnRefresh.AddListener(UIOnRefresh);
            }
        }

        protected virtual void Start()
        {
            
        }

        private void OnDestroy()
        {
            EventUIOnTopmost.RemoveListener(UIOnTopmost);
            EventUIOnCovered.RemoveListener(UIOnCovered);
            EventUIOnEnable.RemoveListener(UIOnEnable);
            EventUIOnRefresh.RemoveListener(UIOnRefresh);
        }

        protected virtual void UIOnTopmost(EventUIOnTopmost msg)
        {
            if (msg != null)
            {
                if(Equals(msg.ui, _ui))
                {
                    onTopmostEvent?.Invoke(_ui);
                }
            }
        }

        protected virtual void UIOnCovered(EventUIOnCovered msg)
        {
            if (msg != null)
            {
                if(Equals(msg.ui, _ui))
                {
                    onCoveredEvent?.Invoke(_ui);
                }
            }
        }

        protected virtual void UIOnEnable(EventUIOnEnable msg)
        {
            if (msg != null)
            {
                if(Equals(msg.ui, _ui))
                {
                    onEnableEvent?.Invoke(_ui);
                }
            }
        }

        protected virtual void UIOnRefresh(EventUIOnRefresh msg)
        {
            if (msg != null)
            {
                if(Equals(msg.ui, _ui))
                {
                    onRefreshEvent?.Invoke(_ui);
                }
            }
        }

    }
}
