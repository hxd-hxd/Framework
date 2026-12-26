using System.Collections.Generic;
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
        bool _showFieldNamesInCell;

        /// <summary>打开后每个实格都画输入框。关闭时只有选中格画输入框。实际切换跟布局走，避免同一帧控件编号错位。</summary>
        public bool AlwaysShowFields { get; set; }

        /// <summary>勾选后，没有专属行高的行优先使用默认行高，不再被单元格内容高度抬高。</summary>
        public bool ForceDefaultRowHeight { get; set; }

        /// <summary>打开后按字段列绘制。由外壳每帧写入。</summary>
        public bool ExpandFieldsByColumn { get; set; }

        /// <summary>方案二下是否提供左侧字段名固定列。基类默认不提供。</summary>
        public virtual bool ProvidesRowFieldNames
        {
            get { return false; }
        }

        /// <summary>填入该行要显示的字段名。外壳和固定列不解析具体字段。</summary>
        public virtual void CopyRowFieldNames(int row, List<GUIContent> names)
        {
            if (names != null)
                names.Clear();
        }

        /// <summary>填入该视图列展开后的字段名。默认不申报，外壳按单列处理。</summary>
        public virtual void CopyViewColumnFieldNames(int viewColumn, List<GUIContent> names)
        {
            if (names != null)
                names.Clear();
        }

        /// <summary>填入该行各字段块的高度。默认不申报，固定列按单行排列。</summary>
        public virtual void CopyRowFieldHeights(int row, List<float> heights)
        {
            if (heights != null)
                heights.Clear();
        }

        /// <summary>字段名与格子内第一行字段对齐时的上边距。</summary>
        public virtual float FieldNamePadTop
        {
            get { return 4f; }
        }

        /// <summary>字段名各行之间的间距，与格子内字段间距一致。</summary>
        public virtual float FieldNameGap
        {
            get { return 2f; }
        }

        /// <summary>方案二下是否仍在格子里画字段名。子类覆盖为 true 即可不遵守默认规则。</summary>
        public virtual bool KeepsFieldNamesInCell
        {
            get { return false; }
        }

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

        /// <summary>指针落在字段上时，选区让给 Unity。Ctrl+C 仍复制焦点整格；多选时 Ctrl+V 粘贴到全部选中格。</summary>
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
            bool showPlus = context == null || context.FieldIndex <= 0;
            DrawHole(context, showPlus ? PlusContent : null);
        }

        /// <summary>布局时记下是否始终显示输入框，以及本帧格子是否显示字段名。同一帧后面的事件沿用这份结果，控件编号才稳定。</summary>
        protected void CaptureShowFields()
        {
            CaptureShowFields(null);
        }

        /// <summary>布局时记下输入框和字段名显示。方案一始终在格子里显示字段名；方案二看 <see cref="KeepsFieldNamesInCell"/>。</summary>
        protected void CaptureShowFields(TableContext context)
        {
            if (UnityEngine.Event.current == null || UnityEngine.Event.current.type != UnityEngine.EventType.Layout)
                return;

            _fieldsVisible = AlwaysShowFields;
            bool expand = context != null && context.View != null && context.View.ExpandFieldsByColumn;
            bool inCell = context != null && context.View != null && context.View.ShowFieldNamesInCell;
            _showFieldNamesInCell = !expand && (inCell || KeepsFieldNamesInCell);
        }

        /// <summary>本帧格子是否显示字段名。在布局时定下，同一帧后面的事件不再改。</summary>
        protected bool ShowsFieldNamesInCell
        {
            get { return _showFieldNamesInCell; }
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
