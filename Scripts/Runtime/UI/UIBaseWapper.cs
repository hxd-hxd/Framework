using System.Collections.Generic;
using Framework.UI;
using UnityEngine;

namespace Framework
{
    /// <summary>把 <see cref="UIBase"/> 的行为转发到 <see cref="_target"/>。</summary>
    [DefaultExecutionOrder(-10)]
    public class UIBaseWapper : UIBase, IUI
    {
        [SerializeField]
        private UIBase _target;

        static readonly HashSet<UIBaseWapper> _sourceResolving = new HashSet<UIBaseWapper>();

        public UIBase target
        {
            get => _target;
            set
            {
                if (_target == value) return;
                _target = value;
            }
        }

        /// <summary>被包装的界面。目标仍是包装器时继续往下解析。</summary>
        public override UIBase source
        {
            get
            {
                if (!_sourceResolving.Add(this))
                    return this;

                try
                {
                    if (!TryGetTarget(out UIBase target))
                        return this;
                    return target.source;
                }
                finally
                {
                    _sourceResolving.Remove(this);
                }
            }
        }

        public override bool isEnable
        {
            get => TryGetTarget(out UIBase target) ? target.isEnable : base.isEnable;
            set
            {
                if (TryGetTarget(out UIBase target))
                    target.isEnable = value;
                else
                    base.isEnable = value;
            }
        }

        public override IUIGroup group
        {
            get => TryGetTarget(out UIBase target) ? target.group : base.group;
            set
            {
                if (TryGetTarget(out UIBase target))
                    target.group = value;
                else
                    base.group = value;
            }
        }

        public override int sortOrder
        {
            get => TryGetTarget(out UIBase target) ? target.sortOrder : base.sortOrder;
            set
            {
                if (TryGetTarget(out UIBase target))
                    target.sortOrder = value;
                else
                    base.sortOrder = value;
            }
        }

        public override bool topmostIgnore => TryGetTarget(out UIBase target) ? target.topmostIgnore : base.topmostIgnore;

        public override bool topmostInEnabled
        {
            get => TryGetTarget(out UIBase target) ? target.topmostInEnabled : base.topmostInEnabled;
            set
            {
                if (TryGetTarget(out UIBase target))
                    target.topmostInEnabled = value;
                else
                    base.topmostInEnabled = value;
            }
        }

        string IUI.name
        {
            get => TryGetTarget(out UIBase target) ? ((IUI)target).name : name;
            set
            {
                if (TryGetTarget(out UIBase target))
                    ((IUI)target).name = value;
                else
                    name = value;
            }
        }

        string IUIGroupItem.itemName
        {
            get => TryGetTarget(out UIBase target) ? ((IUIGroupItem)target).itemName : name;
            set
            {
                if (TryGetTarget(out UIBase target))
                    ((IUIGroupItem)target).itemName = value;
                else
                    name = value;
            }
        }

        [ExecuteInEditMode]
        protected override void Awake()
        {
            if (_target && _target != this)
                return;

            var list = TypePool.root.GetList<UIBase>();
            GetComponents(list);
            for (int i = 0; i < list.Count; i++)
            {
                UIBase candidate = list[i];
                if (candidate && candidate != this)
                {
                    _target = candidate;
                    TypePool.root.Return(list);
                    return;
                }
            }
            TypePool.root.Return(list);

            _target = null;
        }

        // 目标上的 Unity 消息会自己执行，这里不转发，避免重复调用。
        protected override void Start()
        {

        }

        protected override void OnEnable()
        {

        }

        protected override void OnDestroy()
        {

        }

        public override void Init()
        {
            if (TryGetTarget(out UIBase target))
                target.Init();
            else
                base.Init();
        }

        public override void Enable(bool isEnable)
        {
            if (TryGetTarget(out UIBase target))
                target.Enable(isEnable);
            else
                base.Enable(isEnable);
        }

        public override void Destroy()
        {
            if (TryGetTarget(out UIBase target))
                target.Destroy();
            else
                base.Destroy();
        }

        public override void OnEnabled(bool isEnable)
        {
            if (TryGetTarget(out UIBase target))
                target.OnEnabled(isEnable);
            else
                base.OnEnabled(isEnable);
        }

        public override void OnRefresh()
        {
            if (TryGetTarget(out UIBase target))
                target.OnRefresh();
            else
                base.OnRefresh();
        }

        public override void OnTopmost()
        {
            if (TryGetTarget(out UIBase target))
                target.OnTopmost();
            else
                base.OnTopmost();
        }

        public override void OnCovered()
        {
            if (TryGetTarget(out UIBase target))
                target.OnCovered();
            else
                base.OnCovered();
        }

        public override void OnNotCovered()
        {
            if (TryGetTarget(out UIBase target))
                target.OnNotCovered();
            else
                base.OnNotCovered();
        }

        public override bool Equals(object other)
        {
            if (other is UIBaseWapper uiRef)
            {
                return uiRef._target == _target;
            }
            else if (other is UIBase uiBase)
            {
                return uiBase == _target;
            }
            return base.Equals(other);
        }

        public override int GetHashCode()
        {
            if (TryGetTarget(out UIBase target))
                return target.GetHashCode();
            return base.GetHashCode();
        }

        bool TryGetTarget(out UIBase target)
        {
            target = _target;
            if (target && target != this)
                return true;

            target = null;
            return false;
        }
    }
}
