using System;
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
    /// 行是数组、格子是行里的子数组。列数取最长的那一行。短出来的位置 HasCell 为 false。
    /// CreateCell 会把到达目标坐标所需的前缀下标补成实格。新格子抄模板；没有模板时，以及清空格子时，按类型写成空值。
    /// 绘制前调用 RefreshFields。字段顺序、标签、哪些字段进格子、清空时的特例，覆盖对应的受保护方法。
    /// 属性名默认是 items、items、defaultItem。
    /// </summary>
    public class SerializedListTableModel : ITableModel, ITablePadRows, ISerializedCellSource
    {
        readonly List<TableField> _fields = new List<TableField>(8);
        readonly Dictionary<string, GUIContent> _labelCache = new Dictionary<string, GUIContent>();
        SerializedObject _serializedObject;
        SerializedProperty _rowsCache;
        SerializedProperty[] _rowItemsCache;
        int _rowItemsCount;
        int _columnCountCache;
        bool _queryReady;
        int _fieldsTargetId;
        int _cellFieldCount;
        float _cellLabelWidth = TableCellLayout.MinLabelWidth;

        public SerializedListTableModel()
        {
            RowsPropertyName = "items";
            CellsPropertyName = "items";
            TemplatePropertyName = "defaultItem";
        }

        public string RowsPropertyName { get; set; }

        public string CellsPropertyName { get; set; }

        /// <summary>空字符串表示没有模板，新格子和清空都写成类型空值。</summary>
        public string TemplatePropertyName { get; set; }

        public IList<TableField> Fields
        {
            get { return _fields; }
        }

        public int CellFieldCount
        {
            get { return _cellFieldCount; }
        }

        public float CellLabelWidth
        {
            get { return _cellLabelWidth; }
        }

        public int RowCount
        {
            get
            {
                if (_queryReady)
                    return _rowItemsCount;
                SerializedProperty rows = Rows;
                return rows != null && rows.isArray ? rows.arraySize : 0;
            }
        }

        public int ColumnCount
        {
            get
            {
                if (_queryReady)
                    return _columnCountCache;
                return CountColumns(Rows, CellsPropertyName);
            }
        }

        public virtual bool CanInsertRow { get { return true; } }
        public virtual bool CanDeleteRow { get { return true; } }
        public virtual bool CanMoveRow { get { return true; } }
        public virtual bool CanDuplicateRow { get { return true; } }
        public virtual bool CanInsertColumn { get { return true; } }
        public virtual bool CanDeleteColumn { get { return true; } }
        public virtual bool CanMoveColumn { get { return true; } }
        public virtual bool CanCreateCell { get { return true; } }
        public virtual bool CanClearCell { get { return true; } }
        public virtual bool CanDeleteCell { get { return true; } }

        public bool CreateCellMaterializesPrefix
        {
            get { return true; }
        }

        public void Bind(SerializedObject serializedObject)
        {
            if (_serializedObject != serializedObject)
                InvalidateQuery();
            _serializedObject = serializedObject;
        }

        /// <summary>
        /// 一次绘制开始时把行列表和每行的格子数组记下来。滑动时不再为每个格子从资产根重新查找。
        /// </summary>
        public void BeginQuery()
        {
            _rowsCache = FindTopLevel(_serializedObject, RowsPropertyName);
            int rowCount = _rowsCache != null && _rowsCache.isArray ? _rowsCache.arraySize : 0;
            if (_rowItemsCache == null || _rowItemsCache.Length < rowCount)
            {
                int capacity = 16;
                while (capacity < rowCount)
                    capacity *= 2;
                _rowItemsCache = new SerializedProperty[capacity];
            }

            int columns = 0;
            for (int i = 0; i < rowCount; i++)
            {
                SerializedProperty items = CellsOf(_rowsCache.GetArrayElementAtIndex(i));
                _rowItemsCache[i] = items;
                if (items != null && items.isArray && items.arraySize > columns)
                    columns = items.arraySize;
            }

            _rowItemsCount = rowCount;
            _columnCountCache = columns;
            _queryReady = true;
        }

        public void EndQuery()
        {
            _queryReady = false;
        }

        void InvalidateQuery()
        {
            _queryReady = false;
        }

        public bool HasRowsList()
        {
            SerializedProperty rows = Rows;
            return rows != null && rows.isArray;
        }

        public bool HasCell(int row, int column)
        {
            SerializedProperty items = GetItems(row);
            return items != null && column >= 0 && column < items.arraySize;
        }

        public SerializedProperty GetItems(int row)
        {
            if (_queryReady)
            {
                if (row < 0 || row >= _rowItemsCount)
                    return null;
                return _rowItemsCache[row];
            }

            SerializedProperty rows = Rows;
            if (rows == null || row < 0 || row >= rows.arraySize)
                return null;
            return CellsOf(rows.GetArrayElementAtIndex(row));
        }

        public SerializedProperty GetCell(int row, int column)
        {
            SerializedProperty items = GetItems(row);
            if (items == null || column < 0 || column >= items.arraySize)
                return null;
            return items.GetArrayElementAtIndex(column);
        }

        public SerializedProperty GetTemplate()
        {
            if (string.IsNullOrEmpty(TemplatePropertyName))
                return null;
            return FindTopLevel(_serializedObject, TemplatePropertyName);
        }

        public void InsertRow(int index)
        {
            SerializedProperty rows = Rows;
            if (rows == null)
                return;

            int columns = CountColumns(rows, CellsPropertyName);
            if (columns == 0)
                columns = 1;
            if (index < 0)
                index = 0;
            if (index > rows.arraySize)
                index = rows.arraySize;

            if (index == rows.arraySize)
                rows.arraySize++;
            else
                rows.InsertArrayElementAtIndex(index);

            SerializedProperty items = CellsOf(rows.GetArrayElementAtIndex(index));
            if (items == null)
            {
                InvalidateQuery();
                return;
            }

            items.arraySize = columns;
            for (int c = 0; c < columns; c++)
                ApplyDefaultItem(items.GetArrayElementAtIndex(c));
            InvalidateQuery();
        }

        public void DeleteRow(int row)
        {
            SerializedProperty rows = Rows;
            if (rows == null || row < 0 || row >= rows.arraySize)
                return;
            rows.DeleteArrayElementAtIndex(row);
            InvalidateQuery();
        }

        public void MoveRow(int from, int to)
        {
            SerializedProperty rows = Rows;
            if (rows == null || from == to)
                return;
            if (from < 0 || to < 0 || from >= rows.arraySize || to >= rows.arraySize)
                return;
            rows.MoveArrayElement(from, to);
            InvalidateQuery();
        }

        public void DuplicateRow(int row)
        {
            SerializedProperty rows = Rows;
            if (rows == null || row < 0 || row >= rows.arraySize)
                return;
            rows.InsertArrayElementAtIndex(row);
            InvalidateQuery();
        }

        public void InsertColumn(int index)
        {
            SerializedProperty rows = Rows;
            if (rows == null || rows.arraySize == 0)
                return;

            int count = CountColumns(rows, CellsPropertyName);
            if (index < 0)
                index = 0;
            if (index > count)
                index = count;

            for (int r = 0; r < rows.arraySize; r++)
            {
                SerializedProperty items = CellsOf(rows.GetArrayElementAtIndex(r));
                if (items == null)
                    continue;

                if (items.arraySize <= index)
                {
                    int oldSize = items.arraySize;
                    items.arraySize = index + 1;
                    for (int c = oldSize; c < items.arraySize; c++)
                        ApplyDefaultItem(items.GetArrayElementAtIndex(c));
                }
                else
                {
                    items.InsertArrayElementAtIndex(index);
                    ApplyDefaultItem(items.GetArrayElementAtIndex(index));
                }
            }

            InvalidateQuery();
        }

        public void DeleteColumn(int column)
        {
            SerializedProperty rows = Rows;
            if (rows == null || column < 0)
                return;

            for (int i = 0; i < rows.arraySize; i++)
            {
                SerializedProperty items = CellsOf(rows.GetArrayElementAtIndex(i));
                if (items != null && column < items.arraySize)
                    items.DeleteArrayElementAtIndex(column);
            }

            InvalidateQuery();
        }

        public void MoveColumn(int from, int to)
        {
            SerializedProperty rows = Rows;
            if (rows == null || from == to)
                return;

            int count = CountColumns(rows, CellsPropertyName);
            if (from < 0 || to < 0 || from >= count || to >= count)
                return;

            for (int r = 0; r < rows.arraySize; r++)
            {
                SerializedProperty items = CellsOf(rows.GetArrayElementAtIndex(r));
                if (items == null || from >= items.arraySize)
                    continue;

                if (to >= items.arraySize)
                {
                    int oldSize = items.arraySize;
                    items.arraySize = to + 1;
                    for (int c = oldSize; c < items.arraySize; c++)
                        ApplyDefaultItem(items.GetArrayElementAtIndex(c));
                }

                items.MoveArrayElement(from, to);
            }

            InvalidateQuery();
        }

        public void CreateCell(int row, int column)
        {
            if (row < 0 || column < 0)
                return;

            SerializedProperty rows = Rows;
            if (rows == null || !rows.isArray)
                return;

            int existingRows = rows.arraySize;
            if (existingRows <= row)
            {
                rows.arraySize = row + 1;
                for (int r = existingRows; r < rows.arraySize; r++)
                    ClearRowItems(rows, r);
            }

            int last = row < rows.arraySize ? row : rows.arraySize - 1;
            for (int r = 0; r <= last; r++)
                EnsureRowWidth(rows, r, column + 1);
            InvalidateQuery();
        }

        public void ClearCell(int row, int column)
        {
            SerializedProperty cell = GetCell(row, column);
            if (cell != null)
                ResetItem(cell);
        }

        public void DeleteCell(int row, int column)
        {
            SerializedProperty items = GetItems(row);
            if (items == null || column < 0 || column >= items.arraySize)
                return;
            items.DeleteArrayElementAtIndex(column);
            InvalidateQuery();
        }

        public bool IsRectangular()
        {
            SerializedProperty rows = Rows;
            if (rows == null)
                return true;

            int count = -1;
            for (int i = 0; i < rows.arraySize; i++)
            {
                SerializedProperty items = CellsOf(rows.GetArrayElementAtIndex(i));
                int n = items != null ? items.arraySize : 0;
                if (count < 0)
                    count = n;
                else if (n != count)
                    return false;
            }

            return true;
        }

        public void PadRows()
        {
            SerializedProperty rows = Rows;
            if (rows == null)
                return;

            int count = CountColumns(rows, CellsPropertyName);
            for (int r = 0; r < rows.arraySize; r++)
            {
                SerializedProperty items = CellsOf(rows.GetArrayElementAtIndex(r));
                if (items == null || items.arraySize >= count)
                    continue;

                int oldSize = items.arraySize;
                items.arraySize = count;
                for (int c = oldSize; c < count; c++)
                    ApplyDefaultItem(items.GetArrayElementAtIndex(c));
            }

            InvalidateQuery();
        }

        public SerializedProperty FindSchemaField(SerializedProperty item, string name)
        {
            if (item == null || string.IsNullOrEmpty(name))
                return null;

            for (int i = 0; i < _fields.Count; i++)
            {
                if (_fields[i].Name == name)
                    return item.FindChild(name);
            }

            return null;
        }

        public string FieldNameForObject(UnityEngine.Object obj)
        {
            if (obj == null)
                return null;

            string inherited = null;
            Type objType = obj.GetType();
            for (int i = 0; i < _fields.Count; i++)
            {
                TableField field = _fields[i];
                if (field.PropertyType != SerializedPropertyType.ObjectReference)
                    continue;

                string serializedType = ObjectReferenceTypeName(field.TypeName);
                if (string.IsNullOrEmpty(serializedType))
                    continue;

                if (TypeNameEquals(objType, serializedType))
                    return field.Name;

                if (inherited == null && InheritsTypeName(objType, serializedType))
                    inherited = field.Name;
            }

            return inherited;
        }

        /// <summary>
        /// 从模板或第一格读出当前真实字段。要在绘制过程中调用，标签宽度用到编辑器样式。
        /// 之后只按这份名单取字段，删掉的字段不会再被查找。
        /// </summary>
        public void RefreshFields()
        {
            int targetId = _serializedObject != null && _serializedObject.targetObject != null
                ? _serializedObject.targetObject.GetInstanceID()
                : 0;
            if (targetId != 0 && targetId == _fieldsTargetId && _fields.Count > 0)
                return;

            _fields.Clear();
            _cellFieldCount = 0;
            _cellLabelWidth = TableCellLayout.MinLabelWidth;
            _fieldsTargetId = targetId;

            SerializedProperty sample = SampleItem();
            if (sample == null)
                return;

            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(sample, true);
            List<TableField> pending = new List<TableField>(children.Count);
            for (int i = 0; i < children.Count; i++)
            {
                SerializedProperty child = children[i];
                pending.Add(new TableField
                {
                    Name = child.name,
                    Label = LabelFor(child.name),
                    ShowInCell = ShowInCell(child),
                    PropertyType = child.propertyType,
                    TypeName = child.type
                });
            }

            string[] order = PreferredFieldOrder;
            if (order != null)
            {
                for (int i = 0; i < order.Length; i++)
                {
                    int index = IndexOfName(pending, order[i]);
                    if (index < 0)
                        continue;
                    _fields.Add(pending[index]);
                    pending.RemoveAt(index);
                }
            }

            for (int i = 0; i < pending.Count; i++)
                _fields.Add(pending[i]);

            float widest = 0f;
            for (int i = 0; i < _fields.Count; i++)
            {
                if (!_fields[i].ShowInCell)
                    continue;

                _cellFieldCount++;
                float labelWidth = TableCellLayout.MeasureLabelWidth(_fields[i].Label ?? GUIContent.none);
                if (labelWidth > widest)
                    widest = labelWidth;
            }

            if (widest > 0f)
                _cellLabelWidth = TableCellLayout.ClampLabelWidth(widest);
        }

        public static int CountColumns(SerializedProperty rows, string cellsPropertyName)
        {
            if (rows == null || !rows.isArray || string.IsNullOrEmpty(cellsPropertyName))
                return 0;

            int count = 0;
            for (int i = 0; i < rows.arraySize; i++)
            {
                SerializedProperty items = rows.GetArrayElementAtIndex(i).FindChild(cellsPropertyName);
                if (items != null && items.arraySize > count)
                    count = items.arraySize;
            }

            return count;
        }

        public static SerializedProperty FindTopLevel(SerializedObject serializedObject, string name)
        {
            if (serializedObject == null || string.IsNullOrEmpty(name))
                return null;

            SerializedProperty iterator = serializedObject.GetIterator();
            if (!iterator.Next(true))
                return null;

            do
            {
                if (iterator.name == name)
                    return iterator.Copy();
            }
            while (iterator.Next(false));

            return null;
        }

        /// <summary>这些名字排在前面，名单里没有的字段会跳过。其余字段保持序列化顺序。</summary>
        protected virtual string[] PreferredFieldOrder
        {
            get { return null; }
        }

        /// <summary>返回 true 时用这份标签。否则用整理过的字段名。</summary>
        protected virtual bool TryCustomLabel(string name, out GUIContent label)
        {
            label = null;
            return false;
        }

        /// <summary>单值进格子。数组和复合字段只出现在详情里。</summary>
        protected virtual bool ShowInCell(SerializedProperty property)
        {
            return IsSingleValue(property);
        }

        /// <summary>清空和没有模板时的叶子空值。子类可按字段名改个别值。</summary>
        protected virtual void ResetLeaf(SerializedProperty property)
        {
            if (property == null)
                return;

            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Character:
                    property.intValue = 0;
                    break;
                case SerializedPropertyType.Boolean:
                    property.boolValue = false;
                    break;
                case SerializedPropertyType.Float:
                    property.floatValue = 0f;
                    break;
                case SerializedPropertyType.String:
                    property.stringValue = string.Empty;
                    break;
                case SerializedPropertyType.Color:
                    property.colorValue = Color.clear;
                    break;
                case SerializedPropertyType.ObjectReference:
                    property.objectReferenceValue = null;
                    break;
                case SerializedPropertyType.ExposedReference:
                    property.exposedReferenceValue = null;
                    break;
                case SerializedPropertyType.Enum:
                    property.enumValueIndex = 0;
                    break;
                case SerializedPropertyType.Vector2:
                    property.vector2Value = Vector2.zero;
                    break;
                case SerializedPropertyType.Vector3:
                    property.vector3Value = Vector3.zero;
                    break;
                case SerializedPropertyType.Vector4:
                    property.vector4Value = Vector4.zero;
                    break;
                case SerializedPropertyType.Rect:
                    property.rectValue = new Rect();
                    break;
                case SerializedPropertyType.Bounds:
                    property.boundsValue = new Bounds();
                    break;
                case SerializedPropertyType.Quaternion:
                    property.quaternionValue = Quaternion.identity;
                    break;
                case SerializedPropertyType.Vector2Int:
                    property.vector2IntValue = Vector2Int.zero;
                    break;
                case SerializedPropertyType.Vector3Int:
                    property.vector3IntValue = Vector3Int.zero;
                    break;
                case SerializedPropertyType.RectInt:
                    property.rectIntValue = new RectInt();
                    break;
                case SerializedPropertyType.BoundsInt:
                    property.boundsIntValue = new BoundsInt();
                    break;
                case SerializedPropertyType.Hash128:
                    property.hash128Value = new Hash128();
                    break;
                case SerializedPropertyType.AnimationCurve:
                    property.animationCurveValue = new AnimationCurve();
                    break;
                case SerializedPropertyType.Gradient:
                    property.gradientValue = new Gradient();
                    break;
                case SerializedPropertyType.ManagedReference:
                    property.managedReferenceValue = null;
                    break;
            }
        }

        /// <summary>
        /// 用模板填满新格子。按字段名复制，配置项以后新增的字段也会自动带上模板里的值。
        /// </summary>
        void ApplyDefaultItem(SerializedProperty item)
        {
            if (item == null)
                return;

            SerializedProperty defaults = GetTemplate();
            if (defaults == null)
            {
                ResetItem(item);
                return;
            }

            PropertySnapshot snapshot = PropertySnapshot.Capture(defaults);
            if (snapshot.CanApplyTo(item))
            {
                snapshot.ApplyTo(item);
                return;
            }

            if (snapshot.children == null)
                return;

            for (int i = 0; i < snapshot.children.Count; i++)
            {
                PropertySnapshot child = snapshot.children[i];
                SerializedProperty target = item.FindChild(child.childName);
                if (target != null)
                    child.ApplyTo(target);
            }
        }

        SerializedProperty Rows
        {
            get { return FindTopLevel(_serializedObject, RowsPropertyName); }
        }

        SerializedProperty CellsOf(SerializedProperty rowElement)
        {
            if (rowElement == null || string.IsNullOrEmpty(CellsPropertyName))
                return null;
            return rowElement.FindChild(CellsPropertyName);
        }

        void ClearRowItems(SerializedProperty rows, int row)
        {
            SerializedProperty items = CellsOf(rows.GetArrayElementAtIndex(row));
            if (items != null && items.isArray && items.arraySize != 0)
                items.arraySize = 0;
        }

        void EnsureRowWidth(SerializedProperty rows, int row, int width)
        {
            if (width < 1)
                return;

            SerializedProperty items = CellsOf(rows.GetArrayElementAtIndex(row));
            if (items == null || !items.isArray || items.arraySize >= width)
                return;

            int oldSize = items.arraySize;
            items.arraySize = width;
            for (int c = oldSize; c < items.arraySize; c++)
                ApplyDefaultItem(items.GetArrayElementAtIndex(c));
        }

        SerializedProperty SampleItem()
        {
            SerializedProperty defaults = GetTemplate();
            if (defaults != null)
                return defaults;

            SerializedProperty rows = Rows;
            if (rows == null || !rows.isArray)
                return null;

            for (int r = 0; r < rows.arraySize; r++)
            {
                SerializedProperty items = CellsOf(rows.GetArrayElementAtIndex(r));
                if (items != null && items.isArray && items.arraySize > 0)
                    return items.GetArrayElementAtIndex(0);
            }

            return null;
        }

        void ResetItem(SerializedProperty item)
        {
            ResetDirectChildren(item);
        }

        void ResetDirectChildren(SerializedProperty parent)
        {
            if (parent == null)
                return;

            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(parent, false);
            for (int i = 0; i < children.Count; i++)
                ResetProperty(children[i]);
        }

        void ResetProperty(SerializedProperty property)
        {
            if (property == null)
                return;

            if (property.propertyType != SerializedPropertyType.String && property.isArray)
            {
                property.arraySize = 0;
                return;
            }

            if (property.propertyType == SerializedPropertyType.Generic)
            {
                ResetDirectChildren(property);
                return;
            }

            ResetLeaf(property);
        }

        GUIContent LabelFor(string name)
        {
            if (string.IsNullOrEmpty(name))
                return GUIContent.none;

            GUIContent label;
            if (_labelCache.TryGetValue(name, out label))
                return label;

            if (!TryCustomLabel(name, out label) || label == null)
                label = new GUIContent(ObjectNames.NicifyVariableName(name));
            _labelCache[name] = label;
            return label;
        }

        static int IndexOfName(List<TableField> fields, string name)
        {
            for (int i = 0; i < fields.Count; i++)
            {
                if (fields[i].Name == name)
                    return i;
            }

            return -1;
        }

        static bool IsSingleValue(SerializedProperty property)
        {
            if (property == null || (property.propertyType != SerializedPropertyType.String && property.isArray))
                return false;

            switch (property.propertyType)
            {
                case SerializedPropertyType.Generic:
                case SerializedPropertyType.ManagedReference:
                    return false;
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.Boolean:
                case SerializedPropertyType.Float:
                case SerializedPropertyType.String:
                case SerializedPropertyType.Color:
                case SerializedPropertyType.ObjectReference:
                case SerializedPropertyType.Enum:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Character:
                case SerializedPropertyType.AnimationCurve:
                case SerializedPropertyType.ExposedReference:
                case SerializedPropertyType.Hash128:
                    return true;
                default:
                    return !property.hasVisibleChildren;
            }
        }

        static string ObjectReferenceTypeName(string propertyType)
        {
            if (string.IsNullOrEmpty(propertyType))
                return null;

            const string prefix = "PPtr<$";
            if (propertyType.StartsWith(prefix, StringComparison.Ordinal) && propertyType.EndsWith(">", StringComparison.Ordinal))
                return propertyType.Substring(prefix.Length, propertyType.Length - prefix.Length - 1);

            const string alt = "PPtr<";
            if (propertyType.StartsWith(alt, StringComparison.Ordinal) && propertyType.EndsWith(">", StringComparison.Ordinal))
                return propertyType.Substring(alt.Length, propertyType.Length - alt.Length - 1);

            return propertyType;
        }

        static bool TypeNameEquals(Type type, string serializedType)
        {
            if (type == null || string.IsNullOrEmpty(serializedType))
                return false;
            if (type.Name == serializedType || type.FullName == serializedType)
                return true;

            int dot = serializedType.LastIndexOf('.');
            return dot >= 0 && dot < serializedType.Length - 1 && type.Name == serializedType.Substring(dot + 1);
        }

        static bool InheritsTypeName(Type type, string serializedType)
        {
            Type current = type != null ? type.BaseType : null;
            while (current != null && current != typeof(object))
            {
                if (TypeNameEquals(current, serializedType))
                    return true;
                current = current.BaseType;
            }

            return false;
        }
    }
}
