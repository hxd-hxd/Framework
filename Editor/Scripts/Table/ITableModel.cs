using UnityEditor;

namespace Framework.Editor
{
    /// <summary>
    /// 表格数据。行、列都是索引，外壳不认识具体字段。
    /// 做不到的操作让对应 Can* 返回 false，工具栏、菜单和工具头会把控件藏起来；方法体可以留空。
    /// </summary>
    public interface ITableModel
    {
        /// <summary>资产里已经有的行数。视图另外铺出来的虚行不算在内。</summary>
        int RowCount { get; }

        /// <summary>各行里最长的那一行的长度。短行和数据范围外的坐标 HasCell 为 false。</summary>
        int ColumnCount { get; }

        bool HasCell(int row, int column);

        /// <summary>
        /// 为 true 时，CreateCell 会把到达目标坐标所需的前缀下标也变成实格（列表扩容）。
        /// 视图以 HasCell 为准，不要据此分叉绘制。
        /// </summary>
        bool CreateCellMaterializesPrefix { get; }

        bool CanInsertRow { get; }
        bool CanDeleteRow { get; }
        bool CanMoveRow { get; }
        bool CanDuplicateRow { get; }
        bool CanInsertColumn { get; }
        bool CanDeleteColumn { get; }
        bool CanMoveColumn { get; }
        bool CanCreateCell { get; }
        bool CanClearCell { get; }
        bool CanDeleteCell { get; }

        void InsertRow(int index);
        void DeleteRow(int row);
        void MoveRow(int from, int to);
        void DuplicateRow(int row);
        void InsertColumn(int index);
        void DeleteColumn(int column);
        void MoveColumn(int from, int to);
        void CreateCell(int row, int column);
        void ClearCell(int row, int column);
        void DeleteCell(int row, int column);
    }

    /// <summary>锯齿列表可以补齐较短的行。外壳只在实现了这个接口时显示对应菜单。</summary>
    public interface ITablePadRows
    {
        bool IsRectangular();

        void PadRows();
    }

    /// <summary>按编辑器行列取格子的序列化属性。行列从 0 开始。</summary>
    public interface ISerializedCellSource
    {
        bool HasCell(int row, int column);

        SerializedProperty GetCell(int row, int column);
    }

    /// <summary>
    /// 可选的复制粘贴。格子上的 Ctrl+C 只复制焦点格。
    /// 只选中 1 格时 Ctrl+V 粘贴焦点格，虚格也可以粘贴整格。
    /// 选中多格时，Ctrl+V 把当前这一份剪贴板写到全部选中格。
    /// 详情栏字段有键盘焦点时不拦截，方便只复制粘贴该属性，并和检视面板互通。
    /// </summary>
    public interface ITableClipboard
    {
        bool CanCopy(int row, int column);
        void Copy(int row, int column);

        /// <summary>能否粘贴到当前焦点格。undoName 用来给撤销分组，例如「粘贴格子」或「粘贴属性」。</summary>
        bool CanPaste(int row, int column, out string undoName);

        void Paste(int row, int column);

        /// <summary>
        /// 按当前选区判断能否粘贴。只选中 1 格时等同焦点格粘贴；多选时只要有一格能接收就允许。
        /// undoName 用来给撤销分组，例如「粘贴格子」「粘贴选中格」。
        /// </summary>
        bool CanPasteSelection(int focusRow, int focusColumn, out string undoName);

        /// <summary>按当前选区粘贴。只选中 1 格时只写焦点格；多选时写到全部选中格，并保留原选区。</summary>
        void PasteSelection(int focusRow, int focusColumn);
    }

    /// <summary>
    /// 按格搬运数据。外壳只拿不透明快照，不认识具体字段。
    /// 拖动替换、以后的整块复制都可以走这一套。
    /// </summary>
    public interface ITableCellTransfer
    {
        bool CanTransfer(int row, int column);

        object Capture(int row, int column);

        void Apply(int row, int column, object snapshot);
    }
}
