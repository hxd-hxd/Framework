using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>列头默认只显示「列 N」和选中底色。选中程度：无、部分、整列。</summary>
    public class TableColumnHeader
    {
        static readonly GUIContent Tooltip = new GUIContent(string.Empty, "选中整列。按住拖动可连续选中，按住 Ctrl 追加");
        GUIStyle _style;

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
            Rect rect = context.Rect;
            HeaderMark mark = context.Selection != null ? context.Selection.ColumnMark(context.Column) : HeaderMark.None;
            EditorGUI.DrawRect(rect, TableChrome.HeaderMarkColor(mark));
            GUIContent content = new GUIContent("列 " + (context.Column + 1), Tooltip.tooltip);
            GUI.Label(rect, content, Style());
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
