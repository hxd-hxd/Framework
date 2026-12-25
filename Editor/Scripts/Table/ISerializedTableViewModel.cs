using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>格子上的一个直接子字段。ShowInCell 为真时画进格子，详情里总会列出。</summary>
    public struct TableField
    {
        public string Name;
        public GUIContent Label;
        public bool ShowInCell;
        public SerializedPropertyType PropertyType;
        public string TypeName;
    }

    /// <summary>
    /// 带字段名单和可选模板的序列化表格模型。
    /// 列表模型和字典模型都可以提供这份接口，格子、详情和模板折页按它取字段。
    /// </summary>
    public interface ISerializedTableViewModel : ITableModel
    {
        SerializedProperty GetCell(int row, int column);

        IList<TableField> Fields { get; }

        int CellFieldCount { get; }

        float CellLabelWidth { get; }

        void Bind(SerializedObject serializedObject);

        void RefreshFields();

        SerializedProperty GetTemplate();

        SerializedProperty FindSchemaField(SerializedProperty item, string name);

        string FieldNameForObject(UnityEngine.Object obj);
    }
}
