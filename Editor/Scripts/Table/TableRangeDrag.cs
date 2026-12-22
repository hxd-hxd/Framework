using System;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 从矩形选区边框拖动。默认移动，按住 Ctrl 复制。框选仍从格子内部开始，两者分开。
    /// 按下发生在表体绘制时，坐标跟格子走；拖动和松开在滚动结束后处理，坐标跟视口走。
    /// </summary>
    public sealed class TableRangeDrag
    {
        public struct Drop
        {
            public int SrcRowMin;
            public int SrcColumnMin;
            public int SrcRowMax;
            public int SrcColumnMax;
            public int DestRowMin;
            public int DestColumnMin;
            public int DestRowMax;
            public int DestColumnMax;
            public int FocusRow;
            public int FocusColumn;
            public bool Copy;
        }

        const float DragThreshold = 5f;
        const float EdgeScrollPad = 18f;
        const float EdgeScrollStep = 12f;

        readonly TableSelection _selection;
        readonly TableMetrics _metrics;
        readonly TableSelectionChrome _chrome;

        Rect _bodyOrigin;
        int _controlId;
        int _dragId;
        bool _dragging;
        bool _copy;
        Vector2 _dragStart;
        int _srcRowMin;
        int _srcColumnMin;
        int _srcRowMax;
        int _srcColumnMax;
        int _grabRow;
        int _grabColumn;
        int _destRowMin;
        int _destColumnMin;
        int _destRowMax;
        int _destColumnMax;
        bool _hasDrop;
        Drop _drop;
        string _tooltip;

        public Action Repaint;

        public TableRangeDrag(TableSelection selection, TableMetrics metrics, TableSelectionChrome chrome)
        {
            _selection = selection;
            _metrics = metrics;
            _chrome = chrome;
        }

        public bool Active
        {
            get { return _dragId != 0; }
        }

        public bool Dragging
        {
            get { return _dragging; }
        }

        public bool Copy
        {
            get { return _copy; }
        }

        public string Tooltip
        {
            get { return _tooltip; }
        }

        public void SetBodyOrigin(Rect bodyOrigin)
        {
            _bodyOrigin = bodyOrigin;
        }

        /// <summary>每帧表体绘制都要取一次控件编号，拖动过程中 hotControl 才能对上。</summary>
        public void AllocateControl()
        {
            _controlId = GUIUtility.GetControlID(FocusType.Passive);
        }

        public bool CanStart(bool transferReady)
        {
            return transferReady && _selection != null && _selection.IsRectangular();
        }

        public bool HitBorder(Vector2 mouse, Rect bodyOrigin)
        {
            Rect bounds;
            return TryBoundsRect(bodyOrigin, out bounds) && _chrome.HitBorder(mouse, bounds, TableSelectionChrome.BorderHotPad);
        }

        public bool TrySelectionBounds(Rect bodyOrigin, out Rect bounds)
        {
            return TryBoundsRect(bodyOrigin, out bounds);
        }

        public bool TryDestBounds(Rect bodyOrigin, out Rect bounds)
        {
            bounds = default(Rect);
            if (!_dragging || _chrome == null || _metrics == null)
                return false;
            bounds = _chrome.BoundsRect(_metrics, bodyOrigin, _destRowMin, _destColumnMin, _destRowMax, _destColumnMax);
            return bounds.width > 1f && bounds.height > 1f;
        }

        /// <summary>在表体里按下边框时开始拖。成功则吃掉事件，格子不要再开框选。</summary>
        public bool HandlePress(Rect bodyOrigin, bool enabled)
        {
            _bodyOrigin = bodyOrigin;
            if (!enabled || Active || _selection == null || _chrome == null)
                return false;

            UnityEngine.Event current = UnityEngine.Event.current;
            if (current == null || current.type != UnityEngine.EventType.MouseDown || current.button != 0)
                return false;
            if (GUIUtility.hotControl != 0)
                return false;
            if (!HitBorder(current.mousePosition, bodyOrigin))
                return false;

            int grabRow;
            int grabColumn;
            if (!TryHitBody(current.mousePosition, bodyOrigin, out grabRow, out grabColumn))
                return false;

            int rowMin;
            int columnMin;
            int rowMax;
            int columnMax;
            if (!_selection.TryGetBounds(out rowMin, out columnMin, out rowMax, out columnMax))
                return false;

            _dragId = _controlId != 0 ? _controlId : GUIUtility.GetControlID(FocusType.Passive);
            _dragging = false;
            _copy = current.control || current.command;
            _dragStart = current.mousePosition;
            _srcRowMin = rowMin;
            _srcColumnMin = columnMin;
            _srcRowMax = rowMax;
            _srcColumnMax = columnMax;
            _grabRow = grabRow;
            _grabColumn = grabColumn;
            _destRowMin = rowMin;
            _destColumnMin = columnMin;
            _destRowMax = rowMax;
            _destColumnMax = columnMax;
            _tooltip = null;
            _hasDrop = false;

            GUIUtility.hotControl = _dragId;
            GUIUtility.keyboardControl = 0;
            EditorGUIUtility.editingTextField = false;
            current.Use();
            RequestRepaint();
            return true;
        }

        public void Update(ref Vector2 scroll)
        {
            if (_dragId == 0)
                return;

            UnityEngine.Event current = UnityEngine.Event.current;
            if (current == null)
                return;

            if (current.type == UnityEngine.EventType.KeyDown && current.keyCode == KeyCode.Escape)
            {
                EndDrag();
                current.Use();
                RequestRepaint();
                return;
            }

            bool owns = GUIUtility.hotControl == _dragId;
            if (!owns)
                return;

            _copy = current.control || current.command;
            if (current.type == UnityEngine.EventType.MouseDrag)
            {
                if (!_dragging && (current.mousePosition - WindowDragStart()).sqrMagnitude >= DragThreshold * DragThreshold)
                    _dragging = true;

                if (_dragging)
                {
                    AutoScroll(ref scroll, current.mousePosition);
                    UpdateDest(current.mousePosition);
                    current.Use();
                    RequestRepaint();
                }

                return;
            }

            if (current.rawType != UnityEngine.EventType.MouseUp || current.button != 0)
                return;

            bool dragged = _dragging;
            if (dragged)
                UpdateDest(current.mousePosition);

            if (dragged && !SameRange())
            {
                _drop = new Drop
                {
                    SrcRowMin = _srcRowMin,
                    SrcColumnMin = _srcColumnMin,
                    SrcRowMax = _srcRowMax,
                    SrcColumnMax = _srcColumnMax,
                    DestRowMin = _destRowMin,
                    DestColumnMin = _destColumnMin,
                    DestRowMax = _destRowMax,
                    DestColumnMax = _destColumnMax,
                    FocusRow = _selection.FocusRow + (_destRowMin - _srcRowMin),
                    FocusColumn = _selection.FocusColumn + (_destColumnMin - _srcColumnMin),
                    Copy = _copy
                };
                _hasDrop = true;
            }

            EndDrag();
            current.Use();
            RequestRepaint();
        }

        public bool TryTakeDrop(out Drop drop)
        {
            drop = _drop;
            if (!_hasDrop)
                return false;
            _hasDrop = false;
            return true;
        }

        public void EndDrag()
        {
            if (_dragId != 0 && GUIUtility.hotControl == _dragId)
                GUIUtility.hotControl = 0;
            _dragId = 0;
            _dragging = false;
            _copy = false;
            _tooltip = null;
        }

        bool TryBoundsRect(Rect bodyOrigin, out Rect bounds)
        {
            bounds = default(Rect);
            if (_selection == null || _chrome == null || _metrics == null || !_selection.IsRectangular())
                return false;

            int rowMin;
            int columnMin;
            int rowMax;
            int columnMax;
            if (!_selection.TryGetBounds(out rowMin, out columnMin, out rowMax, out columnMax))
                return false;

            bounds = _chrome.BoundsRect(_metrics, bodyOrigin, rowMin, columnMin, rowMax, columnMax);
            return bounds.width > 1f && bounds.height > 1f;
        }

        void UpdateDest(Vector2 mouse)
        {
            int hitRow;
            int hitColumn;
            if (!_selection.TryHitCell(mouse, out hitRow, out hitColumn))
                return;

            int rowDelta = hitRow - _grabRow;
            int columnDelta = hitColumn - _grabColumn;
            int height = _srcRowMax - _srcRowMin;
            int width = _srcColumnMax - _srcColumnMin;
            int rowCount = _selection.ViewRowCount;
            int columnCount = _selection.ViewColumnCount;

            int destRowMin = _srcRowMin + rowDelta;
            int destColumnMin = _srcColumnMin + columnDelta;
            if (rowCount > 0)
            {
                if (destRowMin < 0)
                    destRowMin = 0;
                if (destRowMin + height >= rowCount)
                    destRowMin = Mathf.Max(0, rowCount - 1 - height);
            }

            if (columnCount > 0)
            {
                if (destColumnMin < 0)
                    destColumnMin = 0;
                if (destColumnMin + width >= columnCount)
                    destColumnMin = Mathf.Max(0, columnCount - 1 - width);
            }

            _destRowMin = destRowMin;
            _destColumnMin = destColumnMin;
            _destRowMax = destRowMin + height;
            _destColumnMax = destColumnMin + width;
            _tooltip = BuildTooltip();
        }

        string BuildTooltip()
        {
            string action = _copy ? "复制" : "替换";
            string rows = FormatSpan("行", _destRowMin, _destRowMax);
            string columns = FormatSpan("列", _destColumnMin, _destColumnMax);
            return action + " " + rows + "，" + columns;
        }

        static string FormatSpan(string prefix, int min, int max)
        {
            int from = min + 1;
            int to = max + 1;
            if (from == to)
                return prefix + from;
            return prefix + from + "-" + to;
        }

        bool SameRange()
        {
            return _destRowMin == _srcRowMin
                && _destColumnMin == _srcColumnMin
                && _destRowMax == _srcRowMax
                && _destColumnMax == _srcColumnMax;
        }

        void AutoScroll(ref Vector2 scroll, Vector2 mouse)
        {
            Rect viewport = _selection.ScrollViewport;
            if (viewport.width <= 1f || viewport.height <= 1f)
                return;

            if (mouse.y < viewport.y + EdgeScrollPad)
                scroll.y -= EdgeScrollStep;
            else if (mouse.y > viewport.yMax - EdgeScrollPad)
                scroll.y += EdgeScrollStep;

            if (mouse.x < viewport.x + EdgeScrollPad)
                scroll.x -= EdgeScrollStep;
            else if (mouse.x > viewport.xMax - EdgeScrollPad)
                scroll.x += EdgeScrollStep;

            if (scroll.x < 0f)
                scroll.x = 0f;
            if (scroll.y < 0f)
                scroll.y = 0f;
        }

        Vector2 WindowDragStart()
        {
            Rect viewport = _selection.ScrollViewport;
            if (viewport.width <= 1f || viewport.height <= 1f)
                return _dragStart;

            return new Vector2(
                viewport.x + _dragStart.x - _selection.Scroll.x,
                viewport.y + _dragStart.y - _selection.Scroll.y);
        }

        bool TryHitBody(Vector2 mouse, Rect bodyOrigin, out int row, out int column)
        {
            row = HitAxis(mouse.y - bodyOrigin.y, _selection.ViewRowCount, false);
            column = HitAxis(mouse.x - bodyOrigin.x, _selection.ViewColumnCount, true);
            return row >= 0 && column >= 0;
        }

        int HitAxis(float position, int count, bool column)
        {
            if (count <= 0 || _metrics == null)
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

        void RequestRepaint()
        {
            if (Repaint != null)
                Repaint();
        }
    }
}
