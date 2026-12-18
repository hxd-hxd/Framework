using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 单元格。OnGUI 没有默认内容，调用方自己画字段。
    /// 外壳不传入 SerializedProperty。
    /// </summary>
    public abstract class TableCellView
    {
        static readonly GUIContent PlusContent = new GUIContent("+", "再次点击已选中的虚格以创建");
        static GUIStyle _holeStyle;

        public virtual float PreferredRowHeight
        {
            get { return 66f; }
        }

        /// <summary>在绘制控件之前记下字段矩形，供本帧命中。属性控件会吃掉事件，所以要先算位置。</summary>
        public virtual void Prepare(TableContext context)
        {
        }

        /// <summary>指针落在字段上时，选区让给 Unity，Ctrl+C / Ctrl+V 也不拦截。</summary>
        public virtual bool PointerOnField(TableContext context)
        {
            return false;
        }

        public virtual bool BlocksSelection(TableContext context)
        {
            return false;
        }

        /// <summary>返回 true 表示已经往菜单里加过内容，外壳会先加分隔线再补插入、删除。</summary>
        public virtual bool PopulateMenu(GenericMenu menu, TableContext context)
        {
            return false;
        }

        public abstract void OnGUI(TableContext context);

        /// <summary>
        /// 短行上不存在的格子。模型允许新建时画一个「+」，格子仍显示为空。
        /// 第一次点击只选中。再次点击已选中的焦点虚格时，由外壳调用 CreateCell。
        /// </summary>
        public virtual void OnGUIEmpty(TableContext context)
        {
            DrawHole(context, PlusContent);
        }

        /// <summary>虚格的底色和提示。内容为 null，或模型不允许新建时，只画底色。</summary>
        protected void DrawHole(TableContext context, GUIContent content)
        {
            bool selected = context.Selection != null && context.Selection.IsCellSelected(context.Row, context.Column);
            EditorGUI.DrawRect(context.Rect, selected
                ? TableChrome.CellBackground(true, false, context.Row)
                : TableChrome.HoleColor());
            if (content != null && context.Model != null && context.Model.CanCreateCell)
                GUI.Label(context.Rect, content, HoleStyle());
        }

        static GUIStyle HoleStyle()
        {
            if (_holeStyle == null)
            {
                _holeStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel)
                {
                    fontSize = 18,
                    alignment = TextAnchor.MiddleCenter
                };
            }

            return _holeStyle;
        }
    }
}
