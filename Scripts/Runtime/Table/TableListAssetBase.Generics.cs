using System;
using System.Collections;
using System.Collections.Generic;
using Framework.Extend;

namespace Framework.Table
{
    // 作为稠密表格实现方案
    /// <summary>按列表存储的表格资产基类</summary>
    public abstract partial class TableListAssetBase<T> : TableAssetBase<T>, ITable
    {
        /// <summary>数据</summary>
        public abstract List<TableRow<List<T>>> datas { get; set; }

        public override T GetCellData(int row, int column)
        {
            if (datas == null) return default;
            row -= 1;
            column -= 1;
            if (datas.TryIndex(row, out var rowData))
            {
                if (rowData.value.TryIndex(column, out var data))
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
                if (rowData.value.TryIndex(column, out data))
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
                if (rowData != null && rowData.value.Count > 0)
                {
                    for (int i = 0; i < rowData.value.Count; i++)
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
            return true;
        }

        public override bool RemoveColumn(int column)
        {
            return InternalRemoveColumnData(column, true);
        }

        public override bool HasCellData(int row, int column)
        {
            if (datas == null) return default;
            row -= 1;
            column -= 1;
            if (row < 0 || column < 0) return default;
            if (datas.TryIndex(row, out var rowData))
            {
                if (rowData != null && column < rowData.value.Count)
                {
                    if (IsValidData(rowData.value[column]))
                        return true;
                }
            }
            return default;
        }

        public override bool HasCell(int row, int column)
        {
            if (datas == null) return default;
            row -= 1;
            column -= 1;
            if (row < 0 || column < 0) return default;
            if (datas.TryIndex(row, out var rowData))
            {
                if (rowData != null && column < rowData.value.Count)
                {
                    return true;
                }
            }
            return default;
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

        protected TableRow<List<T>> CreateRow()
        {
            return new TableRow<List<T>>();
        }

        private bool InternalRemoveCellData(int row, int column, bool remove)
        {
            if (datas == null) return default;
            row -= 1;
            column -= 1;
            if (column < 0) return default;
            if (datas.TryIndex(row, out var rowData))
            {
                if (rowData != null && column < rowData.value.Count)
                {
                    if (remove)
                        rowData.value.RemoveAt(column);
                    else
                        CleanupCellData(rowData.value, column);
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
                if (rowData == null || column >= rowData.value.Count) continue;

                if (remove)
                    rowData.value.RemoveAt(column);
                else
                    CleanupCellData(rowData.value, column);

                r = true;
            }
            return r;
        }

        /// <summary>设置单元格数据
        /// <para><paramref name="supplementReplaceData"/>：补齐时使用指定数据替换对应单元格处的数据</para>
        /// </summary>
        private void InternalSetCellData(int row, int column, T data, bool supplementReplaceData)
        {
            if (datas == null) return;
            row -= 1;
            column -= 1;
            if (row < 0 || column < 0) return;

            if (datas.TryIndex(row, out var rowData))
            {
                if (rowData == null) datas[row] = rowData = CreateRow();
                if (supplementReplaceData && rowData.value.Count > column)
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

            //func_plan1();

            func_plan2();

            // 方案一：补齐本行的列
            void func_plan1()
            {
                if (datas.TryIndex(row, out var rowData))
                {
                    if (rowData == null) datas[row] = rowData = CreateRow();
                    IndexSupplement(rowData.value, column, eIndex =>
                    {
                        if (supplementReplaceData && eIndex == column)
                        {
                            return data;
                        }
                        return CreateData();
                    });
                }
            }

            // 方案二：补齐每一行的列
            void func_plan2()
            {
                for (int i = 0; i < datas.Count; i++)
                {
                    var rowData = datas[i];
                    if (rowData == null) datas[i] = rowData = CreateRow();
                    IndexSupplement(rowData.value, column, eIndex =>
                    {
                        if (supplementReplaceData && i == row && eIndex == column)
                        {
                            return data;
                        }
                        return CreateData();
                    });
                }
            }
        }
    }
}
