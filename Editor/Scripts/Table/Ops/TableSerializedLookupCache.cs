using System.Collections.Generic;
using UnityEditor;

namespace Framework.Editor
{
    /// <summary>
    /// 本轮绘制里复用的序列化查找结果。
    /// SerializedObject.Update 之后旧属性会失效，所以每次绑定、Update、Apply 都要重新开始。
    /// </summary>
    public static class TableSerializedLookupCache
    {
        static int s_writeGeneration;

        /// <summary>资产被本编辑器或外部改过之后递增。Update 门闩靠它决定要不要重新拉取。</summary>
        public static int WriteGeneration => s_writeGeneration;

        /// <summary>表格或设置已经写回。其它窗口下一轮不能继续用旧的序列化快照。</summary>
        public static void NotifyAssetWritten()
        {
            unchecked { s_writeGeneration++; }
        }

        static SerializedObject _object;
        static readonly Dictionary<string, SerializedProperty> Roots = new Dictionary<string, SerializedProperty>();
        static readonly Dictionary<long, SerializedProperty> Cells = new Dictionary<long, SerializedProperty>();
        static readonly Dictionary<string, List<SerializedProperty>> Children = new Dictionary<string, List<SerializedProperty>>();
        static bool _cellsIndexed;

        /// <summary>丢掉上一轮结果，并绑定当前序列化对象。同一对象再次调用也会清空。</summary>
        public static void Begin(SerializedObject serializedObject)
        {
            Clear();
            _object = serializedObject;
        }

        /// <summary>属性已经失效时清空。下次查找会按未缓存路径走，直到再次 Begin。</summary>
        public static void Invalidate()
        {
            Clear();
            _object = null;
        }

        public static bool IsBoundTo(SerializedObject serializedObject)
        {
            return serializedObject != null && _object == serializedObject;
        }

        public static SerializedProperty FindRoot(SerializedObject serializedObject, string name)
        {
            if (serializedObject == null || string.IsNullOrEmpty(name))
                return null;

            if (!IsBoundTo(serializedObject))
                return CopyOrNull(serializedObject.FindProperty(name));

            SerializedProperty cached;
            if (Roots.TryGetValue(name, out cached))
                return CopyOrNull(cached);

            SerializedProperty found = serializedObject.FindProperty(name);
            Roots[name] = found;
            return CopyOrNull(found);
        }

        public static bool TryGetCell(SerializedObject serializedObject, int rowKey, int columnKey, out SerializedProperty cell)
        {
            cell = null;
            if (!IsBoundTo(serializedObject) || rowKey < 1 || columnKey < 1)
                return false;

            EnsureCellsIndexed(serializedObject);
            SerializedProperty cached;
            if (!Cells.TryGetValue(CellKey(rowKey, columnKey), out cached))
                return true;

            cell = CopyOrNull(cached);
            return true;
        }

        public static bool TryGetChildren(
            SerializedProperty parent,
            bool visibleOnly,
            out List<SerializedProperty> children)
        {
            children = null;
            if (parent == null || parent.serializedObject == null || !IsBoundTo(parent.serializedObject))
                return false;

            List<SerializedProperty> cached;
            if (!Children.TryGetValue(ChildKey(parent.propertyPath, visibleOnly), out cached) || cached == null)
                return false;

            children = CopyChildren(cached);
            return true;
        }

        public static void StoreChildren(SerializedProperty parent, bool visibleOnly, List<SerializedProperty> children)
        {
            if (parent == null || parent.serializedObject == null || !IsBoundTo(parent.serializedObject) || children == null)
                return;

            string key = ChildKey(parent.propertyPath, visibleOnly);
            if (Children.ContainsKey(key))
                return;

            Children[key] = CopyChildrenKept(children);
        }

        public static bool TryFindChild(SerializedProperty parent, string name, out SerializedProperty child)
        {
            child = null;
            if (parent == null || string.IsNullOrEmpty(name) || parent.serializedObject == null || !IsBoundTo(parent.serializedObject))
                return false;

            List<SerializedProperty> cached;
            if (!Children.TryGetValue(ChildKey(parent.propertyPath, false), out cached) || cached == null)
                return false;

            for (int i = 0; i < cached.Count; i++)
            {
                SerializedProperty candidate = cached[i];
                if (candidate != null && candidate.name == name)
                {
                    child = candidate.Copy();
                    return true;
                }
            }

            return true;
        }

        static void EnsureCellsIndexed(SerializedObject serializedObject)
        {
            if (_cellsIndexed)
                return;

            _cellsIndexed = true;
            Cells.Clear();

            SerializedProperty datas = FindRoot(serializedObject, TableCellPropertyLocator.DatasPropertyName);
            if (datas == null)
                return;

            if (datas.isArray)
            {
                IndexList(datas);
                return;
            }

            SerializedProperty entries = datas.FindPropertyRelative("_entries");
            if (entries != null && entries.isArray)
                IndexDict(entries);
        }

        static void IndexList(SerializedProperty rows)
        {
            for (int row = 0; row < rows.arraySize; row++)
            {
                SerializedProperty rowProperty = rows.GetArrayElementAtIndex(row);
                SerializedProperty cells = rowProperty.FindPropertyRelative("value");
                if (cells == null || !cells.isArray)
                {
                    if (!rowProperty.isArray)
                        continue;
                    cells = rowProperty;
                }

                for (int column = 0; column < cells.arraySize; column++)
                    Cells[CellKey(row + 1, column + 1)] = cells.GetArrayElementAtIndex(column).Copy();
            }
        }

