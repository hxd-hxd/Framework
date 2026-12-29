using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>默认表的格子详情。字段来自当前格子的序列化结果。属性名按最长的一条对齐，列宽不超过详情栏一半。字符串按内容增高。多选时值相同显示具体值，不同则画成横杠，只把改过的路径写回选中格。属性上右键可以复制、粘贴该属性。数组和 List 按可拖拽列表绘制。</summary>
    public sealed class TableAssetDetailView : TableDetailView
    {
        const float StringIndentStep = 15f;
        const float StringRowFallbackPad = 20f;
        const float StringListHandleWidth = 20f;

        readonly ITableModel _table;
        readonly ISerializedCellSource _model;
        readonly SerializedTableClipboard _clipboard;
        readonly List<int> _selectedRows = new List<int>(8);
        readonly List<int> _selectedColumns = new List<int>(8);
        readonly Dictionary<string, bool> _mixedCache = new Dictionary<string, bool>();
        readonly Dictionary<string, float> _stringRowWidths = new Dictionary<string, float>();
        float _stringRowWidth;
        TableContext _context;
        SerializedProperty _cell;
        int _row = -1;
        int _column = -1;
        bool _bulkEdit;

        public TableAssetDetailView(ITableModel model, SerializedTableClipboard clipboard)
        {
            _table = model;
            _model = model as ISerializedCellSource;
            _clipboard = clipboard;
        }

        protected override void DrawBeforeProperties(TableContext context)
        {
            if (_model == null || context == null || context.Selection == null)
                return;
            int row = context.Selection.FocusRow;
            int column = context.Selection.FocusColumn;
            if (row < 0 || column < 0)
                return;
            if (!_model.HasCell(row, column))
            {
                EditorGUILayout.HelpBox("这一格还没有数据。", MessageType.Info);
                return;
            }

            SerializedProperty cell = _model.GetCell(row, column);
            if (cell == null)
            {
                EditorGUILayout.HelpBox("这一格暂时不能在详情里编辑。", MessageType.Info);
                return;
            }

            _context = context;
            _cell = cell;
            _row = row;
            _column = column;
            CollectSelection(context.Selection);
            _mixedCache.Clear();

            float previousLabelWidth = EditorGUIUtility.labelWidth;
            float labelWidth = ResolveDetailLabelWidth(cell);
            if (labelWidth > 0f)
                EditorGUIUtility.labelWidth = labelWidth;
            try
            {
                if (cell.propertyType == SerializedPropertyType.Generic && !cell.isArray)
                {
                    List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(cell, true);
                    try
                    {
                        for (int i = 0; i < children.Count; i++)
                            DrawDetailProperty(children[i], null, null, false);
                    }
                    finally
                    {
                        TypePool.root.Return(children);
                    }
                }
                else
                {
                    DrawDetailProperty(cell, GUIContent.none, null, false);
                }
            }
            finally
            {
                EditorGUIUtility.labelWidth = previousLabelWidth;
                _context = null;
                _cell = null;
                _row = -1;
                _column = -1;
                _bulkEdit = false;
                _selectedRows.Clear();
                _selectedColumns.Clear();
                _mixedCache.Clear();
            }
        }

        void CollectSelection(TableSelection selection)
        {
            _selectedRows.Clear();
            _selectedColumns.Clear();
            _bulkEdit = false;
            if (selection == null || _model == null)
                return;

            selection.CollectExistingSelected(_table, _selectedRows, _selectedColumns, TableSelection.BulkEditLimit);
            _bulkEdit = _selectedRows.Count > 1;
        }

        float ResolveDetailLabelWidth(SerializedProperty cell)
        {
            float widest = 0f;
            if (cell != null && cell.propertyType == SerializedPropertyType.Generic && !cell.isArray)
            {
                List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(cell, true);
                try
                {
                    for (int i = 0; i < children.Count; i++)
                        ConsiderVisibleLabelWidth(children[i], ref widest);
                }
                finally
                {
                    TypePool.root.Return(children);
                }
            }

            float panelWidth = PanelWidth > 1f ? PanelWidth : TableView.DetailDefaultWidth;
            return TableCellLayout.ResolveAlignedLabelWidth(widest, panelWidth);
        }

        static void ConsiderVisibleLabelWidth(SerializedProperty property, ref float widest)
        {
            if (property == null)
                return;

            float width = TableCellLayout.MeasureLabelWidth(LabelName(property));
            if (width > widest)
                widest = width;

            if (property.propertyType == SerializedPropertyType.String || !property.isExpanded)
                return;

            if (property.isArray)
            {
                int count = property.arraySize;
                for (int i = 0; i < count; i++)
                    ConsiderListElementLabelWidth(property.GetArrayElementAtIndex(i), ref widest);
                return;
            }

            if (!HasDrawableGenericChildren(property))
                return;

            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(property, true);
            try
            {
                for (int i = 0; i < children.Count; i++)
                    ConsiderVisibleLabelWidth(children[i], ref widest);
            }
            finally
            {
                TypePool.root.Return(children);
            }
        }

        static void ConsiderListElementLabelWidth(SerializedProperty element, ref float widest)
        {
            if (element == null || SerializedArrayListGUI.IsSimpleValue(element) || !element.isExpanded)
                return;

            if (element.isArray)
            {
                int count = element.arraySize;
                for (int i = 0; i < count; i++)
                    ConsiderListElementLabelWidth(element.GetArrayElementAtIndex(i), ref widest);
                return;
            }

            if (!HasDrawableGenericChildren(element))
                return;

            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(element, true);
            try
            {
                for (int i = 0; i < children.Count; i++)
                    ConsiderVisibleLabelWidth(children[i], ref widest);
            }
            finally
            {
                TypePool.root.Return(children);
            }
        }

        static bool HasDrawableGenericChildren(SerializedProperty property)
        {
            if (property == null || property.propertyType != SerializedPropertyType.Generic || property.isArray)
                return false;

            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(property, true);
            try
            {
                return children.Count > 0;
            }
            finally
            {
                TypePool.root.Return(children);
            }
        }

        static string LabelName(SerializedProperty property)
        {
            if (property == null)
                return string.Empty;
            string name = string.IsNullOrEmpty(property.displayName) ? property.name : property.displayName;
            return name ?? string.Empty;
        }

        void DrawDetailProperty(SerializedProperty property, GUIContent label, string commitRoot, bool forceMixed)
        {
            if (property == null)
                return;

            GUIContent shown = ResolveLabel(property, label);
            bool hasLabel = shown != null && shown != GUIContent.none && !string.IsNullOrEmpty(shown.text);
            float height = MeasureDetailProperty(property, shown, commitRoot, forceMixed, 0f);
            if (height < 1f)
                height = EditorGUIUtility.singleLineHeight;

            Rect rect = EditorGUILayout.GetControlRect(hasLabel, height);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            try
            {
                DrawDetailProperty(rect, property, label, commitRoot, forceMixed);
            }
            finally
            {
                EditorGUI.indentLevel = indent;
            }
        }

        void DrawLeafProperty(Rect rect, SerializedProperty property, GUIContent shown, string commitRoot, bool mixed)
        {
            HandlePropertyContext(rect, property);
            string path = RelativeOf(property);

            bool changed;
            if (mixed)
            {
                EditorGUI.showMixedValue = true;
                try
                {
                    changed = SerializedMixedPropertyGUI.DrawLeafControl(rect, property, shown);
                }
                finally
                {
                    EditorGUI.showMixedValue = false;
                }
            }
            else
            {
                EditorGUI.BeginChangeCheck();
                EditorGUI.PropertyField(rect, property, shown, false);
                changed = EditorGUI.EndChangeCheck();
            }

            if (changed)
                ApplyPath(commitRoot ?? path);
        }

        float MeasureArrayList(SerializedProperty property, string writePath, bool mixed, float rowWidth)
        {
            float elementWidth = rowWidth > 1f ? Mathf.Max(40f, rowWidth - StringListHandleWidth) : 0f;
            return SerializedArrayListGUI.GetHeight(property, (array, index) =>
            {
                if (array == null || index < 0 || index >= array.arraySize)
                    return SerializedArrayListGUI.ElementHeight(EditorGUIUtility.singleLineHeight);
                SerializedProperty element = array.GetArrayElementAtIndex(index);
                return SerializedArrayListGUI.ElementHeight(MeasureDetailProperty(element, ListElementLabel(element), writePath, mixed, elementWidth));
            });
        }

        void DrawArrayList(Rect listRect, SerializedProperty property, string path, string writePath, bool mixed)
        {
            HandlePropertyContext(listRect, property);
            bool changed = SerializedArrayListGUI.Draw(
                listRect,
                property,
                (rect, index) =>
                {
                    SerializedProperty current = FindOn(_cell, path);
                    if (current == null || index < 0 || index >= current.arraySize)
                        return;
                    SerializedProperty element = current.GetArrayElementAtIndex(index);
                    DrawDetailProperty(SerializedArrayListGUI.ElementContentRect(rect), element, ListElementLabel(element), writePath, mixed);
                },
                (array, index) =>
                {
                    if (array == null || index < 0 || index >= array.arraySize)
                        return SerializedArrayListGUI.ElementHeight(EditorGUIUtility.singleLineHeight);
                    SerializedProperty element = array.GetArrayElementAtIndex(index);
                    float elementWidth = Mathf.Max(40f, listRect.width - StringListHandleWidth);
                    return SerializedArrayListGUI.ElementHeight(MeasureDetailProperty(element, ListElementLabel(element), writePath, mixed, elementWidth));
                });

            if (!changed)
                return;

            ApplyPath(writePath);
            RefreshCell(path, out property);
        }

        static GUIContent ListElementLabel(SerializedProperty element)
        {
            return SerializedArrayListGUI.ElementLabel(element);
        }

        void DrawDetailProperty(Rect rect, SerializedProperty property, GUIContent label, string commitRoot, bool forceMixed)
        {
            if (property == null)
                return;

            if (property.propertyType == SerializedPropertyType.String)
            {
                DrawStringProperty(rect, property, label, commitRoot, forceMixed);
                return;
            }

            if (property.propertyType != SerializedPropertyType.String && property.isArray)
            {
                DrawArrayProperty(rect, property, label, commitRoot, forceMixed);
                return;
            }

            if (HasDrawableGenericChildren(property))
            {
                DrawGenericProperty(rect, property, label, commitRoot, forceMixed);
                return;
            }

            GUIContent shown = ResolveLabel(property, label);
            string path = RelativeOf(property);
            bool mixed = forceMixed || (commitRoot == null && PathMixed(path));
            DrawLeafProperty(rect, property, shown, commitRoot, mixed);
        }

        float MeasureDetailProperty(SerializedProperty property, GUIContent label, string commitRoot, bool forceMixed, float rowWidth)
        {
            if (property == null)
                return 0f;

            GUIContent shown = ResolveLabel(property, label);
            string path = RelativeOf(property);
            bool mixed = forceMixed || (commitRoot == null && PathMixed(path));
            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;

            if (property.propertyType == SerializedPropertyType.String)
                return MeasureStringHeight(property, shown, mixed, rowWidth);

            if (property.propertyType != SerializedPropertyType.String && property.isArray)
            {
                float height = line;
                if (!property.isExpanded)
                    return height;
                return height + spacing + MeasureArrayList(property, commitRoot ?? path, mixed, ChildRowWidth(rowWidth));
            }

            if (HasDrawableGenericChildren(property))
            {
                float height = line;
                if (!property.isExpanded)
                    return height;

                float childWidth = ChildRowWidth(rowWidth);
                List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(property, true);
                try
                {
                    for (int i = 0; i < children.Count; i++)
                        height += spacing + MeasureDetailProperty(children[i], null, commitRoot, commitRoot != null && mixed, childWidth);
                    return height;
                }
                finally
                {
                    TypePool.root.Return(children);
                }
            }

            return mixed
                ? SerializedMixedPropertyGUI.LeafHeight(property, shown)
                : EditorGUI.GetPropertyHeight(property, shown, false);
        }

        void DrawGenericProperty(Rect rect, SerializedProperty property, GUIContent label, string commitRoot, bool forceMixed)
        {
            GUIContent shown = ResolveLabel(property, label);
            string path = RelativeOf(property);
            bool mixed = forceMixed || (commitRoot == null && PathMixed(path));
            float line = EditorGUIUtility.singleLineHeight;
            Rect foldRect = new Rect(rect.x, rect.y, rect.width, line);
            HandlePropertyContext(foldRect, property);
            bool expanded = DrawFoldout(foldRect, property, shown, mixed);
            if (!expanded)
                return;

            float y = foldRect.yMax + EditorGUIUtility.standardVerticalSpacing;
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            try
            {
                List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(property, true);
                try
                {
                    for (int i = 0; i < children.Count; i++)
                    {
                        SerializedProperty child = children[i];
                        Rect childRect = IndentRect(new Rect(rect.x, y, rect.width, line));
                        float height = MeasureDetailProperty(child, null, commitRoot, commitRoot != null && mixed, childRect.width);
                        childRect.height = height;
                        DrawDetailProperty(childRect, child, null, commitRoot, commitRoot != null && mixed);
                        y += height + EditorGUIUtility.standardVerticalSpacing;
                    }
                }
                finally
                {
                    TypePool.root.Return(children);
                }
            }
            finally
            {
                EditorGUI.indentLevel = indent;
            }
        }

        void DrawArrayProperty(Rect rect, SerializedProperty property, GUIContent label, string commitRoot, bool forceMixed)
        {
            GUIContent shown = ResolveLabel(property, label);
            string path = RelativeOf(property);
            bool mixed = forceMixed || (commitRoot == null && PathMixed(path));
            string writePath = commitRoot ?? path;
            float line = EditorGUIUtility.singleLineHeight;
            Rect foldRect = new Rect(rect.x, rect.y, rect.width, line);
            HandlePropertyContext(foldRect, property);
            bool sizeChanged;
            bool expanded = SerializedArrayListGUI.DrawHeader(foldRect, property, shown, mixed, out sizeChanged);
            if (sizeChanged)
            {
                ApplyPath(writePath);
                RefreshCell(path, out property);
                if (property == null)
                    return;
            }

            if (!expanded)
                return;

            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            try
            {
                Rect listRect = IndentRect(new Rect(rect.x, foldRect.yMax + EditorGUIUtility.standardVerticalSpacing, rect.width, line));
                float listHeight = MeasureArrayList(property, writePath, mixed, listRect.width);
                listRect.height = listHeight;
                DrawArrayList(listRect, property, path, writePath, mixed);
            }
            finally
            {
                EditorGUI.indentLevel = indent;
            }
        }

        bool DrawFoldout(Rect row, SerializedProperty property, GUIContent label, bool mixed)
        {
            bool expanded = property.isExpanded;
            Rect fold = row;
            if (!expanded && mixed)
                fold.width = Mathf.Min(fold.width, EditorGUIUtility.labelWidth);
            bool previousChanged = GUI.changed;
            expanded = EditorGUI.Foldout(fold, expanded, label, true);
            GUI.changed = previousChanged;
            property.isExpanded = expanded;
            if (!expanded && mixed)
            {
                Rect dash = row;
                dash.xMin = Mathf.Min(row.xMax, row.x + EditorGUIUtility.labelWidth);
                if (dash.width > 8f)
                    SerializedMixedPropertyGUI.DrawMixedDash(dash);
            }

            return expanded;
        }

        static GUIContent ResolveLabel(SerializedProperty property, GUIContent label)
        {
            if (label != null)
                return label;

            string name = LabelName(property);
            return string.IsNullOrEmpty(name) ? GUIContent.none : new GUIContent(name);
        }

        void DrawStringProperty(Rect rect, SerializedProperty property, GUIContent label, string commitRoot, bool forceMixed)
        {
            GUIContent shown = ResolveLabel(property, label);
            bool hasLabel = shown != null && !string.IsNullOrEmpty(shown.text);
            string path = RelativeOf(property);
            bool mixed = forceMixed || (commitRoot == null && PathMixed(path));
            string text = property.stringValue ?? string.Empty;

            HandlePropertyContext(rect, property);
            Rect fieldRect = hasLabel ? EditorGUI.PrefixLabel(rect, shown) : rect;
            RememberStringRowWidth(path, rect.width, rect.width);
            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            string next = text;
            try
            {
                next = EditorGUI.TextArea(fieldRect, text, EditorStyles.textArea);
            }
            finally
            {
                EditorGUI.showMixedValue = false;
            }

            if (EditorGUI.EndChangeCheck() && next != text)
            {
                property.stringValue = next ?? string.Empty;
                GUI.changed = true;
                ApplyPath(commitRoot ?? path);
            }
        }

        float MeasureStringHeight(SerializedProperty property, GUIContent shown, bool mixed, float rowWidth)
        {
            float line = EditorGUIUtility.singleLineHeight;
            if (mixed)
                return line;

            bool hasLabel = shown != null && !string.IsNullOrEmpty(shown.text);
            string text = property.stringValue ?? string.Empty;
            float totalWidth = ResolveStringRowWidth(RelativeOf(property), rowWidth);
            float fieldWidth = hasLabel
                ? Mathf.Max(40f, totalWidth - EditorGUIUtility.labelWidth)
                : totalWidth;
            GUIContent measure = new GUIContent(text.Length == 0 ? " " : text);
            return Mathf.Max(line, EditorStyles.textArea.CalcHeight(measure, fieldWidth));
        }

        float ResolveStringRowWidth(string path, float rowWidth)
        {
            if (rowWidth > 1f)
                return rowWidth;

            float cached;
            if (_stringRowWidths.TryGetValue(path ?? string.Empty, out cached) && cached > 1f)
                return cached;

            if (_stringRowWidth > 1f)
                return Mathf.Max(40f, _stringRowWidth - EditorGUI.indentLevel * StringIndentStep);

            float panel = PanelWidth > 1f ? PanelWidth : TableView.DetailDefaultWidth;
            return Mathf.Max(40f, panel - StringRowFallbackPad - EditorGUI.indentLevel * StringIndentStep);
        }

        static Rect IndentRect(Rect rect)
        {
            rect.x += StringIndentStep;
            rect.width = Mathf.Max(1f, rect.width - StringIndentStep);
            return rect;
        }

        void RememberStringRowWidth(string path, float width, float measuredWidth)
        {
            if (width <= 1f)
                return;

            string key = path ?? string.Empty;
            float previous;
            bool had = _stringRowWidths.TryGetValue(key, out previous);
            _stringRowWidths[key] = width;
            _stringRowWidth = width;
            if (_context == null || _context.Repaint == null)
                return;
            if (!had || Mathf.Abs(previous - width) > 0.5f || Mathf.Abs(measuredWidth - width) > 0.5f)
                _context.Repaint();
        }

        static float ChildRowWidth(float rowWidth)
        {
            if (rowWidth <= 1f)
                return 0f;
            return Mathf.Max(40f, rowWidth - StringIndentStep);
        }

        void HandlePropertyContext(Rect rect, SerializedProperty property)
        {
            UnityEngine.Event current = UnityEngine.Event.current;
            if (property == null || current == null || !rect.Contains(current.mousePosition))
                return;
            if (_clipboard == null || _model == null || _cell == null || !_model.HasCell(_row, _column))
                return;

            if (current.type == UnityEngine.EventType.MouseDown && current.button == 0)
            {
                _clipboard.RememberDetailEdited(_cell, property);
                return;
            }

            if (current.type == UnityEngine.EventType.MouseDown && current.button == 1)
            {
                current.Use();
                return;
            }

            if (current.type != UnityEngine.EventType.ContextClick)
                return;

            _clipboard.RememberDetailEdited(_cell, property);
            GenericMenu menu = new GenericMenu();
            TableEditSession session = _context != null ? _context.Session : null;
            _clipboard.AddPropertyMenuItems(menu, property, _row, _column, session);
            current.Use();
            menu.ShowAsContext();
        }

        bool PathMixed(string relativePath)
        {
            if (!_bulkEdit)
                return false;

            string key = relativePath ?? string.Empty;
            bool cached;
            if (_mixedCache.TryGetValue(key, out cached))
                return cached;

            SerializedProperty source = FindOn(_cell, relativePath);
            bool mixed = source == null;
            if (!mixed)
            {
                PropertySnapshot snapshot = PropertySnapshot.Capture(source);
                for (int i = 0; i < _selectedRows.Count; i++)
                {
                    if (_selectedRows[i] == _row && _selectedColumns[i] == _column)
                        continue;

                    SerializedProperty otherCell = _model.GetCell(_selectedRows[i], _selectedColumns[i]);
                    SerializedProperty other = FindOn(otherCell, relativePath);
                    if (other == null || !SerializedMixedPropertyGUI.SameSnapshot(snapshot, PropertySnapshot.Capture(other)))
                    {
                        mixed = true;
                        break;
                    }
                }
            }

            _mixedCache[key] = mixed;
            return mixed;
        }

        void ApplyPath(string relativePath)
        {
            if (!_bulkEdit || _cell == null || _model == null)
                return;

            SerializedProperty source = FindOn(_cell, relativePath);
            if (source == null)
                return;

            PropertySnapshot snapshot = PropertySnapshot.Capture(source);
            for (int i = 0; i < _selectedRows.Count; i++)
            {
                int row = _selectedRows[i];
                int column = _selectedColumns[i];
                if (row == _row && column == _column)
                    continue;
                if (!_model.HasCell(row, column))
                    continue;

                SerializedProperty targetCell = _model.GetCell(row, column);
                SerializedProperty target = FindOn(targetCell, relativePath);
                if (target != null && snapshot.CanApplyTo(target))
                    snapshot.ApplyTo(target);
            }

            _mixedCache.Clear();
        }

        void RefreshCell(string path, out SerializedProperty property)
        {
            if (_model != null)
                _cell = _model.GetCell(_row, _column);
            property = FindOn(_cell, path);
        }

        string RelativeOf(SerializedProperty property)
        {
            if (_cell == null || property == null)
                return string.Empty;
            if (property.propertyPath == _cell.propertyPath)
                return string.Empty;
            return SerializedTableClipboard.RelativePath(_cell, property) ?? string.Empty;
        }

        static SerializedProperty FindOn(SerializedProperty cell, string relativePath)
        {
            if (cell == null)
                return null;
            if (string.IsNullOrEmpty(relativePath))
                return cell;
            return SerializedTableClipboard.FindRelative(cell, relativePath);
        }
    }
}
