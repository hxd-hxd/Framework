using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 行头居中显示「行 N」和选中底色。数据行在右上角放删除。
    /// 行高不够时不画这个按钮，删除仍在工具栏和右键菜单里。
    /// 整列宽度由 <see cref="PreferredWidth"/> 按标题和左右附属区申报。子类增加内容时，覆盖宽度和左右占位，绘制与测量保持一致。
    /// 这是左侧第一条固定列，列头带交给角落全选。
    /// </summary>
    public class TableRowHeader : TableFixedColumn
    {
        static readonly GUIContent Tooltip = new GUIContent(string.Empty, "选中整行。按住拖动可连续选中，按住 Shift 扩选，按住 Ctrl 追加");
        static readonly GUIContent DeleteContent = new GUIContent("×", "删除此行");
        const float LabelPad = 4f;
        const float DeleteWidth = 18f;
        const float DeleteHeight = 16f;
        const float DeletePad = 3f;
        const float AccessoryGap = 3f;
        GUIStyle _style;

        public override bool UsesCornerHeader
        {
            get { return true; }
        }

        /// <summary>
        /// 整列行头需要的宽度。外壳在布局前调用一次，用返回值作为冻结行头列宽。
        /// 默认按最大行号的标题，加上 <see cref="LeftAccessoryWidth"/> 和 <see cref="RightAccessoryWidth"/>。
        /// 子类加了内容后覆盖此方法，或覆盖左右占位，把新增宽度算进去。不要按当前矩形反推，也不要只按可见行计算。
        /// </summary>
        public override float PreferredWidth(ITableModel model, int viewRowCount)
        {
            float title = MeasureTitleWidth(viewRowCount);
            float width = LeftAccessoryWidth(model, viewRowCount) + title + RightAccessoryWidth(model, viewRowCount);
            if (width < TableMetrics.RowHeaderWidth)
                width = TableMetrics.RowHeaderWidth;
            return width;
        }

        /// <summary>标题左侧要留出的宽度。默认只留内边距。子类在左侧加图标或按钮时覆盖。</summary>
        protected virtual float LeftAccessoryWidth(ITableModel model, int viewRowCount)
        {
            return LabelPad;
        }

        /// <summary>
        /// 标题右侧要留出的宽度。默认可删行时留出删除按钮和间距，否则只留内边距。
        /// 子类在右侧再加内容时覆盖，并与绘制位置一致。
        /// </summary>
        protected virtual float RightAccessoryWidth(ITableModel model, int viewRowCount)
        {
            if (model != null && model.CanDeleteRow && model.RowCount > 0)
                return DeletePad + DeleteWidth + AccessoryGap;
            return LabelPad;
        }

        public override bool BlocksSelection(TableContext context)
        {
            UnityEngine.Event current = UnityEngine.Event.current;
            if (current == null || !ShowsDelete(context))
                return false;
            return DeleteButton(context.Rect).Contains(current.mousePosition);
        }

        public override bool PopulateMenu(GenericMenu menu, TableContext context)
        {
            return false;
        }

        public override void OnGUI(TableContext context)
        {
            Rect rect = context.Rect;
            HeaderMark mark = context.Selection != null ? context.Selection.RowMark(context.Row) : HeaderMark.None;
            EditorGUI.DrawRect(rect, TableChrome.HeaderMarkColor(mark));

            int viewRowCount = context != null ? context.ViewRowCount : 0;
            ITableModel model = context != null ? context.Model : null;
            float left = LeftAccessoryWidth(model, viewRowCount);
            float right = RightAccessoryWidth(model, viewRowCount);
            Rect label = new Rect(rect.x + left, rect.y, Mathf.Max(0f, rect.width - left - right), rect.height);
            GUI.Label(label, new GUIContent(AxisTitle(context) + " " + (context.Row + 1), Tooltip.tooltip), Style());

            if (!ShowsDelete(context))
                return;

            if (GUI.Button(DeleteButton(rect), DeleteContent, EditorStyles.miniButton) && context.View != null)
                context.View.DeleteRow(context.Row, "删除行", false);
        }

        float MeasureTitleWidth(int viewRowCount)
        {
            int number = viewRowCount < 1 ? 1 : viewRowCount;
            string title = string.IsNullOrEmpty(AxisTitleText) ? "行" : AxisTitleText;
            return Mathf.Ceil(Style().CalcSize(new GUIContent(title + " " + number)).x);
        }

        /// <summary>行头标题前缀。互换后由外壳改成“列”。</summary>
        public string AxisTitleText { get; set; }

        static string AxisTitle(TableContext context)
        {
            if (context != null && context.View != null && !string.IsNullOrEmpty(context.View.RowAxisTitle))
                return context.View.RowAxisTitle;
            return "行";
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
            return new Rect(rect.xMax - DeletePad - DeleteWidth, rect.y + DeletePad, DeleteWidth, DeleteHeight);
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
