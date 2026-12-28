using System;
using System.Collections.Generic;
using Framework.Table;
using UnityEditor;

namespace Framework.Editor
{
    /// <summary>
    /// 任意 <see cref="TableAssetBase"/> 的编辑模型基类。
    /// 显示范围用最大行键、最大列键。插入、移动、复制和格子增删走运行时通用库。
    /// 删除行列由列表模型和字典模型各自实现。
    /// </summary>
    public abstract class TableAssetTableModel : ITableModel, ISerializedCellSource
    {
        readonly TableAssetBase _table;
        readonly HashSet<long> _occupied = new HashSet<long>();
        readonly List<int> _occupiedRows = new List<int>();
        readonly List<int> _occupiedColumns = new List<int>();
        SerializedObject _serializedObject;
        bool _occupiedReady;
        int _cachedRowCount;
        int _cachedColumnCount;
        bool _countsReady;

        protected TableAssetTableModel(TableAssetBase table, SerializedObject serializedObject)
        {
            _table = table;
            _serializedObject = serializedObject;
        }

        public static TableAssetTableModel Create(TableAssetBase table, SerializedObject serializedObject)
        {
            if (IsListTable(table))
                return new TableListAssetTableModel(table, serializedObject);
            return new TableDictAssetTableModel(table, serializedObject);
        }

        public TableAssetBase Table => _table;

        public int RowCount
        {
            get
            {
                EnsureCounts();
                return _cachedRowCount;
            }
        }

        public int ColumnCount
        {
            get
            {
                EnsureCounts();
                return _cachedColumnCount;
            }
        }

        public abstract bool CreateCellMaterializesPrefix { get; }

        public virtual bool CanInsertRow => true;
        public virtual bool CanDeleteRow => true;
        public virtual bool CanMoveRow => true;
        public virtual bool CanDuplicateRow => true;
        public virtual bool CanDuplicateColumn => true;
        public virtual bool CanInsertColumn => true;
        public virtual bool CanDeleteColumn => true;
        public virtual bool CanMoveColumn => true;
        public virtual bool CanCreateCell => true;
        public virtual bool CanClearCell => true;
        public virtual bool CanDeleteCell => true;

        public abstract void DeleteRow(int row);

        public abstract void DeleteColumn(int column);

        public virtual void Bind(SerializedObject serializedObject)
        {
            _serializedObject = serializedObject;
            _countsReady = false;
            _occupiedReady = false;
            TableSerializedLookupCache.Begin(serializedObject);
        }

        public bool HasCell(int row, int column)
        {
            if (_table == null)
                return false;
            if (_table.rowCount == 0)
                return false;

            EnsureOccupied();
            return _occupied.Contains(OccupiedKey(TableEditorIndex.ToKey(row), TableEditorIndex.ToKey(column)));
        }

        public SerializedProperty GetCell(int row, int column)
        {
            return TableCellPropertyLocator.FindCell(_serializedObject, TableEditorIndex.ToKey(row), TableEditorIndex.ToKey(column));
        }

        public void InsertRow(int index) => Edit(() => TableStructureOps.InsertRow(_table, TableEditorIndex.ToKey(index)));

        public void MoveRow(int from, int to) => Edit(() => TableStructureOps.MoveRow(_table, TableEditorIndex.ToKey(from), TableEditorIndex.ToKey(to)));

        public void DuplicateRow(int row) => Edit(() => TableStructureOps.DuplicateRow(_table, TableEditorIndex.ToKey(row)));

        public void DuplicateColumn(int column) => Edit(() => TableStructureOps.DuplicateColumn(_table, TableEditorIndex.ToKey(column)));

        public void InsertColumn(int index) => Edit(() => TableStructureOps.InsertColumn(_table, TableEditorIndex.ToKey(index)));

        public void MoveColumn(int from, int to) => Edit(() => TableStructureOps.MoveColumn(_table, TableEditorIndex.ToKey(from), TableEditorIndex.ToKey(to)));

        public void CreateCell(int row, int column) => Edit(() => TableStructureOps.CreateCell(_table, TableEditorIndex.ToKey(row), columnKey: TableEditorIndex.ToKey(column)));

        public void ClearCell(int row, int column) => Edit(() => _table.RemoveCellData(TableEditorIndex.ToKey(row), TableEditorIndex.ToKey(column)));

        public void DeleteCell(int row, int column) => Edit(() => _table.RemoveCell(TableEditorIndex.ToKey(row), TableEditorIndex.ToKey(column)));

        protected void Edit(Action mutate)
        {
            if (_table == null || mutate == null)
                return;
            Undo.RecordObject(_table, "编辑表格");
            mutate();
            EditorUtility.SetDirty(_table);
            _countsReady = false;
            _occupiedReady = false;
            TableSerializedLookupCache.NotifyAssetWritten();
            if (_serializedObject != null)
            {
                _serializedObject.Update();
                TableSerializedLookupCache.Begin(_serializedObject);
            }
        }

        void EnsureCounts()
        {
            if (_countsReady)
                return;
            _cachedRowCount = _table != null ? _table.maxRow : 0;
            _cachedColumnCount = _table != null ? _table.maxColumn : 0;
            _countsReady = true;
        }

        void EnsureOccupied()
        {
            if (_occupiedReady)
                return;

            _occupied.Clear();
            _occupiedReady = true;
            if (_table == null || _table.rowCount == 0)
                return;

            _table.CollectRowKeys(_occupiedRows);
            for (int i = 0; i < _occupiedRows.Count; i++)
            {
                int rowKey = _occupiedRows[i];
                _table.CollectColumnKeys(rowKey, _occupiedColumns);
                for (int c = 0; c < _occupiedColumns.Count; c++)
                    _occupied.Add(OccupiedKey(rowKey, _occupiedColumns[c]));
            }
        }

        static long OccupiedKey(int rowKey, int columnKey)
        {
            return ((long)rowKey << 32) | (uint)columnKey;
        }

        static bool IsListTable(TableAssetBase table)
        {
            if (table == null)
                return false;

            Type type = table.GetType();
            while (type != null)
            {
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(TableListAssetBase<>))
                    return true;
                type = type.BaseType;
            }

            return false;
        }
    }
}
