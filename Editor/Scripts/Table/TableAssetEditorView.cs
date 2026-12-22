using System;
using Framework.Table;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>默认表格界面。检视面板和独立窗口共用，不区分具体存储。</summary>
    public sealed class TableAssetEditorView
    {
        readonly TableView _table = new TableView();
        readonly TableSettingsBinding _settings = new TableSettingsBinding();
        TableAssetTableModel _model;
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

            int id = table.GetInstanceID();
            if (_model == null || _model.Table != table || id != _targetId)
            {
                _targetId = id;
                _model = TableAssetTableModel.Create(table, serializedObject);
                TableAssetClipboard clipboard = new TableAssetClipboard(_model);
                _table.Model = _model;
                _table.Cell = new TableAssetCellView(_model);
                _table.Clipboard = clipboard;
                _table.Transfer = clipboard;
                _table.Detail = new TableAssetDetailView(_model);
                _table.ClearSelection();
            }

            _model.Bind(serializedObject);
            _table.Repaint = repaint;
            _table.Session.SerializedObject = serializedObject;
            _table.Session.Repaint = repaint;
            _settings.Load(table, _table, _table.Metrics, _table.Detail, _table.Cell, _model.RowCount, _model.ColumnCount);

            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            try
            {
                _table.Draw(viewWidth, expand);
            }
            finally
            {
                EditorGUI.indentLevel = indent;
            }

            _settings.Save(table, _table, _table.Metrics, _table.Detail, _table.Cell, _model.RowCount, _model.ColumnCount);
        }
    }
}
