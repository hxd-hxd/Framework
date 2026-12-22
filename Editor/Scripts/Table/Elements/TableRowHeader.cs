using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 行头居中显示「行 N」和选中底色。数据行在右上角放删除。
    /// 行高不够时不画这个按钮，删除仍在工具栏和右键菜单里。
    /// </summary>
    public class TableRowHeader
    {
        static readonly GUIContent Tooltip = new GUIContent(string.Empty, "选中整行。按住拖动可连续选中，按住 Ctrl 追加");
        static readonly GUIContent DeleteContent = new GUIContent("×", "删除此行");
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
            HeaderMark mark = context.Selection != null ? context.Selection.RowMark(context.Row) : HeaderMark.None;
            EditorGUI.DrawRect(rect, TableChrome.HeaderMarkColor(mark));

            bool showDelete = ShowsDelete(context);
            // 左右留出同样宽度，标题仍落在行头正中，也不会压到右上角的删除按钮。
            float inset = showDelete ? DeleteButton(rect).width + 6f : 4f;
            Rect label = new Rect(rect.x + inset, rect.y, Mathf.Max(0f, rect.width - inset * 2f), rect.height);
            GUI.Label(label, new GUIContent("行 " + (context.Row + 1), Tooltip.tooltip), Style());

            if (!showDelete)
                return;

            if (GUI.Button(DeleteButton(rect), DeleteContent, EditorStyles.miniButton) && context.View != null)
                context.View.DeleteRow(context.Row, "删除行", false);
        }

        static bool ShowsDelete(TableContext context)
        {
            if (context == null || context.Model == null || !context.Model.CanDeleteRow)
                return false;
            if (context.Row < 0 || context.Row >= context.Model.RowCount)
                return false;
            Rect button = DeleteButton(context.Rect);
            return button.xMin >= context.Rect.xMin && button.yMax <= context.Rect.yMax + 0.5f;
        }

        static Rect DeleteButton(Rect rect)
        {
            const float width = 18f;
            const float height = 16f;
            const float pad = 3f;
            return new Rect(rect.xMax - pad - width, rect.y + pad, width, height);
        }

        GUIStyle Style()
        {
            if (_style == null)
            {
                _style = new GUIStyle(EditorStyles.label)
                {
                    alignment = TextAnchor.MiddleCenter
                };
            }

            return _style;
        }
    }
}
