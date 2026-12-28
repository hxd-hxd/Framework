using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 从模板或样例格子读出字段名单。绘制前刷新。
    /// 之后只按这份名单取字段，删掉的字段不会再被查找。
    /// </summary>
    public sealed class SerializedTableFieldSchema
    {
        readonly List<TableField> _fields = new List<TableField>(8);
        readonly Dictionary<string, GUIContent> _labelCache = new Dictionary<string, GUIContent>();
        int _fieldsTargetId;
        int _cellFieldCount;
        float _cellLabelWidth = TableCellLayout.MinLabelWidth;

        public IList<TableField> Fields
        {
            get { return _fields; }
        }

        public bool IsCurrent(SerializedObject serializedObject)
        {
            int targetId = serializedObject != null && serializedObject.targetObject != null
                ? serializedObject.targetObject.GetInstanceID()
                : 0;
            return targetId != 0 && targetId == _fieldsTargetId && _fields.Count > 0;
        }

        public int CellFieldCount
        {
            get { return _cellFieldCount; }
        }

        public float CellLabelWidth
        {
            get { return _cellLabelWidth; }
        }

        /// <summary>
        /// 从样例格子读出当前真实字段。要在绘制过程中调用，标签宽度用到编辑器样式。
        /// preferredOrder 里的名字排在前面，名单里没有的会跳过。其余字段保持序列化顺序。
        /// customLabel 返回非空时用这份标签，否则用整理过的字段名。
        /// </summary>
        public void Refresh(
            SerializedObject serializedObject,
            SerializedProperty sample,
            string[] preferredOrder,
            Func<string, GUIContent> customLabel)
        {
            int targetId = serializedObject != null && serializedObject.targetObject != null
                ? serializedObject.targetObject.GetInstanceID()
                : 0;
            if (targetId != 0 && targetId == _fieldsTargetId && _fields.Count > 0)
                return;

            _fields.Clear();
            _cellFieldCount = 0;
            _cellLabelWidth = TableCellLayout.MinLabelWidth;
            _fieldsTargetId = targetId;

            if (sample == null)
                return;

            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(sample, true);
            try
            {
                List<TableField> pending = TypePool.root.GetList<TableField>();
                try
                {
                    for (int i = 0; i < children.Count; i++)
                    {
                        SerializedProperty child = children[i];
                        pending.Add(new TableField
                        {
                            Name = child.name,
                            Label = LabelFor(child.name, customLabel),
                            ShowInCell = ShowInCell(child),
                            PropertyType = child.propertyType,
                            TypeName = child.type
                        });
                    }

                    if (preferredOrder != null)
                    {
                        for (int i = 0; i < preferredOrder.Length; i++)
                        {
                            int index = IndexOfName(pending, preferredOrder[i]);
                            if (index < 0)
                                continue;
                            _fields.Add(pending[index]);
                            pending.RemoveAt(index);
                        }
                    }

                    for (int i = 0; i < pending.Count; i++)
                        _fields.Add(pending[i]);
                }
                finally
                {
                    TypePool.root.Return(pending);
                }
            }
            finally
            {
                TypePool.root.Return(children);
            }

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

        GUIContent LabelFor(string name, Func<string, GUIContent> customLabel)
        {
            if (string.IsNullOrEmpty(name))
                return GUIContent.none;

            GUIContent label;
            if (_labelCache.TryGetValue(name, out label))
                return label;

            if (customLabel != null)
                label = customLabel(name);
            if (label == null)
                label = new GUIContent(ObjectNames.NicifyVariableName(name));
            _labelCache[name] = label;
            return label;
        }

        static bool ShowInCell(SerializedProperty property)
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

        static int IndexOfName(List<TableField> fields, string name)
        {
            for (int i = 0; i < fields.Count; i++)
            {
                if (fields[i].Name == name)
                    return i;
            }

            return -1;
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
