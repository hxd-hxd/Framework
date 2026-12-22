using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>复制、粘贴默认表的一格。写入 Unity 剪贴板，便于和检视面板互通。</summary>
    public sealed class TableAssetClipboard : ITableClipboard, ITableCellTransfer
    {
        static PropertySnapshot _snapshot;
        static string _buffer;

        readonly TableAssetTableModel _model;

        public TableAssetClipboard(TableAssetTableModel model)
        {
            _model = model;
        }

        public bool CanCopy(int row, int column)
        {
            return Cell(row, column) != null;
        }

        public void Copy(int row, int column)
        {
            SerializedProperty cell = Cell(row, column);
            if (cell == null)
                return;
            _snapshot = PropertySnapshot.Capture(cell);
            UnityPropertyClipboard.Copy(cell.Copy());
            _buffer = EditorGUIUtility.systemCopyBuffer;
        }

        public bool CanPaste(int row, int column, out string undoName)
        {
            undoName = "粘贴格子";
            SerializedProperty cell = Cell(row, column);
            if (cell == null)
                return false;
            if (Untouched && _snapshot != null && _snapshot.CanApplyTo(cell))
                return true;
            return UnityPropertyClipboard.CanPaste(cell) || UnityPropertyClipboard.HasGenericProperty();
        }

        public void Paste(int row, int column)
        {
            SerializedProperty cell = Cell(row, column);
            if (cell == null)
                return;
            if (Untouched && _snapshot != null && _snapshot.CanApplyTo(cell))
            {
                _snapshot.ApplyTo(cell);
                return;
            }

            if (!UnityPropertyClipboard.Paste(cell))
                UnityPropertyClipboard.PasteGeneric(cell);
        }

        public bool CanTransfer(int row, int column)
        {
            return Cell(row, column) != null;
        }

        public object Capture(int row, int column)
        {
            SerializedProperty cell = Cell(row, column);
            if (cell == null)
                return null;
            return PropertySnapshot.Capture(cell);
        }

        public void Apply(int row, int column, object snapshot)
        {
            PropertySnapshot captured = snapshot as PropertySnapshot;
            SerializedProperty cell = Cell(row, column);
            if (captured == null || cell == null)
                return;
            captured.ApplyTo(cell);
        }

        SerializedProperty Cell(int row, int column)
        {
            if (_model == null || !_model.HasCell(row, column))
                return null;
            return _model.GetCell(row, column);
        }

        static bool Untouched => _buffer != null && EditorGUIUtility.systemCopyBuffer == _buffer;
    }
}
