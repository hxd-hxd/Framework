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
        bool _fieldsVisible;

        /// <summary>打开后每个实格都画输入框。关闭时只有选中格画输入框。实际切换跟布局走，避免同一帧控件编号错位。</summary>
        public bool AlwaysShowFields { get; set; }

        /// <summary>勾选后，没有专属行高的行优先使用默认行高，不再被单元格内容高度抬高。</summary>
        public bool ForceDefaultRowHeight { get; set; }

        /// <summary>为 true 时，没有专属行高的行会采用 <see cref="PreferredRowHeight"/>。</summary>
        public virtual bool DeclaresContentRowHeight
        {
            get { return false; }
        }

        /// <summary>为 true 时，内容行高只作下限，未强制默认行高时与设置默认或代码固定值取较大值。</summary>
        public virtual bool ContentRowHeightAsFloor
        {
            get { return false; }
        }

        /// <summary>单元格按内容算出的行高。只有 <see cref="DeclaresContentRowHeight"/> 为 true 时才会被采用。</summary>
        public virtual float PreferredRowHeight
        {
            get { return TableMetrics.CodeRowHeight; }
        }

        /// <summary>指针停在溢出格子上时吃掉滚轮。返回 true 表示外层表格不要再滚。</summary>
        public virtual bool TryHandleWheel(TableContext context)
        {
            return false;
        }

        /// <summary>内容代数变化时丢掉按内容缓存的尺寸。默认实现什么都不做。</summary>
        public virtual void SyncContent(int generation)
        {
        }

        /// <summary>在绘制控件之前记下字段矩形，供本帧命中。属性控件会吃掉事件，所以要先算位置。</summary>
        public virtual void Prepare(TableContext context)
        {
        }

        /// <summary>指针落在字段上时，选区让给 Unity。Ctrl+C / Ctrl+V 仍复制粘贴整格。</summary>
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

        /// <summary>布局时记下是否始终显示输入框。同一帧后面的事件沿用这份结果，控件编号才稳定。</summary>
        protected void CaptureShowFields()
        {
            if (UnityEngine.Event.current.type == UnityEngine.EventType.Layout)
                _fieldsVisible = AlwaysShowFields;
        }

        /// <summary>始终显示输入框时每个实格都画字段。否则只有本帧布局时记下的焦点格。</summary>
        protected bool ShowsEditor(TableContext context)
        {
            if (_fieldsVisible)
                return context != null;
            return context != null
                && context.EditRow >= 0
                && context.Row == context.EditRow
                && context.Column == context.EditColumn;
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
