using Framework.Table;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 表格资产检视面板的共用流程。
    /// 子类只提供窗口入口、占用判断和表格内容绘制。
    /// </summary>
    public abstract class TableAssetTableInspector : TableAssetBaseEditor
    {
        readonly TableSerializedUpdateGate _serializedUpdate = new TableSerializedUpdateGate();

        public override bool RequiresConstantRepaint()
        {
            if (IsEditingInWindow)
                return false;
            return PointerOverHeaders || PointerOverResize;
        }

        public override void OnInspectorGUI()
        {
            OnSettingsAsset();

            TableAssetBase table = target as TableAssetBase;
            bool editingInWindow = IsEditingInWindow;
            if (!editingInWindow)
            {
                EditorWindow hovered = EditorWindow.mouseOverWindow;
                if (hovered != null && !(hovered is TableAssetEditorWindowBase))
                    hovered.wantsMouseMove = true;
            }

            UnityEngine.EventType eventType = UnityEngine.Event.current.type;
            if (eventType == UnityEngine.EventType.MouseMove
                && !editingInWindow
                && !NeedsMouseMove(UnityEngine.Event.current.mousePosition))
                return;

            bool touchSerialized = eventType != UnityEngine.EventType.MouseMove && eventType != UnityEngine.EventType.ScrollWheel;
            if (touchSerialized)
                _serializedUpdate.UpdateIfNeeded(serializedObject);

            DrawScript();
            if (editingInWindow)
            {
                EditorGUILayout.HelpBox("正在独立窗口中编辑此表。关闭窗口后可以回到这里继续编辑。", MessageType.Info);
                DrawSizeLabel(table);
                if (GUILayout.Button("聚焦窗口"))
                    FocusEditorWindow(table);
                _serializedUpdate.NoteApplied(serializedObject.ApplyModifiedProperties());
                TableSerializedLookupCache.Invalidate();
                return;
            }

            if (GUILayout.Button("在独立窗口中编辑"))
            {
                if (serializedObject.hasModifiedProperties)
                    serializedObject.ApplyModifiedProperties();
                OpenEditorWindow(table);
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.Space(4f);
            DrawTableContent(table, EditorGUIUtility.currentViewWidth);
            bool applied = serializedObject.ApplyModifiedProperties();
            _serializedUpdate.NoteApplied(applied);
            if (applied)
                NotifyContentChanged();
            TableSerializedLookupCache.Invalidate();
        }

        protected abstract bool IsEditingInWindow { get; }

        protected abstract bool PointerOverHeaders { get; }

        protected abstract bool PointerOverResize { get; }

        protected abstract bool NeedsMouseMove(Vector2 mouse);

        protected abstract void NotifyContentChanged();

        protected abstract void FocusEditorWindow(TableAssetBase table);

        protected abstract void OpenEditorWindow(TableAssetBase table);

        protected abstract void DrawTableContent(TableAssetBase table, float viewWidth);

        void DrawScript()
        {
            SerializedProperty script = serializedObject.FindProperty("m_Script");
            if (script == null)
                return;
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.PropertyField(script);
        }

        static void DrawSizeLabel(TableAssetBase table)
        {
            int rowCount = table != null ? table.maxRow : 0;
            int columnCount = table != null ? table.maxColumn : 0;
            EditorGUILayout.LabelField(rowCount + " 行 × " + columnCount + " 列");
        }
    }
}
