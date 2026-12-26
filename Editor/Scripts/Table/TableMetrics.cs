using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 列宽、行高和冻结区尺寸。增删移动行列时同步专属尺寸，不给每一行建视图对象。
    /// 行高：专属设置优先。未强制默认行高时，内容行高可作下限或直接采用；强制后默认行高排在单元格前面。
    /// 只有虚单元格的行没有专属行高时，默认设置行高排在单元格内容行高前面。
    /// 列宽：专属设置，否则设置默认值，否则代码固定值。
    /// 展开字段列时，默认列宽作用于每一个字段列；视图列宽等于组内字段列宽加上中间网格线。
    /// 固定列宽由各列申报。左侧冻结区宽度跟着可见固定列的总宽走。
    /// </summary>
    public sealed class TableMetrics
    {
        public const float GridLine = 2f;
        /// <summary>行头列的最小宽度。实际宽度由行头按标题和附属内容申报，不会小于这个值。</summary>
        public const float RowHeaderWidth = 72f;
        public const float MinColumnWidth = 40f;
        public const float MaxColumnWidth = 560f;
        public const float MinRowHeight = 22f;
        public const float MaxRowHeight = 360f;
        public const float CodeRowHeight = 66f;
        public const float CodeColumnWidth = 180f;
        public const float ColHeaderHeight = 22f;
        public const float ToolSize = 22f;
        public const float ToolButtonSize = 14f;
        public const float FrozenHeight = GridLine + ToolSize + GridLine + ColHeaderHeight + GridLine;
        public const float FieldNameRowHeight = ColHeaderHeight;

        float[] _fixedColumnWidths = { RowHeaderWidth };

        bool _hasSettingsDefault;
        float _settingsRowHeight;
        float _settingsColumnWidth;
        bool _hasCellRowHeight;
        float _cellRowHeight;
        bool _cellRowHeightAsFloor;
        bool _forceDefaultRowHeight;

        bool[] _rowExclusive;
        float[] _rowHeights;
        bool[] _rowHasRealCell;
        bool[] _columnExclusive;
        float[] _columnWidths;
        bool[] _fieldColumnExclusive;
        float[] _fieldColumnWidths;
        bool _expandFields;
        TableColumnLayout _layout;

        /// <summary>当前行头列宽度。未申报前用最小宽度。行头是第一条固定列。</summary>
        public float CurrentRowHeaderWidth
        {
            get { return FixedColumnWidth(0); }
        }

        /// <summary>本帧可见固定列数量。</summary>
        public int FixedColumnCount
        {
            get { return _fixedColumnWidths != null ? _fixedColumnWidths.Length : 0; }
        }

        /// <summary>打开后按字段列排布。列宽接口改走字段列，视图列宽改为组宽。</summary>
        public bool ExpandFields
        {
            get { return _expandFields; }
        }

        /// <summary>当前冻结表头高度。展开后多出一行字段名。</summary>
        public float CurrentFrozenHeight
        {
            get
            {
                if (!_expandFields)
                    return FrozenHeight;
                return FrozenHeight + GridLine + FieldNameRowHeight;
            }
        }

        public void BindLayout(TableColumnLayout layout, bool expandFields)
        {
            _layout = layout;
            _expandFields = expandFields;
        }

        /// <summary>左侧冻结区宽度，含工具头、全部可见固定列和网格线。</summary>
        public float FrozenWidth
        {
            get
            {
                float width = GridLine + ToolSize;
                int count = FixedColumnCount;
                for (int i = 0; i < count; i++)
                    width += GridLine + _fixedColumnWidths[i];
                return width + GridLine;
            }
        }

        /// <summary>可见固定列的内容宽度。越界时返回 0。</summary>
        public float FixedColumnWidth(int index)
        {
            if (_fixedColumnWidths == null || index < 0 || index >= _fixedColumnWidths.Length)
                return 0f;
            return _fixedColumnWidths[index];
        }

        /// <summary>采用本帧可见固定列申报的宽度。没有可见列时仍留出行头最小宽度。</summary>
        public void SetFixedColumnWidths(System.Collections.Generic.IList<float> widths)
        {
            int count = widths != null ? widths.Count : 0;
            if (count <= 0)
            {
                _fixedColumnWidths = new[] { RowHeaderWidth };
                return;
            }

            if (_fixedColumnWidths == null || _fixedColumnWidths.Length != count)
                _fixedColumnWidths = new float[count];
            for (int i = 0; i < count; i++)
            {
                float width = widths[i];
                _fixedColumnWidths[i] = width < 1f ? 1f : width;
            }
        }

        /// <summary>采用行头申报的宽度。小于最小宽度时仍用最小宽度。</summary>
        public void SetRowHeaderWidth(float width)
        {
            if (width < RowHeaderWidth)
                width = RowHeaderWidth;
            if (_fixedColumnWidths == null || _fixedColumnWidths.Length == 0)
                _fixedColumnWidths = new[] { width };
            else
                _fixedColumnWidths[0] = width;
        }

        /// <summary>没有专属列宽时使用的宽度。有设置默认值用设置，否则用代码固定值。</summary>
        public float DefaultColumnWidth
        {
            get { return FallbackColumnWidth; }
        }

        /// <summary>铺视口时一条视图列的默认宽度。展开后按典型字段数把默认字段列宽加总。</summary>
        public float DefaultViewColumnWidth
        {
            get
            {
                if (!_expandFields || _layout == null)
                    return FallbackColumnWidth;

                int fields = _layout.TypicalStoredFieldCount();
                if (fields < 1)
                    fields = 1;
                return fields * FallbackColumnWidth + (fields - 1) * GridLine;
            }
        }

        /// <summary>没有专属行高、单元格也没有声明内容行高时使用的高度。</summary>
        public float DefaultRowHeight
        {
            get
            {
                if (_hasSettingsDefault)
                    return _settingsRowHeight;
                return CodeRowHeight;
            }
        }

        /// <summary>虚行和铺视口用的行高。没有专属设置时用默认设置行高，不跟单元格内容行高。</summary>
        public float UniformRowHeight
        {
            get { return DefaultRowHeight; }
        }

        /// <summary>工具栏显示的默认行高。有设置资产时显示设置默认值，否则显示当前回退高度。</summary>
        public float ToolbarRowHeight
        {
            get
            {
                if (_hasSettingsDefault)
                    return _settingsRowHeight;
                return FallbackRowHeight;
            }
        }

        /// <summary>工具栏显示的默认列宽。</summary>
        public float ToolbarColumnWidth
        {
            get { return FallbackColumnWidth; }
        }

        float FallbackRowHeight
        {
            get
            {
                float baseline = _hasSettingsDefault ? _settingsRowHeight : CodeRowHeight;
                if (_forceDefaultRowHeight)
                {
                    if (_hasSettingsDefault)
                        return _settingsRowHeight;
                    if (_hasCellRowHeight)
                        return _cellRowHeight;
                    return CodeRowHeight;
                }

                if (_hasCellRowHeight && _cellRowHeightAsFloor)
                    return Mathf.Max(_cellRowHeight, baseline);
                if (_hasCellRowHeight)
                    return _cellRowHeight;
                return baseline;
            }
        }

        float FallbackColumnWidth
        {
            get
            {
                if (_hasSettingsDefault)
                    return _settingsColumnWidth;
                return CodeColumnWidth;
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

        public void BindSettingsDefaults(float rowHeight, float columnWidth)
        {
            _hasSettingsDefault = true;
            _settingsRowHeight = ClampRowHeight(rowHeight);
            _settingsColumnWidth = ClampColumnWidth(columnWidth);
        }

        public void ClearSettingsDefaults()
        {
            _hasSettingsDefault = false;
            _settingsRowHeight = 0f;
            _settingsColumnWidth = 0f;
        }

        public void SetDeclaredRowHeight(float height)
        {
            SetDeclaredRowHeight(height, false);
        }

        /// <summary>记下单元格声明的内容行高。<paramref name="asFloor"/> 为 true 时，未强制默认行高则与默认高度取较大值。</summary>
        public void SetDeclaredRowHeight(float height, bool asFloor)
        {
            _hasCellRowHeight = true;
            _cellRowHeight = ClampRowHeight(height);
            _cellRowHeightAsFloor = asFloor;
        }

        public void ClearDeclaredRowHeight()
        {
            _hasCellRowHeight = false;
            _cellRowHeight = 0f;
            _cellRowHeightAsFloor = false;
        }

        /// <summary>勾选后，没有专属行高的行优先使用默认行高，不再被单元格内容高度抬高。</summary>
        public void SetForceDefaultRowHeight(bool force)
        {
            _forceDefaultRowHeight = force;
        }

        /// <summary>当前专属行高数组长度。虚行上的专属行高也会把这个长度撑开。</summary>
        public int ExclusiveRowCapacity
        {
            get { return _rowExclusive != null ? _rowExclusive.Length : 0; }
        }

        /// <summary>当前专属列宽数组长度。虚列上的专属列宽也会把这个长度撑开。</summary>
        public int ExclusiveColumnCapacity
        {
            get { return _columnExclusive != null ? _columnExclusive.Length : 0; }
        }

        /// <summary>当前专属字段列宽数组长度。</summary>
        public int ExclusiveFieldColumnCapacity
        {
            get { return _fieldColumnExclusive != null ? _fieldColumnExclusive.Length : 0; }
        }

        public void ReplaceExclusiveRows(int count, Dictionary<int, float> keyedByTableKey)
        {
            count = ExpandCountToKeys(count, keyedByTableKey);
            _rowExclusive = new bool[count];
            _rowHeights = new float[count];
            EnsureRowHasRealCell(count);
            if (keyedByTableKey == null)
                return;
            for (int i = 0; i < count; i++)
            {
                float height;
                if (!keyedByTableKey.TryGetValue(TableEditorIndex.ToKey(i), out height))
                    continue;
                _rowExclusive[i] = true;
                _rowHeights[i] = ClampRowHeight(height);
            }
        }

        public void ReplaceExclusiveColumns(int count, Dictionary<int, float> keyedByTableKey)
        {
            count = ExpandCountToKeys(count, keyedByTableKey);
            _columnExclusive = new bool[count];
            _columnWidths = new float[count];
            if (keyedByTableKey == null)
                return;
            for (int i = 0; i < count; i++)
            {
                float width;
                if (!keyedByTableKey.TryGetValue(TableEditorIndex.ToKey(i), out width))
                    continue;
                _columnExclusive[i] = true;
                _columnWidths[i] = ClampColumnWidth(width);
            }
        }

        public void ReplaceExclusiveFieldColumns(int count, Dictionary<int, float> keyedByTableKey)
        {
            count = ExpandCountToKeys(count, keyedByTableKey);
            _fieldColumnExclusive = new bool[count];
            _fieldColumnWidths = new float[count];
            if (keyedByTableKey == null)
                return;
            for (int i = 0; i < count; i++)
            {
                float width;
                if (!keyedByTableKey.TryGetValue(TableEditorIndex.ToKey(i), out width))
                    continue;
                _fieldColumnExclusive[i] = true;
                _fieldColumnWidths[i] = ClampColumnWidth(width);
            }
        }

        static int ExpandCountToKeys(int count, Dictionary<int, float> keyedByTableKey)
        {
            if (count < 0)
                count = 0;
            if (keyedByTableKey == null)
                return count;

            foreach (KeyValuePair<int, float> pair in keyedByTableKey)
            {
                int index = TableEditorIndex.ToIndex(pair.Key);
                if (index + 1 > count)
                    count = index + 1;
            }

            return count;
        }

        public void EnsureColumns(int count)
        {
            if (count < 0)
                count = 0;
            int current = _columnWidths != null ? _columnWidths.Length : 0;
            if (current >= count)
                return;

            bool[] exclusive = new bool[count];
            float[] next = new float[count];
            for (int i = 0; i < current; i++)
            {
                exclusive[i] = _columnExclusive != null && _columnExclusive[i];
                next[i] = _columnWidths[i];
            }

            _columnExclusive = exclusive;
            _columnWidths = next;
        }

        public void EnsureFieldColumns(int count)
        {
            if (count < 0)
                count = 0;
            int current = _fieldColumnWidths != null ? _fieldColumnWidths.Length : 0;
            if (current >= count)
                return;

            bool[] exclusive = new bool[count];
            float[] next = new float[count];
            for (int i = 0; i < current; i++)
            {
                exclusive[i] = _fieldColumnExclusive != null && _fieldColumnExclusive[i];
                next[i] = _fieldColumnWidths[i];
            }

            _fieldColumnExclusive = exclusive;
            _fieldColumnWidths = next;
        }

        public void EnsureRows(int count)
        {
            if (count < 0)
                count = 0;
            int current = _rowHeights != null ? _rowHeights.Length : 0;
            if (current < count)
            {
                bool[] exclusive = new bool[count];
                float[] next = new float[count];
                for (int i = 0; i < current; i++)
                {
                    exclusive[i] = _rowExclusive != null && _rowExclusive[i];
                    next[i] = _rowHeights[i];
                }

                _rowExclusive = exclusive;
                _rowHeights = next;
            }

            EnsureRowHasRealCell(count);
        }

        /// <summary>记下这一行是否至少有一个实格。没有实格的行按虚行处理行高。</summary>
        public void SetRowHasRealCell(int row, bool hasRealCell)
        {
            EnsureRows(row + 1);
            if (_rowHasRealCell == null || row < 0 || row >= _rowHasRealCell.Length)
                return;
            _rowHasRealCell[row] = hasRealCell;
        }

        void EnsureRowHasRealCell(int count)
        {
            if (count < 0)
                count = 0;
            int current = _rowHasRealCell != null ? _rowHasRealCell.Length : 0;
            if (current >= count)
                return;

            bool[] next = new bool[count];
            for (int i = 0; i < current; i++)
                next[i] = _rowHasRealCell[i];
            _rowHasRealCell = next;
        }

        /// <summary>这一行没有任何实格。超出已记录范围的行也视为只有虚单元格。</summary>
        public bool IsHoleOnlyRow(int row)
        {
            if (row < 0)
                return true;
            if (_rowHasRealCell == null || row >= _rowHasRealCell.Length)
                return true;
            return !_rowHasRealCell[row];
        }

        /// <summary>清掉当前模式下的全部专属列宽，并把设置默认列宽改成这个值。展开时清的是字段列宽。</summary>
        public void SetUniformColumnWidth(float width)
        {
            width = ClampColumnWidth(width);
            if (!_hasSettingsDefault)
            {
                _settingsRowHeight = CodeRowHeight;
                _hasSettingsDefault = true;
            }

            _settingsColumnWidth = width;
            if (_expandFields)
                ClearExclusive(_fieldColumnExclusive);
            else
                ClearExclusive(_columnExclusive);
        }

        /// <summary>清掉全部专属行高，并把设置默认行高改成这个值。</summary>
        public void SetUniformRowHeight(float height)
        {
            height = ClampRowHeight(height);
            if (!_hasSettingsDefault)
            {
                _settingsColumnWidth = CodeColumnWidth;
                _hasSettingsDefault = true;
            }

            _settingsRowHeight = height;
            ClearExclusive(_rowExclusive);
        }

        public float ColumnWidth(int column)
        {
            if (_expandFields)
                return ViewGroupWidth(column);
            if (HasExclusiveColumnWidth(column))
                return _columnWidths[column];
            return FallbackColumnWidth;
        }

        /// <summary>布局列宽度。未展开时与视图列宽相同。</summary>
        public float FieldColumnWidth(int layoutColumn)
        {
            if (!_expandFields)
                return ColumnWidth(layoutColumn);
            if (HasExclusiveFieldColumnWidth(layoutColumn))
                return _fieldColumnWidths[layoutColumn];
            return FallbackColumnWidth;
        }

        float ViewGroupWidth(int viewColumn)
        {
            if (_layout == null)
                return FallbackColumnWidth;

            int start = _layout.ViewStart(viewColumn);
            int count = _layout.MappedFieldCount(viewColumn);
            float width = 0f;
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                    width += GridLine;
                width += FieldColumnWidth(start + i);
            }

            return width > 0f ? width : FallbackColumnWidth;
        }

        public float RowHeight(int row)
        {
            if (HasExclusiveRowHeight(row))
                return _rowHeights[row];
            if (IsHoleOnlyRow(row))
                return DefaultRowHeight;
            return FallbackRowHeight;
        }

        public bool HasExclusiveRowHeight(int row)
        {
            return _rowExclusive != null && row >= 0 && row < _rowExclusive.Length && _rowExclusive[row];
        }

        public bool HasExclusiveColumnWidth(int column)
        {
            return _columnExclusive != null && column >= 0 && column < _columnExclusive.Length && _columnExclusive[column];
        }

        public bool HasExclusiveFieldColumnWidth(int layoutColumn)
        {
            return _fieldColumnExclusive != null
                && layoutColumn >= 0
                && layoutColumn < _fieldColumnExclusive.Length
                && _fieldColumnExclusive[layoutColumn];
        }

        public bool TryGetExclusiveRowHeight(int row, out float height)
        {
            if (!HasExclusiveRowHeight(row))
            {
                height = 0f;
                return false;
            }

            height = _rowHeights[row];
            return true;
        }

        public bool TryGetExclusiveColumnWidth(int column, out float width)
        {
            if (!HasExclusiveColumnWidth(column))
            {
                width = 0f;
                return false;
            }

            width = _columnWidths[column];
            return true;
        }

        public bool TryGetExclusiveFieldColumnWidth(int layoutColumn, out float width)
        {
            if (!HasExclusiveFieldColumnWidth(layoutColumn))
            {
                width = 0f;
                return false;
            }

            width = _fieldColumnWidths[layoutColumn];
            return true;
        }

        public void SetColumnWidth(int column, float width)
        {
            EnsureColumns(Mathf.Max(column + 1, _columnWidths != null ? _columnWidths.Length : 0));
            if (_columnWidths == null || column < 0 || column >= _columnWidths.Length)
                return;
            _columnExclusive[column] = true;
            _columnWidths[column] = ClampColumnWidth(width);
        }

        public void SetFieldColumnWidth(int layoutColumn, float width)
        {
            EnsureFieldColumns(Mathf.Max(layoutColumn + 1, _fieldColumnWidths != null ? _fieldColumnWidths.Length : 0));
            if (_fieldColumnWidths == null || layoutColumn < 0 || layoutColumn >= _fieldColumnWidths.Length)
                return;
            _fieldColumnExclusive[layoutColumn] = true;
            _fieldColumnWidths[layoutColumn] = ClampColumnWidth(width);
        }

        public void SetRowHeight(int row, float height)
        {
            EnsureRows(Mathf.Max(row + 1, _rowHeights != null ? _rowHeights.Length : 0));
            if (_rowHeights == null || row < 0 || row >= _rowHeights.Length)
                return;
            _rowExclusive[row] = true;
            _rowHeights[row] = ClampRowHeight(height);
        }

        public void ClearRowHeight(int row)
        {
            if (!HasExclusiveRowHeight(row))
                return;
            _rowExclusive[row] = false;
            _rowHeights[row] = 0f;
        }

        public void ClearColumnWidth(int column)
        {
            if (!HasExclusiveColumnWidth(column))
                return;
            _columnExclusive[column] = false;
            _columnWidths[column] = 0f;
        }

        public void ClearFieldColumnWidth(int layoutColumn)
        {
            if (!HasExclusiveFieldColumnWidth(layoutColumn))
                return;
            _fieldColumnExclusive[layoutColumn] = false;
            _fieldColumnWidths[layoutColumn] = 0f;
        }

        public void InsertColumnSize(int index)
        {
            InsertSlot(ref _columnExclusive, ref _columnWidths, index, false, 0f);
        }

        public void InsertFieldColumnGroup(int layoutIndex, int count)
        {
            if (count < 1)
                count = 1;
            for (int i = 0; i < count; i++)
                InsertSlot(ref _fieldColumnExclusive, ref _fieldColumnWidths, layoutIndex + i, false, 0f);
        }

        public void InsertRowSize(int index)
        {
            InsertSlot(ref _rowExclusive, ref _rowHeights, index, false, 0f);
        }

        /// <summary>复制行后，新行插在源行后面。源行有专属行高时，新行带上同样的专属行高。</summary>
        public void DuplicateRowSize(int row)
        {
            bool exclusive = HasExclusiveRowHeight(row);
            float height = exclusive ? _rowHeights[row] : 0f;
            InsertSlot(ref _rowExclusive, ref _rowHeights, row + 1, exclusive, height);
        }

        public void RemoveColumnSize(int index)
        {
            RemoveSlot(ref _columnExclusive, ref _columnWidths, index);
        }

        public void RemoveFieldColumnGroup(int layoutIndex, int count)
        {
            if (count < 1)
                count = 1;
            for (int i = 0; i < count; i++)
                RemoveSlot(ref _fieldColumnExclusive, ref _fieldColumnWidths, layoutIndex);
        }

        public void RemoveRowSize(int index)
        {
            RemoveSlot(ref _rowExclusive, ref _rowHeights, index);
        }

        public void MoveColumnSize(int from, int to)
        {
            MoveSlot(_columnExclusive, _columnWidths, from, to);
        }

        public void MoveFieldColumnGroup(int fromView, int toView, TableColumnLayout layout)
        {
            if (layout == null || fromView == toView)
                return;

            int fromStart = layout.StoredViewStart(fromView);
            int count = layout.StoredFieldCount(fromView);
            if (count < 1)
                count = 1;

            bool[] exclusive = new bool[count];
            float[] widths = new float[count];
            for (int i = 0; i < count; i++)
            {
                int index = fromStart + i;
                exclusive[i] = HasExclusiveFieldColumnWidth(index);
                widths[i] = exclusive[i] ? _fieldColumnWidths[index] : 0f;
            }

            for (int i = 0; i < count; i++)
                RemoveSlot(ref _fieldColumnExclusive, ref _fieldColumnWidths, fromStart);

            int toStart = layout.StoredViewStart(toView);
            if (fromView < toView)
                toStart -= count;
            if (toStart < 0)
                toStart = 0;

            for (int i = 0; i < count; i++)
                InsertSlot(ref _fieldColumnExclusive, ref _fieldColumnWidths, toStart + i, exclusive[i], widths[i]);
        }

        public void MoveRowSize(int from, int to)
        {
            MoveSlot(_rowExclusive, _rowHeights, from, to);
        }

        /// <summary>前 <paramref name="count"/> 条视图列占用的宽度，含每列后面的网格线。</summary>
        public float ColumnOffset(int count)
        {
            float width = 0f;
            if (count <= 0)
                return 0f;
            for (int c = 0; c < count; c++)
                width += ColumnWidth(c) + GridLine;
            return width;
        }

        /// <summary>前 <paramref name="count"/> 条布局列占用的宽度，含每列后面的网格线。</summary>
        public float FieldColumnOffset(int count)
        {
            if (!_expandFields)
                return ColumnOffset(count);

            float width = 0f;
            if (count <= 0)
                return 0f;
            for (int c = 0; c < count; c++)
                width += FieldColumnWidth(c) + GridLine;
            return width;
        }

        public float FieldColumnContentWidth(int layoutCount)
        {
            return FieldColumnOffset(layoutCount);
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

        public static float ClampRowHeight(float height)
        {
            return Mathf.Clamp(height, MinRowHeight, MaxRowHeight);
        }

        public static float ClampColumnWidth(float width)
        {
            return Mathf.Clamp(width, MinColumnWidth, MaxColumnWidth);
        }

        static void ClearExclusive(bool[] exclusive)
        {
            if (exclusive == null)
                return;
            for (int i = 0; i < exclusive.Length; i++)
                exclusive[i] = false;
        }

        static void InsertSlot(ref bool[] exclusive, ref float[] values, int index, bool hasExclusive, float value)
        {
            int count = values != null ? values.Length : 0;
            if (index < 0)
                index = 0;
            if (index > count)
                index = count;

            bool[] nextExclusive = new bool[count + 1];
            float[] nextValues = new float[count + 1];
            for (int i = 0; i < index; i++)
            {
                nextExclusive[i] = exclusive != null && exclusive[i];
                nextValues[i] = values[i];
            }

            nextExclusive[index] = hasExclusive;
            nextValues[index] = value;
            for (int i = index; i < count; i++)
            {
                nextExclusive[i + 1] = exclusive != null && exclusive[i];
                nextValues[i + 1] = values[i];
            }

            exclusive = nextExclusive;
            values = nextValues;
        }

        static void RemoveSlot(ref bool[] exclusive, ref float[] values, int index)
        {
            if (values == null || index < 0 || index >= values.Length)
                return;

            bool[] nextExclusive = new bool[values.Length - 1];
            float[] nextValues = new float[values.Length - 1];
            for (int i = 0, write = 0; i < values.Length; i++)
            {
                if (i == index)
                    continue;
                nextExclusive[write] = exclusive != null && exclusive[i];
                nextValues[write] = values[i];
                write++;
            }

            exclusive = nextExclusive;
            values = nextValues;
        }

        static void MoveSlot(bool[] exclusive, float[] values, int from, int to)
        {
            if (values == null || from == to)
                return;
            if (from < 0 || to < 0 || from >= values.Length || to >= values.Length)
                return;

            bool exclusiveValue = exclusive != null && exclusive[from];
            float value = values[from];
            if (from < to)
            {
                for (int i = from; i < to; i++)
                {
                    values[i] = values[i + 1];
                    if (exclusive != null)
                        exclusive[i] = exclusive[i + 1];
                }
            }
            else
            {
                for (int i = from; i > to; i--)
                {
                    values[i] = values[i - 1];
                    if (exclusive != null)
                        exclusive[i] = exclusive[i - 1];
                }
            }

            values[to] = value;
            if (exclusive != null)
                exclusive[to] = exclusiveValue;
        }
    }
}
