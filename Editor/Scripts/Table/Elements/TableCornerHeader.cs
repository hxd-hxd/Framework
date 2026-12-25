using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 表格左上角。点击选中全表，再次点击仍然全选。
    /// 以后要加角落按钮或菜单，覆盖绘制和点击即可。
    /// </summary>
    public class TableCornerHeader
    {
        static readonly GUIContent Tooltip = new GUIContent(string.Empty, "选中全表。再次点击仍然全选");

        public virtual bool BlocksSelection(TableContext context)
        {
            return false;
        }

        public virtual bool PopulateMenu(GenericMenu menu, TableContext context)
        {
            return false;
        }

        public virtual void OnGUI(TableContext context)
        {
            if (context == null)
                return;

            Rect rect = context.Rect;
            HeaderMark mark = context.Selection != null ? context.Selection.AllMark() : HeaderMark.None;
            EditorGUI.DrawRect(rect, TableChrome.HeaderMarkColor(mark));
            GUI.Label(rect, Tooltip);
        }
    }
}
