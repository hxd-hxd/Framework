using System;
using Framework.Table;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 任意 <see cref="TableAssetBase"/> 的编辑模型。
    /// 显示范围用最大行键、最大列键。结构操作走运行时通用库。
    /// </summary>
    public class TableAssetTableModel : ITableModel, ISerializedCellSource
    {
        readonly TableAssetBase _table;
        readonly bool _materializesPrefix;
        SerializedObject _serializedObject;

        public TableAssetTableModel(TableAssetBase table, SerializedObject serializedObject, bool materializesPrefix)
        {
            _table = table;
            _serializedObject = serializedObject;
            _materializesPrefix = materializesPrefix;
        }

        public static TableAssetTableModel Create(TableAssetBase table, SerializedObject serializedObject)
        {
            if (TableCellPropertyLocator.DatasIsArray(serializedObject))
                return new TableAssetTableModel(table, serializedObject, true);
            return new SparseTableAssetTableModel(table, serializedObject);
        }

        public TableAssetBase Table => _table;

        public int RowCount => _table != null ? _table.maxRow : 0;

        public int ColumnCount => _table != null ? _table.maxColumn : 0;

        public bool CreateCellMaterializesPrefix => _materializesPrefix;

        public virtual bool CanInsertRow => true;
        public virtual bool CanDeleteRow => true;
        public virtual bool CanMoveRow => true;
        public virtual bool CanDuplicateRow => true;
        public virtual bool CanInsertColumn => true;
        public virtual bool CanDeleteColumn => true;
        public virtual bool CanMoveColumn => true;
        public virtual bool CanCreateCell => true;
        public virtual bool CanClearCell => true;
        public virtual bool CanDeleteCell => true;

        public void Bind(SerializedObject serializedObject)
        {
            _serializedObject = serializedObject;
        }

        public bool HasCell(int row, int column)
        {
            return _table != null && _table.HasCell(TableEditorIndex.ToKey(row), TableEditorIndex.ToKey(column));
        }

        public SerializedProperty GetCell(int row, int column)
        {
            return TableCellPropertyLocator.FindCell(_serializedObject, TableEditorIndex.ToKey(row), TableEditorIndex.ToKey(column));
        }

        public void InsertRow(int index) => Edit(() => TableStructureOps.InsertRow(_table, TableEditorIndex.ToKey(index)));

        public void DeleteRow(int row) => Edit(() => _table.RemoveRow(TableEditorIndex.ToKey(row)));

        public void MoveRow(int from, int to) => Edit(() => TableStructureOps.MoveRow(_table, TableEditorIndex.ToKey(from), TableEditorIndex.ToKey(to)));

        public void DuplicateRow(int row) => Edit(() => TableStructureOps.DuplicateRow(_table, TableEditorIndex.ToKey(row)));

        public void InsertColumn(int index) => Edit(() => TableStructureOps.InsertColumn(_table, TableEditorIndex.ToKey(index)));

        public void DeleteColumn(int column) => Edit(() => _table.RemoveColumn(TableEditorIndex.ToKey(column)));

        public void MoveColumn(int from, int to) => Edit(() => TableStructureOps.MoveColumn(_table, TableEditorIndex.ToKey(from), TableEditorIndex.ToKey(to)));

        public void CreateCell(int row, int column) => Edit(() => TableStructureOps.CreateCell(_table, TableEditorIndex.ToKey(row), columnKey: TableEditorIndex.ToKey(column)));

        public void ClearCell(int row, int column) => Edit(() => _table.RemoveCellData(TableEditorIndex.ToKey(row), TableEditorIndex.ToKey(column)));

        public void DeleteCell(int row, int column) => Edit(() => _table.RemoveCell(TableEditorIndex.ToKey(row), TableEditorIndex.ToKey(column)));

        void Edit(Action mutate)
        {
            if (_table == null || mutate == null)
                return;
            Undo.RecordObject(_table, "编辑表格");
            mutate();
            EditorUtility.SetDirty(_table);
            if (_serializedObject != null)
                _serializedObject.Update();
        }
    }

    /// <summary>序列化数据不是数组时，创建格子不补前缀。</summary>
    public sealed class SparseTableAssetTableModel : TableAssetTableModel, ISparseTableModel
    {
        public SparseTableAssetTableModel(TableAssetBase table, SerializedObject serializedObject)
            : base(table, serializedObject, false)
        {
        }
    }
}
