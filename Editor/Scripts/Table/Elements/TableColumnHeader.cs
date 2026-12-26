using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>列头显示「列 N」和选中底色。数据列在右侧放删除。选中程度：无、部分、整列。</summary>
    public class TableColumnHeader
    {
        static readonly GUIContent Tooltip = new GUIContent(string.Empty, "选中整列。按住拖动可连续选中，按住 Shift 扩选，按住 Ctrl 追加");
        static readonly GUIContent DeleteContent = new GUIContent("×", "删除此列");
        GUIStyle _style;

        public virtual bool BlocksSelection(TableContext context)
        {
            UnityEngine.Event current = UnityEngine.Event.current;
            if (current == null || !ShowsDelete(context))
                return false;
            return DeleteButton(context.Rect).Contains(current.mousePosition);
        }

        public virtual bool PopulateMenu(GenericMenu menu, TableContext context)
        {
            return false;
        }

        public virtual void OnGUI(TableContext context)
        {
            Rect rect = context.Rect;
            HeaderMark mark = context.Selection != null ? context.Selection.ColumnMark(context.Column) : HeaderMark.None;
            EditorGUI.DrawRect(rect, TableChrome.HeaderMarkColor(mark));

            bool showDelete = ShowsDelete(context);
            string axis = context.View != null ? context.View.ColumnAxisTitle : "列";
            GUIContent content = new GUIContent(axis + " " + (context.Column + 1), Tooltip.tooltip);
            Rect label = rect;
            if (showDelete)
            {
                Rect button = DeleteButton(rect);
                label.width = Mathf.Max(0f, button.x - rect.x - 2f);
            }

            GUI.Label(label, content, Style());

            if (!showDelete)
                return;

            if (GUI.Button(DeleteButton(rect), DeleteContent, EditorStyles.miniButton) && context.View != null)
                context.View.DeleteColumn(context.Column, "删除列", false);
        }

        static bool ShowsDelete(TableContext context)
        {
            if (context == null || context.Model == null || !context.Model.CanDeleteColumn)
                return false;
            if (context.Column < 0 || context.Column >= context.Model.ColumnCount)
                return false;
            Rect button = DeleteButton(context.Rect);
            return button.xMin >= context.Rect.xMin && button.yMax <= context.Rect.yMax + 0.5f;
        }

        static Rect DeleteButton(Rect rect)
        {
            const float width = 18f;
            const float height = 16f;
            // 右侧多留一点，避开列宽拖拽热区。
            const float rightPad = 8f;
            float y = rect.y + Mathf.Max(0f, (rect.height - height) * 0.5f);
            return new Rect(rect.xMax - rightPad - width, y, width, height);
        }

        GUIStyle Style()
        {
            if (_style == null)
            {
                _style = new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    alignment = TextAnchor.MiddleCenter
                };
            }

            return _style;
        }
    }
}
