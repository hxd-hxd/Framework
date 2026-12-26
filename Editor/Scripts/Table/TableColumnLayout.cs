using System.Collections.Generic;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 视图列到布局列的映射。关闭展开时一条视图列就是一条布局列。
    /// 打开后，每条视图列按单元格申报的字段拆成多条字段列。虚列沿用同一套字段数，网格才对齐。
    /// </summary>
    public sealed class TableColumnLayout
    {
        readonly List<int> _storedFieldCounts = new List<int>(16);
        readonly List<int> _mappedFieldCounts = new List<int>(16);
        readonly List<int> _viewStarts = new List<int>(16);
        readonly List<int> _layoutView = new List<int>(32);
        readonly List<int> _layoutField = new List<int>(32);
        readonly List<GUIContent> _names = new List<GUIContent>(8);
        readonly List<List<GUIContent>> _viewNames = new List<List<GUIContent>>(16);

        bool _expand;
        int _viewCount;
        int _layoutCount;

        public bool Expand
        {
            get { return _expand; }
        }

        public int ViewCount
        {
            get { return _viewCount; }
        }

        public int LayoutCount
        {
            get { return _layoutCount; }
        }

        /// <summary>按单元格申报字段数累计的槽位数。未展开时也用它保存字段列宽。</summary>
        public int StoredLayoutCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _storedFieldCounts.Count; i++)
                    count += StoredFieldCount(i);
                return count;
            }
        }

        /// <summary>按当前视图列数和单元格字段名单重建映射。</summary>
        public void Rebuild(bool expand, int viewColumnCount, TableCellView cell)
        {
            if (viewColumnCount < 0)
                viewColumnCount = 0;

            _expand = expand;
            _viewCount = viewColumnCount;
            _layoutCount = 0;
            _storedFieldCounts.Clear();
            _mappedFieldCounts.Clear();
            _viewStarts.Clear();
            _layoutView.Clear();
            _layoutField.Clear();
            EnsureViewNameSlots(viewColumnCount);

            for (int view = 0; view < viewColumnCount; view++)
            {
                List<GUIContent> names = _viewNames[view];
                names.Clear();
                if (cell != null)
                    cell.CopyViewColumnFieldNames(view, names);

                int stored = names.Count > 0 ? names.Count : 1;
                int mapped = expand ? stored : 1;
                _storedFieldCounts.Add(stored);
                _mappedFieldCounts.Add(mapped);
                _viewStarts.Add(_layoutCount);

                for (int field = 0; field < mapped; field++)
                {
                    _layoutView.Add(view);
                    _layoutField.Add(expand ? field : 0);
                    _layoutCount++;
                }
            }
        }

        public int StoredFieldCount(int viewColumn)
        {
            if (viewColumn < 0 || viewColumn >= _storedFieldCounts.Count)
                return 1;
            int count = _storedFieldCounts[viewColumn];
            return count < 1 ? 1 : count;
        }

        public int MappedFieldCount(int viewColumn)
        {
            if (viewColumn < 0 || viewColumn >= _mappedFieldCounts.Count)
                return 1;
            int count = _mappedFieldCounts[viewColumn];
            return count < 1 ? 1 : count;
        }

        public int ViewStart(int viewColumn)
        {
            if (viewColumn <= 0)
                return 0;
            if (viewColumn >= _viewStarts.Count)
                return _layoutCount;
            return _viewStarts[viewColumn];
        }

        /// <summary>展开时按字段数累计的布局起点。插删移列时即使当前未展开也用它移动字段列宽。</summary>
        public int StoredViewStart(int viewColumn)
        {
            if (viewColumn <= 0)
                return 0;

            int start = 0;
            int limit = viewColumn < _storedFieldCounts.Count ? viewColumn : _storedFieldCounts.Count;
            for (int i = 0; i < limit; i++)
                start += StoredFieldCount(i);
            if (viewColumn > _storedFieldCounts.Count)
                start += viewColumn - _storedFieldCounts.Count;
            return start;
        }

        public int TypicalStoredFieldCount()
        {
            if (_storedFieldCounts.Count == 0)
                return 1;
            return StoredFieldCount(0);
        }

        public int ViewColumnOf(int layoutColumn)
        {
            if (layoutColumn < 0 || layoutColumn >= _layoutView.Count)
                return -1;
            return _layoutView[layoutColumn];
        }

        public int FieldIndexOf(int layoutColumn)
        {
            if (layoutColumn < 0 || layoutColumn >= _layoutField.Count)
                return 0;
            return _layoutField[layoutColumn];
        }

        public GUIContent FieldName(int viewColumn, int fieldIndex)
        {
            if (viewColumn < 0 || viewColumn >= _viewNames.Count)
                return GUIContent.none;
            List<GUIContent> names = _viewNames[viewColumn];
            if (fieldIndex < 0 || fieldIndex >= names.Count)
                return GUIContent.none;
            GUIContent name = names[fieldIndex];
            return name ?? GUIContent.none;
        }

        public int LayoutColumnAt(float position, TableMetrics metrics)
        {
            if (_layoutCount <= 0 || metrics == null)
                return -1;
            if (position < 0f)
                return 0;

            float cursor = 0f;
            for (int i = 0; i < _layoutCount; i++)
            {
                float size = metrics.FieldColumnWidth(i);
                if (position < cursor + size + TableMetrics.GridLine)
                    return i;
                cursor += size + TableMetrics.GridLine;
            }

            return _layoutCount - 1;
        }

        void EnsureViewNameSlots(int viewColumnCount)
        {
            while (_viewNames.Count < viewColumnCount)
                _viewNames.Add(new List<GUIContent>(8));
        }
    }
}
