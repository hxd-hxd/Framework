using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 格子详情里的数组和 List。画成和字典相同的可拖拽列表：表头、行、底部增减。
    /// 折页行右侧放大小，用来直接改长度。
    /// 按属性路径缓存列表，避免每帧重建把拖拽状态冲掉。
    /// </summary>
    static class SerializedArrayListGUI
    {
        const float ElementPad = 2f;
        const float SizeWidth = 48f;
        const float SizeGap = 2f;
        const float SizeRightInset = 2f;

        static readonly GUIContent ValueHeader = new GUIContent("值");
        static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>();

        sealed class Entry
        {
            public ReorderableList list;
            public Func<SerializedProperty, int, float> elementHeight;
            public Action<Rect, int> drawElement;
            public bool changed;
        }

        /// <summary>数组元素是单值时不画标签，行里只留输入框。</summary>
        public static bool IsSimpleValue(SerializedProperty property)
        {
            if (property == null)
                return false;
            if (property.propertyType == SerializedPropertyType.String)
                return true;
            if (property.isArray)
                return false;

            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.Boolean:
                case SerializedPropertyType.Float:
                case SerializedPropertyType.Color:
                case SerializedPropertyType.ObjectReference:
                case SerializedPropertyType.Enum:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Character:
                case SerializedPropertyType.AnimationCurve:
                case SerializedPropertyType.Gradient:
                case SerializedPropertyType.Hash128:
                case SerializedPropertyType.Vector2:
                case SerializedPropertyType.Vector3:
                case SerializedPropertyType.Vector4:
                case SerializedPropertyType.Vector2Int:
                case SerializedPropertyType.Vector3Int:
                case SerializedPropertyType.Quaternion:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>复合元素不用 Element N。显示名还是数组下标时改用类型名。</summary>
        public static GUIContent ElementLabel(SerializedProperty property)
        {
            if (property == null || IsSimpleValue(property))
                return GUIContent.none;

            string name = string.IsNullOrEmpty(property.displayName) ? property.name : property.displayName;
            if (string.IsNullOrEmpty(name) || IsElementIndexName(name))
                name = string.IsNullOrEmpty(property.type) ? "值" : property.type;
            return new GUIContent(name);
        }

        public static float ElementHeight(float contentHeight)
        {
            float height = contentHeight > 1f ? contentHeight : EditorGUIUtility.singleLineHeight;
            return height + ElementPad;
        }

        public static Rect ElementContentRect(Rect rect)
        {
            rect.y += 1f;
            rect.height = Mathf.Max(1f, rect.height - ElementPad);
            return rect;
        }

        public static float GetHeight(
            SerializedProperty array,
            Func<SerializedProperty, int, float> elementHeight)
        {
            if (array == null || elementHeight == null)
                return 0f;

            Entry entry = Bind(array, elementHeight, null);
            return entry.list.GetHeight();
        }

        /// <summary>折页标题在左，大小在右。返回是否展开。sizeChanged 为真时长度已经写回。</summary>
        public static bool DrawHeader(Rect row, SerializedProperty array, GUIContent label, bool mixed, out bool sizeChanged)
        {
            sizeChanged = false;
            if (array == null)
                return false;

            Rect fold = row;
            fold.width = Mathf.Max(0f, row.width - SizeWidth - SizeGap - SizeRightInset);
            Rect sizeRect = new Rect(row.xMax - SizeWidth - SizeRightInset, row.y, SizeWidth, row.height);

            bool expanded = array.isExpanded;
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            bool previousChanged = GUI.changed;
            try
            {
                expanded = EditorGUI.Foldout(fold, expanded, label ?? GUIContent.none, true);
                GUI.changed = previousChanged;
                array.isExpanded = expanded;

                EditorGUI.showMixedValue = mixed;
                EditorGUI.BeginChangeCheck();
                int nextSize = array.arraySize;
                try
                {
                    nextSize = EditorGUI.DelayedIntField(sizeRect, GUIContent.none, array.arraySize);
                }
                finally
                {
                    EditorGUI.showMixedValue = false;
                }

                if (EditorGUI.EndChangeCheck())
                {
                    nextSize = Mathf.Max(0, nextSize);
                    if (nextSize != array.arraySize)
                    {
                        array.arraySize = nextSize;
                        sizeChanged = true;
                    }
                }
            }
            finally
            {
                EditorGUI.indentLevel = indent;
                GUI.changed = previousChanged;
            }

            return expanded;
        }

        /// <summary>画出列表。返回是否发生了增删或排序。行内编辑由绘制回调自己处理。</summary>
        public static bool Draw(
            Rect rect,
            SerializedProperty array,
            Action<Rect, int> drawElement,
            Func<SerializedProperty, int, float> elementHeight)
        {
            if (array == null || drawElement == null || elementHeight == null)
                return false;

            Entry entry = Bind(array, elementHeight, drawElement);
            entry.changed = false;
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            try
            {
                entry.list.DoList(rect);
            }
            finally
            {
                EditorGUI.indentLevel = indent;
            }

            return entry.changed;
        }

        static Entry Bind(
            SerializedProperty array,
            Func<SerializedProperty, int, float> elementHeight,
            Action<Rect, int> drawElement)
        {
            string id = CacheId(array);
            Entry entry;
            if (!Entries.TryGetValue(id, out entry) || entry == null)
            {
                entry = new Entry();
                Entries[id] = entry;
            }

            if (entry.list == null
                || entry.list.serializedProperty == null
                || entry.list.serializedProperty.serializedObject != array.serializedObject)
            {
                entry.list = CreateList(entry, array);
            }

            entry.elementHeight = elementHeight;
            if (drawElement != null)
                entry.drawElement = drawElement;
            entry.list.serializedProperty = array;
            entry.list.draggable = true;
            return entry;
        }

        static ReorderableList CreateList(Entry entry, SerializedProperty array)
        {
            var list = new ReorderableList(array.serializedObject, array, true, true, true, true);
            list.drawHeaderCallback = rect => EditorGUI.LabelField(rect, ValueHeader);
            list.drawElementCallback = (rect, index, active, focused) =>
            {
                if (entry.drawElement != null)
                    entry.drawElement(rect, index);
            };
            list.elementHeightCallback = index =>
            {
                SerializedProperty array = list.serializedProperty;
                if (array == null || entry.elementHeight == null || index < 0 || index >= array.arraySize)
                    return EditorGUIUtility.singleLineHeight + ElementPad;
                return entry.elementHeight(array, index);
            };
            list.onAddCallback = added =>
            {
                SerializedProperty array = added.serializedProperty;
                if (array == null)
                    return;
                int count = array.arraySize + 1;
                array.arraySize = count;
                added.index = count - 1;
                entry.changed = true;
            };
            list.onRemoveCallback = removed =>
            {
                SerializedProperty array = removed.serializedProperty;
                if (array == null)
                    return;
                int index = removed.index;
                if (index < 0 || index >= array.arraySize)
                    index = array.arraySize - 1;
                DeleteElement(array, index);
                if (array.arraySize == 0)
                    removed.index = -1;
                else if (removed.index >= array.arraySize)
                    removed.index = array.arraySize - 1;
                entry.changed = true;
            };
            list.onReorderCallback = reordered =>
            {
                entry.changed = true;
            };
            return list;
        }

        static void DeleteElement(SerializedProperty array, int index)
        {
            if (array == null || index < 0 || index >= array.arraySize)
                return;

            int size = array.arraySize;
            SerializedProperty element = array.GetArrayElementAtIndex(index);
            if (element.propertyType == SerializedPropertyType.ObjectReference && element.objectReferenceValue != null)
                element.objectReferenceValue = null;

            array.DeleteArrayElementAtIndex(index);
            if (array.arraySize == size && index < array.arraySize)
                array.DeleteArrayElementAtIndex(index);
        }

        static string CacheId(SerializedProperty array)
        {
            int targetId = 0;
            if (array.serializedObject != null && array.serializedObject.targetObject != null)
                targetId = array.serializedObject.targetObject.GetInstanceID();
            return targetId + ":" + array.propertyPath;
        }

        static bool IsElementIndexName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            if (name.StartsWith("Element ", StringComparison.Ordinal))
                return true;
            return name.StartsWith("元素 ", StringComparison.Ordinal);
        }
    }
}
