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
        int _focusRowBackup = -1;
        int _focusColBackup = -1;
        Vector2 _dragStart;
        bool _dragging;
        bool _fromField;
        bool _additive;
        bool _createFocusedHole;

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
            EndDrag();
            if (had)
                Notify();
        }

        public bool IsCellSelected(int row, int column)
        {
            return row >= 0 && column >= 0 && _selectedCells.Contains(PackCell(row, column));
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
            if (rowCount <= 0 || columnCount <= 0)
                return;

            if (_selectedRow < 0 || _selectedCol < 0)
            {
                SetOnlyCell(0, 0);
                return;
            }

            int rowIndex = _selectedRow;
            int columnIndex = _selectedCol;
            switch (keyCode)
            {
                case KeyCode.LeftArrow:
                    columnIndex--;
                    break;
                case KeyCode.RightArrow:
                    columnIndex++;
                    break;
                case KeyCode.UpArrow:
                    rowIndex--;
                    break;
                case KeyCode.DownArrow:
                    rowIndex++;
                    break;
            }

            SetOnlyCell(Mathf.Clamp(rowIndex, 0, rowCount - 1), Mathf.Clamp(columnIndex, 0, columnCount - 1));
        }

        public void SetOnlyCell(int row, int column)
        {
            _selectedCells.Clear();
            _selectedRow = row;
            _selectedCol = column;
            if (row >= 0 && column >= 0)
                _selectedCells.Add(PackCell(row, column));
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
                _dragKind = TableSelectionKind.None;
                return;
            }

            _selectedRow = row;
            if (_viewColumnCount > 0 && (_selectedCol < 0 || _selectedCol >= _viewColumnCount))
                _selectedCol = 0;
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
                _dragKind = TableSelectionKind.None;
                return;
            }

            _selectedCol = column;
            if (_viewRowCount > 0 && (_selectedRow < 0 || _selectedRow >= _viewRowCount))
                _selectedRow = 0;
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
            EnsureFocusInSelection();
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

            EnsureFocusInSelection();
            Notify();
        }

        public void AfterMoveRow(int from, int to)
        {
            _selectedRow = AdjustMovedIndex(_selectedRow, from, to);
            Remap(value => AdjustMovedIndex(value, from, to), value => value);
            EnsureFocusInSelection();
            Notify();
        }

        public void AfterMoveColumn(int from, int to)
        {
            _selectedCol = AdjustMovedIndex(_selectedCol, from, to);
            Remap(value => value, value => AdjustMovedIndex(value, from, to));
            EnsureFocusInSelection();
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

                Notify();
                return;
            }

            if (kind == TableSelectionKind.Column)
            {
                if (_viewRowCount <= 0)
                {
                    _selectedCol = _selectedCol == column ? -1 : column;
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

                Notify();
                return;
            }

            long key = PackCell(row, column);
            if (!_selectedCells.Remove(key))
            {
                _selectedCells.Add(key);
                _selectedRow = row;
                _selectedCol = column;
                Notify();
                return;
            }

            EnsureFocusInSelection();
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
            Notify();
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
