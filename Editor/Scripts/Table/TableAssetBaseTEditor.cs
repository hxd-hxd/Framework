using Framework.Table;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>泛型表格资产的检视面板。具体存储和格子类型由资产自己决定。</summary>
    [CustomEditor(typeof(TableAssetBase<>), true)]
    public class TableAssetBaseTEditor :
        //UnityEditor.Editor
        TableAssetBaseEditor
    {
        TableAssetEditorView _view;

        void OnEnable()
        {
            _view = new TableAssetEditorView();
        }

        public override bool RequiresConstantRepaint()
        {
            if (TableAssetEditorWindow.IsEditing(target))
                return false;
            return _view != null && (_view.PointerOverHeaders || _view.PointerOverResize);
        }

        public override void OnInspectorGUI()
        {
            //base.OnInspectorGUI();
            OnSettingsAsset();

            TableAssetBase table = target as TableAssetBase;
            bool editingInWindow = TableAssetEditorWindow.IsEditing(target);
            if (!editingInWindow)
            {
                EditorWindow hovered = EditorWindow.mouseOverWindow;
                if (hovered != null && !(hovered is TableAssetEditorWindowBase))
                    hovered.wantsMouseMove = true;
            }

            UnityEngine.EventType eventType = UnityEngine.Event.current.type;
            if (eventType == UnityEngine.EventType.MouseMove
                && !editingInWindow
                && _view != null
                && !_view.NeedsMouseMove(UnityEngine.Event.current.mousePosition))
                return;

            bool touchSerialized = eventType != UnityEngine.EventType.MouseMove && eventType != UnityEngine.EventType.ScrollWheel;
            if (touchSerialized)
                serializedObject.Update();

            DrawScript();
            if (editingInWindow)
            {
                EditorGUILayout.HelpBox("正在独立窗口中编辑此表。关闭窗口后可以回到这里继续编辑。", MessageType.Info);
                if (GUILayout.Button("聚焦窗口"))
                    TableAssetEditorWindow.FocusOpen(table);
                serializedObject.ApplyModifiedProperties();
                return;
            }

            if (GUILayout.Button("在独立窗口中编辑"))
            {
                if (serializedObject.hasModifiedProperties)
                    serializedObject.ApplyModifiedProperties();
                TableAssetEditorWindow.Open(table);
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.Space(4f);
            DrawFields(table);
            if (serializedObject.ApplyModifiedProperties())
                _view.NotifyContentChanged();
        }

        void DrawScript()
        {
            SerializedProperty script = serializedObject.FindProperty("m_Script");
            if (script == null)
                return;
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.PropertyField(script);
        }

        void DrawFields(TableAssetBase table)
        {
            bool drewTable = false;
            SerializedProperty iterator = serializedObject.GetIterator();
            bool enterChildren = true;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (iterator.propertyPath == "m_Script")
                    continue;
                if (iterator.name == TableCellPropertyLocator.DatasPropertyName)
                {
                    EditorGUILayout.Space(4f);
                    _view.Draw(table, serializedObject, EditorGUIUtility.currentViewWidth, false, Repaint);
                    drewTable = true;
                    continue;
                }

                EditorGUILayout.PropertyField(iterator.Copy(), true);
            }

            if (!drewTable)
            {
                EditorGUILayout.HelpBox("找不到 " + TableCellPropertyLocator.DatasPropertyName + "。", MessageType.Warning);
                _view.Draw(table, serializedObject, EditorGUIUtility.currentViewWidth, false, Repaint);
            }
        }
    }
}
