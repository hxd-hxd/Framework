using System;
using System.Collections;
using System.Collections.Generic;
using Framework.Extend;
using UnityEngine;

namespace Framework.Table
{
    // 作为稠密表格实现方案
    /// <summary>按列表存储的表格资产基类</summary>
    public abstract partial class TableListAssetBase<T> : TableAssetBase<T>, ISerializationCallbackReceiver
    {
        /// <summary>数据</summary>
        public abstract List<TableRowList<T>> datas { get; set; }

        /// <summary>为 true 时，写格子会把已有各行都补到目标列。当前默认只补当前行。</summary>
        protected virtual bool PadAllRows => false;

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
            for (int i = 0; i < datas.Count; i++)
                keys.Add(i + 1);
        }

        public override void CollectColumnKeys(int row, List<int> keys)
        {
            if (keys == null) return;
            keys.Clear();
            if (datas == null) return;
            int index = row - 1;
            if (index < 0 || index >= datas.Count) return;
            CollectRowColumnKeys(datas[index], keys);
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
            row -= 1;
            column -= 1;
            if (datas.TryIndex(row, out var rowData))
            {
                if (rowData.TryIndex(column, out var data))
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
            row -= 1;
            column -= 1;
            if (datas.TryIndex(row, out var rowData))
            {
                if (rowData.TryIndex(column, out data))
                {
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
            row -= 1;
            if (row < 0 || row >= datas.Count) return false;
            if (datas.TryIndex(row, out var rowData))
            {
                if (rowData != null && rowData.Count > 0)
                {
                    for (int i = 0; i < rowData.Count; i++)
                    {
                        CleanupCellData(rowData.value, i);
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
            row -= 1;
            if (row < 0 || row >= datas.Count) return false;
            datas.RemoveAt(row);
            InvalidateExtents();
            return true;
        }

        public override bool RemoveColumn(int column)
        {
            return InternalRemoveColumnData(column, true);
        }

        public override bool HasCellData(int row, int column)
        {
            if (datas == null || datas.Count == 0) return default;
            row -= 1;
            column -= 1;
            if (row < 0 || column < 0) return default;
            if (datas.TryIndex(row, out var rowData))
            {
                if (rowData != null && column < rowData.Count)
                {
                    if (IsValidData(rowData.value[column]))
                        return true;
                }
            }
            return default;
        }

        public override bool HasCell(int row, int column)
        {
            if (datas == null || datas.Count == 0) return default;
            row -= 1;
            column -= 1;
            if (row < 0 || column < 0) return default;
            if (datas.TryIndex(row, out var rowData))
            {
                if (rowData != null && column < rowData.Count)
                {
                    return true;
                }
            }
            return default;
        }

        public void OnBeforeSerialize()
        {
        }

        public void OnAfterDeserialize()
        {
            InvalidateExtents();
        }

        /// <summary>设置单元格数据
        /// <para>行、列均从 1 开始</para>
        /// </summary>
        public override void SetCellData(int row, int column, T data)
        {
            InternalSetCellData(row, column, data, true);
        }

        /// <summary>设置单元格数据
        /// <para>行、列均从 1 开始</para>
        /// <para>将填充对应行列的内容</para>
        /// </summary>
        public void SetCellData(int row, int column)
        {
            InternalSetCellData(row, column, default, false);
        }

        // 可由用户自定义清理的行为，例如设置自定义值
        /// <summary>清理单元格数据</summary>
        protected virtual void CleanupCellData(List<T> rowData, int i)
        {
            rowData[i] = default;
        }

        /// <summary>判断数据是否有效</summary>
        protected virtual bool IsValidData(T data)
        {
            return !EqualityComparer<T>.Default.Equals(data, default);
        }

        /// <summary>长度不够索引的时候补齐到索引的长度</summary>
        /// <returns>是否需要补齐</returns>
        protected bool IndexSupplement<E>(List<E> vs, int index, Func<int, E> createCallback)
        {
            if (vs == null || index < 0 || vs.Count > index)
            {
                return false;
            }

            while (vs.Count <= index)
            {
                E v = createCallback != null ? createCallback(vs.Count) : Activator.CreateInstance<E>();
                vs.Add(v);
            }

            return true;
        }

        protected TableRowList<T> CreateRow()
        {
            return new TableRowList<T>();
        }

        private bool InternalRemoveCellData(int row, int column, bool remove)
        {
            if (datas == null) return default;
            row -= 1;
            column -= 1;
            if (column < 0) return default;
            if (datas.TryIndex(row, out var rowData))
            {
                if (rowData != null && column < rowData.Count)
                {
                    if (remove)
                        rowData.RemoveAt(column);
                    else
                        CleanupCellData(rowData.value, column);
                    InvalidateExtents();
                    return true;
                }
            }
            return default;
        }

        private bool InternalRemoveColumnData(int column, bool remove)
        {
            if (datas == null) return default;
            column -= 1;
            if (column < 0) return false;
            bool r = false;
            for (int i = 0; i < datas.Count; i++)
            {
                var rowData = datas[i];
                if (rowData == null || column >= rowData.Count) continue;

                if (remove)
                    rowData.RemoveAt(column);
                else
                    CleanupCellData(rowData.value, column);

                r = true;
            }
            if (r)
                InvalidateExtents();
            return r;
        }

        /// <summary>设置单元格数据
        /// <para><paramref name="supplementReplaceData"/>：补齐时使用指定数据替换对应单元格处的数据</para>
        /// </summary>
        private void InternalSetCellData(int row, int column, T data, bool supplementReplaceData)
        {
            if (datas == null)
                datas = new List<TableRowList<T>>();
            row -= 1;
            column -= 1;
            if (row < 0 || column < 0) return;
            InvalidateExtents();

            if (datas.TryIndex(row, out var rowData))
            {
                if (rowData == null) datas[row] = rowData = CreateRow();
                if (supplementReplaceData && rowData.Count > column)
                {
                    // 对应的单元格有数据，只需替换
                    // 由于涉及到使用的方案，这里不能直接退出，后续的补齐操作不会重复替换
                    rowData.value[column] = data;
                }
            }
            else
            {
                // 行始终需要补齐
                // 补齐前面的行
                IndexSupplement(datas, row, eIndex => CreateRow());
            }

            if (PadAllRows)
                PadEveryRow(row, column, data, supplementReplaceData);
            else
                PadCurrentRow(row, column, data, supplementReplaceData);

        }

        /// <summary>只把当前行补到目标列。</summary>
        void PadCurrentRow(int row, int column, T data, bool supplementReplaceData)
        {
            if (!datas.TryIndex(row, out var rowData))
                return;
            if (rowData == null) datas[row] = rowData = CreateRow();
            IndexSupplement(rowData.value, column, eIndex =>
            {
                if (supplementReplaceData && eIndex == column)
                    return data;
                return CreateData();
            });
        }

        /// <summary>把已有每一行都补到目标列。</summary>
        void PadEveryRow(int row, int column, T data, bool supplementReplaceData)
        {
            for (int i = 0; i < datas.Count; i++)
            {
                var rowData = datas[i];
                if (rowData == null) datas[i] = rowData = CreateRow();
                IndexSupplement(rowData.value, column, eIndex =>
                {
                    if (supplementReplaceData && i == row && eIndex == column)
                        return data;
                    return CreateData();
                });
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

            _minRow = 1;
            _maxRow = current.Count;
            ScanColumns(out _minColumn, out _maxColumn);
            for (int i = 0; i < current.Count; i++)
            {
                var row = current[i];
                if (row != null && _columnCount < row.Count)
                    _columnCount = row.Count;
            }
        }

        void ScanColumns(out int min, out int max)
        {
            min = 0;
            max = 0;
            if (datas == null || datas.Count == 0)
                return;
            if (PadAllRows && TryScanAlignedColumns(out min, out max))
                return;

            bool any = false;
            for (int i = 0; i < datas.Count; i++)
                IncludeRowColumns(datas[i], ref any, ref min, ref max);
        }

        /// <summary>各行长度一致时只扫一行。长度不一致则退回全表扫描。</summary>
        bool TryScanAlignedColumns(out int min, out int max)
        {
            min = 0;
            max = 0;
            int length = -1;
            for (int i = 0; i < datas.Count; i++)
            {
                int count = datas[i] == null ? 0 : datas[i].Count;
                if (length < 0)
                    length = count;
                else if (count != length)
                    return false;
            }

            if (length <= 0)
                return true;

            bool any = false;
            IncludeRowColumns(datas[0], ref any, ref min, ref max);
            return true;
        }

        static void IncludeRowColumns(TableRowList<T> row, ref bool any, ref int min, ref int max)
        {
            if (row == null || row.value == null)
                return;
            for (int c = 0; c < row.Count; c++)
            {
                int key = c + 1;
                if (!any)
                {
                    min = key;
                    max = key;
                    any = true;
                    continue;
                }
                if (key < min) min = key;
                if (key > max) max = key;
            }
        }

        static void CollectRowColumnKeys(TableRowList<T> row, List<int> keys)
        {
            if (row == null || row.value == null)
                return;
            for (int c = 0; c < row.Count; c++)
                keys.Add(c + 1);
        }
    }
}
