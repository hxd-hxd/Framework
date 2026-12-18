using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 列宽、行高和冻结区尺寸。增删移动行列时同步这里的尺寸，不给每一行建视图对象。
    /// </summary>
    public sealed class TableMetrics
    {
        public const float GridLine = 2f;
        public const float RowHeaderWidth = 72f;
        public const float MinColumnWidth = 120f;
        public const float MaxColumnWidth = 560f;
        public const float MaxRowHeight = 360f;
        public const float ColHeaderHeight = 22f;
        public const float ToolSize = 22f;
        public const float ToolButtonSize = 14f;
        public const float FrozenWidth = GridLine + ToolSize + GridLine + RowHeaderWidth + GridLine;
        public const float FrozenHeight = GridLine + ToolSize + GridLine + ColHeaderHeight + GridLine;

        public float DefaultColumnWidth = 180f;

        /// <summary>格子内容所需的最小行高。绘制前由单元格写入，单行拖动不能低于它。</summary>
        public float DefaultRowHeight = 66f;

        /// <summary>工具栏设过的整体行高。0 表示还没设过，虚行和新行用内容所需高度。</summary>
        float _uniformRowHeight;

        float[] _columnWidths;
        float[] _rowHeights;

        /// <summary>虚行、新建行和铺视口用的行高。设过整体行高后不会低于内容所需高度。</summary>
        public float UniformRowHeight
        {
            get
            {
                float height = _uniformRowHeight > 0f ? _uniformRowHeight : DefaultRowHeight;
                if (height < DefaultRowHeight)
                    height = DefaultRowHeight;
                return height;
            }
        }

        /// <summary>
        /// 至少比数据多一格，并且铺满视口。viewport 是可见宽或高，defaultSize 是默认行高或默认列宽。
        /// 滚到边缘后多出来的虚格由表格外壳另记，不为虚格预分配数组。
        /// </summary>
        public static int ViewLineCount(int dataCount, float viewport, float defaultSize)
        {
            if (dataCount < 0)
                dataCount = 0;

            float stride = defaultSize + GridLine;
            int cover = 0;
            if (viewport > 1f && stride > 1f)
                cover = Mathf.CeilToInt(viewport / stride);

            return Mathf.Max(dataCount + 1, cover);
        }

        public void EnsureColumns(int count)
        {
            if (count < 0)
                count = 0;
            int current = _columnWidths != null ? _columnWidths.Length : 0;
            if (current >= count)
                return;

            float[] next = new float[count];
            for (int i = 0; i < count; i++)
                next[i] = i < current ? _columnWidths[i] : DefaultColumnWidth;
            _columnWidths = next;
        }

        public void EnsureRows(int count)
        {
            if (count < 0)
                count = 0;
            int current = _rowHeights != null ? _rowHeights.Length : 0;
            if (current >= count)
                return;

            float[] next = new float[count];
            for (int i = 0; i < count; i++)
                next[i] = i < current
                    ? Mathf.Max(DefaultRowHeight, _rowHeights[i])
                    : UniformRowHeight;
            _rowHeights = next;
        }

        /// <summary>把每一列改成同一宽度，并作为之后新建列和虚列的宽度。</summary>
        public void SetUniformColumnWidth(float width)
        {
            width = Mathf.Clamp(width, MinColumnWidth, MaxColumnWidth);
            DefaultColumnWidth = width;
            if (_columnWidths == null)
                return;
            for (int i = 0; i < _columnWidths.Length; i++)
                _columnWidths[i] = width;
        }

        /// <summary>把每一行改成同一高度，并作为之后新建行和虚行的高度。低于内容所需高度时抬到该高度。</summary>
        public void SetUniformRowHeight(float height)
        {
            if (height < DefaultRowHeight)
                height = DefaultRowHeight;
            if (height > MaxRowHeight)
                height = MaxRowHeight;
            _uniformRowHeight = height;
            if (_rowHeights == null)
                return;
            for (int i = 0; i < _rowHeights.Length; i++)
                _rowHeights[i] = height;
        }

        public float ColumnWidth(int column)
        {
            if (_columnWidths == null || column < 0 || column >= _columnWidths.Length)
                return DefaultColumnWidth;
            return _columnWidths[column];
        }

        public float RowHeight(int row)
        {
            if (_rowHeights == null || row < 0 || row >= _rowHeights.Length)
                return UniformRowHeight;
            return Mathf.Max(DefaultRowHeight, _rowHeights[row]);
        }

        public void SetColumnWidth(int column, float width)
        {
            EnsureColumns(Mathf.Max(column + 1, _columnWidths != null ? _columnWidths.Length : 0));
            if (_columnWidths == null || column < 0 || column >= _columnWidths.Length)
                return;
            _columnWidths[column] = width;
        }

        public void SetRowHeight(int row, float height)
        {
            EnsureRows(Mathf.Max(row + 1, _rowHeights != null ? _rowHeights.Length : 0));
            if (_rowHeights == null || row < 0 || row >= _rowHeights.Length)
                return;
            _rowHeights[row] = height;
        }

        public void InsertColumnSize(int index, float value)
        {
            InsertSize(ref _columnWidths, index, value);
        }

        public void InsertRowSize(int index, float value)
        {
            InsertSize(ref _rowHeights, index, value);
        }

        public void RemoveColumnSize(int index)
        {
            RemoveSize(ref _columnWidths, index);
        }

        public void RemoveRowSize(int index)
        {
            RemoveSize(ref _rowHeights, index);
        }

        public void MoveColumnSize(int from, int to)
        {
            MoveSize(_columnWidths, from, to);
        }

        public void MoveRowSize(int from, int to)
        {
            MoveSize(_rowHeights, from, to);
        }

        /// <summary>前 <paramref name="count"/> 列占用的宽度，含每列后面的网格线。</summary>
        public float ColumnOffset(int count)
        {
            float width = 0f;
            if (count <= 0)
                return 0f;
            for (int c = 0; c < count; c++)
                width += ColumnWidth(c) + GridLine;
            return width;
        }

        /// <summary>前 <paramref name="count"/> 行占用的高度，含每行下面的网格线。</summary>
        public float RowOffset(int count)
        {
            float height = 0f;
            if (count <= 0)
                return 0f;
            for (int r = 0; r < count; r++)
                height += RowHeight(r) + GridLine;
            return height;
        }

        public float ColumnContentWidth(int columnCount)
        {
            return ColumnOffset(columnCount);
        }

        public float RowsContentHeight(int rowCount)
        {
            if (rowCount <= 0)
                return 8f + EditorGUIUtility.singleLineHeight + 4f;

            float height = 4f;
            for (int r = 0; r < rowCount; r++)
                height += RowHeight(r) + GridLine;
            return height;
        }

        public static void InsertSize(ref float[] values, int index, float value)
        {
            int count = values != null ? values.Length : 0;
            if (index < 0)
                index = 0;
            if (index > count)
                index = count;

            float[] next = new float[count + 1];
            for (int i = 0; i < index; i++)
                next[i] = values[i];
            next[index] = value;
            for (int i = index; i < count; i++)
                next[i + 1] = values[i];
            values = next;
        }

        public static void RemoveSize(ref float[] values, int index)
        {
            if (values == null || index < 0 || index >= values.Length)
                return;

            float[] next = new float[values.Length - 1];
            for (int i = 0, write = 0; i < values.Length; i++)
            {
                if (i == index)
                    continue;
                next[write++] = values[i];
            }

            values = next;
        }

        public static void MoveSize(float[] values, int from, int to)
        {
            if (values == null || from == to)
                return;
            if (from < 0 || to < 0 || from >= values.Length || to >= values.Length)
                return;

            float value = values[from];
            if (from < to)
            {
                for (int i = from; i < to; i++)
                    values[i] = values[i + 1];
            }
            else
            {
                for (int i = from; i > to; i--)
                    values[i] = values[i - 1];
            }

            values[to] = value;
        }
    }
}
