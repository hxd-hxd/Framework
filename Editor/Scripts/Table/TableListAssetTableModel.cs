using Framework.Table;
using UnityEditor;

namespace Framework.Editor
{
    /// <summary>
    /// 列表表（稠密表）编辑模型。创建格子会补齐当前行前缀。
    /// 删除行列走运行时 RemoveAt，后面的下标本来就会前移。长短不一时可以补齐较短的行。
    /// </summary>
    public class TableListAssetTableModel : TableAssetTableModel, ITablePadRows
    {
        public TableListAssetTableModel(TableAssetBase table, SerializedObject serializedObject)
            : base(table, serializedObject)
        {
        }

        public override bool CreateCellMaterializesPrefix => true;

        public override void DeleteRow(int row) => Edit(() =>
        {
            if (Table != null)
                Table.RemoveRow(TableEditorIndex.ToKey(row));
        });

        public override void DeleteColumn(int column) => Edit(() =>
        {
            if (Table != null)
                Table.RemoveColumn(TableEditorIndex.ToKey(column));
        });

        public bool IsRectangular()
        {
            int rows = RowCount;
            int columns = ColumnCount;
            if (rows <= 0 || columns <= 0)
                return true;

            for (int row = 0; row < rows; row++)
            {
                if (!HasCell(row, columns - 1))
                    return false;
            }

            return true;
        }

        public void PadRows()
        {
            Edit(() =>
            {
                if (Table == null)
                    return;

                int rows = RowCount;
                int columns = ColumnCount;
                for (int row = 0; row < rows; row++)
                {
                    for (int column = 0; column < columns; column++)
                    {
                        if (HasCell(row, column))
                            continue;
                        TableStructureOps.CreateCell(Table, TableEditorIndex.ToKey(row), TableEditorIndex.ToKey(column));
                    }
                }
            });
        }
    }
}