        static void IndexDict(SerializedProperty entries)
        {
            for (int i = 0; i < entries.arraySize; i++)
            {
                SerializedProperty rowEntry = entries.GetArrayElementAtIndex(i);
                int rowKey;
                if (!TryReadKey(rowEntry, out rowKey))
                    continue;

                SerializedProperty nestedEntries = NestedEntries(rowEntry);
                if (nestedEntries == null || !nestedEntries.isArray)
                    continue;

                for (int j = 0; j < nestedEntries.arraySize; j++)
                {
                    SerializedProperty cellEntry = nestedEntries.GetArrayElementAtIndex(j);
                    int columnKey;
                    if (!TryReadKey(cellEntry, out columnKey))
                        continue;

                    SerializedProperty value = cellEntry.FindPropertyRelative("_value");
                    if (value != null)
                        Cells[CellKey(rowKey, columnKey)] = value.Copy();
                }
            }
        }

        static SerializedProperty NestedEntries(SerializedProperty rowEntry)
        {
            SerializedProperty rowValue = rowEntry != null ? rowEntry.FindPropertyRelative("_value") : null;
            SerializedProperty nested = rowValue != null ? rowValue.FindPropertyRelative("value") : null;
            SerializedProperty nestedEntries = nested != null ? nested.FindPropertyRelative("_entries") : null;
            if (nestedEntries == null && rowValue != null)
                nestedEntries = rowValue.FindPropertyRelative("_entries");
            return nestedEntries;
        }

        static bool TryReadKey(SerializedProperty entry, out int key)
        {
            key = 0;
            SerializedProperty keyProperty = entry != null ? entry.FindPropertyRelative("_key") : null;
            if (keyProperty == null || keyProperty.propertyType != SerializedPropertyType.Integer)
                return false;
            key = keyProperty.intValue;
            return key >= 1;
        }

        static void Clear()
        {
            Roots.Clear();
            Cells.Clear();
            foreach (List<SerializedProperty> children in Children.Values)
            {
                if (children != null)
                    TypePool.root.Return(children);
            }

            Children.Clear();
            _cellsIndexed = false;
        }

        static long CellKey(int rowKey, int columnKey)
        {
            return ((long)rowKey << 32) | (uint)columnKey;
        }

        static string ChildKey(string path, bool visibleOnly)
        {
            return (visibleOnly ? "v:" : "a:") + (path ?? string.Empty);
        }

        static List<SerializedProperty> CopyChildren(List<SerializedProperty> source)
        {
            var copy = TypePool.root.GetList<SerializedProperty>();
            for (int i = 0; i < source.Count; i++)
                copy.Add(CopyOrNull(source[i]));
            return copy;
        }

        static List<SerializedProperty> CopyChildrenKept(List<SerializedProperty> source)
        {
            var copy = TypePool.root.GetList<SerializedProperty>();
            for (int i = 0; i < source.Count; i++)
                copy.Add(CopyOrNull(source[i]));
            return copy;
        }

        static SerializedProperty CopyOrNull(SerializedProperty property)
        {
            return property != null ? property.Copy() : null;
        }
    }

    /// <summary>
    /// 同一份序列化快照在没有 Apply、Undo、外部改资产时可以留给后续只读事件。
    /// Layout 先 Update；若这一轮没有写回，后面的 Repaint 不再 Update。
    /// </summary>
    public sealed class TableSerializedUpdateGate
    {
        static TableSerializedUpdateGate()
        {
            Undo.undoRedoPerformed += TableSerializedLookupCache.NotifyAssetWritten;
            EditorApplication.projectChanged += TableSerializedLookupCache.NotifyAssetWritten;
            ObjectChangeEvents.changesPublished += OnChangesPublished;
        }

        SerializedObject _object;
        int _seenWrite = -1;
        bool _ready;

        /// <summary>需要序列化数据时调用。快照仍有效则跳过 Update。</summary>
        public void UpdateIfNeeded(SerializedObject serializedObject)
        {
            if (serializedObject == null)
                return;

            int write = TableSerializedLookupCache.WriteGeneration;
            if (_ready
                && _object == serializedObject
                && _seenWrite == write
                && serializedObject.targetObject != null)
                return;

            serializedObject.Update();
            TableSerializedLookupCache.Invalidate();
            _object = serializedObject;
            _seenWrite = TableSerializedLookupCache.WriteGeneration;
            _ready = true;
        }

        /// <summary>Apply 之后调用。有改动则下一轮必须重新 Update。</summary>
        public void NoteApplied(bool changed)
        {
            if (!changed)
                return;
            TableSerializedLookupCache.NotifyAssetWritten();
            _ready = false;
        }

        /// <summary>Undo、重新绑定或主动 Update 之后，丢掉可复用标记。</summary>
        public void Invalidate()
        {
            _ready = false;
        }

        static void OnChangesPublished(ref ObjectChangeEventStream stream)
        {
            TableSerializedLookupCache.NotifyAssetWritten();
        }
    }
}
