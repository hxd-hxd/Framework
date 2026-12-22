using UnityEditor;

namespace Framework.Editor
{
    /// <summary>按行键、列键找到格子的序列化属性。不判断表格的具体存储类型。</summary>
    public static class TableCellPropertyLocator
    {
        public const string DatasPropertyName = "_datas";

        public static SerializedProperty FindDatas(SerializedObject serializedObject)
        {
            if (serializedObject == null)
                return null;
            return serializedObject.FindProperty(DatasPropertyName);
        }

        public static bool DatasIsArray(SerializedObject serializedObject)
        {
            SerializedProperty datas = FindDatas(serializedObject);
            return datas != null && datas.isArray;
        }

        public static SerializedProperty FindCell(SerializedObject serializedObject, int rowKey, int columnKey)
        {
            if (rowKey < 1 || columnKey < 1)
                return null;
            SerializedProperty datas = FindDatas(serializedObject);
            if (datas == null)
                return null;
            if (datas.isArray)
                return FindArrayCell(datas, rowKey - 1, columnKey - 1);

            SerializedProperty entries = datas.FindPropertyRelative("_entries");
            if (entries != null && entries.isArray)
                return FindEntryCell(entries, rowKey, columnKey);
            return null;
        }

        static SerializedProperty FindArrayCell(SerializedProperty rows, int rowIndex, int columnIndex)
        {
            if (rowIndex < 0 || rowIndex >= rows.arraySize)
                return null;

            SerializedProperty row = rows.GetArrayElementAtIndex(rowIndex);
            SerializedProperty cells = row.FindPropertyRelative("value");
            if (cells != null && cells.isArray)
                return ElementAt(cells, columnIndex);
            if (row.isArray)
                return ElementAt(row, columnIndex);
            return null;
        }

        static SerializedProperty FindEntryCell(SerializedProperty entries, int rowKey, int columnKey)
        {
            SerializedProperty rowEntry = FindEntry(entries, rowKey);
            if (rowEntry == null)
                return null;

            SerializedProperty rowValue = rowEntry.FindPropertyRelative("_value");
            SerializedProperty nested = rowValue != null ? rowValue.FindPropertyRelative("value") : null;
            SerializedProperty nestedEntries = nested != null ? nested.FindPropertyRelative("_entries") : null;
            if (nestedEntries == null && rowValue != null)
                nestedEntries = rowValue.FindPropertyRelative("_entries");
            SerializedProperty cellEntry = FindEntry(nestedEntries, columnKey);
            if (cellEntry == null)
                return null;
            return cellEntry.FindPropertyRelative("_value");
        }

        static SerializedProperty FindEntry(SerializedProperty entries, int key)
        {
            if (entries == null || !entries.isArray)
                return null;
            for (int i = 0; i < entries.arraySize; i++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(i);
                SerializedProperty keyProperty = entry.FindPropertyRelative("_key");
                if (keyProperty != null && keyProperty.propertyType == SerializedPropertyType.Integer && keyProperty.intValue == key)
                    return entry;
            }
            return null;
        }

        static SerializedProperty ElementAt(SerializedProperty array, int index)
        {
            if (array == null || !array.isArray || index < 0 || index >= array.arraySize)
                return null;
            return array.GetArrayElementAtIndex(index);
        }
    }
}
