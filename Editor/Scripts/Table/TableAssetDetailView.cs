using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>默认表的格子详情。字段来自当前格子的序列化结果。属性名按最长的一条对齐，列宽不超过详情栏一半。字符串按内容增高。多选时值相同显示具体值，不同则画成横杠，只把改过的路径写回选中格。属性上右键可以复制、粘贴该属性。</summary>
    public sealed class TableAssetDetailView : TableDetailView
    {
        static readonly GUIContent ArraySizeContent = new GUIContent("Size");

        readonly TableAssetTableModel _model;
        readonly SerializedTableClipboard _clipboard;
        readonly List<int> _selectedRows = new List<int>(8);
        readonly List<int> _selectedColumns = new List<int>(8);
        readonly Dictionary<string, bool> _mixedCache = new Dictionary<string, bool>();
        float _stringFieldWidth;
        TableContext _context;
        SerializedProperty _cell;
        int _row = -1;
        int _column = -1;
        bool _bulkEdit;

        public TableAssetDetailView(TableAssetTableModel model, SerializedTableClipboard clipboard)
        {
            _model = model;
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
                    for (int i = 0; i < children.Count; i++)
                        DrawDetailProperty(children[i], null, null, false);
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

            selection.CollectExistingSelected(_model, _selectedRows, _selectedColumns, TableSelection.BulkEditLimit);
            _bulkEdit = _selectedRows.Count > 1;
        }

        float ResolveDetailLabelWidth(SerializedProperty cell)
        {
            float widest = 0f;
            if (cell != null && cell.propertyType == SerializedPropertyType.Generic && !cell.isArray)
            {
                List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(cell, true);
                for (int i = 0; i < children.Count; i++)
                    ConsiderVisibleLabelWidth(children[i], ref widest);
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
                float sizeWidth = TableCellLayout.MeasureLabelWidth(ArraySizeContent);
                if (sizeWidth > widest)
                    widest = sizeWidth;
                int count = property.arraySize;
                for (int i = 0; i < count; i++)
                    ConsiderVisibleLabelWidth(property.GetArrayElementAtIndex(i), ref widest);
                return;
            }

            if (property.propertyType != SerializedPropertyType.Generic || !property.hasVisibleChildren)
                return;

            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(property, true);
            for (int i = 0; i < children.Count; i++)
                ConsiderVisibleLabelWidth(children[i], ref widest);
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

            if (property.propertyType == SerializedPropertyType.String)
            {
                DrawStringProperty(property, label, commitRoot, forceMixed);
                return;
            }

            if (property.propertyType != SerializedPropertyType.String && property.isArray)
            {
                DrawArrayProperty(property, label, commitRoot, forceMixed);
                return;
            }

            if (property.propertyType == SerializedPropertyType.Generic && property.hasVisibleChildren)
            {
                DrawGenericProperty(property, label, commitRoot, forceMixed);
                return;
            }

            DrawLeafProperty(property, label, commitRoot, forceMixed);
        }

        void DrawLeafProperty(SerializedProperty property, GUIContent label, string commitRoot, bool forceMixed)
        {
            GUIContent shown = ResolveLabel(property, label);
            string path = RelativeOf(property);
            bool mixed = forceMixed || (commitRoot == null && PathMixed(path));
            float height = mixed
                ? SerializedMixedPropertyGUI.LeafHeight(property, shown)
                : EditorGUI.GetPropertyHeight(property, shown, false);
            Rect rect = EditorGUILayout.GetControlRect(shown != GUIContent.none && !string.IsNullOrEmpty(shown.text), height);
            HandlePropertyContext(rect, property);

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

        void DrawGenericProperty(SerializedProperty property, GUIContent label, string commitRoot, bool forceMixed)
        {
            GUIContent shown = ResolveLabel(property, label);
            string path = RelativeOf(property);
            bool mixed = forceMixed || (commitRoot == null && PathMixed(path));
            Rect foldRect = EditorGUILayout.GetControlRect(true);
            HandlePropertyContext(foldRect, property);
            bool expanded = DrawFoldout(foldRect, property, shown, mixed);
            if (!expanded)
                return;

            EditorGUI.indentLevel++;
            try
            {
                List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(property, true);
                for (int i = 0; i < children.Count; i++)
                    DrawDetailProperty(children[i], null, commitRoot, commitRoot != null && mixed);
            }
            finally
            {
                EditorGUI.indentLevel--;
            }
        }

        void DrawArrayProperty(SerializedProperty property, GUIContent label, string commitRoot, bool forceMixed)
        {
            GUIContent shown = ResolveLabel(property, label);
            string path = RelativeOf(property);
            bool mixed = forceMixed || (commitRoot == null && PathMixed(path));
            string writePath = commitRoot ?? path;
            Rect foldRect = EditorGUILayout.GetControlRect(true);
            HandlePropertyContext(foldRect, property);
            bool expanded = DrawFoldout(foldRect, property, shown, mixed);
            if (!expanded)
                return;

            EditorGUI.indentLevel++;
            try
            {
                Rect sizeRect = EditorGUILayout.GetControlRect(true);
                HandlePropertyContext(sizeRect, property);
                EditorGUI.showMixedValue = mixed;
                EditorGUI.BeginChangeCheck();
                int size = property.arraySize;
                try
                {
                    size = EditorGUI.IntField(sizeRect, ArraySizeContent, property.arraySize);
                }
                finally
                {
                    EditorGUI.showMixedValue = false;
                }

                if (EditorGUI.EndChangeCheck())
                {
                    property.arraySize = Mathf.Max(0, size);
                    ApplyPath(writePath);
                    if (_model != null)
                        _cell = _model.GetCell(_row, _column);
                    property = FindOn(_cell, path);
                    if (property == null)
                        return;
                }

                int count = property.arraySize;
                for (int i = 0; i < count; i++)
                {
                    SerializedProperty element = property.GetArrayElementAtIndex(i);
                    GUIContent elementLabel = new GUIContent(string.IsNullOrEmpty(element.displayName) ? "Element " + i : element.displayName);
                    DrawDetailProperty(element, elementLabel, writePath, mixed);
                }
            }
            finally
            {
                EditorGUI.indentLevel--;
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

        void DrawStringProperty(SerializedProperty property, GUIContent label, string commitRoot, bool forceMixed)
        {
            GUIContent shown = ResolveLabel(property, label);
            bool hasLabel = shown != null && !string.IsNullOrEmpty(shown.text);
            string path = RelativeOf(property);
            bool mixed = forceMixed || (commitRoot == null && PathMixed(path));
            string text = property.stringValue ?? string.Empty;
            float line = EditorGUIUtility.singleLineHeight;
            float totalWidth = _stringFieldWidth > 1f
                ? _stringFieldWidth
                : Mathf.Max(80f, EditorGUIUtility.currentViewWidth - 40f);
            float fieldWidth = hasLabel
                ? Mathf.Max(40f, totalWidth - EditorGUIUtility.labelWidth)
                : totalWidth;
            GUIContent measure = new GUIContent(text.Length == 0 ? " " : text);
            float height = mixed ? line : Mathf.Max(line, EditorStyles.textArea.CalcHeight(measure, fieldWidth));

            Rect rect = EditorGUILayout.GetControlRect(hasLabel, height);
            HandlePropertyContext(rect, property);
            Rect fieldRect = hasLabel ? EditorGUI.PrefixLabel(rect, shown) : rect;
            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            string next = text;
            try
            {
                next = EditorGUI.TextArea(fieldRect, text);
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

            if (UnityEngine.Event.current.type == UnityEngine.EventType.Repaint)
                _stringFieldWidth = rect.width;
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
