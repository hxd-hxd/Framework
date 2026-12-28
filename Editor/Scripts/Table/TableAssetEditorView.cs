using System;
using Framework.Table;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 默认表格界面。检视面板和独立窗口共用，不区分具体存储。
    /// 按序列化顺序画资产字段，遇到表格数据换成表格。
    /// Ctrl+C 只复制焦点格。只选中 1 格时 Ctrl+V 粘贴焦点格，虚格也可以粘贴。多选时 Ctrl+V 把这一份剪贴板写到全部选中格。
    /// 在属性上右键可直接复制、粘贴该属性，格子和详情都适用。
    /// 复制写入 Unity 剪贴板，可以和检视面板自带的复制、粘贴互相使用。详情栏字段有焦点时，Ctrl+C、Ctrl+V 交给 Unity 处理。
    /// </summary>
    public sealed class TableAssetEditorView
    {
        readonly TableView _table = new TableView();
        readonly TableSettingsBinding _settings = new TableSettingsBinding();
        TableAssetTableModel _model;
        TableDisplayModel _display;
        int _targetId;

        public bool PointerOverHeaders => _table.PointerOverHeaders;

        public bool PointerOverResize => _table.PointerOverResize;

        public bool NeedsMouseMove(Vector2 mouse) => _table.NeedsMouseMove(mouse);

        public void NotifyContentChanged() => _table.NotifyContentChanged();

        public void ClearSelection() => _table.ClearSelection();

        public void Draw(TableAssetBase table, SerializedObject serializedObject, float viewWidth, bool expand, Action repaint)
        {
            if (table == null || serializedObject == null)
                return;

            EnsureModel(table, serializedObject);
            _model.Bind(serializedObject);
            _table.Repaint = repaint;
            _table.Session.SerializedObject = serializedObject;
            _table.Session.Repaint = repaint;
            int rowCount = _model.RowCount;
            int columnCount = _model.ColumnCount;
            _settings.Load(table, _table, _table.Metrics, _table.Detail, _table.Cell, rowCount, columnCount);

            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            try
            {
                DrawSerializedFields(serializedObject, viewWidth, expand);
            }
            finally
            {
                EditorGUI.indentLevel = indent;
            }

            _settings.Save(table, _table, _table.Metrics, _table.Detail, _table.Cell, _model.RowCount, _model.ColumnCount);
        }

        void EnsureModel(TableAssetBase table, SerializedObject serializedObject)
        {
            int id = table.GetInstanceID();
            if (_model != null && _model.Table == table && id == _targetId)
                return;

            _targetId = id;
            _model = TableAssetTableModel.Create(table, serializedObject);
            _display = new TableDisplayModel(_model);
            SerializedTableClipboard clipboard = new SerializedTableClipboard(_display, _table.Selection);
            _table.Model = _display;
            _table.Cell = new TableAssetCellView(_display, clipboard);
            _table.Clipboard = clipboard;
            _table.Transfer = clipboard;
            _table.Detail = new TableAssetDetailView(_display, clipboard);
            _table.ClearSelection();
        }

        void DrawSerializedFields(SerializedObject serializedObject, float viewWidth, bool expand)
        {
            bool drewTable = false;
            SerializedProperty iterator = serializedObject.GetIterator();
            bool enterChildren = true;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (iterator.propertyPath == "m_Script")
                    continue;
                if (iterator.name == "_settingsAsset")
                    continue;
                if (iterator.name == TableCellPropertyLocator.DatasPropertyName)
                {
                    EditorGUILayout.Space(4f);
                    DrawTable(viewWidth, expand);
                    drewTable = true;
                    continue;
                }

                EditorGUILayout.PropertyField(iterator.Copy(), true);
            }

            if (!drewTable)
            {
                EditorGUILayout.HelpBox("找不到 " + TableCellPropertyLocator.DatasPropertyName + "。", MessageType.Warning);
                DrawTable(viewWidth, expand);
            }
        }

        void DrawTable(float viewWidth, bool expand)
        {
            _table.Draw(viewWidth, expand);
        }
    }
}
