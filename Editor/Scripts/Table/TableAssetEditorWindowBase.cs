using System;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 按资产实例打开独立编辑窗口。同一资产再次打开时聚焦已有窗口。
    /// 默认每张表一扇独立浮窗；打开标签归类后，新窗口会加成已有表格窗口的标签。
    /// 子类默认获得此行为；需要自己的窗口时可重写打开、查找和绘制。
    /// 专用窗口应标记 <see cref="DedicatedTableEditorWindowAttribute"/>，通用窗口不会打开已被认领的表。
    /// </summary>
    public abstract class TableAssetEditorWindowBase : EditorWindow
    {
        [SerializeField] UnityEngine.Object _asset;
        [SerializeField] bool _hasAppliedDefaultSize;
        [SerializeField] bool _openedAsTab;

        SerializedObject _serializedObject;
        readonly TableSerializedUpdateGate _serializedUpdate = new TableSerializedUpdateGate();

        /// <summary>本窗口绑定的资产。空窗口为 null。</summary>
        protected UnityEngine.Object WindowAsset => _asset;

        /// <summary>当前资产的序列化对象。未绑定资产时为 null。</summary>
        protected SerializedObject WindowSerializedObject => _serializedObject;

        protected virtual Vector2 MinWindowSize => new Vector2(760f, 480f);

        protected virtual Vector2 DefaultWindowSize => new Vector2(1000f, 640f);

        protected virtual string EmptyWindowTitle => "表格";

        protected virtual string AssetFieldLabel => "表格";

        protected virtual Type AssetFieldType => typeof(UnityEngine.Object);

        protected virtual string EmptyHelpText => "在 Project 中双击表格资产打开本窗口。";

        /// <summary>该窗口是否编辑指定资产。空资产返回 false。</summary>
        public static bool IsEditingInWindow<TWindow>(UnityEngine.Object asset)
            where TWindow : TableAssetEditorWindowBase
        {
            return FindBoundWindow<TWindow>(asset) != null;
        }

        /// <summary>查找已绑定该资产的窗口。包含 TWindow 的子类窗口。</summary>
        public static TWindow FindBoundWindow<TWindow>(UnityEngine.Object asset)
            where TWindow : TableAssetEditorWindowBase
        {
            if (asset == null)
                return null;

            TWindow[] windows = Resources.FindObjectsOfTypeAll<TWindow>();
            for (int i = 0; i < windows.Length; i++)
            {
                TWindow window = windows[i];
                if (window != null && window._asset == asset)
                    return window;
            }

            return null;
        }

        /// <summary>查找未绑定资产的空窗口。</summary>
        public static TWindow FindEmptyWindow<TWindow>()
            where TWindow : TableAssetEditorWindowBase
        {
            TWindow[] windows = Resources.FindObjectsOfTypeAll<TWindow>();
            for (int i = 0; i < windows.Length; i++)
            {
                TWindow window = windows[i];
                if (window != null && window._asset == null)
                    return window;
            }

            return null;
        }

        /// <summary>已有窗口则聚焦，否则新建。asset 为空时打开或聚焦空窗口。</summary>
        public static TWindow FocusOpenWindow<TWindow>(UnityEngine.Object asset)
            where TWindow : TableAssetEditorWindowBase
        {
            TWindow existing = asset != null
                ? FindBoundWindow<TWindow>(asset)
                : FindEmptyWindow<TWindow>();
            if (existing != null)
            {
                existing.Focus();
                return existing;
            }

            return OpenWindow<TWindow>(asset);
        }

        /// <summary>已有窗口则显示并聚焦，否则新建并绑定资产。</summary>
        public static TWindow OpenWindow<TWindow>(UnityEngine.Object asset)
            where TWindow : TableAssetEditorWindowBase
        {
            TWindow existing = asset != null
                ? FindBoundWindow<TWindow>(asset)
                : FindEmptyWindow<TWindow>();
            if (existing != null)
            {
                existing.Show();
                existing.Focus();
                return existing;
            }

            if (TableAssetEditorWindowOpenSettings.OpenAsTabs)
                return OpenWindowAsTab<TWindow>(asset);

            return OpenWindowFloating<TWindow>(asset);
        }

        /// <summary>独立浮窗方案。每张表各自打开一扇窗口。</summary>
        static TWindow OpenWindowFloating<TWindow>(UnityEngine.Object asset)
            where TWindow : TableAssetEditorWindowBase
        {
            TWindow window = CreateInstance<TWindow>();
            window.minSize = window.MinWindowSize;
            window.BindAsset(asset);
            window.Show();
            window.Focus();
            return window;
        }

        /// <summary>标签归类方案。已有表格窗口时，新窗口加成同一组标签。</summary>
        static TWindow OpenWindowAsTab<TWindow>(UnityEngine.Object asset)
            where TWindow : TableAssetEditorWindowBase
        {
            TableAssetEditorWindowBase host = TableAssetEditorWindowOpenSettings.FindTabHostWindow();
            if (host == null)
                return OpenWindowFloating<TWindow>(asset);

            TWindow window = CreateInstance<TWindow>();
            window.minSize = window.MinWindowSize;
            window.BindAsset(asset);
            if (TableAssetEditorWindowOpenSettings.TryDockAsTab(host, window))
            {
                window._openedAsTab = true;
                window.Focus();
                return window;
            }

            DestroyImmediate(window);

            Type[] dockNextTo = TableAssetEditorWindowOpenSettings.CollectOpenTableWindowTypes();
            if (dockNextTo.Length == 0)
                return OpenWindowFloating<TWindow>(asset);

            window = CreateWindow<TWindow>(dockNextTo);
            window.minSize = window.MinWindowSize;
            window.BindAsset(asset);
            window._openedAsTab = true;
            window.Focus();
            return window;
        }

        /// <summary>子类可拒绝不能在本窗口编辑的资产。</summary>
        protected virtual bool CanBindAsset(UnityEngine.Object asset)
        {
            return asset != null;
        }

        protected virtual string GetWindowTitle()
        {
            return _asset != null ? EmptyWindowTitle + " - " + _asset.name : EmptyWindowTitle;
        }

        /// <summary>资产绑定或域重载恢复后调用。子类在这里准备自己的视图。</summary>
        protected virtual void OnAssetBound()
        {
        }

        /// <summary>撤销或重做后调用。序列化对象已经 Update。</summary>
        protected virtual void OnUndoRedoAsset()
        {
        }

        /// <summary>绘制已绑定资产的内容。此时序列化对象已经 Update。</summary>
        protected abstract void DrawAssetContent();

        /// <summary>把本帧改过的字段写回资产。返回是否有改动。</summary>
        protected bool ApplyWindowProperties()
        {
            bool changed = _serializedObject != null && _serializedObject.ApplyModifiedProperties();
            _serializedUpdate.NoteApplied(changed);
            TableSerializedLookupCache.Invalidate();
            return changed;
        }

        protected virtual void OnEnable()
        {
            wantsMouseMove = true;
            minSize = MinWindowSize;
            RestoreBinding();
            Undo.undoRedoPerformed += HandleUndoRedo;
            UpdateTitle();
            if (!_hasAppliedDefaultSize)
            {
                _hasAppliedDefaultSize = true;
                EditorApplication.delayCall += ApplyDefaultSize;
            }
        }

        protected virtual void OnDisable()
        {
            Undo.undoRedoPerformed -= HandleUndoRedo;
            EditorApplication.delayCall += InternalEditorUtility.RepaintAllViews;
        }

        protected virtual void OnGUI()
        {
            wantsMouseMove = true;
            EditorGUILayout.Space(6f);
            DrawAssetField();
            TableAssetEditorWindowOpenSettings.DrawToggle();

            if (_asset == null || !CanBindAsset(_asset))
            {
                _serializedObject = null;
                _serializedUpdate.Invalidate();
                EditorGUILayout.HelpBox(EmptyHelpText, MessageType.Info);
                return;
            }

            if (_serializedObject == null || _serializedObject.targetObject != _asset)
            {
                _serializedObject = new SerializedObject(_asset);
                _serializedUpdate.Invalidate();
            }

            UnityEngine.EventType eventType = UnityEngine.Event.current.type;
            if (eventType != UnityEngine.EventType.MouseMove && eventType != UnityEngine.EventType.ScrollWheel)
                _serializedUpdate.UpdateIfNeeded(_serializedObject);

            DrawAssetContent();
        }

        void RestoreBinding()
        {
            if (_asset != null && !CanBindAsset(_asset))
                _asset = null;
            _serializedObject = _asset != null ? new SerializedObject(_asset) : null;
            _serializedUpdate.Invalidate();
            OnAssetBound();
        }

        void BindAsset(UnityEngine.Object asset)
        {
            UnityEngine.Object next = asset != null && CanBindAsset(asset) ? asset : null;
            if (next == _asset && (next == null || _serializedObject != null))
            {
                UpdateTitle();
                return;
            }

            if (_serializedObject != null && _serializedObject.targetObject != null)
                _serializedObject.ApplyModifiedProperties();

            _asset = next;
            _serializedObject = next != null ? new SerializedObject(next) : null;
            _serializedUpdate.Invalidate();
            OnAssetBound();
            UpdateTitle();
            Repaint();
        }

        void DrawAssetField()
        {
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField(AssetFieldLabel, _asset, AssetFieldType, false);
        }

        void HandleUndoRedo()
        {
            TableSerializedLookupCache.NotifyAssetWritten();
            _serializedUpdate.Invalidate();
            if (_serializedObject != null)
            {
                _serializedObject.Update();
                TableSerializedLookupCache.Invalidate();
            }
            OnUndoRedoAsset();
            Repaint();
        }

        void UpdateTitle()
        {
            titleContent = new GUIContent(GetWindowTitle());
        }

        void ApplyDefaultSize()
        {
            if (this == null || _openedAsTab)
                return;
            Rect pos = position;
            pos.width = Mathf.Max(pos.width, DefaultWindowSize.x);
            pos.height = Mathf.Max(pos.height, DefaultWindowSize.y);
            position = pos;
        }
    }
}
