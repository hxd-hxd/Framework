using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 序列化格子的详情。字段来自模型刷新出来的名单，顺序和标签由模型决定。
    /// 单值和复合字段都会列出。焦点是虚格且有模板时，显示模板的值，编辑不会写回模板。
    /// 多选时值相同显示具体值，不同则画成横杠。嵌套字段只写被改的路径；数组按整条比较、整条写回。数组和 List 按可拖拽列表绘制。
    /// </summary>
    public class SerializedTableDetailView : TableDetailView, ITableDetailPropertySource
    {
        const float IndentStep = 15f;

        readonly ISerializedTableViewModel _model;
        readonly SerializedTableClipboard _clipboard;
        readonly List<string> _names = new List<string>(8);
        readonly List<GUIContent> _labels = new List<GUIContent>(8);
        readonly List<int> _selectedRows = new List<int>(8);
        readonly List<int> _selectedColumns = new List<int>(8);
        readonly List<int> _existingRows = new List<int>(8);
        readonly List<int> _existingColumns = new List<int>(8);
        readonly Dictionary<string, bool> _mixedCache = new Dictionary<string, bool>();

        TableContext _context;
        bool _sourceIsDefault;
        bool _focusExists;
        PropertySnapshot _defaultRestore;
        int _sourceRow = -1;
        int _sourceColumn = -1;
        int _focusRow = -1;
        int _focusColumn = -1;

        PropertySnapshot _pending;
        string _pendingPath;
        bool _pendingSkipSource;
        int _pendingSourceRow = -1;
        int _pendingSourceColumn = -1;

        float _originX;
        float _cursorY;
        float _blockTop;
        float _width;
        int _depth;
        bool _paint;
        bool _changed;
        string _changedPath;

        public SerializedTableDetailView(ISerializedTableViewModel model, SerializedTableClipboard clipboard)
        {
            _model = model;
            _clipboard = clipboard;
            Properties = this;
        }

        protected bool FocusExists
        {
            get { return _focusExists; }
        }

        protected int FocusRow
        {
            get { return _focusRow; }
        }

        protected int FocusColumn
        {
            get { return _focusColumn; }
        }

        public int Count
        {
            get { return _names.Count; }
        }

        public GUIContent GetLabel(int index)
        {
            if (index < 0 || index >= _labels.Count || _labels[index] == null)
                return GUIContent.none;
            return _labels[index];
        }

        public float GetHeight(int index, TableContext context)
        {
            string name;
            GUIContent label;
            if (!TryIndex(index, out name, out label))
                return 0f;

            BeginLayout(0f, 0f, 1f, false);
            LayoutNode(name, label, null, false);
            return Mathf.Max(0f, _cursorY - _blockTop);
        }

        public bool IsMixed(int index, TableContext context)
        {
            string name;
            GUIContent label;
            if (!TryIndex(index, out name, out label))
                return false;

            SerializedProperty property = Fresh(name);
            if (IsInlineVector(property))
                return false;
            return PathMixed(name);
        }

        public bool Draw(Rect rect, int index, bool mixed, TableContext context)
        {
            string name;
            GUIContent label;
            if (!TryIndex(index, out name, out label))
                return false;

            BeginLayout(rect.x, rect.y, rect.width, true);
            LayoutNode(name, label, null, mixed);
            if (!_changed)
                return false;
            return CapturePending(_changedPath);
        }

        /// <summary>展开的数组、复合字段里的子属性名也参与这一列的宽度，和顶层名字对齐。</summary>
        protected override float ExtraPropertyLabelWidth(TableContext context)
        {
            float widest = 0f;
            for (int i = 0; i < _names.Count; i++)
            {
                GUIContent label = i < _labels.Count ? _labels[i] : null;
                if (label == null)
                    label = new GUIContent(_names[i]);
                ConsiderVisibleLabelWidth(_names[i], label, ref widest);
            }

            return widest;
        }

        void ConsiderVisibleLabelWidth(string path, GUIContent label, ref float widest)
        {
            float width = MeasurePropertyLabel(label);
            if (width > widest)
                widest = width;

            SerializedProperty property = Fresh(path);
            if (property == null || IsInlineVector(property))
                return;

            if (IsArrayProperty(property))
            {
                if (!property.isExpanded)
                    return;

                int count = property.arraySize;
                for (int i = 0; i < count; i++)
                    ConsiderListElementLabelWidth(ElementPath(path, i), ref widest);
                return;
            }

            if (!IsFoldedObject(property) || !property.isExpanded)
                return;

            string[] names = DirectChildNames(property);
            try
            {
                for (int i = 0; i < names.Length; i++)
                {
                    string childPath = JoinPath(path, names[i]);
                    SerializedProperty child = Fresh(childPath);
                    GUIContent childLabel = child != null
                        ? new GUIContent(string.IsNullOrEmpty(child.displayName) ? child.name : child.displayName)
                        : new GUIContent(names[i]);
                    ConsiderVisibleLabelWidth(childPath, childLabel, ref widest);
                }
            }
            finally
            {
                TypePool.root.Return(names);
            }
        }

        void ConsiderListElementLabelWidth(string path, ref float widest)
        {
            SerializedProperty element = Fresh(path);
            if (element == null || SerializedArrayListGUI.IsSimpleValue(element) || !element.isExpanded)
                return;

            if (IsArrayProperty(element))
            {
                int count = element.arraySize;
                for (int i = 0; i < count; i++)
                    ConsiderListElementLabelWidth(ElementPath(path, i), ref widest);
                return;
            }

            if (!IsFoldedObject(element))
                return;

            string[] names = DirectChildNames(element);
            try
            {
                for (int i = 0; i < names.Length; i++)
                {
                    string childPath = JoinPath(path, names[i]);
                    SerializedProperty child = Fresh(childPath);
                    GUIContent childLabel = child != null
                        ? new GUIContent(string.IsNullOrEmpty(child.displayName) ? child.name : child.displayName)
                        : new GUIContent(names[i]);
                    ConsiderVisibleLabelWidth(childPath, childLabel, ref widest);
                }
            }
            finally
            {
                TypePool.root.Return(names);
            }
        }

        public void Apply(int index, int row, int column, TableContext context)
        {
            if (_pending == null || string.IsNullOrEmpty(_pendingPath) || _model == null)
                return;
            if (_pendingSkipSource && row == _pendingSourceRow && column == _pendingSourceColumn)
                return;
            if (!_model.HasCell(row, column))
                return;

            SerializedProperty cell = _model.GetCell(row, column);
            SerializedProperty target = SerializedTableClipboard.FindRelative(cell, _pendingPath);
            if (target != null && _pending.CanApplyTo(target))
                _pending.ApplyTo(target);
            _mixedCache.Remove(_pendingPath);
        }

        protected override void PrepareDetail(TableContext context)
        {
            _context = context;
            _mixedCache.Clear();
            _sourceIsDefault = false;
            _defaultRestore = null;
            _focusExists = false;
            _focusRow = -1;
            _focusColumn = -1;
            _sourceRow = -1;
            _sourceColumn = -1;
            _selectedRows.Clear();
            _selectedColumns.Clear();
            _existingRows.Clear();
            _existingColumns.Clear();
            RebuildProperties();

            TableSelection selection = context != null ? context.Selection : null;
            int row = selection != null ? selection.FocusRow : -1;
            int column = selection != null ? selection.FocusColumn : -1;
            if (_model == null || selection == null || row < 0 || column < 0)
                return;

            _focusRow = row;
            _focusColumn = column;
            CollectSelection(selection);
            _focusExists = _model.HasCell(row, column);
            if (!_focusExists)
            {
                SerializedProperty defaults = _model.GetTemplate();
                if (defaults == null)
                    return;

                _sourceIsDefault = true;
                _sourceRow = row;
                _sourceColumn = column;
                _defaultRestore = PropertySnapshot.Capture(defaults);
                return;
            }

            if (selection.IsCellSelected(row, column))
            {
                _sourceRow = row;
                _sourceColumn = column;
            }
            else if (_existingRows.Count > 0)
            {
                _sourceRow = _existingRows[0];
                _sourceColumn = _existingColumns[0];
            }
            else
            {
                _sourceRow = row;
                _sourceColumn = column;
            }
        }

        protected override void DrawBeforeProperties(TableContext context)
        {
            if (_focusExists || _model == null || _model.GetTemplate() != null)
                return;
            EditorGUILayout.HelpBox("这一格还没有数据。", MessageType.Info);
        }

        void RebuildProperties()
        {
            _names.Clear();
            _labels.Clear();
            if (_model == null)
                return;

            IList<TableField> fields = _model.Fields;
            for (int i = 0; i < fields.Count; i++)
            {
                TableField field = fields[i];
                _names.Add(field.Name);
                _labels.Add(field.Label ?? new GUIContent(field.Name));
            }
        }

        bool TryIndex(int index, out string name, out GUIContent label)
        {
            if (index < 0 || index >= _names.Count)
            {
                name = null;
                label = GUIContent.none;
                return false;
            }

            name = _names[index];
            label = _labels[index] ?? new GUIContent(name);
            return !string.IsNullOrEmpty(name);
        }

        void CollectSelection(TableSelection selection)
        {
            if (selection.HasUnboundedMarks)
            {
                selection.CollectExistingSelected(_model, _existingRows, _existingColumns, TableSelection.BulkEditLimit);
                for (int i = 0; i < _existingRows.Count; i++)
                {
                    _selectedRows.Add(_existingRows[i]);
                    _selectedColumns.Add(_existingColumns[i]);
                }
                return;
            }

            selection.CollectFiniteSelected(_selectedRows, _selectedColumns);
            for (int i = 0; i < _selectedRows.Count; i++)
            {
                if (!_model.HasCell(_selectedRows[i], _selectedColumns[i]))
                    continue;
                _existingRows.Add(_selectedRows[i]);
                _existingColumns.Add(_selectedColumns[i]);
            }
        }

        void BeginLayout(float x, float y, float width, bool paint)
        {
            _originX = x;
            _cursorY = y;
            _blockTop = y;
            _width = width > 1f ? width : 1f;
            _depth = 0;
            _paint = paint;
            _changed = false;
            _changedPath = null;
        }

        Rect Take(float height)
        {
            float x = _originX + _depth * IndentStep;
            float width = _width - _depth * IndentStep;
            if (width < 1f)
                width = 1f;
            if (height < 1f)
                height = EditorGUIUtility.singleLineHeight;
            Rect rect = new Rect(x, _cursorY, width, height);
            _cursorY += height + EditorGUIUtility.standardVerticalSpacing;
            return rect;
        }

        /// <summary>
        /// commitRoot 非空表示当前画在某个数组里面，任何修改都写回那一个数组。
        /// forceMixed 为真时，这一支全部画成横杠，不再逐个子字段比较。
        /// </summary>
        void LayoutNode(string path, GUIContent label, string commitRoot, bool forceMixed)
        {
            SerializedProperty property = Fresh(path);
            if (property == null)
                return;

            if (IsArrayProperty(property))
            {
                LayoutArray(path, label, commitRoot, forceMixed);
                return;
            }

            if (IsInlineVector(property))
            {
                LayoutInlineVector(path, label, commitRoot, forceMixed);
                return;
            }

            if (IsFoldedObject(property))
            {
                LayoutFolded(path, label, commitRoot, forceMixed);
                return;
            }

            LayoutLeaf(path, label, commitRoot, forceMixed);
        }

        void LayoutArray(string path, GUIContent label, string commitRoot, bool forceMixed)
        {
            SerializedProperty property = Fresh(path);
            if (property == null)
                return;

            bool mixed = forceMixed || (commitRoot == null && PathMixed(path));
            string writePath = commitRoot ?? path;
            bool sizeChanged;
            bool wasExpanded = LayoutArrayHeader(property, label, mixed, out sizeChanged);
            if (sizeChanged)
            {
                NoteChange(writePath);
                property = Fresh(path);
            }

            if (!wasExpanded)
                return;

            _depth++;
            try
            {
                property = Fresh(path);
                float listHeight = MeasureArrayList(property, path, writePath, mixed);
                Rect listRect = Take(listHeight);
                if (!_paint || property == null)
                    return;

                HandlePropertyContext(listRect, property, _sourceRow, _sourceColumn);
                bool changed = SerializedArrayListGUI.Draw(
                    listRect,
                    property,
                    (rect, index) => DrawListElement(path, writePath, mixed, rect, index),
                    (array, index) => MeasureListElement(path, writePath, mixed, array, index));
                if (changed)
                    NoteChange(writePath);
            }
            finally
            {
                _depth--;
            }
        }

        float MeasureArrayList(SerializedProperty property, string path, string writePath, bool mixed)
        {
            if (property == null)
                return 0f;
            return SerializedArrayListGUI.GetHeight(property, (array, index) => MeasureListElement(path, writePath, mixed, array, index));
        }

        float MeasureListElement(string arrayPath, string writePath, bool mixed, SerializedProperty array, int index)
        {
            if (array == null || index < 0 || index >= array.arraySize)
                return SerializedArrayListGUI.ElementHeight(EditorGUIUtility.singleLineHeight);

            string elementPath = ElementPath(arrayPath, index);
            SerializedProperty element = Fresh(elementPath);
            return SerializedArrayListGUI.ElementHeight(MeasureNode(elementPath, SerializedArrayListGUI.ElementLabel(element), writePath, mixed));
        }

        void DrawListElement(string arrayPath, string writePath, bool mixed, Rect rect, int index)
        {
            SerializedProperty array = Fresh(arrayPath);
            if (array == null || index < 0 || index >= array.arraySize)
                return;

            string elementPath = ElementPath(arrayPath, index);
            SerializedProperty element = Fresh(elementPath);
            Rect content = SerializedArrayListGUI.ElementContentRect(rect);
            LayoutNodeInRect(content, elementPath, SerializedArrayListGUI.ElementLabel(element), writePath, mixed);
        }

        float MeasureNode(string path, GUIContent label, string commitRoot, bool forceMixed)
        {
            float originX = _originX;
            float cursorY = _cursorY;
            float blockTop = _blockTop;
            float width = _width;
            int depth = _depth;
            bool paint = _paint;
            try
            {
                BeginLayout(0f, 0f, Mathf.Max(1f, _width), false);
                LayoutNode(path, label, commitRoot, forceMixed);
                float height = _cursorY - _blockTop;
                if (height > EditorGUIUtility.standardVerticalSpacing)
                    height -= EditorGUIUtility.standardVerticalSpacing;
                return Mathf.Max(EditorGUIUtility.singleLineHeight, height);
            }
            finally
            {
                _originX = originX;
                _cursorY = cursorY;
                _blockTop = blockTop;
                _width = width;
                _depth = depth;
                _paint = paint;
            }
        }

        void LayoutNodeInRect(Rect rect, string path, GUIContent label, string commitRoot, bool forceMixed)
        {
            float originX = _originX;
            float cursorY = _cursorY;
            float blockTop = _blockTop;
            float width = _width;
            int depth = _depth;
            bool paint = _paint;
            try
            {
                BeginLayout(rect.x, rect.y, rect.width, true);
                LayoutNode(path, label, commitRoot, forceMixed);
            }
            finally
            {
                _originX = originX;
                _cursorY = cursorY;
                _blockTop = blockTop;
                _width = width;
                _depth = depth;
                _paint = paint;
            }
        }

        void LayoutFolded(string path, GUIContent label, string commitRoot, bool forceMixed)
        {
            SerializedProperty property = Fresh(path);
            if (property == null)
                return;

            bool mixed = forceMixed || (commitRoot == null && PathMixed(path));
            bool wasExpanded = property.isExpanded;
            LayoutFoldout(property, label, mixed);
            if (!wasExpanded)
                return;

            _depth++;
            try
            {
                LayoutChildren(path, commitRoot, commitRoot != null && mixed);
            }
            finally
            {
                _depth--;
            }
        }

        void LayoutChildren(string path, string commitRoot, bool forceMixed)
        {
            SerializedProperty property = Fresh(path);
            if (property == null)
                return;

            string[] names = DirectChildNames(property);
            try
            {
                for (int i = 0; i < names.Length; i++)
                {
                    string childPath = JoinPath(path, names[i]);
                    SerializedProperty child = Fresh(childPath);
                    GUIContent childLabel = child != null
                        ? new GUIContent(string.IsNullOrEmpty(child.displayName) ? child.name : child.displayName)
                        : new GUIContent(names[i]);
                    LayoutNode(childPath, childLabel, commitRoot, forceMixed);
                }
            }
            finally
            {
                TypePool.root.Return(names);
            }
        }

        void LayoutInlineVector(string path, GUIContent label, string commitRoot, bool forceMixed)
        {
            SerializedProperty property = Fresh(path);
            if (property == null)
                return;

            string[] names = DirectChildNames(property);
            try
            {
                if (names.Length == 0)
                {
                    LayoutLeaf(path, label, commitRoot, forceMixed);
                    return;
                }

                float line = EditorGUIUtility.singleLineHeight;
                bool header = !EditorGUIUtility.wideMode && label != null && !string.IsNullOrEmpty(label.text);
                float height = header ? line * 2f + EditorGUIUtility.standardVerticalSpacing : line;
                Rect row = Take(height);
                if (!_paint)
                    return;

                Rect fieldRect;
                if (header)
                {
                    Rect headerRect = new Rect(row.x, row.y, row.width, line);
                    HandlePropertyContext(headerRect, property, _sourceRow, _sourceColumn);
                    EditorGUI.LabelField(headerRect, label);
                    fieldRect = new Rect(row.x, row.y + line + EditorGUIUtility.standardVerticalSpacing, row.width, line);
                }
                else
                {
                    int indent = EditorGUI.indentLevel;
                    EditorGUI.indentLevel = 0;
                    fieldRect = EditorGUI.PrefixLabel(row, label);
                    EditorGUI.indentLevel = indent;
                    Rect labelRect = row;
                    labelRect.xMax = Mathf.Min(row.xMax, fieldRect.x);
                    if (labelRect.width > 1f)
                        HandlePropertyContext(labelRect, property, _sourceRow, _sourceColumn);
                }

                int count = names.Length;
                float spacing = 4f;
                if (fieldRect.width < 1f)
                    fieldRect.width = 1f;
                float slotWidth = count > 0 ? (fieldRect.width - spacing * (count - 1)) / count : fieldRect.width;
                if (slotWidth < 1f)
                    slotWidth = 1f;
                float labelWidth = EditorGUIUtility.labelWidth;
                int savedIndent = EditorGUI.indentLevel;
                EditorGUI.indentLevel = 0;
                try
                {
                    for (int i = 0; i < count; i++)
                    {
                        string childPath = JoinPath(path, names[i]);
                        SerializedProperty child = Fresh(childPath);
                        if (child == null)
                            continue;

                        Rect slot = new Rect(fieldRect.x + i * (slotWidth + spacing), fieldRect.y, slotWidth, line);
                        GUIContent childLabel = new GUIContent(string.IsNullOrEmpty(child.displayName) ? child.name : child.displayName);
                        HandlePropertyContext(slot, child, _sourceRow, _sourceColumn);
                        bool mixed = forceMixed || (commitRoot == null && PathMixed(childPath));
                        EditorGUIUtility.labelWidth = Mathf.Clamp(EditorStyles.label.CalcSize(childLabel).x, 12f, Mathf.Max(12f, slot.width * 0.5f));
                        EditorGUI.showMixedValue = mixed;
                        bool changed;
                        try
                        {
                            changed = DrawLeafControl(slot, child, childLabel);
                        }
                        finally
                        {
                            EditorGUI.showMixedValue = false;
                        }

                        if (changed)
                            NoteChange(commitRoot ?? childPath);
                    }
                }
                finally
                {
                    EditorGUI.showMixedValue = false;
                    EditorGUIUtility.labelWidth = labelWidth;
                    EditorGUI.indentLevel = savedIndent;
                }
            }
            finally
            {
                TypePool.root.Return(names);
            }
        }

        void LayoutLeaf(string path, GUIContent label, string commitRoot, bool forceMixed)
        {
            SerializedProperty property = Fresh(path);
            if (property == null)
                return;

            float height = LeafHeight(property, label);
            Rect rect = Take(height);
            if (!_paint)
                return;

            bool mixed = forceMixed || (commitRoot == null && PathMixed(path));
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            try
            {
                HandlePropertyContext(rect, property, _sourceRow, _sourceColumn);
                EditorGUI.showMixedValue = mixed;
                bool changed;
                try
                {
                    changed = DrawLeafControl(rect, property, label);
                }
                finally
                {
                    EditorGUI.showMixedValue = false;
                }

                if (changed)
                    NoteChange(commitRoot ?? path);
            }
            finally
            {
                EditorGUI.indentLevel = indent;
            }
        }

        bool LayoutArrayHeader(SerializedProperty property, GUIContent label, bool mixed, out bool sizeChanged)
        {
            sizeChanged = false;
            Rect row = Take(EditorGUIUtility.singleLineHeight);
            if (!_paint || property == null)
                return property != null && property.isExpanded;

            HandlePropertyContext(row, property, _sourceRow, _sourceColumn);
            return SerializedArrayListGUI.DrawHeader(row, property, label, mixed, out sizeChanged);
        }

        bool LayoutFoldout(SerializedProperty property, GUIContent label, bool mixed)
        {
            Rect row = Take(EditorGUIUtility.singleLineHeight);
            if (!_paint || property == null)
                return property != null && property.isExpanded;

            bool expanded = property.isExpanded;
            Rect fold = row;
            if (!expanded && mixed)
                fold.width = Mathf.Min(fold.width, EditorGUIUtility.labelWidth);
            HandlePropertyContext(fold.width < row.width ? fold : row, property, _sourceRow, _sourceColumn);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            bool previous = GUI.changed;
            expanded = EditorGUI.Foldout(fold, expanded, label, true);
            GUI.changed = previous;
            EditorGUI.indentLevel = indent;
            property.isExpanded = expanded;
            if (!expanded && mixed)
            {
                Rect dash = row;
                dash.xMin = Mathf.Min(row.xMax, row.x + EditorGUIUtility.labelWidth);
                if (dash.width > 8f)
                    DrawMixedDash(dash);
            }

            return expanded;
        }

        void NoteChange(string path)
        {
            if (_changed || string.IsNullOrEmpty(path))
                return;
            _changed = true;
            _changedPath = path;
        }

        bool CapturePending(string path)
        {
            if (string.IsNullOrEmpty(path))
                return false;

            SerializedProperty source = Fresh(path);
            if (source == null)
            {
                if (_sourceIsDefault)
                    RestoreDefaultItem();
                return false;
            }

            _pending = PropertySnapshot.Capture(source);
            _pendingPath = path;
            _pendingSkipSource = !_sourceIsDefault;
            _pendingSourceRow = _sourceRow;
            _pendingSourceColumn = _sourceColumn;
            if (_sourceIsDefault)
            {
                RestoreDefaultItem();
                TableSerializedLookupCache.NotifyAssetWritten();
                SerializedObject serializedObject = _context != null && _context.Session != null
                    ? _context.Session.SerializedObject
                    : null;
                if (serializedObject != null)
                {
                    serializedObject.Update();
                    TableSerializedLookupCache.Begin(serializedObject);
                }
            }

            return _pending != null;
        }

        void RestoreDefaultItem()
        {
            if (_defaultRestore == null || _model == null)
                return;

            SerializedProperty defaults = _model.GetTemplate();
            if (defaults != null && _defaultRestore.CanApplyTo(defaults))
                _defaultRestore.ApplyTo(defaults);
        }

        bool PathMixed(string relativePath)
        {
            int comparable = _existingRows.Count + (_sourceIsDefault ? 1 : 0);
            if (comparable <= 1 || string.IsNullOrEmpty(relativePath))
                return false;

            bool cached;
            if (_mixedCache.TryGetValue(relativePath, out cached))
                return cached;

            SerializedProperty source = Fresh(relativePath);
            bool mixed = source == null;
            if (!mixed)
            {
                PropertySnapshot snapshot = PropertySnapshot.Capture(source);
                for (int i = 0; i < _existingRows.Count; i++)
                {
                    if (_existingRows[i] == _sourceRow && _existingColumns[i] == _sourceColumn)
                        continue;

                    SerializedProperty otherCell = _model.GetCell(_existingRows[i], _existingColumns[i]);
                    SerializedProperty other = SerializedTableClipboard.FindRelative(otherCell, relativePath);
                    if (other == null || !SameSnapshot(snapshot, PropertySnapshot.Capture(other)))
                    {
                        mixed = true;
                        break;
                    }
                }
            }

            _mixedCache[relativePath] = mixed;
            return mixed;
        }

        SerializedProperty Fresh(string relativePath)
        {
            if (_model == null)
                return null;

            SerializedProperty root = _sourceIsDefault
                ? _model.GetTemplate()
                : _model.GetCell(_sourceRow, _sourceColumn);
            if (root == null || string.IsNullOrEmpty(relativePath))
                return root;
            return SerializedTableClipboard.FindRelative(root, relativePath);
        }

        void HandlePropertyContext(Rect rect, SerializedProperty property, int row, int column)
        {
            UnityEngine.Event current = UnityEngine.Event.current;
            if (property == null || current == null || !rect.Contains(current.mousePosition))
                return;

            if (_sourceIsDefault || _model == null || !_model.HasCell(row, column))
            {
                if (current.type == UnityEngine.EventType.MouseDown && current.button == 1)
                    current.Use();
                else if (current.type == UnityEngine.EventType.ContextClick)
                    current.Use();
                return;
            }

            if (_clipboard == null)
                return;

            if (current.type == UnityEngine.EventType.MouseDown && current.button == 0)
            {
                SerializedProperty cell = _model.GetCell(row, column);
                _clipboard.RememberDetailEdited(cell, property);
                return;
            }

            if (current.type == UnityEngine.EventType.MouseDown && current.button == 1)
            {
                current.Use();
                return;
            }

            if (current.type != UnityEngine.EventType.ContextClick)
                return;

            SerializedProperty owner = _model.GetCell(row, column);
            _clipboard.RememberDetailEdited(owner, property);
            GenericMenu menu = new GenericMenu();
            TableEditSession session = _context != null ? _context.Session : null;
            _clipboard.AddPropertyMenuItems(menu, property, row, column, session);
            current.Use();
            menu.ShowAsContext();
        }

        static void DrawMixedDash(Rect rect)
        {
            EditorGUI.showMixedValue = true;
            bool enabled = GUI.enabled;
            GUI.enabled = false;
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            try
            {
                EditorGUI.BeginChangeCheck();
                EditorGUI.TextField(rect, GUIContent.none, string.Empty);
                EditorGUI.EndChangeCheck();
            }
            finally
            {
                EditorGUI.indentLevel = indent;
                GUI.enabled = enabled;
                EditorGUI.showMixedValue = false;
            }
        }

        /// <summary>
        /// 不用 PropertyField 画这些叶子。PropertyField 开头会把 showMixedValue 改成多对象差异，单资产上永远是 false，横杠就画不出来。
        /// </summary>
        static bool DrawLeafControl(Rect rect, SerializedProperty property, GUIContent label)
        {
            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer:
                    return DrawInteger(rect, property, label);
                case SerializedPropertyType.Boolean:
                    return AssignBool(rect, property, label);
                case SerializedPropertyType.Float:
                    return DrawFloat(rect, property, label);
                case SerializedPropertyType.String:
                    return AssignString(rect, property, label);
                case SerializedPropertyType.Color:
                    return AssignColor(rect, property, label);
                case SerializedPropertyType.ObjectReference:
                    return AssignObject(rect, property, label);
                case SerializedPropertyType.Enum:
                    return AssignEnum(rect, property, label);
                case SerializedPropertyType.LayerMask:
                    return AssignInt(rect, property, label);
                case SerializedPropertyType.Character:
                    return AssignCharacter(rect, property, label);
                case SerializedPropertyType.AnimationCurve:
                    return AssignCurve(rect, property, label);
                case SerializedPropertyType.Gradient:
                    return AssignGradient(rect, property, label);
                case SerializedPropertyType.Hash128:
                    return AssignHash(rect, property, label);
                default:
                    EditorGUI.BeginChangeCheck();
                    EditorGUI.PropertyField(rect, property, label, true);
                    return EditorGUI.EndChangeCheck();
            }
        }

        static float LeafHeight(SerializedProperty property, GUIContent label)
        {
            switch (property.propertyType)
            {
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
                case SerializedPropertyType.Gradient:
                case SerializedPropertyType.Hash128:
                    return EditorGUIUtility.singleLineHeight;
                default:
                    return Mathf.Max(EditorGUIUtility.singleLineHeight, EditorGUI.GetPropertyHeight(property, label, true));
            }
        }

        static bool DrawInteger(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            switch (property.numericType)
            {
                case SerializedPropertyNumericType.Int64:
                {
                    long value = EditorGUI.LongField(rect, label, property.longValue);
                    if (!EditorGUI.EndChangeCheck())
                        return false;
                    property.longValue = value;
                    return true;
                }
                case SerializedPropertyNumericType.UInt64:
                {
                    string text = EditorGUI.TextField(rect, label, property.ulongValue.ToString());
                    if (!EditorGUI.EndChangeCheck())
                        return false;
                    ulong value;
                    if (!ulong.TryParse(text, out value))
                        return false;
                    property.ulongValue = value;
                    return true;
                }
                case SerializedPropertyNumericType.UInt32:
                case SerializedPropertyNumericType.UInt16:
                case SerializedPropertyNumericType.UInt8:
                {
                    long current = property.numericType == SerializedPropertyNumericType.UInt32
                        ? property.uintValue
                        : property.intValue;
                    long value = EditorGUI.LongField(rect, label, current);
                    if (!EditorGUI.EndChangeCheck())
                        return false;
                    if (value < 0)
                        value = 0;
                    if (property.numericType == SerializedPropertyNumericType.UInt32)
                    {
                        if (value > uint.MaxValue)
                            value = uint.MaxValue;
                        property.uintValue = (uint)value;
                    }
                    else if (property.numericType == SerializedPropertyNumericType.UInt16)
                    {
                        if (value > ushort.MaxValue)
                            value = ushort.MaxValue;
                        property.intValue = (int)value;
                    }
                    else
                    {
                        if (value > byte.MaxValue)
                            value = byte.MaxValue;
                        property.intValue = (int)value;
                    }
                    return true;
                }
                default:
                {
                    int value = EditorGUI.IntField(rect, label, property.intValue);
                    if (!EditorGUI.EndChangeCheck())
                        return false;
                    property.intValue = value;
                    return true;
                }
            }
        }

        static bool DrawFloat(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            if (property.numericType == SerializedPropertyNumericType.Double)
            {
                double value = EditorGUI.DoubleField(rect, label, property.doubleValue);
                if (!EditorGUI.EndChangeCheck())
                    return false;
                property.doubleValue = value;
                return true;
            }

            float valueFloat = EditorGUI.FloatField(rect, label, property.floatValue);
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.floatValue = valueFloat;
            return true;
        }

        static bool AssignBool(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            bool value = EditorGUI.Toggle(rect, label, property.boolValue);
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.boolValue = value;
            return true;
        }

        static bool AssignString(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            string value = EditorGUI.TextField(rect, label, property.stringValue ?? string.Empty);
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.stringValue = value ?? string.Empty;
            return true;
        }

        static bool AssignColor(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            Color value = EditorGUI.ColorField(rect, label, property.colorValue);
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.colorValue = value;
            return true;
        }

        static bool AssignObject(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            UnityEngine.Object value = EditorGUI.ObjectField(
                rect,
                label,
                property.objectReferenceValue,
                FindObjectType(property),
                AllowSceneObjects(property));
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.objectReferenceValue = value;
            return true;
        }

        static bool AssignEnum(Rect rect, SerializedProperty property, GUIContent label)
        {
            string[] names = property.enumDisplayNames;
            if (names == null || names.Length == 0)
                return false;

            GUIContent[] options = new GUIContent[names.Length];
            for (int i = 0; i < names.Length; i++)
                options[i] = new GUIContent(names[i]);

            EditorGUI.BeginChangeCheck();
            int index = EditorGUI.Popup(rect, label, property.enumValueIndex, options);
            if (!EditorGUI.EndChangeCheck())
                return false;
            if (index < 0 || index >= names.Length)
                return false;
            property.enumValueIndex = index;
            return true;
        }

        static bool AssignInt(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            int value = EditorGUI.IntField(rect, label, property.intValue);
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.intValue = value;
            return true;
        }

        static bool AssignCharacter(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            string value = EditorGUI.TextField(rect, label, ((char)property.intValue).ToString());
            if (!EditorGUI.EndChangeCheck())
                return false;
            if (string.IsNullOrEmpty(value))
                return false;
            property.intValue = value[0];
            return true;
        }

        static bool AssignCurve(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            AnimationCurve value = EditorGUI.CurveField(rect, label, property.animationCurveValue);
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.animationCurveValue = value;
            return true;
        }

        static bool AssignGradient(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            Gradient value = EditorGUI.GradientField(rect, label, property.gradientValue);
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.gradientValue = value;
            return true;
        }

        static bool AssignHash(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            string value = EditorGUI.TextField(rect, label, property.hash128Value.ToString());
            if (!EditorGUI.EndChangeCheck())
                return false;
            try
            {
                property.hash128Value = Hash128.Parse(value);
            }
            catch (ArgumentException)
            {
                return false;
            }

            return true;
        }

        static bool IsArrayProperty(SerializedProperty property)
        {
            return property != null && property.propertyType != SerializedPropertyType.String && property.isArray;
        }

        static bool IsInlineVector(SerializedProperty property)
        {
            if (property == null || !property.hasVisibleChildren)
                return false;

            switch (property.propertyType)
            {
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

        static bool IsFoldedObject(SerializedProperty property)
        {
            if (property == null || !property.hasVisibleChildren || IsArrayProperty(property))
                return false;

            switch (property.propertyType)
            {
                case SerializedPropertyType.Generic:
                case SerializedPropertyType.Rect:
                case SerializedPropertyType.RectInt:
                case SerializedPropertyType.Bounds:
                case SerializedPropertyType.BoundsInt:
                    return true;
                default:
                    return false;
            }
        }

        static string[] DirectChildNames(SerializedProperty property)
        {
            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(property, true);
            try
            {
                string[] names = TypePool.root.GetArray<string>(children.Count);
                for (int i = 0; i < children.Count; i++)
                    names[i] = children[i].name;
                return names;
            }
            finally
            {
                TypePool.root.Return(children);
            }
        }

        static string JoinPath(string parent, string child)
        {
            if (string.IsNullOrEmpty(parent))
                return child;
            return parent + "." + child;
        }

        static string ElementPath(string arrayPath, int index)
        {
            return arrayPath + ".Array.data[" + index + "]";
        }

        static bool SameSnapshot(PropertySnapshot left, PropertySnapshot right)
        {
            if (left == null || right == null)
                return left == right;
            if (left.isArray != right.isArray || left.propertyType != right.propertyType || left.typeName != right.typeName || left.usesChildren != right.usesChildren)
                return false;
            if (left.isArray && left.arraySize != right.arraySize)
                return false;
            if (left.isArray || left.usesChildren)
                return SameChildren(left.children, right.children);
            return ValueEquals(left.value, right.value);
        }

        static bool SameChildren(List<PropertySnapshot> left, List<PropertySnapshot> right)
        {
            int leftCount = left != null ? left.Count : 0;
            int rightCount = right != null ? right.Count : 0;
            if (leftCount != rightCount)
                return false;
            for (int i = 0; i < leftCount; i++)
            {
                if (left[i].childName != right[i].childName)
                    return false;
                if (!SameSnapshot(left[i], right[i]))
                    return false;
            }

            return true;
        }

        static bool ValueEquals(object left, object right)
        {
            if (IsUnset(left) && IsUnset(right))
                return true;
            if (IsUnset(left) || IsUnset(right))
                return false;

            AnimationCurve curve = left as AnimationCurve;
            if (curve != null || right is AnimationCurve)
                return CurveEquals(curve, right as AnimationCurve);

            Gradient gradient = left as Gradient;
            if (gradient != null || right is Gradient)
                return GradientEquals(gradient, right as Gradient);

            return left.Equals(right);
        }

        static bool IsUnset(object value)
        {
            if (value == null)
                return true;
            if (!(value is UnityEngine.Object))
                return false;
            return (UnityEngine.Object)value == null;
        }

        static bool CurveEquals(AnimationCurve left, AnimationCurve right)
        {
            if (left == null || right == null)
                return left == null && right == null;
            if (left.preWrapMode != right.preWrapMode || left.postWrapMode != right.postWrapMode || left.length != right.length)
                return false;

            Keyframe[] leftKeys = left.keys;
            Keyframe[] rightKeys = right.keys;
            for (int i = 0; i < leftKeys.Length; i++)
            {
                if (leftKeys[i].time != rightKeys[i].time || leftKeys[i].value != rightKeys[i].value)
                    return false;
                if (leftKeys[i].inTangent != rightKeys[i].inTangent || leftKeys[i].outTangent != rightKeys[i].outTangent)
                    return false;
                if (leftKeys[i].inWeight != rightKeys[i].inWeight || leftKeys[i].outWeight != rightKeys[i].outWeight)
                    return false;
                if (leftKeys[i].weightedMode != rightKeys[i].weightedMode)
                    return false;
            }

            return true;
        }

        static bool GradientEquals(Gradient left, Gradient right)
        {
            if (left == null || right == null)
                return left == null && right == null;
            if (left.mode != right.mode)
                return false;

            GradientColorKey[] leftColors = left.colorKeys;
            GradientColorKey[] rightColors = right.colorKeys;
            if (leftColors.Length != rightColors.Length)
                return false;
            for (int i = 0; i < leftColors.Length; i++)
            {
                if (leftColors[i].time != rightColors[i].time || !leftColors[i].color.Equals(rightColors[i].color))
                    return false;
            }

            GradientAlphaKey[] leftAlpha = left.alphaKeys;
            GradientAlphaKey[] rightAlpha = right.alphaKeys;
            if (leftAlpha.Length != rightAlpha.Length)
                return false;
            for (int i = 0; i < leftAlpha.Length; i++)
            {
                if (leftAlpha[i].time != rightAlpha[i].time || leftAlpha[i].alpha != rightAlpha[i].alpha)
                    return false;
            }

            return true;
        }

        static readonly Dictionary<string, Type> ObjectTypes = new Dictionary<string, Type>();

        static Type FindObjectType(SerializedProperty property)
        {
            string name = UnwrapPPtr(property != null ? property.type : null);
            if (string.IsNullOrEmpty(name))
                return typeof(UnityEngine.Object);

            Type cached;
            if (ObjectTypes.TryGetValue(name, out cached))
                return cached;

            Type resolved = ResolveObjectType(name);
            if (resolved == null)
                resolved = typeof(UnityEngine.Object);
            ObjectTypes[name] = resolved;
            return resolved;
        }

        static string UnwrapPPtr(string propertyType)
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

        static Type ResolveObjectType(string name)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type direct = assemblies[i].GetType(name);
                if (direct != null && typeof(UnityEngine.Object).IsAssignableFrom(direct))
                    return direct;
            }

            for (int i = 0; i < assemblies.Length; i++)
            {
                Type[] types = SafeTypes(assemblies[i]);
                for (int t = 0; t < types.Length; t++)
                {
                    Type type = types[t];
                    if (type == null || !typeof(UnityEngine.Object).IsAssignableFrom(type))
                        continue;
                    if (type.FullName == name || type.Name == name)
                        return type;
                }
            }

            return null;
        }

        static Type[] SafeTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                return exception.Types ?? new Type[0];
            }
            catch (Exception)
            {
                return new Type[0];
            }
        }

        static bool AllowSceneObjects(SerializedProperty property)
        {
            UnityEngine.Object target = property != null && property.serializedObject != null
                ? property.serializedObject.targetObject
                : null;
            return target != null && !EditorUtility.IsPersistent(target);
        }
    }
}
