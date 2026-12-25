using Framework.Table;
using UnityEditor;

namespace Framework.Editor
{
    /// <summary>
    /// 字典表（稀疏表）编辑模型。创建格子只写入传入的那一个坐标。
    /// 删除行列时丢掉该键，后面的键整体前移。
    /// </summary>
    public class TableDictAssetTableModel : TableAssetTableModel
    {
        public TableDictAssetTableModel(TableAssetBase table, SerializedObject serializedObject)
            : base(table, serializedObject)
        {
        }

        public override bool CreateCellMaterializesPrefix => false;

        public override void DeleteRow(int row) => Edit(() =>
        {
            TableStructureOps.DeleteRow(Table, TableEditorIndex.ToKey(row));
        });

        public override void DeleteColumn(int column) => Edit(() =>
        {
            TableStructureOps.DeleteColumn(Table, TableEditorIndex.ToKey(column));
        });
    }
}
