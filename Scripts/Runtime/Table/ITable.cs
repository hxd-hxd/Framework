using System.Collections.Generic;

namespace Framework.Table
{
    /// <summary>表格接口</summary>
    public interface ITable
    {
        /// <summary>行数</summary>
        int rowCount { get; }

        /// <summary>列数</summary>
        int columnCount { get; }

        /// <summary>已有行里最小的行键。没有行时为 0。行键从 1 开始。</summary>
        int minRow { get; }

        /// <summary>已有行里最大的行键。没有行时为 0。行键从 1 开始。</summary>
        int maxRow { get; }

        /// <summary>已有格子里最小的列键。没有列时为 0。列键从 1 开始。</summary>
        int minColumn { get; }

        /// <summary>已有格子里最大的列键。没有列时为 0。列键从 1 开始。</summary>
        int maxColumn { get; }

        /// <summary>收集已有行键。会先清空 <paramref name="keys"/>。</summary>
        void CollectRowKeys(List<int> keys);

        /// <summary>收集某一行已有的列键。会先清空 <paramref name="keys"/>。行键从 1 开始。</summary>
        void CollectColumnKeys(int row, List<int> keys);

        /// <summary>获取单元格数据
        /// <para>行、列均从 1 开始</para>
        /// </summary>
        T GetCellData<T>(int row, int column);

        /// <summary>设置单元格数据
        /// <para>行、列均从 1 开始</para>
        /// </summary>
        void SetCellData<T>(int row, int column, T data);

        /// <summary>尝试获取单元格数据
        /// <para>行、列均从 1 开始</para>
        /// </summary>
        bool TryGetCellData<T>(int row, int column, out T data);

        /// <summary>创建数据</summary>
        T CreateData<T>();

        /// <summary>移除单元格数据
        /// <para>行、列均从 1 开始</para>
        /// </summary>
        bool RemoveCellData(int row, int column);

        /// <summary>移除行数据
        /// <para>行从 1 开始</para>
        /// </summary>
        bool RemoveRowData(int row);

        /// <summary>移除列数据
        /// <para>列从 1 开始</para>
        /// </summary>
        bool RemoveColumnData(int column);

        /// <summary>移除单元格
        /// <para>行、列均从 1 开始</para>
        /// </summary>
        bool RemoveCell(int row, int column);

        /// <summary>移除行
        /// <para>行从 1 开始</para>
        /// </summary>
        bool RemoveRow(int row);

        /// <summary>移除列
        /// <para>列从 1 开始</para>
        /// </summary>
        bool RemoveColumn(int column);

        /// <summary>存在单元格</summary>
        bool HasCell(int row, int column);

        /// <summary>存在单元格数据</summary>
        bool HasCellData(int row, int column);

    }
}
