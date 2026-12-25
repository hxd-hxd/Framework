using Framework.Table;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>泛型表格资产的检视面板。具体存储和格子类型由资产自己决定。</summary>
    [CustomEditor(typeof(TableAssetBase<>), true)]
    public class TableAssetBaseTEditor : TableAssetTableInspector
    {
        TableAssetEditorView _view;

        void OnEnable()
        {
            _view = new TableAssetEditorView();
        }

        protected override bool IsEditingInWindow
        {
            get { return TableAssetEditorWindow.IsEditing(target); }
        }

        protected override bool PointerOverHeaders
        {
            get { return _view != null && _view.PointerOverHeaders; }
        }

        protected override bool PointerOverResize
        {
            get { return _view != null && _view.PointerOverResize; }
        }

        protected override bool NeedsMouseMove(Vector2 mouse)
        {
            return _view != null && _view.NeedsMouseMove(mouse);
        }

        protected override void NotifyContentChanged()
        {
            if (_view != null)
                _view.NotifyContentChanged();
        }

        protected override void FocusEditorWindow(TableAssetBase table)
        {
            TableAssetEditorWindow.FocusOpen(table);
        }

        protected override void OpenEditorWindow(TableAssetBase table)
        {
            TableAssetEditorWindow.Open(table);
        }

        protected override void DrawTableContent(TableAssetBase table, float viewWidth)
        {
            if (_view != null)
                _view.Draw(table, serializedObject, viewWidth, false, Repaint);
        }
    }
}
