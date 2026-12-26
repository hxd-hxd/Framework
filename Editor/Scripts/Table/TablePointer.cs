using System;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    enum TableReorderKind
    {
        None,
        Row,
        Column,
    }

    /// <summary>
        /// 悬停时的工具头、拖拽调序、拖行头列头分隔线改尺寸，以及冻结表头上的滚轮。
        /// 拖拽分割线改尺寸期间记下这一条，供外壳加粗变绿。格子之间的分割线不参与改尺寸。
    /// 指针停在工具头加号上时记下对应分割线，供外壳高亮即将插入的位置。
    /// 这些状态机留在外壳，不放进单元格。
    /// </summary>
    public sealed class TablePointer
    {
        readonly TableMetrics _metrics;

        int _hotColumn = -1;
        int _hotRow = -1;
        bool _overHeaders;
        TableReorderKind _dragKind;
        int _activeDragId;
        int _dragIndex = -1;
        int _dropIndex = -1;
        Vector2 _dragStart;
        bool _dragging;
        int _resizeIndex = -1;
        bool _resizeIsColumn;
        bool _resizeIsFieldColumn;
        float _resizeStartMouse;
        float _resizeStartSize;
        int _hoverIndex = -1;
        bool _hoverIsColumn;
        int _scanIndex = -1;
        bool _scanIsColumn;
        bool _overResize;
        // -2 没有；-1 是第一列左侧或第一行上方；其余是该列右侧或该行下方的分割线。
        int _insertHoverIndex = -2;
        bool _insertHoverColumn = true;
        int _insertScanIndex = -2;
        bool _insertScanColumn;
        bool _insertScanHit;

        Rect[] _rowHeaderRects;
        Rect[] _columnHeaderRects;

        public Rect ColumnToolView;
        public Rect ColumnHeaderView;
        public Rect RowToolView;
        public Rect RowHeaderView;
        public Rect FixedColumnsView;
        public Rect HeaderBandRect;
        public Rect RowSlotRect;
        public Rect ScrollViewport;
        public Action Repaint;

        public TablePointer(TableMetrics metrics)
        {
            _metrics = metrics;
        }

        public int HotColumn
        {
            get { return _hotColumn; }
        }

        public int HotRow
        {
            get { return _hotRow; }
        }

        public bool OverHeaders
        {
            get { return _overHeaders; }
        }

        /// <summary>指针在可拖拽的分割线上，或正在拖这条线改尺寸。</summary>
        public bool OverResize
        {
            get { return _overResize; }
        }

        public bool Dragging
        {
            get { return _dragging; }
        }

        public Rect[] RowHeaderRects
        {
            get { return _rowHeaderRects; }
        }

        public Rect[] ColumnHeaderRects
        {
            get { return _columnHeaderRects; }
        }

        public void EnsureHeaderRects(int rowCount, int columnCount)
        {
            EnsureRects(ref _columnHeaderRects, columnCount);
            EnsureRects(ref _rowHeaderRects, rowCount);
        }

        public void SetColumnHeaderRect(int index, Rect rect)
        {
            if (_columnHeaderRects != null && index >= 0 && index < _columnHeaderRects.Length)
                _columnHeaderRects[index] = rect;
        }

        public void SetRowHeaderRect(int index, Rect rect)
        {
            if (_rowHeaderRects != null && index >= 0 && index < _rowHeaderRects.Length)
                _rowHeaderRects[index] = rect;
        }

        public void RefreshHover(Vector2 mouse, Vector2 scroll, int rowCount, int columnCount)
        {
            int nextColumn = -1;
            int nextRow = -1;
            if (ContainsColumnChrome(mouse))
            {
                float originX = ColumnToolView.Contains(mouse) ? ColumnToolView.x : ColumnHeaderView.x;
                nextColumn = HitIndex(mouse.x - originX + scroll.x, columnCount, true);
            }

            if (ContainsRowChrome(mouse))
            {
                float originY = RowToolView.Contains(mouse)
                    ? RowToolView.y
                    : (FixedColumnsView.height > 1f ? FixedColumnsView.y : RowHeaderView.y);
                nextRow = HitIndex(mouse.y - originY + scroll.y, rowCount, false);
            }

            bool overHeaders = ContainsColumnChrome(mouse) || ContainsRowChrome(mouse);
            bool changed = _hotColumn != nextColumn || _hotRow != nextRow || _overHeaders != overHeaders;
            _hotColumn = nextColumn;
            _hotRow = nextRow;
            _overHeaders = overHeaders;
            if (Repaint == null)
                return;

            // 布局会先把悬停记下来。若只在“刚变化”时重绘，紧跟着的鼠标移动会以为没有变化，工具头要等下一次别的重绘才出现。
            // 和分割线一样：原始事件仍是鼠标移动时，只要停在表头上就请求重绘。
            UnityEngine.Event current = UnityEngine.Event.current;
            UnityEngine.EventType type = current.type;
            UnityEngine.EventType raw = current.rawType;
            bool pointer = type == UnityEngine.EventType.MouseMove
                || type == UnityEngine.EventType.MouseDrag
                || type == UnityEngine.EventType.MouseDown
                || type == UnityEngine.EventType.MouseUp
                || raw == UnityEngine.EventType.MouseMove
                || raw == UnityEngine.EventType.MouseDrag
                || raw == UnityEngine.EventType.MouseDown
                || raw == UnityEngine.EventType.MouseUp;
            if (pointer && (changed || overHeaders))
                Repaint();
            else if (type == UnityEngine.EventType.Repaint && changed)
                Repaint();
        }

        /// <summary>滚轮停在冻结的列头或行头上时，仍然滚动表格正文。</summary>
        public void HandleWheel(ref Vector2 scroll)
        {
            UnityEngine.Event current = UnityEngine.Event.current;
            if (current.type != UnityEngine.EventType.ScrollWheel)
                return;

            float deltaX = current.delta.x * 20f;
            float deltaY = current.delta.y * 20f;
            if (HeaderBandRect.height > 1f && HeaderBandRect.Contains(current.mousePosition))
            {
                scroll.x = Mathf.Max(0f, scroll.x + deltaX + deltaY);
                current.Use();
                if (Repaint != null)
                    Repaint();
                return;
            }

            if (RowSlotRect.width > 1f && RowSlotRect.Contains(current.mousePosition))
            {
                scroll.x = Mathf.Max(0f, scroll.x + deltaX);
                scroll.y = Mathf.Max(0f, scroll.y + deltaY);
                current.Use();
                if (Repaint != null)
                    Repaint();
            }
        }

        public void BeginResizeHoverScan()
        {
            _scanIndex = -1;
        }

        /// <summary>正在拖这条分割线改尺寸。指针只是停在分割线上时不高亮。</summary>
        public bool IsResizeDividerDragging(int index, bool column)
        {
            return index >= 0 && _resizeIndex >= 0 && _resizeIsColumn == column && _resizeIndex == index;
        }

        public void BeginInsertHoverScan()
        {
            _insertScanIndex = -2;
            _insertScanHit = false;
        }

        /// <summary>加号热区命中时记下它对准的分割线。-1 表示第一列左侧或第一行上方。</summary>
        public void ConsiderInsertDivider(Rect button, int index, bool column)
        {
            if (_insertScanHit || index < -1)
                return;

            UnityEngine.Event current = UnityEngine.Event.current;
            if (current == null || !button.Contains(current.mousePosition))
                return;

            _insertScanHit = true;
            _insertScanIndex = index;
            _insertScanColumn = column;
        }

        /// <summary>上一帧指针所在加号对应的分割线。正在拖分割线改尺寸时不返回，避免和拖拽高亮叠在一起。</summary>
        public bool TryGetInsertDivider(out int index, out bool column)
        {
            index = _insertHoverIndex;
            column = _insertHoverColumn;
            return _resizeIndex < 0 && _insertHoverIndex >= -1;
        }

        public void EndResizeHoverScan()
        {
            UnityEngine.Event current = UnityEngine.Event.current;
            if (current == null)
                return;

            UnityEngine.EventType type = current.type;
            UnityEngine.EventType raw = current.rawType;
            bool apply = type == UnityEngine.EventType.Repaint
                || type == UnityEngine.EventType.MouseMove
                || type == UnityEngine.EventType.MouseDrag
                || type == UnityEngine.EventType.MouseDown
                || type == UnityEngine.EventType.MouseUp
                || raw == UnityEngine.EventType.MouseMove
                || raw == UnityEngine.EventType.MouseDrag
                || raw == UnityEngine.EventType.MouseDown
                || raw == UnityEngine.EventType.MouseUp;
            if (!apply)
                return;

            bool changed = _hoverIndex != _scanIndex || (_scanIndex >= 0 && _hoverIsColumn != _scanIsColumn);
            _hoverIndex = _scanIndex;
            _hoverIsColumn = _scanIsColumn;
            _overResize = _resizeIndex >= 0 || _hoverIndex >= 0;
            if (Repaint == null)
                return;

            bool pointer = type == UnityEngine.EventType.MouseMove
                || type == UnityEngine.EventType.MouseDrag
                || type == UnityEngine.EventType.MouseDown
                || type == UnityEngine.EventType.MouseUp
                || raw == UnityEngine.EventType.MouseMove
                || raw == UnityEngine.EventType.MouseDrag
                || raw == UnityEngine.EventType.MouseDown
                || raw == UnityEngine.EventType.MouseUp;
            if (pointer && (changed || _overResize))
                Repaint();
            else if (type == UnityEngine.EventType.Repaint && changed)
                Repaint();
        }

        public void EndInsertHoverScan()
        {
            UnityEngine.Event current = UnityEngine.Event.current;
            if (current == null)
                return;

            UnityEngine.EventType type = current.type;
            UnityEngine.EventType raw = current.rawType;
            bool apply = type == UnityEngine.EventType.Repaint
                || type == UnityEngine.EventType.MouseMove
                || type == UnityEngine.EventType.MouseDrag
                || type == UnityEngine.EventType.MouseDown
                || type == UnityEngine.EventType.MouseUp
                || raw == UnityEngine.EventType.MouseMove
                || raw == UnityEngine.EventType.MouseDrag
                || raw == UnityEngine.EventType.MouseDown
                || raw == UnityEngine.EventType.MouseUp;
            if (!apply)
                return;

            bool changed = _insertHoverIndex != _insertScanIndex
                || (_insertScanIndex >= -1 && _insertHoverColumn != _insertScanColumn);
            _insertHoverIndex = _insertScanIndex;
            _insertHoverColumn = _insertScanColumn;
            if (Repaint != null && changed)
                Repaint();
        }

        public void HandleResize(Rect line, int index, bool column, float min, float max)
        {
            HandleResize(line, index, column, false, min, max);
        }

        public void HandleFieldResize(Rect line, int layoutColumn, float min, float max)
        {
            HandleResize(line, layoutColumn, true, true, min, max);
        }

        void HandleResize(Rect line, int index, bool column, bool fieldColumn, float min, float max)
        {
            Rect hot = line;
            if (column)
            {
                hot.x -= 5f;
                hot.width += 10f;
            }
            else
            {
                hot.y -= 5f;
                hot.height += 10f;
            }

            ConsiderResizeHover(hot, index, column);
            EditorGUIUtility.AddCursorRect(hot, column ? MouseCursor.ResizeHorizontal : MouseCursor.ResizeVertical);
            int id = GUIUtility.GetControlID(FocusType.Passive);
            UnityEngine.Event current = UnityEngine.Event.current;
            bool active = GUIUtility.hotControl == id;

            if (current.type == UnityEngine.EventType.MouseDown && current.button == 0 && GUIUtility.hotControl == 0 && hot.Contains(current.mousePosition))
            {
                GUIUtility.hotControl = id;
                _resizeIndex = index;
                _resizeIsColumn = column;
                _resizeIsFieldColumn = fieldColumn;
                _resizeStartMouse = column ? current.mousePosition.x : current.mousePosition.y;
                if (!column)
                    _resizeStartSize = _metrics.RowHeight(index);
                else if (fieldColumn)
                    _resizeStartSize = _metrics.FieldColumnWidth(index);
                else
                    _resizeStartSize = _metrics.ColumnWidth(index);
                current.Use();
                if (Repaint != null)
                    Repaint();
                return;
            }

            if (!active)
                return;

            if (current.type == UnityEngine.EventType.MouseDrag)
            {
                float delta = (column ? current.mousePosition.x : current.mousePosition.y) - _resizeStartMouse;
                float size = Mathf.Clamp(_resizeStartSize + delta, min, max);
                if (!column)
                    _metrics.SetRowHeight(index, size);
                else if (_resizeIsFieldColumn)
                    _metrics.SetFieldColumnWidth(index, size);
                else
                    _metrics.SetColumnWidth(index, size);
                current.Use();
                if (Repaint != null)
                    Repaint();
                return;
            }

            if (current.rawType == UnityEngine.EventType.MouseUp && current.button == 0)
            {
                GUIUtility.hotControl = 0;
                _resizeIndex = -1;
                _resizeIsFieldColumn = false;
                current.Use();
                if (Repaint != null)
                    Repaint();
            }
        }

        void ConsiderResizeHover(Rect hot, int index, bool column)
        {
            if (_scanIndex >= 0 || index < 0)
                return;

            UnityEngine.Event current = UnityEngine.Event.current;
            if (current == null || !hot.Contains(current.mousePosition))
                return;

            _scanIndex = index;
            _scanIsColumn = column;
        }

        public void BeginReorder(int controlId, Rect rect, bool column, int index)
        {
            UnityEngine.Event current = UnityEngine.Event.current;
            if (current.type != UnityEngine.EventType.MouseDown || current.button != 0 || GUIUtility.hotControl != 0)
                return;
            if (!rect.Contains(current.mousePosition))
                return;

            GUIUtility.hotControl = controlId;
            GUIUtility.keyboardControl = 0;
            _activeDragId = controlId;
            _dragKind = column ? TableReorderKind.Column : TableReorderKind.Row;
            _dragIndex = index;
            _dropIndex = index;
            _dragStart = current.mousePosition;
            _dragging = false;
            current.Use();
        }

        public void UpdateReorder(Action<bool, int, int> commitMove)
        {
            if (_activeDragId == 0 || GUIUtility.hotControl != _activeDragId)
                return;

            UnityEngine.Event current = UnityEngine.Event.current;
            if (_dragging)
            {
                Vector2 pointer = current.mousePosition;
                EditorGUIUtility.AddCursorRect(new Rect(pointer.x - 2000f, pointer.y - 2000f, 4000f, 4000f), MouseCursor.MoveArrow);
            }

            if (current.type == UnityEngine.EventType.KeyDown && current.keyCode == KeyCode.Escape)
            {
                EndDrag();
                current.Use();
                if (Repaint != null)
                    Repaint();
                return;
            }

            if (current.type == UnityEngine.EventType.MouseDrag)
            {
                if (!_dragging && (current.mousePosition - _dragStart).sqrMagnitude >= 25f)
                    _dragging = true;
                if (_dragging)
                {
                    _dropIndex = _dragKind == TableReorderKind.Row
                        ? HitDragIndex(_rowHeaderRects, current.mousePosition, true)
                        : HitDragIndex(_columnHeaderRects, current.mousePosition, false);
                    current.Use();
                    if (Repaint != null)
                        Repaint();
                }
                return;
            }

            if (current.rawType != UnityEngine.EventType.MouseUp || current.button != 0)
                return;

            if (_dragging)
            {
                _dropIndex = _dragKind == TableReorderKind.Row
                    ? HitDragIndex(_rowHeaderRects, current.mousePosition, true)
                    : HitDragIndex(_columnHeaderRects, current.mousePosition, false);
            }

            int from = _dragIndex;
            int to = _dropIndex;
            TableReorderKind kind = _dragKind;
            bool moved = _dragging && to >= 0 && to != from;
            EndDrag();
            current.Use();

            if (!moved)
            {
                if (Repaint != null)
                    Repaint();
                return;
            }

            if (commitMove != null)
                commitMove(kind == TableReorderKind.Column, from, to);
        }

        public void EndDrag()
        {
            if (_activeDragId != 0 && GUIUtility.hotControl == _activeDragId)
                GUIUtility.hotControl = 0;
            _dragging = false;
            _dragKind = TableReorderKind.None;
            _activeDragId = 0;
            _dragIndex = -1;
            _dropIndex = -1;
        }

        public void DrawDragMarker(Rect rect, int index, bool column)
        {
            if (!_dragging)
                return;
            if (column && _dragKind != TableReorderKind.Column)
                return;
            if (!column && _dragKind != TableReorderKind.Row)
                return;

            if (index == _dragIndex)
                EditorGUI.DrawRect(rect, new Color(0.2f, 0.7f, 1f, 0.16f));

            if (index != _dropIndex || index == _dragIndex)
                return;

            if (column)
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, 4f, rect.height), new Color(0.2f, 0.7f, 1f, 1f));
            else
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 4f), new Color(0.2f, 0.7f, 1f, 1f));
        }

        public int HitIndex(float position, int count, bool column)
        {
            if (count <= 0 || position < 0f)
                return -1;

            float cursor = 0f;
            for (int i = 0; i < count; i++)
            {
                float size = column ? _metrics.ColumnWidth(i) : _metrics.RowHeight(i);
                if (position < cursor + size)
                    return i;
                cursor += size;
                if (i < count - 1 && position < cursor + TableMetrics.GridLine)
                    return i;
                cursor += TableMetrics.GridLine;
            }

            return -1;
        }

        bool ContainsColumnChrome(Vector2 mouse)
        {
            if (ColumnToolView.width > 1f && ColumnToolView.Contains(mouse))
                return true;
            return ColumnHeaderView.width > 1f && ColumnHeaderView.Contains(mouse);
        }

        bool ContainsRowChrome(Vector2 mouse)
        {
            if (RowToolView.height > 1f && RowToolView.Contains(mouse))
                return true;
            if (FixedColumnsView.height > 1f && FixedColumnsView.Contains(mouse))
                return true;
            return RowHeaderView.height > 1f && RowHeaderView.Contains(mouse);
        }

        static int HitDragIndex(Rect[] rects, Vector2 mouse, bool vertical)
        {
            if (rects == null || rects.Length == 0)
                return -1;

            int nearest = 0;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < rects.Length; i++)
            {
                float distance = vertical
                    ? Mathf.Abs(mouse.y - rects[i].center.y)
                    : Mathf.Abs(mouse.x - rects[i].center.x);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = i;
                }
            }

            return nearest;
        }

        static void EnsureRects(ref Rect[] rects, int count)
        {
            if (count < 0)
                count = 0;
            if (rects == null || rects.Length != count)
                rects = new Rect[count];
        }
    }
}
