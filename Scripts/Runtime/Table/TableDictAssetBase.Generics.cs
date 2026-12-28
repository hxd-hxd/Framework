using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Table
{
    // 作为稀疏表格实现方案
    /// <summary>按字典存储的表格资产基类</summary>
    public abstract partial class TableDictAssetBase<T> : TableAssetBase<T>, ISerializationCallbackReceiver
    {
        public abstract DictionarySerializable<int, TableRowDict<int, T>> datas { get; set; }

        [System.NonSerialized] bool _extentsValid;
        [System.NonSerialized] object _extentDatas;
        [System.NonSerialized] int _minRow;
        [System.NonSerialized] int _maxRow;
        [System.NonSerialized] int _minColumn;
        [System.NonSerialized] int _maxColumn;
        [System.NonSerialized] int _columnCount;

        public override int rowCount { get => datas == null ? 0 : datas.Count; }

        public override int minRow
        {
            get
            {
                EnsureExtents();
                return _minRow;
            }
        }

        public override int maxRow
        {
            get
            {
                EnsureExtents();
                return _maxRow;
            }
        }

        public override int minColumn
        {
            get
            {
                EnsureExtents();
                return _minColumn;
            }
        }

        public override int maxColumn
        {
            get
            {
                EnsureExtents();
                return _maxColumn;
            }
        }

        public override void CollectRowKeys(List<int> keys)
        {
            if (keys == null) return;
            keys.Clear();
            if (datas == null) return;
            foreach (var item in datas)
                keys.Add(item.Key);
        }

        public override void CollectColumnKeys(int row, List<int> keys)
        {
            if (keys == null) return;
            keys.Clear();
            if (datas == null || !datas.TryGetValue(row, out var rowData) || rowData == null)
                return;
            foreach (var cell in rowData)
                keys.Add(cell.Key);
        }

        public override int columnCount
        {
            get
            {
                EnsureExtents();
                return _columnCount;
            }
        }

        public override T GetCellData(int row, int column)
        {
            if (datas == null) return default;
            if (datas.TryGetValue(row, out var rowData))
            {
                if (rowData != null && rowData.TryGetValue(column, out var data))
                {
                    return data;
                }
            }
            return default;
        }

        public override bool TryGetCellData(int row, int column, out T data)
        {
            data = default;
            if (datas == null) return default;
            if (datas.TryGetValue(row, out var rowData))
            {
                if (rowData != null && rowData.TryGetValue(column, out var str))
                {
                    data = str;
                    return true;
                }
            }
            return default;
        }

        public override bool RemoveCellData(int row, int column)
        {
            return InternalRemoveCellData(row, column, false);
        }

        public override bool RemoveRowData(int row)
        {
            if (datas == null) return default;
            if (datas.TryGetValue(row, out var rowData))
            {
                if (rowData != null && rowData.Count > 0)
                {
                    // 注意这里不能改变集合，如需改变需先收集列号
                    foreach (var item in rowData)
                    {
                        CleanupCellData(rowData, item.Key);
                    }
                    return true;
                }
            }
            return default;
        }

        public override bool RemoveColumnData(int column)
        {
            return InternalRemoveColumnData(column, false);
        }

        public override bool RemoveCell(int row, int column)
        {
            return InternalRemoveCellData(row, column, true);
        }

        public override bool RemoveRow(int row)
        {
            if (datas == null) return default;
            bool removed = datas.Remove(row);
            if (removed)
                InvalidateExtents();
            return removed;
        }

        public override bool RemoveColumn(int column)
        {
            return InternalRemoveColumnData(column, true);
        }

        public override bool HasCellData(int row, int column)
        {
            if (datas == null || datas.Count == 0) return default;
            if (datas.TryGetValue(row, out var rowData))
            {
                if (rowData == null) return default;
                if (rowData.TryGetValue(column, out var data))
                    return IsValidData(data);
            }
            return default;
        }

        public override bool HasCell(int row, int column)
        {
            if (datas == null || datas.Count == 0) return default;
            if (datas.TryGetValue(row, out var rowData))
            {
                if (rowData == null) return default;
                return rowData.ContainsKey(column);
            }
            return default;
        }

        public override void SetCellData(int row, int column, T data)
        {
            EnsureDatas();
            if (!datas.TryGetValue(row, out var rowData) || rowData == null)
            {
                datas[row] = rowData = CreateRow();
            }
            rowData[column] = data;
            InvalidateExtents();
        }

        public void OnBeforeSerialize()
        {
        }

        public void OnAfterDeserialize()
        {
            InvalidateExtents();
        }

        // 可由用户自定义清理的行为，例如设置自定义值
        /// <summary>清理单元格数据</summary>
        protected virtual bool CleanupCellData(TableRowDict<int, T> rowData, int key)
        {
            if (!rowData.ContainsKey(key)) return false;
            if (!IsValidData(rowData[key])) return false;
            rowData[key] = default;
            return true;
        }

        /// <summary>判断数据是否有效</summary>
        protected virtual bool IsValidData(T data)
        {
            return !EqualityComparer<T>.Default.Equals(data, default);
        }

        protected TableRowDict<int, T> CreateRow()
        {
            return new TableRowDict<int, T>();
        }

        void EnsureDatas()
        {
            if (datas == null)
            {
                datas = new DictionarySerializable<int, TableRowDict<int, T>>();
                InvalidateExtents();
            }
        }

        void InvalidateExtents()
        {
            _extentsValid = false;
        }

        void EnsureExtents()
        {
            var current = datas;
            if (_extentsValid && ReferenceEquals(_extentDatas, current))
                return;

            _extentDatas = current;
            _minRow = 0;
            _maxRow = 0;
            _minColumn = 0;
            _maxColumn = 0;
            _columnCount = 0;
            _extentsValid = true;
            if (current == null || current.Count == 0)
                return;

            bool anyRow = false;
            bool anyColumn = false;
            foreach (var item in current)
            {
                int rowKey = item.Key;
                if (!anyRow)
                {
                    _minRow = rowKey;
                    _maxRow = rowKey;
                    anyRow = true;
                }
                else
                {
                    if (rowKey < _minRow) _minRow = rowKey;
                    if (rowKey > _maxRow) _maxRow = rowKey;
                }

                var row = item.Value;
                if (row == null)
                    continue;
                if (_columnCount < row.Count)
                    _columnCount = row.Count;
                foreach (var cell in row)
                {
                    int columnKey = cell.Key;
                    if (!anyColumn)
                    {
                        _minColumn = columnKey;
                        _maxColumn = columnKey;
                        anyColumn = true;
                        continue;
                    }
                    if (columnKey < _minColumn) _minColumn = columnKey;
                    if (columnKey > _maxColumn) _maxColumn = columnKey;
                }
            }
        }

        private bool InternalRemoveCellData(int row, int column, bool remove)
        {
            if (datas == null) return default;
            if (datas.TryGetValue(row, out var rowData))
            {
                if (rowData == null) return default;
                bool changed = remove ? rowData.Remove(column) : CleanupCellData(rowData, column);
                if (changed && remove)
                    InvalidateExtents();
                return changed;
            }
            return default;
        }

        private bool InternalRemoveColumnData(int column, bool remove)
        {
            if (datas == null) return default;
            bool r = false;
            foreach (var item in datas)
            {
                var rowData = item.Value;
                if (rowData == null) continue;
                if (remove)
                {
                    if (rowData.Remove(column)) r = true;
                }
                else
                {
                    if (CleanupCellData(rowData, column)) r = true;
                }
            }
            if (r && remove)
                InvalidateExtents();
            return r;
        }

    }
}
