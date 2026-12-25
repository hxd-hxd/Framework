using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 选中外观。连续选中的格子只在最外围描边，拖动替换的虚线框和提示也画在这里。
    /// 以后要加填充手柄等，覆盖对应的绘制方法即可，不必改格子循环。
    /// </summary>
    public class TableSelectionChrome
    {
        public const float BorderThickness = 2f;
        public const float BorderHotPad = 4f;
        const float DashLength = 6f;
        const float DashGap = 4f;

        static GUIStyle _tooltipStyle;

        public static Color SelectionColor()
        {
            return new Color(0.35f, 0.62f, 1f, 1f);
        }

        public static Color PreviewColor()
        {
            return new Color(0.35f, 0.62f, 1f, 0.95f);
        }

        /// <summary>选区包围矩形，坐标与格子绘制相同。</summary>
        public virtual Rect BoundsRect(TableMetrics metrics, Rect origin, int rowMin, int columnMin, int rowMax, int columnMax)
        {
            if (metrics == null)
                return default(Rect);

            float x = origin.x + metrics.ColumnOffset(columnMin);
            float y = origin.y + metrics.RowOffset(rowMin);
            float xMax = origin.x + metrics.ColumnOffset(columnMax) + metrics.ColumnWidth(columnMax);
            float yMax = origin.y + metrics.RowOffset(rowMax) + metrics.RowHeight(rowMax);
            return Rect.MinMaxRect(x, y, xMax, yMax);
        }

        public virtual Rect CellRect(TableMetrics metrics, Rect origin, int row, int column)
        {
            if (metrics == null)
                return default(Rect);

            return new Rect(
                origin.x + metrics.ColumnOffset(column),
                origin.y + metrics.RowOffset(row),
                metrics.ColumnWidth(column),
                metrics.RowHeight(row));
        }

        /// <summary>指针是否落在包围盒外沿热区。内部仍留给框选和字段。</summary>
        public virtual bool HitBorder(Vector2 mouse, Rect bounds, float pad)
        {
            if (bounds.width < 1f || bounds.height < 1f)
                return false;
            if (pad < 1f)
                pad = BorderHotPad;

            Rect outer = new Rect(bounds.x - pad, bounds.y - pad, bounds.width + pad * 2f, bounds.height + pad * 2f);
            if (!outer.Contains(mouse))
                return false;

            float innerPad = Mathf.Min(pad, Mathf.Min(bounds.width, bounds.height) * 0.5f - 0.5f);
            if (innerPad < 1f)
                return true;

            Rect inner = new Rect(bounds.x + innerPad, bounds.y + innerPad, bounds.width - innerPad * 2f, bounds.height - innerPad * 2f);
            return !inner.Contains(mouse);
        }

        /// <summary>按可见范围画选中轮廓。矩形选区画一整圈，其余按外轮廓拼接。</summary>
        public virtual void DrawSelection(
            TableSelection selection,
            TableMetrics metrics,
            Rect origin,
            int rowStart,
            int rowEnd,
            int columnStart,
            int columnEnd)
        {
            if (selection == null || metrics == null || !selection.HasSelection)
                return;
            if (UnityEngine.Event.current.type != UnityEngine.EventType.Repaint)
                return;

            int rowMin;
            int columnMin;
            int rowMax;
            int columnMax;
            if (!selection.TryGetBounds(out rowMin, out columnMin, out rowMax, out columnMax))
                return;

            Color color = SelectionColor();
            if (selection.IsRectangular() && !selection.HasUnboundedMarks)
            {
                DrawSolidBorder(BoundsRect(metrics, origin, rowMin, columnMin, rowMax, columnMax), color);
                return;
            }

            DrawContour(selection, metrics, origin, rowStart, rowEnd, columnStart, columnEnd, color);
        }

        public virtual void DrawDropPreview(Rect destBounds)
        {
            if (destBounds.width < 1f || destBounds.height < 1f)
                return;
            if (UnityEngine.Event.current.type != UnityEngine.EventType.Repaint)
                return;

            DrawDashedBorder(destBounds, PreviewColor());
        }

        public virtual void DrawTooltip(Vector2 mouse, string text)
        {
            if (string.IsNullOrEmpty(text))
                return;
            if (UnityEngine.Event.current.type != UnityEngine.EventType.Repaint)
                return;

            GUIStyle style = TooltipStyle();
            GUIContent content = new GUIContent(text);
            Vector2 size = style.CalcSize(content);
            Rect rect = new Rect(mouse.x + 16f, mouse.y + 18f, size.x + 12f, size.y + 6f);
            EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin
                ? new Color(0.12f, 0.12f, 0.12f, 0.92f)
                : new Color(1f, 1f, 0.88f, 0.95f));
            DrawSolidBorder(rect, new Color(0.35f, 0.35f, 0.35f, 0.8f));
            GUI.Label(new Rect(rect.x + 6f, rect.y + 3f, size.x, size.y), content, style);
        }

        public virtual void AddBorderCursor(Rect bounds)
        {
            if (bounds.width < 1f || bounds.height < 1f)
                return;

            float pad = BorderHotPad;
            EditorGUIUtility.AddCursorRect(new Rect(bounds.x - pad, bounds.y - pad, bounds.width + pad * 2f, pad * 2f), MouseCursor.MoveArrow);
            EditorGUIUtility.AddCursorRect(new Rect(bounds.x - pad, bounds.yMax - pad, bounds.width + pad * 2f, pad * 2f), MouseCursor.MoveArrow);
            EditorGUIUtility.AddCursorRect(new Rect(bounds.x - pad, bounds.y + pad, pad * 2f, Mathf.Max(0f, bounds.height - pad * 2f)), MouseCursor.MoveArrow);
            EditorGUIUtility.AddCursorRect(new Rect(bounds.xMax - pad, bounds.y + pad, pad * 2f, Mathf.Max(0f, bounds.height - pad * 2f)), MouseCursor.MoveArrow);
        }

        protected virtual void DrawContour(
            TableSelection selection,
            TableMetrics metrics,
            Rect origin,
            int rowStart,
            int rowEnd,
            int columnStart,
            int columnEnd,
            Color color)
        {
            float grid = TableMetrics.GridLine;
            for (int row = rowStart; row < rowEnd; row++)
            {
                for (int column = columnStart; column < columnEnd; column++)
                {
                    if (!selection.IsCellSelected(row, column))
                        continue;

                    Rect rect = CellRect(metrics, origin, row, column);
                    bool top = !selection.IsCellSelected(row - 1, column);
                    bool bottom = !selection.IsCellSelected(row + 1, column);
                    bool left = !selection.IsCellSelected(row, column - 1);
                    bool right = !selection.IsCellSelected(row, column + 1);

                    if (top)
                    {
                        float xMax = rect.xMax;
                        if (selection.IsCellSelected(row, column + 1) && !selection.IsCellSelected(row - 1, column + 1))
                            xMax += grid;
                        EditorGUI.DrawRect(new Rect(rect.x, rect.y, xMax - rect.x, BorderThickness), color);
                    }

                    if (bottom)
                    {
                        float xMax = rect.xMax;
                        if (selection.IsCellSelected(row, column + 1) && !selection.IsCellSelected(row + 1, column + 1))
                            xMax += grid;
                        EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - BorderThickness, xMax - rect.x, BorderThickness), color);
                    }

                    if (left)
                    {
                        float yMax = rect.yMax;
                        if (selection.IsCellSelected(row + 1, column) && !selection.IsCellSelected(row + 1, column - 1))
                            yMax += grid;
                        EditorGUI.DrawRect(new Rect(rect.x, rect.y, BorderThickness, yMax - rect.y), color);
                    }

                    if (right)
                    {
                        float yMax = rect.yMax;
                        if (selection.IsCellSelected(row + 1, column) && !selection.IsCellSelected(row + 1, column + 1))
                            yMax += grid;
                        EditorGUI.DrawRect(new Rect(rect.xMax - BorderThickness, rect.y, BorderThickness, yMax - rect.y), color);
                    }
                }
            }
        }

        protected static void DrawSolidBorder(Rect rect, Color color)
        {
            float thickness = BorderThickness;
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, thickness), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, thickness, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        protected static void DrawDashedBorder(Rect rect, Color color)
        {
            float thickness = BorderThickness;
            DrawDashedHorizontal(rect.x, rect.xMax, rect.y, thickness, color);
            DrawDashedHorizontal(rect.x, rect.xMax, rect.yMax - thickness, thickness, color);
            DrawDashedVertical(rect.y, rect.yMax, rect.x, thickness, color);
            DrawDashedVertical(rect.y, rect.yMax, rect.xMax - thickness, thickness, color);
        }

        static void DrawDashedHorizontal(float x0, float x1, float y, float thickness, Color color)
        {
            float x = x0;
            while (x < x1)
            {
                float next = Mathf.Min(x1, x + DashLength);
                EditorGUI.DrawRect(new Rect(x, y, next - x, thickness), color);
                x = next + DashGap;
            }
        }

        static void DrawDashedVertical(float y0, float y1, float x, float thickness, Color color)
        {
            float y = y0;
            while (y < y1)
            {
                float next = Mathf.Min(y1, y + DashLength);
                EditorGUI.DrawRect(new Rect(x, y, thickness, next - y), color);
                y = next + DashGap;
            }
        }

        static GUIStyle TooltipStyle()
        {
            if (_tooltipStyle == null)
            {
                _tooltipStyle = new GUIStyle(EditorStyles.miniLabel)
                {
                    alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(0, 0, 0, 0)
                };
            }

            _tooltipStyle.normal.textColor = EditorGUIUtility.isProSkin ? Color.white : Color.black;
            return _tooltipStyle;
        }
    }
}
