using System.Collections;
using System.Collections.Generic;

namespace Framework.Table
{
    // 作为稀疏表格实现方案
    /// <summary>按字典存储的表格资产基类</summary>
    public abstract partial class TableDictAssetBase<T> : TableAssetBase<T>
    {
        public abstract DictionarySerializable<int, TableRowDict<int, T>> datas { get; set; }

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
            return datas.Remove(row);
        }

        public override bool RemoveColumn(int column)
        {
            return InternalRemoveColumnData(column, true);
        }

        public override bool HasCellData(int row, int column)
        {
            if (datas == null) return default;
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
            if (datas == null) return default;
            if (datas.TryGetValue(row, out var rowData))
            {
                if (rowData == null) return default;
                return rowData.ContainsKey(column);
            }
            return default;
        }

        public override void SetCellData(int row, int column, T data)
        {
            if (datas == null) return;
            if (!datas.TryGetValue(row, out var rowData) || rowData == null)
            {
                datas[row] = rowData = CreateRow();
            }
            rowData[column] = data;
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

        private bool InternalRemoveCellData(int row, int column, bool remove)
        {
            if (datas == null) return default;
            if (datas.TryGetValue(row, out var rowData))
            {
                if (rowData == null) return default;
                if (remove)
                    return rowData.Remove(column);
                else
                    return CleanupCellData(rowData, column);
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
            return r;
        }

    }
}
