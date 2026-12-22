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
    }

    /// <summary>
    /// 单元格、整行、整列选区。点击表头选中整行或整列，按住拖动连续选，Ctrl 追加。
    /// 方向键移动焦点。按住 Shift 再按方向键，效果和从锚点拖到新焦点一样。按住 Ctrl 再按方向键，效果和 Ctrl 点击目标格一样。
    /// 点在字段上时不抢走 Unity 的控件，只记录选区；从字段拖到别的格子才开始框选。
    /// 虚格第一次点击只选中。再次点击已经是焦点的虚格，且没有按 Ctrl 或 Shift 时，松手才创建这一格。
    /// </summary>
    public sealed class TableSelection
    {
        readonly TableMetrics _metrics;
        readonly HashSet<long> _selectedCells = new HashSet<long>();
        readonly HashSet<long> _selectionBase = new HashSet<long>();
        readonly List<long> _selectionSwap = new List<long>();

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
        TableSelectionKind _rangeKind;
        int _focusRowBackup = -1;
        int _focusColBackup = -1;
        Vector2 _dragStart;
        bool _dragging;
        bool _fromField;
        bool _additive;
        bool _createFocusedHole;
        bool _keyboardExtending;
        bool _keyboardAdditive;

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

        public int Count
        {
            get { return _selectedCells.Count; }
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
            bool had = _selectedRow >= 0 || _selectedCol >= 0 || _selectedCells.Count > 0;
            _selectedRow = -1;
            _selectedCol = -1;
            _selectedCells.Clear();
            ResetRange();
            EndDrag();
            if (had)
                Notify();
        }

        public bool IsCellSelected(int row, int column)
        {
            return row >= 0 && column >= 0 && _selectedCells.Contains(PackCell(row, column));
        }

        /// <summary>当前选区的最小、最大行列。没有选中格时返回 false。</summary>
        public bool TryGetBounds(out int rowMin, out int columnMin, out int rowMax, out int columnMax)
        {
            rowMin = -1;
            columnMin = -1;
            rowMax = -1;
            columnMax = -1;
            if (_selectedCells.Count == 0)
                return false;

            bool first = true;
            foreach (long key in _selectedCells)
            {
                int row;
                int column;
                UnpackCell(key, out row, out column);
                if (first)
                {
                    rowMin = row;
                    rowMax = row;
                    columnMin = column;
                    columnMax = column;
                    first = false;
                    continue;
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

            return true;
        }

        /// <summary>选中格是否铺满其包围矩形。拖动替换只在这种选区上启用。</summary>
        public bool IsRectangular()
        {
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

        /// <summary>把当前选中格抄到调用方的列表里。行列交错存放：row, column, row, column。</summary>
        public void CopySelectedCells(List<int> destination)
        {
            if (destination == null)
                return;

            destination.Clear();
            foreach (long key in _selectedCells)
            {
                int row;
                int column;
                UnpackCell(key, out row, out column);
                destination.Add(row);
                destination.Add(column);
            }
        }

        /// <summary>选中一块矩形，并把焦点放到指定格。焦点不在矩形内时改到左上角。</summary>
        public void SelectRange(int row0, int column0, int row1, int column1, int focusRow, int focusColumn)
        {
            _selectedCells.Clear();
            AddBlock(TableSelectionKind.Cell, row0, column0, row1, column1);
            if (_selectedCells.Count == 0)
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

        public HeaderMark RowMark(int row)
        {
            if (_viewColumnCount <= 0)
                return _selectedRow == row ? HeaderMark.Full : HeaderMark.None;

            int selected = 0;
            for (int column = 0; column < _viewColumnCount; column++)
            {
                if (IsCellSelected(row, column))
                    selected++;
            }

            if (selected <= 0)
                return HeaderMark.None;
            return selected >= _viewColumnCount ? HeaderMark.Full : HeaderMark.Partial;
        }

        public HeaderMark ColumnMark(int column)
        {
            if (_viewRowCount <= 0)
                return _selectedCol == column ? HeaderMark.Full : HeaderMark.None;

            int selected = 0;
            for (int row = 0; row < _viewRowCount; row++)
            {
                if (IsCellSelected(row, column))
                    selected++;
            }

            if (selected <= 0)
                return HeaderMark.None;
            return selected >= _viewRowCount ? HeaderMark.Full : HeaderMark.Partial;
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
            _selectedCells.Clear();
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
            if (!IsRowFullySelected(row))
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
            if (!IsColumnFullySelected(column))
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

            Remap(value => MapRemovedIndex(value, row), value => value);
            RemapRange(value => MapRemovedIndex(value, row), value => value);
            EnsureFocusInSelection();
            RepairRange();
            Notify();
        }

        public void AfterDeleteColumn(int column, int newColumnCount)
        {
            Remap(value => value, value => MapRemovedIndex(value, column));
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
            Remap(value => AdjustMovedIndex(value, from, to), value => value);
            RemapRange(value => AdjustMovedIndex(value, from, to), value => value);
            EnsureFocusInSelection();
            RepairRange();
            Notify();
        }

        public void AfterMoveColumn(int from, int to)
        {
            _selectedCol = AdjustMovedIndex(_selectedCol, from, to);
            Remap(value => value, value => AdjustMovedIndex(value, from, to));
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
                if (_selectedRow >= 0 || _selectedCol >= 0 || _selectedCells.Count > 0)
                {
                    _selectedRow = -1;
                    _selectedCol = -1;
                    _selectedCells.Clear();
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

            if (_selectedCells.Count == 0)
            {
                if (changed)
                    Notify();
                return;
            }

            _selectionSwap.Clear();
            foreach (long key in _selectedCells)
            {
                int row;
                int column;
                UnpackCell(key, out row, out column);
                if (row >= 0 && row < rowCount && column >= 0 && column < columnCount)
                    _selectionSwap.Add(key);
            }

            if (_selectionSwap.Count == _selectedCells.Count)
            {
                if (changed)
                    Notify();
                return;
            }

            _selectedCells.Clear();
            for (int i = 0; i < _selectionSwap.Count; i++)
                _selectedCells.Add(_selectionSwap[i]);
            RepairRange();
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
                if (_fromField && !_dragging)
                {
                    int nextRow;
                    int nextColumn;
                    if (TryHit(current.mousePosition, out nextRow, out nextColumn)
                        && (nextRow != _anchorRow || nextColumn != _anchorCol))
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
                && _anchorRow >= 0 && _anchorRow < _viewRowCount
                && _anchorCol >= 0 && _anchorCol < _viewColumnCount
                && !model.HasCell(_anchorRow, _anchorCol);
            int holeRow = _anchorRow;
            int holeColumn = _anchorCol;
            int hitRow;
            int hitColumn;
            if (wasDragging && TryHit(current.mousePosition, out hitRow, out hitColumn))
                ApplySelectionRange(hitRow, hitColumn);
            else if (_additive && !wasDragging)
                Toggle(_dragKind, _anchorRow, _anchorCol);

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
            _createFocusedHole = false;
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

            _dragId = id;
            _dragKind = kind;
            _anchorRow = row;
            _anchorCol = column;
            _extentRow = row;
            _extentCol = column;
            _rangeKind = kind;
            _keyboardExtending = false;
            _dragStart = current.mousePosition;
            _dragging = false;
            _fromField = fromField;
            _additive = current.control;
            _createFocusedHole = kind == TableSelectionKind.Cell
                && !fromField
                && !current.control
                && !current.shift
                && _selectedRow == row
                && _selectedCol == column
                && IsCellSelected(row, column);
            _focusRowBackup = _selectedRow;
            _focusColBackup = _selectedCol;
            CopyCells(_selectedCells, _selectionBase);
            if (!_additive)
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
            _selectedCells.Clear();
            if (_additive)
            {
                foreach (long key in _selectionBase)
                    _selectedCells.Add(key);
            }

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
            if (kind == TableSelectionKind.Row)
            {
                if (rowCount <= 0 || columnCount <= 0)
                    return;
                int from = Mathf.Clamp(Mathf.Min(row0, row1), 0, rowCount - 1);
                int to = Mathf.Clamp(Mathf.Max(row0, row1), 0, rowCount - 1);
                for (int row = from; row <= to; row++)
                {
                    for (int column = 0; column < columnCount; column++)
                        _selectedCells.Add(PackCell(row, column));
                }
                return;
            }

            if (kind == TableSelectionKind.Column)
            {
                if (rowCount <= 0 || columnCount <= 0)
                    return;
                int from = Mathf.Clamp(Mathf.Min(column0, column1), 0, columnCount - 1);
                int to = Mathf.Clamp(Mathf.Max(column0, column1), 0, columnCount - 1);
                for (int column = from; column <= to; column++)
                {
                    for (int row = 0; row < rowCount; row++)
                        _selectedCells.Add(PackCell(row, column));
                }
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
                    _selectedCells.Add(PackCell(row, column));
            }
        }

        void Toggle(TableSelectionKind kind, int row, int column)
        {
            if (kind == TableSelectionKind.Row)
            {
                if (_viewColumnCount <= 0)
                {
                    _selectedRow = _selectedRow == row ? -1 : row;
                    RememberRange(TableSelectionKind.Row, _selectedRow, 0, _selectedRow, 0);
                    Notify();
                    return;
                }

                if (IsRowFullySelected(row))
                {
                    for (int c = 0; c < _viewColumnCount; c++)
                        _selectedCells.Remove(PackCell(row, c));
                    EnsureFocusInSelection();
                }
                else
                {
                    for (int c = 0; c < _viewColumnCount; c++)
                        _selectedCells.Add(PackCell(row, c));
                    _selectedRow = row;
                    _selectedCol = 0;
                }

                RememberRange(TableSelectionKind.Row, _selectedRow, 0, _selectedRow, 0);
                Notify();
                return;
            }

            if (kind == TableSelectionKind.Column)
            {
                if (_viewRowCount <= 0)
                {
                    _selectedCol = _selectedCol == column ? -1 : column;
                    RememberRange(TableSelectionKind.Column, 0, _selectedCol, 0, _selectedCol);
                    Notify();
                    return;
                }

                if (IsColumnFullySelected(column))
                {
                    for (int r = 0; r < _viewRowCount; r++)
                        _selectedCells.Remove(PackCell(r, column));
                    EnsureFocusInSelection();
                }
                else
                {
                    for (int r = 0; r < _viewRowCount; r++)
                        _selectedCells.Add(PackCell(r, column));
                    _selectedCol = column;
                    _selectedRow = 0;
                }

                RememberRange(TableSelectionKind.Column, 0, _selectedCol, 0, _selectedCol);
                Notify();
                return;
            }

            long key = PackCell(row, column);
            if (!_selectedCells.Remove(key))
            {
                _selectedCells.Add(key);
                _selectedRow = row;
                _selectedCol = column;
                RememberRange(TableSelectionKind.Cell, row, column, row, column);
                Notify();
                return;
            }

            EnsureFocusInSelection();
            RememberRange(TableSelectionKind.Cell, _selectedRow, _selectedCol, _selectedRow, _selectedCol);
            Notify();
        }

        void FocusFromAnchor()
        {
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
            CopyCells(_selectionBase, _selectedCells);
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
                    CopyCells(_selectedCells, _selectionBase);
            }

            int extentRow = _extentRow;
            int extentCol = _extentCol;
            StepIndex(keyCode, rowCount, columnCount, ref extentRow, ref extentCol);
            _extentRow = extentRow;
            _extentCol = extentCol;

            TableSelectionKind kind = _rangeKind == TableSelectionKind.None ? TableSelectionKind.Cell : _rangeKind;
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
            if (_selectedCells.Count == 0)
            {
                if (_selectedRow >= 0 && _selectedCol >= 0)
                    _selectedCells.Add(PackCell(_selectedRow, _selectedCol));
                return;
            }

            foreach (long key in _selectedCells)
            {
                UnpackCell(key, out _selectedRow, out _selectedCol);
                return;
            }
        }

        void Remap(Func<int, int> mapRow, Func<int, int> mapColumn)
        {
            if (_selectedCells.Count == 0)
                return;

            _selectionSwap.Clear();
            foreach (long key in _selectedCells)
            {
                int row;
                int column;
                UnpackCell(key, out row, out column);
                int nextRow = mapRow(row);
                int nextColumn = mapColumn(column);
                if (nextRow >= 0 && nextColumn >= 0)
                    _selectionSwap.Add(PackCell(nextRow, nextColumn));
            }

            _selectedCells.Clear();
            for (int i = 0; i < _selectionSwap.Count; i++)
                _selectedCells.Add(_selectionSwap[i]);
        }

        bool IsRowFullySelected(int row)
        {
            if (_viewColumnCount <= 0)
                return _selectedRow == row;
            for (int column = 0; column < _viewColumnCount; column++)
            {
                if (!IsCellSelected(row, column))
                    return false;
            }

            return true;
        }

        bool IsColumnFullySelected(int column)
        {
            if (_viewRowCount <= 0)
                return _selectedCol == column;
            for (int row = 0; row < _viewRowCount; row++)
            {
                if (!IsCellSelected(row, column))
                    return false;
            }

            return true;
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

        void Notify()
        {
            if (Changed != null)
                Changed();
        }
    }
}
