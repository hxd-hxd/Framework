using System;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    public enum TableAxis
    {
        Row,
        Column,
    }

    /// <summary>
    /// 行、列各放一个实例。悬停到某一格才显示拖动手柄；不允许调序时手柄不出现。
    /// 加号的位置由外壳按滚动偏移算好，这里只负责按钮样子。
    /// </summary>
    public class TableToolHeader
    {
        static readonly GUIContent ColumnGripContent = new GUIContent(string.Empty, "拖动调整列顺序");
        static readonly GUIContent RowGripContent = new GUIContent(string.Empty, "拖动调整行顺序");
        static readonly GUIContent ColumnInsertContent = new GUIContent("+", "在此列前面插入一列，新格子填入默认项");
        static readonly GUIContent ColumnAppendContent = new GUIContent("+", "在此列后面插入一列，新格子填入默认项");
        static readonly GUIContent RowInsertContent = new GUIContent("+", "在此行前面插入一行，新格子填入默认项");
        static readonly GUIContent RowAppendContent = new GUIContent("+", "在此行后面插入一行，新格子填入默认项");

        static readonly GUIContent HitContent = new GUIContent(string.Empty);

        /// <summary>为 true 时改用 <see cref="DrawCenteredPlus"/> 的笔画加号。当前使用 “+” 字符。</summary>
        static readonly bool DrawPlusAsStrokes = false;

        GUIStyle _addStyle;

        public TableToolHeader(TableAxis axis)
        {
            Axis = axis;
        }

        public TableAxis Axis { get; private set; }

        public GUIContent InsertBeforeContent
        {
            get { return Axis == TableAxis.Column ? ColumnInsertContent : RowInsertContent; }
        }

        public GUIContent InsertAfterContent
        {
            get { return Axis == TableAxis.Column ? ColumnAppendContent : RowAppendContent; }
        }

        public virtual void OnGUI(TableContext context)
        {
            if (context.Model == null || context.Pointer == null)
                return;

            bool column = Axis == TableAxis.Column;
            int index = column ? context.Column : context.Row;
            int dataCount = column ? context.Model.ColumnCount : context.Model.RowCount;
            bool inData = index >= 0 && index < dataCount;
            bool canMove = inData && (column ? context.Model.CanMoveColumn : context.Model.CanMoveRow);
            // 每一格都取一次控件号，悬停换格时热控件才不会串。
            int dragId = GUIUtility.GetControlID(FocusType.Passive);
            Rect grip = column ? ColumnGripRect(context.Rect) : RowGripRect(context.Rect);
            bool hot = column ? context.Pointer.HotColumn == index : context.Pointer.HotRow == index;
            if (canMove && hot)
            {
                EditorGUIUtility.AddCursorRect(grip, MouseCursor.MoveArrow);
                GUI.Label(grip, column ? ColumnGripContent : RowGripContent, GUIStyle.none);
                context.Pointer.BeginReorder(dragId, grip, column, index);
                DrawGripIcon(grip);
            }

            context.Pointer.DrawDragMarker(grip, index, column);
        }

        public virtual void DrawInsertButton(Rect rect, GUIContent content, bool enabled, Action onClick)
        {
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = EditorGUIUtility.isProSkin
                ? new Color(0.65f, 1.45f, 0.55f)
                : new Color(0.7f, 1.35f, 0.55f);
            GUIStyle style = AddStyle();
            using (new EditorGUI.DisabledScope(!enabled))
            {
                if (DrawPlusAsStrokes)
                {
                    HitContent.tooltip = content != null ? content.tooltip : string.Empty;
                    if (GUI.Button(rect, HitContent, style) && enabled && onClick != null)
                        onClick();
                    DrawCenteredPlus(rect, style);
                }
                else if (GUI.Button(rect, content, style) && enabled && onClick != null)
                {
                    onClick();
                }
            }

            GUI.backgroundColor = previous;
        }

        /// <summary>备选画法：不用 “+” 字符，按按钮中心画横竖两笔。由 <see cref="DrawPlusAsStrokes"/> 切换。</summary>
        static void DrawCenteredPlus(Rect rect, GUIStyle buttonStyle)
        {
            if (UnityEngine.Event.current.type != UnityEngine.EventType.Repaint)
                return;

            bool hover = GUI.enabled && rect.Contains(UnityEngine.Event.current.mousePosition);
            Color color = hover ? buttonStyle.hover.textColor : buttonStyle.normal.textColor;
            if (color.a <= 0.01f)
                color = buttonStyle.normal.textColor;
            if (!GUI.enabled)
                color.a *= 0.45f;

            const float arm = 10f;
            const float thickness = 2f;
            float cx = rect.x + rect.width * 0.5f;
            float cy = rect.y + rect.height * 0.5f;
            EditorGUI.DrawRect(new Rect(cx - arm * 0.5f, cy - thickness * 0.5f, arm, thickness), color);
            EditorGUI.DrawRect(new Rect(cx - thickness * 0.5f, cy - arm * 0.5f, thickness, arm), color);
        }

        static Rect ColumnGripRect(Rect cell)
        {
            return new Rect(cell.x + 8f, cell.y, Mathf.Max(4f, cell.width - 16f), cell.height);
        }

        static Rect RowGripRect(Rect cell)
        {
            float inset = TableMetrics.ToolButtonSize * 0.5f + 2f;
            return new Rect(cell.x, cell.y + inset, cell.width, Mathf.Max(4f, cell.height - inset * 2f));
        }

        static void DrawGripIcon(Rect rect)
        {
            if (rect.width < 8f || rect.height < 8f)
                return;

            Color color = EditorGUIUtility.isProSkin
                ? new Color(1f, 1f, 1f, 0.75f)
                : new Color(0f, 0f, 0f, 0.65f);
            float barWidth = Mathf.Min(14f, rect.width - 4f);
            const float barHeight = 2f;
            const float gap = 3f;
            float total = barHeight * 3f + gap * 2f;
            float x = rect.x + (rect.width - barWidth) * 0.5f;
            float y = rect.y + (rect.height - total) * 0.5f;
            for (int i = 0; i < 3; i++)
                EditorGUI.DrawRect(new Rect(x, y + i * (barHeight + gap), barWidth, barHeight), color);
        }

        GUIStyle AddStyle()
        {
            if (_addStyle == null)
            {
                _addStyle = new GUIStyle(EditorStyles.miniButton)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    clipping = TextClipping.Overflow,
                    contentOffset = Vector2.zero,
                    fixedHeight = 0f,
                    fixedWidth = 0f,
                    //padding = new RectOffset(0, 0, 0, 0),
                    //margin = new RectOffset(0, 0, 0, 0)
                };
            }

            return _addStyle;
        }
    }
}
