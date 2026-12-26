using UnityEditor;

namespace Framework.Editor
{
    /// <summary>
    /// 贴在数据区左侧的固定列。随行纵向滚动，不随横向滚动。
    /// 不占用数据列下标，也不参与插删移列和专属列宽。
    /// 外壳按列表从左到右排布。以后再加左侧列，注册新项即可。
    /// </summary>
    public abstract class TableFixedColumn
    {
        /// <summary>本帧是否占位。不可见时不计入冻结宽度，也不绘制。</summary>
        public virtual bool Visible
        {
            get { return true; }
        }

        /// <summary>本列内容宽度，不含两侧网格线。</summary>
        public abstract float PreferredWidth(ITableModel model, int viewRowCount);

        /// <summary>列头带是否交给角落全选。行头列为 true，其它列自己画列头。</summary>
        public virtual bool UsesCornerHeader
        {
            get { return false; }
        }

        /// <summary>列头带内容。角落列由外壳画角落，这里默认不画。</summary>
        public virtual void OnHeaderGUI(TableContext context)
        {
        }

        public virtual bool BlocksSelection(TableContext context)
        {
            return false;
        }

        public virtual bool PopulateMenu(GenericMenu menu, TableContext context)
        {
            return false;
        }

        /// <summary>画出与该行对齐的固定列格子。</summary>
        public abstract void OnGUI(TableContext context);
    }
}
