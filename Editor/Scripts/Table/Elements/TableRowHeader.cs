using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 行头显示「行 N」和选中底色。数据行放得下时，在行号下面放删除。
    /// 行高不够时不画这个按钮，删除仍在工具栏和右键菜单里。
    /// </summary>
    public class TableRowHeader
    {
        static readonly GUIContent Tooltip = new GUIContent(string.Empty, "选中整行。按住拖动可连续选中，按住 Ctrl 追加");
        static readonly GUIContent DeleteContent = new GUIContent("×", "删除此行");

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
            float line = EditorGUIUtility.singleLineHeight;
            Rect label = new Rect(rect.x + 4f, rect.y + 4f, Mathf.Max(0f, rect.width - 8f), line);
            GUI.Label(label, new GUIContent("行 " + (context.Row + 1), Tooltip.tooltip));

            if (!ShowsDelete(context))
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
            return DeleteButton(context.Rect).yMax <= context.Rect.yMax + 0.5f;
        }

        static Rect DeleteButton(Rect rect)
        {
            float line = EditorGUIUtility.singleLineHeight;
            return new Rect(rect.x + 4f, rect.y + 8f + line, 24f, 18f);
        }
    }
}
