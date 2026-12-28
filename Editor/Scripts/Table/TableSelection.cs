using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    public enum HeaderMark
    {
        None,
        Partial,
        Full,
    }

    enum TableSelectionKind
    {
        None,
        Cell,
        Row,
        Column,
        All,
    }

    /// <summary>
    /// 单元格、整行、整列和全表选区。整行、整列、全表只做标记，所属格子视为选中。
    /// 取消其中个别格子时写入对应黑名单。点击表头选中整行或整列，按住拖动连续选，Ctrl 追加。
    /// 按住 Shift 再点击，从当前锚点扩到这一格、这一行或这一列，效果和拖拽相同。Ctrl+Shift 在已有选区上追加这一段。
    /// 方向键移动焦点。按住 Shift 再按方向键，效果和从锚点拖到新焦点一样。按住 Ctrl 再按方向键，效果和 Ctrl 点击目标格一样。
    /// 点在字段上时不抢走 Unity 的控件，只记录选区；从字段拖到别的格子才开始框选。
    /// 虚格第一次点击只选中。再次点击已经是焦点的虚格，且没有按 Ctrl 或 Shift 时，松手才创建这一格。
    /// </summary>
    public sealed class TableSelection
    {
        /// <summary>详情栏批量改已有实格的上限。超过后只改焦点格。</summary>
        public const int BulkEditLimit = 256;

        readonly TableMetrics _metrics;
        readonly HashSet<long> _selectedCells = new HashSet<long>();
        readonly HashSet<int> _selectedRows = new HashSet<int>();
        readonly HashSet<int> _selectedColumns = new HashSet<int>();
        readonly HashSet<long> _allBlacklist = new HashSet<long>();
        readonly Dictionary<int, HashSet<long>> _rowBlacklists = new Dictionary<int, HashSet<long>>();
        readonly Dictionary<int, HashSet<long>> _columnBlacklists = new Dictionary<int, HashSet<long>>();
        readonly List<long> _selectionSwap = new List<long>();
        readonly List<int> _indexSwap = new List<int>();
        readonly SelectionSnapshot _selectionBase = new SelectionSnapshot();
        readonly SelectionSnapshot _working = new SelectionSnapshot();

        bool _selectAll;
        int _selectedRow = -1;
        int _selectedCol = -1;
        int _viewRowCount;
        int _viewColumnCount;
        TableSelectionKind _dragKind;
        int _dragId;
        int _anchorRow = -1;
        int _anchorCol = -1;
        int _extentRow = -1;
        int _extentCol = -1;
        int _pressRow = -1;
        int _pressCol = -1;
        TableSelectionKind _rangeKind;
        int _focusRowBackup = -1;
        int _focusColBackup = -1;
        Vector2 _dragStart;
        bool _dragging;
        bool _fromField;
        bool _additive;
        bool _extendRange;
        bool _createFocusedHole;
        bool _keyboardExtending;
        bool _keyboardAdditive;
        bool _pressedAxisMarked;
        bool _pressedAxisHadBlacklist;

        Vector2 _scroll;
        Rect _columnHeaderView;
        Rect _rowHeaderView;
        Rect _scrollViewport;

        public Action Changed;
        public Action Repaint;

        public TableSelection(TableMetrics metrics)
        {
            _metrics = metrics;
        }

        public int FocusRow
        {
            get { return _selectedRow; }
        }

        public int FocusColumn
        {
            get { return _selectedCol; }
        }

        public bool HasSelection
        {
            get
            {
                return _selectAll
                    || _selectedRows.Count > 0
                    || _selectedColumns.Count > 0
                    || _selectedCells.Count > 0;
            }
        }

        public bool SelectAllMarked
        {
            get { return _selectAll; }
        }

        public bool HasAxisMarks
        {
            get { return _selectedRows.Count > 0 || _selectedColumns.Count > 0; }
        }

        public bool HasUnboundedMarks
        {
            get { return _selectAll || HasAxisMarks; }
        }

        public int Count
        {
            get
            {
                if (!HasSelection)
                    return 0;
                if (HasUnboundedMarks)
                    return Math.Max(2, _selectedCells.Count + 2);
                return _selectedCells.Count;
            }
        }

        public int ViewRowCount
        {
            get { return _viewRowCount; }
        }

        public int ViewColumnCount
        {
            get { return _viewColumnCount; }
        }

        public void SetViewSize(int rowCount, int columnCount)
        {
            _viewRowCount = rowCount < 0 ? 0 : rowCount;
            _viewColumnCount = columnCount < 0 ? 0 : columnCount;
        }

        public void SetHitGeometry(Vector2 scroll, Rect columnHeaderView, Rect rowHeaderView, Rect scrollViewport)
        {
            _scroll = scroll;
            _columnHeaderView = columnHeaderView;
            _rowHeaderView = rowHeaderView;
            _scrollViewport = scrollViewport;
        }

        public void Clear()
        {
            bool had = HasSelection || _selectedRow >= 0 || _selectedCol >= 0;
            _selectedRow = -1;
            _selectedCol = -1;
            ClearMarks();
            ResetRange();
            EndDrag();
            if (had)
                Notify();
        }

        public bool IsCellSelected(int row, int column)
        {
            if (row < 0 || column < 0)
                return false;

            long key = PackCell(row, column);
            if (_selectedCells.Contains(key))
                return true;
            if (_selectAll && !_allBlacklist.Contains(key))
                return true;
            if (_selectedRows.Contains(row) && !BlacklistContains(_rowBlacklists, row, key))
                return true;
            if (_selectedColumns.Contains(column) && !BlacklistContains(_columnBlacklists, column, key))
                return true;
            return false;
        }

        /// <summary>当前选区的最小、最大行列。没有选中格时返回 false。全表和整行、整列用当前视口范围，只供绘制和命中。</summary>
        public bool TryGetBounds(out int rowMin, out int columnMin, out int rowMax, out int columnMax)
        {
            rowMin = -1;
            columnMin = -1;
            rowMax = -1;
            columnMax = -1;
            if (!HasSelection)
                return false;

            if (_selectAll)
            {
                if (_viewRowCount <= 0 || _viewColumnCount <= 0)
                    return false;
                rowMin = 0;
                columnMin = 0;
                rowMax = _viewRowCount - 1;
                columnMax = _viewColumnCount - 1;
                return true;
            }

            bool any = false;
            if (_selectedRows.Count > 0 && _viewColumnCount > 0)
            {
                foreach (int row in _selectedRows)
                {
                    IncludeBound(row, 0, ref rowMin, ref columnMin, ref rowMax, ref columnMax, ref any);
                    IncludeBound(row, _viewColumnCount - 1, ref rowMin, ref columnMin, ref rowMax, ref columnMax, ref any);
                }
            }

            if (_selectedColumns.Count > 0 && _viewRowCount > 0)
            {
                foreach (int column in _selectedColumns)
                {
                    IncludeBound(0, column, ref rowMin, ref columnMin, ref rowMax, ref columnMax, ref any);
                    IncludeBound(_viewRowCount - 1, column, ref rowMin, ref columnMin, ref rowMax, ref columnMax, ref any);
                }
            }

            foreach (long key in _selectedCells)
            {
                int row;
                int column;
                UnpackCell(key, out row, out column);
                IncludeBound(row, column, ref rowMin, ref columnMin, ref rowMax, ref columnMax, ref any);
            }

            return any;
        }

        /// <summary>选中格是否铺满其包围矩形。拖动替换只在有限单元格矩形上启用。</summary>
        public bool IsRectangular()
        {
            if (HasUnboundedMarks)
                return false;

            int rowMin;
            int columnMin;
            int rowMax;
            int columnMax;
            if (!TryGetBounds(out rowMin, out columnMin, out rowMax, out columnMax))
                return false;

            int rows = rowMax - rowMin + 1;
            int columns = columnMax - columnMin + 1;
            if (_selectedCells.Count != rows * columns)
                return false;

            for (int row = rowMin; row <= rowMax; row++)
            {
                for (int column = columnMin; column <= columnMax; column++)
                {
                    if (!IsCellSelected(row, column))
                        return false;
                }
            }

            return true;
        }

        /// <summary>把当前视口里选中的格子抄到调用方的列表里。行列交错存放：row, column, row, column。</summary>
        public void CopySelectedCells(List<int> destination)
        {
            if (destination == null)
                return;

            destination.Clear();
            if (!HasUnboundedMarks)
            {
                foreach (long key in _selectedCells)
                {
                    int row;
                    int column;
                    UnpackCell(key, out row, out column);
                    destination.Add(row);
                    destination.Add(column);
                }
                return;
            }

            for (int row = 0; row < _viewRowCount; row++)
            {
                for (int column = 0; column < _viewColumnCount; column++)
                {
                    if (!IsCellSelected(row, column))
                        continue;
                    destination.Add(row);
                    destination.Add(column);
                }
            }
        }

        /// <summary>
        /// 当前选中格数量，含虚格。有限框选直接数集合；整行、整列、全表按当前视口计数。
        /// stopAfter 大于 0 时达到该数量就提前结束。
        /// </summary>
        public int CountSelectedCells(int stopAfter)
        {
            if (!HasSelection)
                return 0;

            if (!HasUnboundedMarks)
            {
                int finite = _selectedCells.Count;
                if (stopAfter > 0 && finite >= stopAfter)
                    return stopAfter;
                return finite;
            }

            int count = 0;
            for (int row = 0; row < _viewRowCount; row++)
            {
                for (int column = 0; column < _viewColumnCount; column++)
                {
                    if (!IsCellSelected(row, column))
                        continue;
                    count++;
                    if (stopAfter > 0 && count >= stopAfter)
                        return count;
                }
            }

            return count;
        }

        /// <summary>收集当前选中格，含虚格。有限框选走格子集合；整行、整列、全表按当前视口收集。</summary>
        public void CollectSelectedCells(List<int> rows, List<int> columns)
        {
            if (rows == null || columns == null)
                return;

            rows.Clear();
            columns.Clear();
            if (!HasSelection)
                return;

            if (!HasUnboundedMarks)
            {
                foreach (long key in _selectedCells)
                {
                    int row;
                    int column;
                    UnpackCell(key, out row, out column);
                    rows.Add(row);
                    columns.Add(column);
                }
                return;
            }

            for (int row = 0; row < _viewRowCount; row++)
            {
                for (int column = 0; column < _viewColumnCount; column++)
                {
                    if (!IsCellSelected(row, column))
                        continue;
                    rows.Add(row);
                    columns.Add(column);
                }
            }
        }

        /// <summary>统计模型里已有且被选中的实格。达到 stopAfter 后提前结束。</summary>
        public int CountExistingSelected(ITableModel model, int stopAfter)
        {
            if (model == null || !HasSelection)
                return 0;

            int count = 0;
            int rowCount = model.RowCount;
            int columnCount = model.ColumnCount;
            for (int row = 0; row < rowCount; row++)
            {
                for (int column = 0; column < columnCount; column++)
                {
                    if (!IsCellSelected(row, column) || !model.HasCell(row, column))
                        continue;
                    count++;
                    if (stopAfter > 0 && count >= stopAfter)
                        return count;
                }
            }

            return count;
        }

        /// <summary>收集已有实格。超过 limit 时只留下焦点格，并返回 false。</summary>
        public bool CollectExistingSelected(ITableModel model, List<int> rows, List<int> columns, int limit)
        {
            if (rows == null || columns == null)
                return false;

            rows.Clear();
            columns.Clear();
            if (model == null || !HasSelection)
                return true;

            int rowCount = model.RowCount;
            int columnCount = model.ColumnCount;
            for (int row = 0; row < rowCount; row++)
            {
                for (int column = 0; column < columnCount; column++)
                {
                    if (!IsCellSelected(row, column) || !model.HasCell(row, column))
                        continue;
                    rows.Add(row);
                    columns.Add(column);
                    if (limit > 0 && rows.Count > limit)
                    {
                        rows.Clear();
                        columns.Clear();
                        if (_selectedRow >= 0 && _selectedCol >= 0 && model.HasCell(_selectedRow, _selectedCol))
                        {
                            rows.Add(_selectedRow);
                            columns.Add(_selectedCol);
                        }
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>有限单元格选区里被选中的格子，含虚格。整行、整列、全表不走这条。</summary>
        public void CollectFiniteSelected(List<int> rows, List<int> columns)
        {
            if (rows == null || columns == null)
                return;

            rows.Clear();
            columns.Clear();
            if (HasUnboundedMarks)
                return;

            foreach (long key in _selectedCells)
            {
                int row;
                int column;
                UnpackCell(key, out row, out column);
                rows.Add(row);
                columns.Add(column);
            }
        }

        /// <summary>打开后选区文字里的“行”“列”对调，和表头一致。</summary>
        public bool SwapRowColumn { get; set; }

        string RowAxisTitle
        {
            get { return SwapRowColumn ? "列" : "行"; }
        }

        string ColumnAxisTitle
        {
            get { return SwapRowColumn ? "行" : "列"; }
        }

        public string FormatSelectionLabel()
        {
            string focus = _selectedRow >= 0 && _selectedCol >= 0
                ? RowAxisTitle + " " + (_selectedRow + 1) + "    " + ColumnAxisTitle + " " + (_selectedCol + 1)
                : string.Empty;

            if (_selectAll)
            {
                string text = "已选全表";
                if (_allBlacklist.Count > 0)
                    text += "    排除 " + _allBlacklist.Count + " 格";
                return string.IsNullOrEmpty(focus) ? text : text + "    " + focus;
            }

            if (HasAxisMarks)
            {
                string text = string.Empty;
                if (_selectedRows.Count > 0)
                    text = "已选 " + _selectedRows.Count + " " + RowAxisTitle;
                if (_selectedColumns.Count > 0)
                {
                    if (text.Length > 0)
                        text += "    ";
                    text += "已选 " + _selectedColumns.Count + " " + ColumnAxisTitle;
                }

                int excluded = CountAxisBlacklist();
                if (excluded > 0)
                    text += "    排除 " + excluded + " 格";
                return string.IsNullOrEmpty(focus) ? text : text + "    " + focus;
            }

            if (_selectedCells.Count > 1)
                return "已选 " + _selectedCells.Count + " 格    " + focus;
            return focus;
        }

        /// <summary>选中一块矩形，并把焦点放到指定格。焦点不在矩形内时改到左上角。</summary>
        public void SelectRange(int row0, int column0, int row1, int column1, int focusRow, int focusColumn)
        {
            ClearMarks();
            AddBlock(TableSelectionKind.Cell, row0, column0, row1, column1);
            if (!HasSelection)
            {
                _selectedRow = -1;
                _selectedCol = -1;
                ResetRange();
                Notify();
                return;
            }

            int rowMin;
            int columnMin;
            int rowMax;
            int columnMax;
            TryGetBounds(out rowMin, out columnMin, out rowMax, out columnMax);
            _selectedRow = focusRow;
            _selectedCol = focusColumn;
            if (!IsCellSelected(_selectedRow, _selectedCol))
            {
                _selectedRow = rowMin;
                _selectedCol = columnMin;
            }

            RememberRange(TableSelectionKind.Cell, rowMin, columnMin, rowMax, columnMax);
            Notify();
        }

        public void SelectAll()
        {
            ApplySelectAll();
            Notify();
        }

        /// <summary>按当前滚动和视口，把窗口坐标落到格子上。拖动替换在滚动结束后用这一套命中。</summary>
        public bool TryHitCell(Vector2 mouse, out int row, out int column)
        {
            row = -1;
            column = -1;
            float originX = _scrollViewport.width > 1f ? _scrollViewport.x : _columnHeaderView.x;
            float originY = _scrollViewport.height > 1f ? _scrollViewport.y : _rowHeaderView.y;
            column = HitAxis(mouse.x - originX + _scroll.x, _viewColumnCount, true);
            row = HitAxis(mouse.y - originY + _scroll.y, _viewRowCount, false);
            return row >= 0 && column >= 0;
        }

        public Vector2 Scroll
        {
            get { return _scroll; }
        }

        public Rect ScrollViewport
        {
            get { return _scrollViewport; }
        }

        public HeaderMark AllMark()
        {
            if (!_selectAll)
                return HasSelection ? HeaderMark.Partial : HeaderMark.None;
            return _allBlacklist.Count > 0 ? HeaderMark.Partial : HeaderMark.Full;
        }

        public HeaderMark RowMark(int row)
        {
            if (row < 0)
                return HeaderMark.None;

            if (_selectedRows.Contains(row))
                return BlacklistEmpty(_rowBlacklists, row) ? HeaderMark.Full : HeaderMark.Partial;

            if (_selectAll)
                return BlacklistHasRow(_allBlacklist, row) ? HeaderMark.Partial : HeaderMark.Full;

            if (RowHasSelectedCell(row))
                return HeaderMark.Partial;
            return HeaderMark.None;
        }

        public HeaderMark ColumnMark(int column)
        {
            if (column < 0)
                return HeaderMark.None;

            if (_selectedColumns.Contains(column))
                return BlacklistEmpty(_columnBlacklists, column) ? HeaderMark.Full : HeaderMark.Partial;

            if (_selectAll)
                return BlacklistHasColumn(_allBlacklist, column) ? HeaderMark.Partial : HeaderMark.Full;

            if (ColumnHasSelectedCell(column))
                return HeaderMark.Partial;
            return HeaderMark.None;
        }

        public void PressCell(Rect rect, int row, int column, bool blocked, bool fromField)
        {
            HandlePress(rect, TableSelectionKind.Cell, row, column, blocked, fromField);
        }

        public void PressRow(Rect rect, int row, bool blocked)
        {
            HandlePress(rect, TableSelectionKind.Row, row, 0, blocked, false);
        }

        public void PressColumn(Rect rect, int column, bool blocked)
        {
            HandlePress(rect, TableSelectionKind.Column, 0, column, blocked, false);
        }

        public void PressAll(Rect rect, bool blocked)
        {
            HandlePress(rect, TableSelectionKind.All, 0, 0, blocked, false);
        }

        public void Move(KeyCode keyCode, int rowCount, int columnCount)
        {
            Move(keyCode, rowCount, columnCount, false, false);
        }

        /// <summary>
        /// 方向键改选区。无修饰键时只留新焦点这一格。
        /// Shift 从当前锚点扩到新端点，和拖拽相同。Ctrl 切换目标格，和 Ctrl 点击相同。
        /// Ctrl+Shift 在已有选区上追加这一段范围，和 Ctrl 拖拽相同。
        /// </summary>
        public void Move(KeyCode keyCode, int rowCount, int columnCount, bool control, bool shift)
        {
            if (rowCount <= 0 || columnCount <= 0)
                return;

            if (_selectedRow < 0 || _selectedCol < 0)
            {
                SetOnlyCell(0, 0);
                return;
            }

            if (!control && !shift)
            {
                int nextRow = _selectedRow;
                int nextColumn = _selectedCol;
                StepIndex(keyCode, rowCount, columnCount, ref nextRow, ref nextColumn);
                SetOnlyCell(nextRow, nextColumn);
                return;
            }

            if (shift)
            {
                MoveExtent(keyCode, rowCount, columnCount, control);
                return;
            }

            int rowIndex = _selectedRow;
            int columnIndex = _selectedCol;
            StepIndex(keyCode, rowCount, columnCount, ref rowIndex, ref columnIndex);
            if (rowIndex == _selectedRow && columnIndex == _selectedCol)
                return;

            Toggle(TableSelectionKind.Cell, rowIndex, columnIndex);
        }

        public void SetOnlyCell(int row, int column)
        {
            ClearMarks();
            _selectedRow = row;
            _selectedCol = column;
            if (row >= 0 && column >= 0)
                _selectedCells.Add(PackCell(row, column));
            RememberRange(TableSelectionKind.Cell, row, column, row, column);
            Notify();
        }

        public void FocusPointerCell(int row, int column)
        {
            if (!IsCellSelected(row, column))
                SetOnlyCell(row, column);
            else
            {
                _selectedRow = row;
                _selectedCol = column;
                RememberRange(TableSelectionKind.Cell, row, column, row, column);
                Notify();
            }
        }

        public void FocusPointerRow(int row)
        {
            if (!_selectedRows.Contains(row) || _selectAll)
            {
                _dragKind = TableSelectionKind.Row;
                _anchorRow = row;
                _anchorCol = 0;
                _additive = false;
                ApplySelectionRange(row, 0);
                FocusFromAnchor();
                RememberRange(TableSelectionKind.Row, row, 0, row, 0);
                _dragKind = TableSelectionKind.None;
                return;
            }

            _selectedRow = row;
            if (_viewColumnCount > 0 && (_selectedCol < 0 || _selectedCol >= _viewColumnCount))
                _selectedCol = 0;
            RememberRange(TableSelectionKind.Row, row, 0, row, 0);
            Notify();
        }

        public void FocusPointerColumn(int column)
        {
            if (!_selectedColumns.Contains(column) || _selectAll)
            {
                _dragKind = TableSelectionKind.Column;
                _anchorRow = 0;
                _anchorCol = column;
                _additive = false;
                ApplySelectionRange(0, column);
                FocusFromAnchor();
                RememberRange(TableSelectionKind.Column, 0, column, 0, column);
                _dragKind = TableSelectionKind.None;
                return;
            }

            _selectedCol = column;
            if (_viewRowCount > 0 && (_selectedRow < 0 || _selectedRow >= _viewRowCount))
                _selectedRow = 0;
            RememberRange(TableSelectionKind.Column, 0, column, 0, column);
            Notify();
        }

        public void AfterDeleteRow(int row, int newRowCount)
        {
            if (newRowCount <= 0)
            {
                Clear();
                return;
            }

            if (_selectedRow > row)
                _selectedRow--;
            else if (_selectedRow >= newRowCount)
                _selectedRow = newRowCount - 1;

            RemapMarks(value => MapRemovedIndex(value, row), value => value);
            RemapRange(value => MapRemovedIndex(value, row), value => value);
            EnsureFocusInSelection();
            RepairRange();
            Notify();
        }

        public void AfterDeleteColumn(int column, int newColumnCount)
        {
            RemapMarks(value => value, value => MapRemovedIndex(value, column));
            _selectedCol = MapRemovedIndex(_selectedCol, column);
            if (_selectedCol < 0)
            {
                _selectedCol = newColumnCount > 0 ? Mathf.Clamp(column, 0, newColumnCount - 1) : -1;
                if (newColumnCount <= 0)
                    _selectedRow = -1;
            }

            RemapRange(value => value, value => MapRemovedIndex(value, column));
            EnsureFocusInSelection();
            RepairRange();
            Notify();
        }

        public void AfterMoveRow(int from, int to)
        {
            _selectedRow = AdjustMovedIndex(_selectedRow, from, to);
            RemapMarks(value => AdjustMovedIndex(value, from, to), value => value);
            RemapRange(value => AdjustMovedIndex(value, from, to), value => value);
            EnsureFocusInSelection();
            RepairRange();
            Notify();
        }

        public void AfterMoveColumn(int from, int to)
        {
            _selectedCol = AdjustMovedIndex(_selectedCol, from, to);
            RemapMarks(value => value, value => AdjustMovedIndex(value, from, to));
            RemapRange(value => value, value => AdjustMovedIndex(value, from, to));
            EnsureFocusInSelection();
            RepairRange();
            Notify();
        }

        public void Clamp(int rowCount, int columnCount)
        {
            if (rowCount < 0)
                rowCount = 0;
            if (columnCount < 0)
                columnCount = 0;

            if (rowCount == 0)
            {
                if (HasSelection || _selectedRow >= 0 || _selectedCol >= 0)
                {
                    _selectedRow = -1;
                    _selectedCol = -1;
                    ClearMarks();
                    ResetRange();
                    Notify();
                }
                return;
            }

            bool changed = false;
            if (_selectedRow >= rowCount)
            {
                _selectedRow = rowCount - 1;
                changed = true;
            }

            if (columnCount <= 0)
            {
                if (_selectedCol != -1)
                {
                    _selectedCol = -1;
                    changed = true;
                }
            }
            else if (_selectedCol >= columnCount)
            {
                _selectedCol = columnCount - 1;
                changed = true;
            }

            changed |= ClampIndexSet(_selectedRows, rowCount);
            changed |= ClampIndexSet(_selectedColumns, columnCount);
            changed |= ClampBlacklistMap(_rowBlacklists, rowCount, columnCount, true);
            changed |= ClampBlacklistMap(_columnBlacklists, rowCount, columnCount, false);
            changed |= ClampCellSet(_selectedCells, rowCount, columnCount);
            changed |= ClampCellSet(_allBlacklist, rowCount, columnCount);

            if (!HasSelection)
            {
                if (changed)
                    Notify();
                return;
            }

            RepairRange();
            if (changed)
                Notify();
        }

        /// <summary>
        /// 松开鼠标时，若这次点的是按下前已经选中的焦点虚格，才通过 createCell 新建。
        /// 拖拽、Ctrl、Shift、表头和方向键都不会创建。从字段按下时不吃掉事件，除非已经拖成框选。
        /// </summary>
        public void UpdateDrag(ITableModel model, Action<int, int> createCell)
        {
            if (_dragId == 0)
                return;

            bool owns = GUIUtility.hotControl == _dragId;
            if (!owns && !_fromField)
                return;

            UnityEngine.Event current = UnityEngine.Event.current;
            if (current.type == UnityEngine.EventType.KeyDown && current.keyCode == KeyCode.Escape)
            {
                RestoreSelectionBase();
                EndDrag();
                current.Use();
                if (Repaint != null)
                    Repaint();
                return;
            }

            bool draggingEvent = current.type == UnityEngine.EventType.MouseDrag
                || (_fromField && current.rawType == UnityEngine.EventType.MouseDrag);
            if (draggingEvent)
            {
                if (_dragKind == TableSelectionKind.All)
                    return;

                if (_fromField && !_dragging)
                {
                    int nextRow;
                    int nextColumn;
                    if (TryHit(current.mousePosition, out nextRow, out nextColumn)
                        && (nextRow != _pressRow || nextColumn != _pressCol))
                    {
                        _dragging = true;
                        GUIUtility.hotControl = _dragId;
                        GUIUtility.keyboardControl = 0;
                        EditorGUIUtility.editingTextField = false;
                        FocusFromAnchor();
                        ApplySelectionRange(nextRow, nextColumn);
                        current.Use();
                        if (Repaint != null)
                            Repaint();
                    }
                    return;
                }

                if (!_dragging && (current.mousePosition - _dragStart).sqrMagnitude >= 25f)
                {
                    _dragging = true;
                    FocusFromAnchor();
                }

                int row;
                int column;
                if (_dragging && TryHit(current.mousePosition, out row, out column))
                    ApplySelectionRange(row, column);
                if (_dragging)
                {
                    current.Use();
                    if (Repaint != null)
                        Repaint();
                }
                return;
            }

            if (current.rawType != UnityEngine.EventType.MouseUp || current.button != 0)
                return;

            bool fromField = _fromField;
            bool wasDragging = _dragging;
            bool createHole = !wasDragging
                && _createFocusedHole
                && !current.control
                && !current.shift
                && model != null
                && model.CanCreateCell
                && _pressRow >= 0 && _pressRow < _viewRowCount
                && _pressCol >= 0 && _pressCol < _viewColumnCount
                && !model.HasCell(_pressRow, _pressCol);
            int holeRow = _pressRow;
            int holeColumn = _pressCol;
            int hitRow;
            int hitColumn;
            if (wasDragging && _dragKind != TableSelectionKind.All && TryHit(current.mousePosition, out hitRow, out hitColumn))
                ApplySelectionRange(hitRow, hitColumn);
            else if (!wasDragging && !_extendRange && _dragKind != TableSelectionKind.All)
            {
                if (_additive)
                    Toggle(_dragKind, _pressRow, _pressCol);
                else if (_pressedAxisMarked && (_dragKind == TableSelectionKind.Row || _dragKind == TableSelectionKind.Column))
                    ApplyRepeatAxisSelect();
            }

            EndDrag();
            if (wasDragging || !fromField)
                current.Use();
            if (createHole && createCell != null)
                createCell(holeRow, holeColumn);
            else if (Repaint != null)
                Repaint();
        }

        public void EndDrag()
        {
            if (_dragId != 0 && GUIUtility.hotControl == _dragId)
                GUIUtility.hotControl = 0;
            _dragId = 0;
            _dragging = false;
            _fromField = false;
            _dragKind = TableSelectionKind.None;
            _additive = false;
            _extendRange = false;
            _createFocusedHole = false;
            _pressedAxisMarked = false;
            _pressedAxisHadBlacklist = false;
        }

        void HandlePress(Rect rect, TableSelectionKind kind, int row, int column, bool blocked, bool fromField)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive);
            UnityEngine.Event current = UnityEngine.Event.current;
            if (blocked || current.type != UnityEngine.EventType.MouseDown || current.button != 0)
                return;
            if (!rect.Contains(current.mousePosition))
                return;
            if (!fromField && GUIUtility.hotControl != 0)
                return;

            int previousAnchorRow = _anchorRow;
            int previousAnchorCol = _anchorCol;
            TableSelectionKind previousRangeKind = _rangeKind;
            int previousFocusRow = _selectedRow;
            int previousFocusCol = _selectedCol;
            bool extendRange = current.shift && kind != TableSelectionKind.All;
            int anchorRow = row;
            int anchorCol = column;
            if (extendRange)
                ResolveShiftAnchor(kind, previousAnchorRow, previousAnchorCol, previousRangeKind, previousFocusRow, previousFocusCol, row, column, out anchorRow, out anchorCol);

            _dragId = id;
            _dragKind = kind;
            _pressRow = row;
            _pressCol = column;
            _anchorRow = anchorRow;
            _anchorCol = anchorCol;
            _extentRow = row;
            _extentCol = column;
            _rangeKind = kind;
            _keyboardExtending = false;
            _dragStart = current.mousePosition;
            _dragging = false;
            _fromField = fromField;
            _additive = current.control;
            _extendRange = extendRange;
            _createFocusedHole = kind == TableSelectionKind.Cell
                && !fromField
                && !current.control
                && !current.command
                && !current.shift
                && _selectedRow == row
                && _selectedCol == column
                && IsCellSelected(row, column);
            _focusRowBackup = _selectedRow;
            _focusColBackup = _selectedCol;
            CaptureSnapshot(_selectionBase);
            _pressedAxisMarked = false;
            _pressedAxisHadBlacklist = false;
            if (kind == TableSelectionKind.Row)
            {
                _pressedAxisMarked = !_selectAll && _selectedRows.Contains(row);
                _pressedAxisHadBlacklist = !BlacklistEmpty(_rowBlacklists, row);
            }
            else if (kind == TableSelectionKind.Column)
            {
                _pressedAxisMarked = !_selectAll && _selectedColumns.Contains(column);
                _pressedAxisHadBlacklist = !BlacklistEmpty(_columnBlacklists, column);
            }

            if (kind == TableSelectionKind.All)
            {
                ApplySelectAll();
                Notify();
            }
            else if (extendRange || !_additive)
            {
                ApplySelectionRange(row, column);
                FocusFromAnchor();
            }

            if (fromField)
            {
                if (Repaint != null)
                    Repaint();
                return;
            }

            GUIUtility.hotControl = id;
            GUIUtility.keyboardControl = 0;
            EditorGUIUtility.editingTextField = false;
            current.Use();
            if (Repaint != null)
                Repaint();
        }

        void ResolveShiftAnchor(
            TableSelectionKind kind,
            int previousAnchorRow,
            int previousAnchorCol,
            TableSelectionKind previousRangeKind,
            int focusRow,
            int focusColumn,
            int pressRow,
            int pressColumn,
            out int anchorRow,
            out int anchorCol)
        {
            if (previousRangeKind == kind)
            {
                if (kind == TableSelectionKind.Row && previousAnchorRow >= 0)
                {
                    anchorRow = previousAnchorRow;
                    anchorCol = 0;
                    return;
                }

                if (kind == TableSelectionKind.Column && previousAnchorCol >= 0)
                {
                    anchorRow = 0;
                    anchorCol = previousAnchorCol;
                    return;
                }

                if (kind == TableSelectionKind.Cell && previousAnchorRow >= 0 && previousAnchorCol >= 0)
                {
                    anchorRow = previousAnchorRow;
                    anchorCol = previousAnchorCol;
                    return;
                }
            }

            if (kind == TableSelectionKind.Row)
            {
                anchorRow = focusRow >= 0 ? focusRow : pressRow;
                anchorCol = 0;
                return;
            }

            if (kind == TableSelectionKind.Column)
            {
                anchorRow = 0;
                anchorCol = focusColumn >= 0 ? focusColumn : pressColumn;
                return;
            }

            if (focusRow >= 0 && focusColumn >= 0)
            {
                anchorRow = focusRow;
                anchorCol = focusColumn;
                return;
            }

            anchorRow = pressRow;
            anchorCol = pressColumn;
        }

        bool TryHit(Vector2 mouse, out int row, out int column)
        {
            row = _anchorRow;
            column = _anchorCol;
            if (_dragKind == TableSelectionKind.Row)
            {
                row = HitAxis(mouse.y - _rowHeaderView.y + _scroll.y, _viewRowCount, false);
                return row >= 0;
            }

            if (_dragKind == TableSelectionKind.Column)
            {
                column = HitAxis(mouse.x - _columnHeaderView.x + _scroll.x, _viewColumnCount, true);
                return column >= 0;
            }

            float originX = _scrollViewport.width > 1f ? _scrollViewport.x : _columnHeaderView.x;
            float originY = _scrollViewport.height > 1f ? _scrollViewport.y : _rowHeaderView.y;
            column = HitAxis(mouse.x - originX + _scroll.x, _viewColumnCount, true);
            row = HitAxis(mouse.y - originY + _scroll.y, _viewRowCount, false);
            return row >= 0 && column >= 0;
        }

        int HitAxis(float position, int count, bool column)
        {
            if (count <= 0)
                return -1;
            if (position < 0f)
                return 0;

            float cursor = 0f;
            for (int i = 0; i < count; i++)
            {
                float size = column ? _metrics.ColumnWidth(i) : _metrics.RowHeight(i);
                if (position < cursor + size + TableMetrics.GridLine)
                    return i;
                cursor += size + TableMetrics.GridLine;
            }

            return count - 1;
        }

        void ApplySelectionRange(int row, int column)
        {
            if (_additive)
                RestoreSnapshot(_selectionBase);
            else
                ClearMarks();

            AddBlock(_dragKind, _anchorRow, _anchorCol, row, column);
            _extentRow = row;
            _extentCol = column;
            if (_dragKind != TableSelectionKind.None)
                _rangeKind = _dragKind;
            Notify();
        }

        void AddBlock(TableSelectionKind kind, int row0, int column0, int row1, int column1)
        {
            int rowCount = _viewRowCount;
            int columnCount = _viewColumnCount;
            if (kind == TableSelectionKind.All)
            {
                ApplySelectAll();
                return;
            }

            if (kind == TableSelectionKind.Row)
            {
                if (rowCount <= 0)
                    return;
                int from = Mathf.Clamp(Mathf.Min(row0, row1), 0, rowCount - 1);
                int to = Mathf.Clamp(Mathf.Max(row0, row1), 0, rowCount - 1);
                for (int row = from; row <= to; row++)
                    MarkRow(row);
                return;
            }

            if (kind == TableSelectionKind.Column)
            {
                if (columnCount <= 0)
                    return;
                int from = Mathf.Clamp(Mathf.Min(column0, column1), 0, columnCount - 1);
                int to = Mathf.Clamp(Mathf.Max(column0, column1), 0, columnCount - 1);
                for (int column = from; column <= to; column++)
                    MarkColumn(column);
                return;
            }

            if (rowCount <= 0 || columnCount <= 0 || row0 < 0 || column0 < 0 || row1 < 0 || column1 < 0)
                return;

            int rowFrom = Mathf.Clamp(Mathf.Min(row0, row1), 0, rowCount - 1);
            int rowTo = Mathf.Clamp(Mathf.Max(row0, row1), 0, rowCount - 1);
            int columnFrom = Mathf.Clamp(Mathf.Min(column0, column1), 0, columnCount - 1);
            int columnTo = Mathf.Clamp(Mathf.Max(column0, column1), 0, columnCount - 1);
            for (int row = rowFrom; row <= rowTo; row++)
            {
                for (int column = columnFrom; column <= columnTo; column++)
                    SelectCell(row, column);
            }
        }

        void Toggle(TableSelectionKind kind, int row, int column)
        {
            if (kind == TableSelectionKind.All)
            {
                ApplySelectAll();
                Notify();
                return;
            }

            if (kind == TableSelectionKind.Row)
            {
                if (_selectAll)
                    ClearSelectAllKeepFocus();

                if (_selectedRows.Contains(row))
                {
                    if (!BlacklistEmpty(_rowBlacklists, row))
                        ClearBlacklist(_rowBlacklists, row);
                    else
                        UnmarkRow(row);
                }
                else
                    MarkRow(row);

                if (HasSelection)
                {
                    _selectedRow = row;
                    if (_viewColumnCount > 0 && (_selectedCol < 0 || _selectedCol >= _viewColumnCount))
                        _selectedCol = 0;
                    EnsureFocusInSelection();
                }
                else
                {
                    _selectedRow = -1;
                    _selectedCol = -1;
                }

                RememberRange(TableSelectionKind.Row, _selectedRow, 0, _selectedRow, 0);
                Notify();
                return;
            }

            if (kind == TableSelectionKind.Column)
            {
                if (_selectAll)
                    ClearSelectAllKeepFocus();

                if (_selectedColumns.Contains(column))
                {
                    if (!BlacklistEmpty(_columnBlacklists, column))
                        ClearBlacklist(_columnBlacklists, column);
                    else
                        UnmarkColumn(column);
                }
                else
                    MarkColumn(column);

                if (HasSelection)
                {
                    _selectedCol = column;
                    if (_viewRowCount > 0 && (_selectedRow < 0 || _selectedRow >= _viewRowCount))
                        _selectedRow = 0;
                    EnsureFocusInSelection();
                }
                else
                {
                    _selectedRow = -1;
                    _selectedCol = -1;
                }

                RememberRange(TableSelectionKind.Column, 0, _selectedCol, 0, _selectedCol);
                Notify();
                return;
            }

            if (IsCellSelected(row, column))
            {
                DeselectCell(row, column);
                EnsureFocusInSelection();
                RememberRange(TableSelectionKind.Cell, _selectedRow, _selectedCol, _selectedRow, _selectedCol);
                Notify();
                return;
            }

            SelectCell(row, column);
            _selectedRow = row;
            _selectedCol = column;
            RememberRange(TableSelectionKind.Cell, row, column, row, column);
            Notify();
        }

        void ApplyRepeatAxisSelect()
        {
            RestoreSnapshot(_selectionBase);
            _selectedRow = _focusRowBackup;
            _selectedCol = _focusColBackup;
            if (_dragKind == TableSelectionKind.Row)
            {
                int row = _pressRow;
                if (_pressedAxisHadBlacklist)
                    ClearBlacklist(_rowBlacklists, row);
                else
                    UnmarkRow(row);
                RememberRange(TableSelectionKind.Row, row, 0, row, 0);
            }
            else if (_dragKind == TableSelectionKind.Column)
            {
                int column = _pressCol;
                if (_pressedAxisHadBlacklist)
                    ClearBlacklist(_columnBlacklists, column);
                else
                    UnmarkColumn(column);
                RememberRange(TableSelectionKind.Column, 0, column, 0, column);
            }

            if (!HasSelection)
            {
                _selectedRow = -1;
                _selectedCol = -1;
            }
            else
                EnsureFocusInSelection();
            Notify();
        }

        void ApplySelectAll()
        {
            ClearMarks();
            _selectAll = true;
            if (_viewRowCount > 0 && _viewColumnCount > 0)
            {
                if (_selectedRow < 0 || _selectedRow >= _viewRowCount)
                    _selectedRow = 0;
                if (_selectedCol < 0 || _selectedCol >= _viewColumnCount)
                    _selectedCol = 0;
            }

            RememberRange(TableSelectionKind.All, 0, 0, 0, 0);
        }

        void ClearSelectAllKeepFocus()
        {
            _selectAll = false;
            _allBlacklist.Clear();
        }

        void MarkRow(int row)
        {
            if (row < 0)
                return;
            ClearSelectAllKeepFocus();
            _selectedRows.Add(row);
            ClearBlacklist(_rowBlacklists, row);
            RemoveCellsInRow(row);
        }

        void MarkColumn(int column)
        {
            if (column < 0)
                return;
            ClearSelectAllKeepFocus();
            _selectedColumns.Add(column);
            ClearBlacklist(_columnBlacklists, column);
            RemoveCellsInColumn(column);
        }

        void UnmarkRow(int row)
        {
            _selectedRows.Remove(row);
            ClearBlacklist(_rowBlacklists, row);
        }

        void UnmarkColumn(int column)
        {
            _selectedColumns.Remove(column);
            ClearBlacklist(_columnBlacklists, column);
        }

        void SelectCell(int row, int column)
        {
            if (row < 0 || column < 0)
                return;

            long key = PackCell(row, column);
            _allBlacklist.Remove(key);
            RemoveFromBlacklist(_rowBlacklists, row, key);
            RemoveFromBlacklist(_columnBlacklists, column, key);
            if (!CoveredByMarks(row, column, key))
                _selectedCells.Add(key);
            else
                _selectedCells.Remove(key);
        }

        void DeselectCell(int row, int column)
        {
            long key = PackCell(row, column);
            _selectedCells.Remove(key);
            if (_selectAll)
                _allBlacklist.Add(key);
            if (_selectedRows.Contains(row))
                AddToBlacklist(_rowBlacklists, row, key);
            if (_selectedColumns.Contains(column))
                AddToBlacklist(_columnBlacklists, column, key);
        }

        bool CoveredByMarks(int row, int column, long key)
        {
            if (_selectAll && !_allBlacklist.Contains(key))
                return true;
            if (_selectedRows.Contains(row) && !BlacklistContains(_rowBlacklists, row, key))
                return true;
            if (_selectedColumns.Contains(column) && !BlacklistContains(_columnBlacklists, column, key))
                return true;
            return false;
        }

        void FocusFromAnchor()
        {
            if (_dragKind == TableSelectionKind.All)
            {
                if (_selectedRow < 0)
                    _selectedRow = _viewRowCount > 0 ? 0 : -1;
                if (_selectedCol < 0)
                    _selectedCol = _viewColumnCount > 0 ? 0 : -1;
                Notify();
                return;
            }

            if (_dragKind == TableSelectionKind.Row)
            {
                _selectedRow = _anchorRow;
                _selectedCol = _viewColumnCount > 0 ? 0 : -1;
                Notify();
                return;
            }

            if (_dragKind == TableSelectionKind.Column)
            {
                _selectedCol = _anchorCol;
                _selectedRow = _viewRowCount > 0 ? 0 : -1;
                Notify();
                return;
            }

            _selectedRow = _anchorRow;
            _selectedCol = _anchorCol;
            Notify();
        }

        void RestoreSelectionBase()
        {
            RestoreSnapshot(_selectionBase);
            _selectedRow = _focusRowBackup;
            _selectedCol = _focusColBackup;
            RememberRange(TableSelectionKind.Cell, _selectedRow, _selectedCol, _selectedRow, _selectedCol);
            Notify();
        }

        void MoveExtent(KeyCode keyCode, int rowCount, int columnCount, bool control)
        {
            EnsureRangeFromFocus();
            if (!_keyboardExtending || _keyboardAdditive != control)
            {
                _keyboardExtending = true;
                _keyboardAdditive = control;
                if (control)
                    CaptureSnapshot(_selectionBase);
            }

            int extentRow = _extentRow;
            int extentCol = _extentCol;
            StepIndex(keyCode, rowCount, columnCount, ref extentRow, ref extentCol);
            _extentRow = extentRow;
            _extentCol = extentCol;

            TableSelectionKind kind = _rangeKind == TableSelectionKind.None ? TableSelectionKind.Cell : _rangeKind;
            if (kind == TableSelectionKind.All)
                kind = TableSelectionKind.Cell;
            _dragKind = kind;
            _additive = control;
            ApplySelectionRange(_extentRow, _extentCol);
            FocusKeyboardExtent(kind);
            _dragKind = TableSelectionKind.None;
        }

        void FocusKeyboardExtent(TableSelectionKind kind)
        {
            if (kind == TableSelectionKind.Row)
            {
                _selectedRow = _extentRow;
                _selectedCol = _viewColumnCount > 0 ? 0 : -1;
            }
            else if (kind == TableSelectionKind.Column)
            {
                _selectedCol = _extentCol;
                _selectedRow = _viewRowCount > 0 ? 0 : -1;
            }
            else
            {
                _selectedRow = _extentRow;
                _selectedCol = _extentCol;
            }

            Notify();
        }

        static void StepIndex(KeyCode keyCode, int rowCount, int columnCount, ref int row, ref int column)
        {
            switch (keyCode)
            {
                case KeyCode.LeftArrow:
                    column--;
                    break;
                case KeyCode.RightArrow:
                    column++;
                    break;
                case KeyCode.UpArrow:
                    row--;
                    break;
                case KeyCode.DownArrow:
                    row++;
                    break;
            }

            row = Mathf.Clamp(row, 0, rowCount - 1);
            column = Mathf.Clamp(column, 0, columnCount - 1);
        }

        void RememberRange(TableSelectionKind kind, int anchorRow, int anchorCol, int extentRow, int extentCol)
        {
            _rangeKind = kind;
            _anchorRow = anchorRow;
            _anchorCol = anchorCol;
            _extentRow = extentRow;
            _extentCol = extentCol;
            _keyboardExtending = false;
        }

        void ResetRange()
        {
            RememberRange(TableSelectionKind.None, -1, -1, -1, -1);
        }

        void EnsureRangeFromFocus()
        {
            if (_anchorRow < 0 || _anchorCol < 0)
            {
                _anchorRow = _selectedRow;
                _anchorCol = _selectedCol;
            }

            if (_extentRow < 0 || _extentCol < 0)
            {
                _extentRow = _selectedRow;
                _extentCol = _selectedCol;
            }

            if (_rangeKind == TableSelectionKind.None)
                _rangeKind = TableSelectionKind.Cell;
        }

        void RemapRange(Func<int, int> mapRow, Func<int, int> mapColumn)
        {
            _anchorRow = mapRow(_anchorRow);
            _anchorCol = mapColumn(_anchorCol);
            _extentRow = mapRow(_extentRow);
            _extentCol = mapColumn(_extentCol);
        }

        void RepairRange()
        {
            if (_selectedRow < 0 || _selectedCol < 0)
            {
                ResetRange();
                return;
            }

            if (_anchorRow < 0 || _anchorCol < 0 || _extentRow < 0 || _extentCol < 0)
                RememberRange(_rangeKind == TableSelectionKind.None ? TableSelectionKind.Cell : _rangeKind,
                    _selectedRow, _selectedCol, _selectedRow, _selectedCol);
        }

        void EnsureFocusInSelection()
        {
            if (_selectedRow >= 0 && _selectedCol >= 0 && IsCellSelected(_selectedRow, _selectedCol))
                return;
            if (!HasSelection)
            {
                if (_selectedRow >= 0 && _selectedCol >= 0)
                    _selectedCells.Add(PackCell(_selectedRow, _selectedCol));
                return;
            }

            if (_selectAll)
            {
                if (TryFindUnblacklisted(_allBlacklist, out _selectedRow, out _selectedCol))
                    return;
            }

            foreach (int row in _selectedRows)
            {
                int column = FirstSelectedColumnInRow(row);
                if (column < 0)
                    continue;
                _selectedRow = row;
                _selectedCol = column;
                return;
            }

            foreach (int column in _selectedColumns)
            {
                int row = FirstSelectedRowInColumn(column);
                if (row < 0)
                    continue;
                _selectedRow = row;
                _selectedCol = column;
                return;
            }

            foreach (long key in _selectedCells)
            {
                UnpackCell(key, out _selectedRow, out _selectedCol);
                return;
            }
        }

        void RemapMarks(Func<int, int> mapRow, Func<int, int> mapColumn)
        {
            RemapIndexSet(_selectedRows, mapRow);
            RemapIndexSet(_selectedColumns, mapColumn);
            RemapCellSet(_selectedCells, mapRow, mapColumn);
            RemapCellSet(_allBlacklist, mapRow, mapColumn);
            RemapBlacklistMap(_rowBlacklists, mapRow, mapColumn, mapRow);
            RemapBlacklistMap(_columnBlacklists, mapRow, mapColumn, mapColumn);
        }

        void ClearMarks()
        {
            _selectAll = false;
            _selectedCells.Clear();
            _selectedRows.Clear();
            _selectedColumns.Clear();
            _allBlacklist.Clear();
            _rowBlacklists.Clear();
            _columnBlacklists.Clear();
        }

        void RemoveCellsInRow(int row)
        {
            _selectionSwap.Clear();
            foreach (long key in _selectedCells)
            {
                int cellRow;
                int cellColumn;
                UnpackCell(key, out cellRow, out cellColumn);
                if (cellRow != row)
                    _selectionSwap.Add(key);
            }

            _selectedCells.Clear();
            for (int i = 0; i < _selectionSwap.Count; i++)
                _selectedCells.Add(_selectionSwap[i]);
        }

        void RemoveCellsInColumn(int column)
        {
            _selectionSwap.Clear();
            foreach (long key in _selectedCells)
            {
                int cellRow;
                int cellColumn;
                UnpackCell(key, out cellRow, out cellColumn);
                if (cellColumn != column)
                    _selectionSwap.Add(key);
            }

            _selectedCells.Clear();
            for (int i = 0; i < _selectionSwap.Count; i++)
                _selectedCells.Add(_selectionSwap[i]);
        }

        bool RowHasSelectedCell(int row)
        {
            foreach (long key in _selectedCells)
            {
                int cellRow;
                int cellColumn;
                UnpackCell(key, out cellRow, out cellColumn);
                if (cellRow == row)
                    return true;
            }

            foreach (int column in _selectedColumns)
            {
                if (IsCellSelected(row, column))
                    return true;
            }

            return false;
        }

        bool ColumnHasSelectedCell(int column)
        {
            foreach (long key in _selectedCells)
            {
                int cellRow;
                int cellColumn;
                UnpackCell(key, out cellRow, out cellColumn);
                if (cellColumn == column)
                    return true;
            }

            foreach (int row in _selectedRows)
            {
                if (IsCellSelected(row, column))
                    return true;
            }

            return false;
        }

        int FirstSelectedColumnInRow(int row)
        {
            int limit = _viewColumnCount > 0 ? _viewColumnCount : 1;
            for (int column = 0; column < limit; column++)
            {
                if (IsCellSelected(row, column))
                    return column;
            }

            return -1;
        }

        int FirstSelectedRowInColumn(int column)
        {
            int limit = _viewRowCount > 0 ? _viewRowCount : 1;
            for (int row = 0; row < limit; row++)
            {
                if (IsCellSelected(row, column))
                    return row;
            }

            return -1;
        }

        bool TryFindUnblacklisted(HashSet<long> blacklist, out int row, out int column)
        {
            row = 0;
            column = 0;
            int rows = _viewRowCount > 0 ? _viewRowCount : 1;
            int columns = _viewColumnCount > 0 ? _viewColumnCount : 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    if (!blacklist.Contains(PackCell(r, c)))
                    {
                        row = r;
                        column = c;
                        return true;
                    }
                }
            }

            return false;
        }

        int CountAxisBlacklist()
        {
            int count = 0;
            foreach (KeyValuePair<int, HashSet<long>> pair in _rowBlacklists)
            {
                if (pair.Value != null)
                    count += pair.Value.Count;
            }

            foreach (KeyValuePair<int, HashSet<long>> pair in _columnBlacklists)
            {
                if (pair.Value != null)
                    count += pair.Value.Count;
            }

            return count;
        }

        void CaptureSnapshot(SelectionSnapshot snapshot)
        {
            snapshot.SelectAll = _selectAll;
            CopyCells(_selectedCells, snapshot.Cells);
            CopyInts(_selectedRows, snapshot.Rows);
            CopyInts(_selectedColumns, snapshot.Columns);
            CopyCells(_allBlacklist, snapshot.AllBlacklist);
            CopyBlacklists(_rowBlacklists, snapshot.RowBlacklists, true);
            CopyBlacklists(_columnBlacklists, snapshot.ColumnBlacklists, true);
        }

        void RestoreSnapshot(SelectionSnapshot snapshot)
        {
            _selectAll = snapshot.SelectAll;
            CopyCells(snapshot.Cells, _selectedCells);
            CopyInts(snapshot.Rows, _selectedRows);
            CopyInts(snapshot.Columns, _selectedColumns);
            CopyCells(snapshot.AllBlacklist, _allBlacklist);
            CopyBlacklists(snapshot.RowBlacklists, _rowBlacklists, false);
            CopyBlacklists(snapshot.ColumnBlacklists, _columnBlacklists, false);
        }

        static void IncludeBound(
            int row,
            int column,
            ref int rowMin,
            ref int columnMin,
            ref int rowMax,
            ref int columnMax,
            ref bool any)
        {
            if (!any)
            {
                rowMin = row;
                rowMax = row;
                columnMin = column;
                columnMax = column;
                any = true;
                return;
            }

            if (row < rowMin)
                rowMin = row;
            if (row > rowMax)
                rowMax = row;
            if (column < columnMin)
                columnMin = column;
            if (column > columnMax)
                columnMax = column;
        }

        static bool BlacklistContains(Dictionary<int, HashSet<long>> map, int index, long key)
        {
            HashSet<long> set;
            return map.TryGetValue(index, out set) && set != null && set.Contains(key);
        }

        static bool BlacklistEmpty(Dictionary<int, HashSet<long>> map, int index)
        {
            HashSet<long> set;
            return !map.TryGetValue(index, out set) || set == null || set.Count == 0;
        }

        static void ClearBlacklist(Dictionary<int, HashSet<long>> map, int index)
        {
            map.Remove(index);
        }

        static void AddToBlacklist(Dictionary<int, HashSet<long>> map, int index, long key)
        {
            HashSet<long> set;
            if (!map.TryGetValue(index, out set) || set == null)
            {
                set = new HashSet<long>();
                map[index] = set;
            }

            set.Add(key);
        }

        static void RemoveFromBlacklist(Dictionary<int, HashSet<long>> map, int index, long key)
        {
            HashSet<long> set;
            if (!map.TryGetValue(index, out set) || set == null)
                return;
            set.Remove(key);
            if (set.Count == 0)
                map.Remove(index);
        }

        static bool BlacklistHasRow(HashSet<long> blacklist, int row)
        {
            foreach (long key in blacklist)
            {
                int cellRow;
                int cellColumn;
                UnpackCell(key, out cellRow, out cellColumn);
                if (cellRow == row)
                    return true;
            }

            return false;
        }

        static bool BlacklistHasColumn(HashSet<long> blacklist, int column)
        {
            foreach (long key in blacklist)
            {
                int cellRow;
                int cellColumn;
                UnpackCell(key, out cellRow, out cellColumn);
                if (cellColumn == column)
                    return true;
            }

            return false;
        }

        static bool ClampIndexSet(HashSet<int> set, int count)
        {
            List<int> remove = null;
            try
            {
                foreach (int value in set)
                {
                    if (value >= 0 && value < count)
                        continue;
                    if (remove == null)
                        remove = TypePool.root.GetList<int>();
                    remove.Add(value);
                }

                if (remove == null)
                    return false;

                for (int i = 0; i < remove.Count; i++)
                    set.Remove(remove[i]);
                return true;
            }
            finally
            {
                if (remove != null)
                    TypePool.root.Return(remove);
            }
        }

        bool ClampCellSet(HashSet<long> set, int rowCount, int columnCount)
        {
            if (set.Count == 0)
                return false;

            _selectionSwap.Clear();
            foreach (long key in set)
            {
                int row;
                int column;
                UnpackCell(key, out row, out column);
                if (row >= 0 && row < rowCount && column >= 0 && column < columnCount)
                    _selectionSwap.Add(key);
            }

            if (_selectionSwap.Count == set.Count)
                return false;

            set.Clear();
            for (int i = 0; i < _selectionSwap.Count; i++)
                set.Add(_selectionSwap[i]);
            return true;
        }

        bool ClampBlacklistMap(Dictionary<int, HashSet<long>> map, int rowCount, int columnCount, bool rowKeys)
        {
            _indexSwap.Clear();
            foreach (KeyValuePair<int, HashSet<long>> pair in map)
            {
                int limit = rowKeys ? rowCount : columnCount;
                if (pair.Key < 0 || pair.Key >= limit)
                    _indexSwap.Add(pair.Key);
                else if (pair.Value != null)
                    ClampCellSet(pair.Value, rowCount, columnCount);
            }

            if (_indexSwap.Count == 0)
                return false;

            for (int i = 0; i < _indexSwap.Count; i++)
                map.Remove(_indexSwap[i]);
            return true;
        }

        void RemapIndexSet(HashSet<int> set, Func<int, int> map)
        {
            _indexSwap.Clear();
            foreach (int value in set)
            {
                int next = map(value);
                if (next >= 0)
                    _indexSwap.Add(next);
            }

            set.Clear();
            for (int i = 0; i < _indexSwap.Count; i++)
                set.Add(_indexSwap[i]);
        }

        void RemapCellSet(HashSet<long> set, Func<int, int> mapRow, Func<int, int> mapColumn)
        {
            if (set.Count == 0)
                return;

            _selectionSwap.Clear();
            foreach (long key in set)
            {
                int row;
                int column;
                UnpackCell(key, out row, out column);
                int nextRow = mapRow(row);
                int nextColumn = mapColumn(column);
                if (nextRow >= 0 && nextColumn >= 0)
                    _selectionSwap.Add(PackCell(nextRow, nextColumn));
            }

            set.Clear();
            for (int i = 0; i < _selectionSwap.Count; i++)
                set.Add(_selectionSwap[i]);
        }

        void RemapBlacklistMap(
            Dictionary<int, HashSet<long>> map,
            Func<int, int> mapRow,
            Func<int, int> mapColumn,
            Func<int, int> mapKey)
        {
            if (map.Count == 0)
                return;

            Dictionary<int, HashSet<long>> next = _working.RowBlacklists;
            CopyBlacklists(map, next, true);
            map.Clear();
            foreach (KeyValuePair<int, HashSet<long>> pair in next)
            {
                int key = mapKey(pair.Key);
                if (key < 0 || pair.Value == null)
                    continue;
                RemapCellSet(pair.Value, mapRow, mapColumn);
                if (pair.Value.Count == 0)
                    continue;
                HashSet<long> existing;
                if (map.TryGetValue(key, out existing) && existing != null)
                {
                    foreach (long cell in pair.Value)
                        existing.Add(cell);
                }
                else
                {
                    HashSet<long> owned = new HashSet<long>();
                    foreach (long cell in pair.Value)
                        owned.Add(cell);
                    map[key] = owned;
                }
            }
        }

        static int AdjustMovedIndex(int selected, int from, int to)
        {
            if (selected < 0 || from == to)
                return selected;
            if (selected == from)
                return to;
            if (from < to)
            {
                if (selected > from && selected <= to)
                    return selected - 1;
            }
            else if (selected >= to && selected < from)
            {
                return selected + 1;
            }

            return selected;
        }

        static int MapRemovedIndex(int value, int removed)
        {
            if (value < 0)
                return value;
            if (value == removed)
                return -1;
            return value > removed ? value - 1 : value;
        }

        static long PackCell(int row, int column)
        {
            return ((long)row << 32) | (uint)column;
        }

        static void UnpackCell(long key, out int row, out int column)
        {
            row = (int)(key >> 32);
            column = (int)(uint)key;
        }

        static void CopyCells(HashSet<long> source, HashSet<long> destination)
        {
            destination.Clear();
            foreach (long key in source)
                destination.Add(key);
        }

        static void CopyInts(HashSet<int> source, HashSet<int> destination)
        {
            destination.Clear();
            foreach (int value in source)
                destination.Add(value);
        }

        static void CopyBlacklists(Dictionary<int, HashSet<long>> source, Dictionary<int, HashSet<long>> destination, bool pooledDestination)
        {
            if (pooledDestination)
                ReturnBlacklists(destination);
            else
                destination.Clear();

            foreach (KeyValuePair<int, HashSet<long>> pair in source)
            {
                HashSet<long> copy = pooledDestination ? TypePool.root.GetHashSet<long>() : new HashSet<long>();
                if (pair.Value != null)
                {
                    foreach (long key in pair.Value)
                        copy.Add(key);
                }

                destination[pair.Key] = copy;
            }
        }

        static void ReturnBlacklists(Dictionary<int, HashSet<long>> map)
        {
            foreach (KeyValuePair<int, HashSet<long>> pair in map)
            {
                if (pair.Value != null)
                    TypePool.root.Return(pair.Value);
            }

            map.Clear();
        }

        void Notify()
        {
            if (Changed != null)
                Changed();
        }

        sealed class SelectionSnapshot
        {
            public bool SelectAll;
            public readonly HashSet<long> Cells = new HashSet<long>();
            public readonly HashSet<int> Rows = new HashSet<int>();
            public readonly HashSet<int> Columns = new HashSet<int>();
            public readonly HashSet<long> AllBlacklist = new HashSet<long>();
            public readonly Dictionary<int, HashSet<long>> RowBlacklists = new Dictionary<int, HashSet<long>>();
            public readonly Dictionary<int, HashSet<long>> ColumnBlacklists = new Dictionary<int, HashSet<long>>();
        }
    }
}
