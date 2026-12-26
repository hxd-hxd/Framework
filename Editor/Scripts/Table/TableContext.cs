using System;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 本帧交给单元格、表头、工具头和工具栏的上下文。部件只使用分给它的矩形。
    /// </summary>
    public sealed class TableContext
    {
        public TableView View;
        public ITableModel Model;
        public TableMetrics Metrics;
        public TableSelection Selection;
        public TablePointer Pointer;
        public TableEditSession Session;
        public Action Repaint;

        public int Row;
        public int Column;
        /// <summary>展开后的字段下标。未展开时为 0。</summary>
        public int FieldIndex;
        public Rect Rect;
        public bool Exists;
        public float ViewWidth;

        /// <summary>本帧画出的行数，含虚行。行头按其中最大行号申报宽度。</summary>
        public int ViewRowCount;

        /// <summary>格子显示缓存的代数。内容写回或撤销后加一，只读格才重新取值。</summary>
        public int ContentGeneration;

        /// <summary>本帧真正画出输入框的格子。在布局时定下，同一帧后面的事件不再改，控件编号才稳定。</summary>
        public int EditRow = -1;
        public int EditColumn = -1;
    }
}
