using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>按格子的序列化字段绘制。叶子画自身，复合格子画其中的单值字段。属性名按最长的一条对齐，列宽不超过单元格一半。TextArea、Multiline、Range 按字段真实高度和表格左右标签绘制。内容超出行高时在格内滚动。右键可以复制、粘贴整格，虚格也可以粘贴；多选时粘贴写到全部选中格。点中字段时还可以复制、粘贴该属性。</summary>
    public sealed class TableAssetCellView : TableCellView
    {
        const float ReadPadLeft = 6f;
        const float ReadPadRight = 4f;
        const float ContentPadTop = 4f;
        const float ContentPadBottom = 4f;
        const float FieldGap = 2f;
        const float EditPad = 4f;
        const float FallbackScrollBarWidth = 15f;
        const float WheelScale = 20f;
        const float PrefixPadding = 2f;

        readonly ITableModel _table;
        readonly ISerializedCellSource _model;
        readonly SerializedTableClipboard _clipboard;
        readonly List<FieldSlot> _fields = new List<FieldSlot>(4);
        readonly Dictionary<long, float> _scrollY = new Dictionary<long, float>();
        readonly Dictionary<long, ReadSnapshot> _readCache = new Dictionary<long, ReadSnapshot>();
        readonly Dictionary<int, GUIContent[]> _rowNameCache = new Dictionary<int, GUIContent[]>();
        readonly Dictionary<int, GUIContent[]> _columnNameCache = new Dictionary<int, GUIContent[]>();
        readonly Dictionary<int, float[]> _rowHeightCache = new Dictionary<int, float[]>();
        readonly Dictionary<long, CachedHeight> _contentHeightCache = new Dictionary<long, CachedHeight>();
        readonly List<float> _measureHeights = new List<float>(8);
        static GUIStyle _clipStyle;
        static GUIStyle _wrapStyle;
        int _layoutGeneration = -1;
        int _readGeneration = -1;
        int _nameCacheGeneration = -1;
        int _heightCacheGeneration = -1;
        int _preparedRow = -1;
        int _preparedColumn = -1;
        int _preparedField = -1;
        int _preparedGeneration = -1;
        int _maxHeightGeneration = -1;
        float _maxContentHeight;
        float _maxHeightFieldWidth;
        float _layoutFieldWidth;
        bool _maxHeightShowNames;
        bool _layoutShowNames;
        bool _readShowNames;
        bool _maxHeightExpand;
        bool _layoutExpand;

        public TableAssetCellView(ITableModel model, SerializedTableClipboard clipboard)
        {
            _table = model;
            _model = model as ISerializedCellSource;
            _clipboard = clipboard;
            _layoutFieldWidth = Mathf.Max(40f, TableMetrics.CodeColumnWidth - EditPad * 2f);
        }

        struct FieldSlot
        {
            public Rect Rect;
            public SerializedProperty Property;
            public GUIContent Label;
        }

        struct ReadLine
        {
            public string Name;
            public string Value;
            public float Height;
            public bool Wrap;
        }

        sealed class ReadSnapshot
        {
            public bool Composite;
            public float LabelWidth;
            public float ViewWidth;
            public float ContentHeight;
            public ReadLine[] Lines;
        }

        struct CachedHeight
        {
            public float RectWidth;
            public float Height;
        }

        public override bool DeclaresContentRowHeight
        {
            get { return true; }
        }

        public override bool ContentRowHeightAsFloor
        {
            get { return true; }
        }

        public override float PreferredRowHeight
        {
            get { return TableMetrics.ClampRowHeight(MaxContentHeight()); }
        }

        public override bool ProvidesRowFieldNames
        {
            get { return true; }
        }

        public override void CopyRowFieldNames(int row, List<GUIContent> names)
        {
            if (names == null)
                return;

            EnsureNameCache();
            GUIContent[] cached;
            if (_rowNameCache.TryGetValue(row, out cached))
            {
                CopyNames(cached, names);
                return;
            }

            CopyCellFieldNames(FindSampleCell(row), names);
            _rowNameCache[row] = names.ToArray();
        }

        public override void CopyViewColumnFieldNames(int viewColumn, List<GUIContent> names)
        {
            if (names == null)
                return;

            EnsureNameCache();
            GUIContent[] cached;
            if (_columnNameCache.TryGetValue(viewColumn, out cached))
            {
                CopyNames(cached, names);
                return;
            }

            CopyCellFieldNames(FindSampleCellInColumn(viewColumn), names);
            _columnNameCache[viewColumn] = names.ToArray();
        }

        void CopyCellFieldNames(SerializedProperty cell, List<GUIContent> names)
        {
            if (names == null)
                return;
            names.Clear();
            if (cell == null)
                return;

            if (!IsComposite(cell))
            {
                names.Add(new GUIContent(LabelName(cell)));
                return;
            }

            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(cell, true);
            try
            {
                for (int i = 0; i < children.Count; i++)
                {
                    if (!IsSingle(children[i]))
                        continue;
                    names.Add(new GUIContent(LabelName(children[i])));
                }
            }
            finally
            {
                TypePool.root.Return(children);
            }
        }

        public override void CopyRowFieldHeights(int row, List<float> heights)
        {
            if (heights == null)
                return;
            heights.Clear();

            EnsureNameCache();
            float[] cachedHeights;
            if (_rowHeightCache.TryGetValue(row, out cachedHeights) && cachedHeights != null)
            {
                for (int i = 0; i < cachedHeights.Length; i++)
                    heights.Add(cachedHeights[i]);
                return;
            }

            bool any = false;
            if (_model != null && _table != null && row >= 0 && row < _table.RowCount)
            {
                for (int column = 0; column < _table.ColumnCount; column++)
                {
                    if (!_model.HasCell(row, column))
                        continue;
                    SerializedProperty cell = _model.GetCell(row, column);
                    if (cell == null)
                        continue;
                    CollectFieldHeights(cell, _layoutFieldWidth, _layoutShowNames, _measureHeights);
                    MergeMaxHeights(heights, _measureHeights);
                    any = true;
                }
            }

            if (!any)
            {
                SerializedProperty sample = FindSampleCell(row);
                if (sample != null)
                    CollectFieldHeights(sample, _layoutFieldWidth, _layoutShowNames, heights);
            }

            _rowHeightCache[row] = heights.ToArray();
        }

        public override void SyncContent(int generation)
        {
            if (_layoutGeneration == generation)
                return;
            _layoutGeneration = generation;
            _maxHeightGeneration = -1;
            ClearReadCache(generation);
            ClearNameCache(generation);
            ClearContentHeightCache(generation);
            _preparedGeneration = -1;
        }

        public override void Prepare(TableContext context)
        {
            CaptureShowFields(context);
            RememberGeneration(context);
            RememberLayout(context);
            _fields.Clear();
            _preparedRow = context != null ? context.Row : -1;
            _preparedColumn = context != null ? context.Column : -1;
            _preparedField = context != null ? context.FieldIndex : -1;
            _preparedGeneration = context != null ? context.ContentGeneration : -1;
            if (!ShowsEditor(context))
                return;
            SerializedProperty cell = _model != null ? _model.GetCell(context.Row, context.Column) : null;
            if (cell == null)
                return;

            float bar = CellContentHeight(context) > context.Rect.height + 0.01f ? ScrollBarWidth() : 0f;
            float scroll = CurrentScroll(context, context.Rect.height);
            float x = context.Rect.x + EditPad;
            float y = context.Rect.y + ContentPadTop - scroll;
            float width = Mathf.Max(0f, context.Rect.width - EditPad * 2f - bar);
            float labelWidth = ShowsFieldNamesInCell ? MeasureCellLabelWidth(cell, width) : 0f;
            if (ExpandFieldsByColumn)
            {
                SerializedProperty field = FieldAt(cell, context.FieldIndex);
                if (field != null)
                    Add(field, x, ref y, width, ControlWidth(width, labelWidth));
                return;
            }

            if (IsComposite(cell))
            {
                List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(cell, true);
                try
                {
                    for (int i = 0; i < children.Count; i++)
                    {
                        if (!IsSingle(children[i]))
                            continue;
                        Add(children[i], x, ref y, width, ControlWidth(width, labelWidth));
                    }
                }
                finally
                {
                    TypePool.root.Return(children);
                }
                return;
            }

            Add(cell, x, ref y, width, ControlWidth(width, labelWidth));
        }

        public override bool PointerOnField(TableContext context)
        {
            CaptureShowFields(context);
            if (!ShowsEditor(context) || context == null)
                return false;
            Vector2 mouse = UnityEngine.Event.current.mousePosition;
            if (!context.Rect.Contains(mouse))
                return false;
            if (Overflows(context) && ScrollBarRect(context.Rect).Contains(mouse))
                return false;
            return Hit(mouse) >= 0;
        }

        public override bool PopulateMenu(GenericMenu menu, TableContext context)
        {
            if (_clipboard == null || menu == null || context == null)
                return false;

            if (context.Exists)
            {
                SerializedProperty hit = HitField(context);
                SerializedProperty cell = _model != null ? _model.GetCell(context.Row, context.Column) : null;
                _clipboard.RememberEditedPath(hit != null && cell != null
                    ? SerializedTableClipboard.RelativePath(cell, hit)
                    : null);
                if (hit != null)
                    _clipboard.AddPropertyMenuItems(menu, hit, context.Row, context.Column, context.Session);
            }

            if (menu.GetItemCount() > 0)
                menu.AddSeparator("");
            _clipboard.AddCellMenuItems(menu, context.Row, context.Column, context.Exists, context.Session);
            return true;
        }

        public override bool TryHandleWheel(TableContext context)
        {
            if (context == null || !context.Exists)
                return false;

            UnityEngine.Event current = UnityEngine.Event.current;
            if (current == null || current.type != UnityEngine.EventType.ScrollWheel)
                return false;
            if (!context.Rect.Contains(current.mousePosition))
                return false;
            if (!Overflows(context))
                return false;

            float next = ClampScroll(context, CurrentScroll(context, context.Rect.height) + current.delta.y * WheelScale, context.Rect.height);
            StoreScroll(context, next);
            current.Use();
            if (context.Repaint != null)
                context.Repaint();
            return true;
        }

        public override void OnGUI(TableContext context)
        {
            CaptureShowFields(context);
            RememberGeneration(context);
            RememberLayout(context);
            Rect rect = context.Rect;
            bool selected = context.Selection != null && context.Selection.IsCellSelected(context.Row, context.Column);
            EditorGUI.DrawRect(rect, TableChrome.CellBackground(selected, false, context.Row));

            float contentHeight = CellContentHeight(context);
            bool overflow = contentHeight > rect.height + 0.01f;
            float bar = overflow ? ScrollBarWidth() : 0f;
            Rect view = rect;
            view.width = Mathf.Max(0f, rect.width - bar);
            float scroll = overflow ? CurrentScroll(context, rect.height) : 0f;
            if (overflow)
                scroll = DrawScrollBar(context, rect, view.height, contentHeight, scroll);
            else
                StoreScroll(context, 0f);

            TryHandleWheel(context);

            if (ShowsEditor(context) && !PreparedFor(context))
                Prepare(context);

            RememberClickedField(context);

            GUI.BeginClip(view);
            try
            {
                if (!ShowsEditor(context))
                {
                    if (UnityEngine.Event.current.type == UnityEngine.EventType.Repaint)
                        DrawRead(context, view, scroll);
                    return;
                }

                float previousLabelWidth = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = ShowsFieldNamesInCell ? ResolveFieldLabelWidth(view.width) : 0f;
                try
                {
                    for (int i = 0; i < _fields.Count; i++)
                    {
                        Rect local = _fields[i].Rect;
                        local.x -= view.x;
                        local.y -= view.y;
                        GUIContent label = ShowsFieldNamesInCell ? _fields[i].Label : GUIContent.none;
                        TableCellPropertyGUI.Draw(local, _fields[i].Property, label);
                    }
                }
                finally
                {
                    EditorGUIUtility.labelWidth = previousLabelWidth;
                }
            }
            finally
            {
                GUI.EndClip();
            }
        }

        float ResolveFieldLabelWidth(float cellWidth)
        {
            float widest = 0f;
            for (int i = 0; i < _fields.Count; i++)
            {
                float width = TableCellLayout.MeasureLabelWidth(_fields[i].Label);
                if (width > widest)
                    widest = width;
            }

            return TableCellLayout.ResolveAlignedLabelWidth(widest, cellWidth);
        }

        void DrawRead(TableContext context, Rect view, float scroll)
        {
            ReadSnapshot snap = GetReadSnapshot(context, view.width);
            if (snap == null || snap.Lines == null || snap.Lines.Length == 0)
                return;

            Rect content = new Rect(ReadPadLeft, 0f, Mathf.Max(0f, view.width - ReadPadLeft - ReadPadRight), view.height);
            float y = ContentPadTop - scroll;
            GUIStyle clip = ClipStyle();
            GUIStyle wrap = WrapStyle();

            if (!snap.Composite || ExpandFieldsByColumn)
            {
                int index = 0;
                if (ExpandFieldsByColumn)
                {
                    if (context.FieldIndex < 0 || context.FieldIndex >= snap.Lines.Length)
                        return;
                    index = context.FieldIndex;
                }
                else if (snap.Lines.Length == 0)
                    return;

                ReadLine line = snap.Lines[index];
                GUI.Label(new Rect(content.x, y, content.width, line.Height), line.Value ?? string.Empty, line.Wrap ? wrap : clip);
                return;
            }

            float labelWidth = ShowsFieldNamesInCell ? snap.LabelWidth : 0f;
            for (int i = 0; i < snap.Lines.Length; i++)
            {
                ReadLine line = snap.Lines[i];
                string name = ShowsFieldNamesInCell ? line.Name : null;
                DrawReadLine(content, y, line.Height, labelWidth, name, line.Value, line.Wrap ? wrap : clip);
                y += line.Height + FieldGap;
            }
        }

        ReadSnapshot GetReadSnapshot(TableContext context, float viewWidth)
        {
            if (context == null)
                return null;

            ClearReadCache(context.ContentGeneration);
            if (_readShowNames != ShowsFieldNamesInCell)
            {
                _readCache.Clear();
                _readShowNames = ShowsFieldNamesInCell;
            }

            long key = CellKey(context.Row, context.Column, ExpandFieldsByColumn ? context.FieldIndex : 0);
            ReadSnapshot snap;
            if (_readCache.TryGetValue(key, out snap) && snap != null && Mathf.Approximately(snap.ViewWidth, viewWidth))
                return snap;

            snap = BuildReadSnapshot(context, viewWidth);
            _readCache[key] = snap;
            return snap;
        }

        ReadSnapshot BuildReadSnapshot(TableContext context, float viewWidth)
        {
            ReadSnapshot snap = new ReadSnapshot();
            snap.ViewWidth = viewWidth;
            SerializedProperty cell = _model != null ? _model.GetCell(context.Row, context.Column) : null;
            if (cell == null)
            {
                snap.Lines = new ReadLine[0];
                snap.ContentHeight = EmptyContentHeight();
                return snap;
            }

            float fieldWidth = Mathf.Max(0f, viewWidth - ReadPadLeft - ReadPadRight);
            if (!IsComposite(cell))
            {
                snap.Composite = false;
                float height = TableCellPropertyGUI.GetHeight(cell, fieldWidth);
                snap.Lines = new[]
                {
                    new ReadLine
                    {
                        Value = Format(cell),
                        Height = height,
                        Wrap = TableCellPropertyGUI.IsWrappedText(cell)
                    }
                };
                snap.ContentHeight = ContentPadTop + height + ContentPadBottom;
                return snap;
            }

            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(cell, true);
            try
            {
                List<ReadLine> lines = TypePool.root.GetList<ReadLine>();
                try
                {
                    float widest = 0f;
                    for (int i = 0; i < children.Count; i++)
                    {
                        if (!IsSingle(children[i]))
                            continue;
                        string name = LabelName(children[i]);
                        float width = TableCellLayout.MeasureLabelWidth(name);
                        if (width > widest)
                            widest = width;
                        lines.Add(new ReadLine { Name = name });
                    }

                    float labelWidth = ShowsFieldNamesInCell ? TableCellLayout.ResolveAlignedLabelWidth(widest, viewWidth) : 0f;
                    float controlWidth = ControlWidth(fieldWidth, labelWidth);
                    float contentHeight = ContentPadTop + ContentPadBottom;
                    int drawn = 0;
                    int lineIndex = 0;
                    for (int i = 0; i < children.Count; i++)
                    {
                        if (!IsSingle(children[i]))
                            continue;
                        float height = TableCellPropertyGUI.GetHeight(children[i], controlWidth);
                        ReadLine line = lines[lineIndex];
                        line.Value = Format(children[i]);
                        line.Height = height;
                        line.Wrap = TableCellPropertyGUI.IsWrappedText(children[i]);
                        lines[lineIndex] = line;
                        lineIndex++;
                        if (drawn > 0)
                            contentHeight += FieldGap;
                        contentHeight += height;
                        drawn++;
                    }

                    if (drawn == 0)
                        contentHeight = EmptyContentHeight();

                    snap.Composite = true;
                    snap.LabelWidth = labelWidth;
                    snap.Lines = lines.ToArray();
                    snap.ContentHeight = contentHeight;
                    return snap;
                }
                finally
                {
                    TypePool.root.Return(lines);
                }
            }
            finally
            {
                TypePool.root.Return(children);
            }
        }

        void ClearReadCache(int generation)
        {
            if (_readGeneration == generation)
                return;
            _readGeneration = generation;
            _readCache.Clear();
        }

        static void DrawReadLine(Rect content, float y, float height, float labelWidth, string name, string value, GUIStyle style)
        {
            float line = EditorGUIUtility.singleLineHeight;
            if (labelWidth > 0f && !string.IsNullOrEmpty(name))
            {
                float nameWidth = Mathf.Max(0f, labelWidth - TableCellLayout.LabelGap);
                GUI.Label(new Rect(content.x, y, nameWidth, line), name, ClipStyle());
                float valueX = content.x + labelWidth;
                float valueWidth = Mathf.Max(0f, content.xMax - valueX);
                GUI.Label(new Rect(valueX, y, valueWidth, height), value ?? string.Empty, style);
                return;
            }

            GUI.Label(new Rect(content.x, y, content.width, height), value ?? string.Empty, style);
        }

        static GUIStyle ClipStyle()
        {
            if (_clipStyle == null)
            {
                _clipStyle = new GUIStyle(EditorStyles.label)
                {
                    clipping = TextClipping.Clip,
                    wordWrap = false
                };
            }

            return _clipStyle;
        }

        static GUIStyle WrapStyle()
        {
            if (_wrapStyle == null)
            {
                _wrapStyle = new GUIStyle(EditorStyles.label)
                {
                    clipping = TextClipping.Clip,
                    wordWrap = true,
                    alignment = TextAnchor.UpperLeft
                };
            }

            return _wrapStyle;
        }

        static string Format(SerializedProperty property)
        {
            if (property == null)
                return string.Empty;
            switch (property.propertyType)
            {
                case SerializedPropertyType.String:
                    return property.stringValue ?? string.Empty;
                case SerializedPropertyType.Integer:
                    return property.intValue.ToString();
                case SerializedPropertyType.Float:
                    return property.floatValue.ToString("0.##");
                case SerializedPropertyType.Boolean:
                    return property.boolValue ? "是" : string.Empty;
                case SerializedPropertyType.ObjectReference:
                    return property.objectReferenceValue != null ? property.objectReferenceValue.name : string.Empty;
                case SerializedPropertyType.Enum:
                    int index = property.enumValueIndex;
                    string[] names = property.enumDisplayNames;
                    return names != null && index >= 0 && index < names.Length ? names[index] : string.Empty;
                default:
                    return string.Empty;
            }
        }

        void Add(SerializedProperty property, float x, ref float y, float width, float controlWidth)
        {
            if (property == null)
                return;
            string name = ShowsFieldNamesInCell ? LabelName(property) : string.Empty;
            float height = TableCellPropertyGUI.GetHeight(property, controlWidth);
            _fields.Add(new FieldSlot
            {
                Rect = new Rect(x, y, width, height),
                Property = property,
                Label = string.IsNullOrEmpty(name) ? GUIContent.none : new GUIContent(name)
            });
            y += height + FieldGap;
        }

        void RememberClickedField(TableContext context)
        {
            if (_clipboard == null || context == null || !ShowsEditor(context))
                return;

            UnityEngine.Event current = UnityEngine.Event.current;
            if (current == null || current.type != UnityEngine.EventType.MouseDown || current.button != 0)
                return;

            SerializedProperty hit = HitField(context);
            if (hit == null)
                return;

            SerializedProperty cell = _model != null ? _model.GetCell(context.Row, context.Column) : null;
            _clipboard.RememberEdited(cell, hit);
        }

        SerializedProperty HitField(TableContext context)
        {
            if (context == null || UnityEngine.Event.current == null)
                return null;

            Vector2 mouse = UnityEngine.Event.current.mousePosition;
            if (!context.Rect.Contains(mouse))
                return null;
            if (Overflows(context) && ScrollBarRect(context.Rect).Contains(mouse))
                return null;

            int index = Hit(mouse);
            if (index < 0)
                return null;
            return _fields[index].Property;
        }

        int Hit(Vector2 mouse)
        {
            for (int i = _fields.Count - 1; i >= 0; i--)
            {
                if (_fields[i].Rect.Contains(mouse))
                    return i;
            }
            return -1;
        }

        static string LabelName(SerializedProperty property)
        {
            if (property == null)
                return string.Empty;
            string name = string.IsNullOrEmpty(property.displayName) ? property.name : property.displayName;
            return name ?? string.Empty;
        }

        static bool IsComposite(SerializedProperty property)
        {
            return property != null
                && property.propertyType == SerializedPropertyType.Generic
                && !property.isArray;
        }

        static bool IsSingle(SerializedProperty property)
        {
            if (property == null || (property.propertyType != SerializedPropertyType.String && property.isArray))
                return false;
            return property.propertyType != SerializedPropertyType.Generic
                && property.propertyType != SerializedPropertyType.ManagedReference;
        }

        void RememberGeneration(TableContext context)
        {
            if (context == null)
                return;
            if (_layoutGeneration == context.ContentGeneration)
                return;
            _layoutGeneration = context.ContentGeneration;
            _maxHeightGeneration = -1;
            ClearReadCache(context.ContentGeneration);
            ClearNameCache(context.ContentGeneration);
            ClearContentHeightCache(context.ContentGeneration);
            _preparedGeneration = -1;
        }

        void RememberLayout(TableContext context)
        {
            if (context == null)
                return;
            bool showNames = ShowsFieldNamesInCell;
            bool expand = ExpandFieldsByColumn;
            if (_layoutShowNames != showNames || _layoutExpand != expand)
            {
                ClearNameCache(_layoutGeneration);
                ClearContentHeightCache(_layoutGeneration);
                _maxHeightGeneration = -1;
            }

            _layoutShowNames = showNames;
            _layoutExpand = expand;
            float width = Mathf.Max(0f, context.Rect.width - EditPad * 2f);
            if (width > 1f && !Mathf.Approximately(_layoutFieldWidth, width))
            {
                _layoutFieldWidth = width;
                _rowHeightCache.Clear();
                _maxHeightGeneration = -1;
            }
            else if (width > 1f)
            {
                _layoutFieldWidth = width;
            }
        }

        float MaxContentHeight()
        {
            int generation = _layoutGeneration;
            if (_maxHeightGeneration == generation
                && _maxContentHeight > 1f
                && _maxHeightShowNames == _layoutShowNames
                && _maxHeightExpand == _layoutExpand
                && Mathf.Approximately(_maxHeightFieldWidth, _layoutFieldWidth))
                return _maxContentHeight;

            float max = EmptyContentHeight();
            if (_model != null && _table != null)
            {
                for (int row = 0; row < _table.RowCount; row++)
                {
                    for (int column = 0; column < _table.ColumnCount; column++)
                    {
                        if (!_model.HasCell(row, column))
                            continue;
                        SerializedProperty cell = _model.GetCell(row, column);
                        if (cell == null)
                            continue;
                        float height = MeasureCellHeight(cell, _layoutFieldWidth, _layoutShowNames);
                        if (height > max)
                            max = height;
                    }
                }
            }

            _maxContentHeight = max;
            _maxHeightGeneration = generation;
            _maxHeightFieldWidth = _layoutFieldWidth;
            _maxHeightShowNames = _layoutShowNames;
            _maxHeightExpand = _layoutExpand;
            return max;
        }

        float CellContentHeight(TableContext context)
        {
            if (context == null)
                return EmptyContentHeight();

            ClearContentHeightCache(context.ContentGeneration);
            long key = CellKey(context.Row, context.Column, ExpandFieldsByColumn ? context.FieldIndex : 0);
            CachedHeight cached;
            if (_contentHeightCache.TryGetValue(key, out cached) && Mathf.Approximately(cached.RectWidth, context.Rect.width))
                return cached.Height;

            float height = MeasureContextHeight(context);
            _contentHeightCache[key] = new CachedHeight { RectWidth = context.Rect.width, Height = height };
            return height;
        }

        float MeasureContextHeight(TableContext context)
        {
            SerializedProperty cell = _model != null ? _model.GetCell(context.Row, context.Column) : null;
            if (cell == null)
                return EmptyContentHeight();

            float fieldWidth = Mathf.Max(0f, context.Rect.width - EditPad * 2f);
            if (ExpandFieldsByColumn)
                return MeasureFieldCellHeight(cell, context.FieldIndex, fieldWidth);
            return MeasureCellHeight(cell, fieldWidth, ShowsFieldNamesInCell);
        }

        float MeasureCellHeight(SerializedProperty cell, float fieldWidth, bool showNames)
        {
            CollectFieldHeights(cell, fieldWidth, showNames, _measureHeights);
            if (_measureHeights.Count == 0)
                return EmptyContentHeight();

            if (ExpandFieldsByColumn)
            {
                float max = 0f;
                for (int i = 0; i < _measureHeights.Count; i++)
                {
                    if (_measureHeights[i] > max)
                        max = _measureHeights[i];
                }

                return ContentPadTop + max + ContentPadBottom;
            }

            float height = ContentPadTop + ContentPadBottom;
            for (int i = 0; i < _measureHeights.Count; i++)
            {
                if (i > 0)
                    height += FieldGap;
                height += _measureHeights[i];
            }

            return height;
        }

        float MeasureFieldCellHeight(SerializedProperty cell, int fieldIndex, float fieldWidth)
        {
            CollectFieldHeights(cell, fieldWidth, false, _measureHeights);
            if (_measureHeights.Count == 0)
                return EmptyContentHeight();
            if (fieldIndex < 0 || fieldIndex >= _measureHeights.Count)
                return EmptyContentHeight();
            return ContentPadTop + _measureHeights[fieldIndex] + ContentPadBottom;
        }

        void CollectFieldHeights(SerializedProperty cell, float fieldWidth, bool showNames, List<float> heights)
        {
            heights.Clear();
            if (cell == null)
                return;

            float labelWidth = showNames ? MeasureCellLabelWidth(cell, fieldWidth) : 0f;
            float controlWidth = ControlWidth(fieldWidth, labelWidth);
            if (!IsComposite(cell))
            {
                heights.Add(TableCellPropertyGUI.GetHeight(cell, controlWidth));
                return;
            }

            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(cell, true);
            try
            {
                for (int i = 0; i < children.Count; i++)
                {
                    if (!IsSingle(children[i]))
                        continue;
                    heights.Add(TableCellPropertyGUI.GetHeight(children[i], controlWidth));
                }
            }
            finally
            {
                TypePool.root.Return(children);
            }
        }

        static void MergeMaxHeights(List<float> target, List<float> source)
        {
            for (int i = 0; i < source.Count; i++)
            {
                if (i >= target.Count)
                    target.Add(source[i]);
                else if (source[i] > target[i])
                    target[i] = source[i];
            }
        }

        float MeasureCellLabelWidth(SerializedProperty cell, float fieldWidth)
        {
            float widest = 0f;
            if (cell == null)
                return 0f;

            if (!IsComposite(cell))
                widest = TableCellLayout.MeasureLabelWidth(LabelName(cell));
            else
            {
                List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(cell, true);
                try
                {
                    for (int i = 0; i < children.Count; i++)
                    {
                        if (!IsSingle(children[i]))
                            continue;
                        float width = TableCellLayout.MeasureLabelWidth(LabelName(children[i]));
                        if (width > widest)
                            widest = width;
                    }
                }
                finally
                {
                    TypePool.root.Return(children);
                }
            }

            return TableCellLayout.ResolveAlignedLabelWidth(widest, fieldWidth);
        }

        static float ControlWidth(float fieldWidth, float labelWidth)
        {
            if (labelWidth <= 0f)
                return Mathf.Max(0f, fieldWidth);
            return Mathf.Max(0f, fieldWidth - labelWidth - PrefixPadding);
        }

        static float EmptyContentHeight()
        {
            float line = EditorGUIUtility.singleLineHeight;
            return ContentPadTop + line + ContentPadBottom;
        }

        SerializedProperty FindSampleCell(int row)
        {
            if (_model == null || _table == null)
                return null;

            if (row >= 0)
            {
                SerializedProperty inRow = FindSampleCellInRow(row);
                if (inRow != null)
                    return inRow;
            }

            for (int r = 0; r < _table.RowCount; r++)
            {
                SerializedProperty cell = FindSampleCellInRow(r);
                if (cell != null)
                    return cell;
            }

            return null;
        }

        SerializedProperty FindSampleCellInRow(int row)
        {
            if (_model == null || _table == null || row < 0 || row >= _table.RowCount)
                return null;

            for (int column = 0; column < _table.ColumnCount; column++)
            {
                if (!_model.HasCell(row, column))
                    continue;
                SerializedProperty cell = _model.GetCell(row, column);
                if (cell != null)
                    return cell;
            }

            return null;
        }

        SerializedProperty FindSampleCellInColumn(int viewColumn)
        {
            if (_model == null || _table == null)
                return null;

            if (viewColumn >= 0 && viewColumn < _table.ColumnCount)
            {
                for (int row = 0; row < _table.RowCount; row++)
                {
                    if (!_model.HasCell(row, viewColumn))
                        continue;
                    SerializedProperty cell = _model.GetCell(row, viewColumn);
                    if (cell != null)
                        return cell;
                }
            }

            return FindSampleCell(-1);
        }

        static SerializedProperty FieldAt(SerializedProperty cell, int fieldIndex)
        {
            if (cell == null)
                return null;
            if (!IsComposite(cell))
                return fieldIndex <= 0 ? cell : null;

            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(cell, true);
            try
            {
                int seen = 0;
                for (int i = 0; i < children.Count; i++)
                {
                    if (!IsSingle(children[i]))
                        continue;
                    if (seen == fieldIndex)
                        return children[i];
                    seen++;
                }

                return null;
            }
            finally
            {
                TypePool.root.Return(children);
            }
        }

        bool Overflows(TableContext context)
        {
            if (context == null)
                return false;
            return CellContentHeight(context) > context.Rect.height + 0.01f;
        }

        static float ScrollBarWidth()
        {
            float width = GUI.skin != null && GUI.skin.verticalScrollbar != null
                ? GUI.skin.verticalScrollbar.fixedWidth
                : 0f;
            return width > 1f ? width : FallbackScrollBarWidth;
        }

        static Rect ScrollBarRect(Rect cell)
        {
            float width = ScrollBarWidth();
            return new Rect(cell.xMax - width, cell.y, width, cell.height);
        }

        float DrawScrollBar(TableContext context, Rect cell, float viewHeight, float contentHeight, float scroll)
        {
            Rect bar = ScrollBarRect(cell);
            float next = GUI.VerticalScrollbar(bar, scroll, viewHeight, 0f, contentHeight);
            next = ClampScroll(context, next, cell.height);
            StoreScroll(context, next);
            return next;
        }

        float CurrentScroll(TableContext context, float viewHeight)
        {
            if (context == null)
                return 0f;
            float scroll;
            if (!_scrollY.TryGetValue(CellKey(context.Row, context.Column, context.FieldIndex), out scroll))
                return 0f;
            return ClampScroll(context, scroll, viewHeight);
        }

        float ClampScroll(TableContext context, float scroll, float viewHeight)
        {
            float max = Mathf.Max(0f, CellContentHeight(context) - viewHeight);
            if (scroll < 0f)
                return 0f;
            if (scroll > max)
                return max;
            return scroll;
        }

        void StoreScroll(TableContext context, float scroll)
        {
            if (context == null)
                return;
            _scrollY[CellKey(context.Row, context.Column, context.FieldIndex)] = scroll;
        }

        void EnsureNameCache()
        {
            if (_nameCacheGeneration == _layoutGeneration)
                return;
            ClearNameCache(_layoutGeneration);
        }

        void ClearNameCache(int generation)
        {
            _nameCacheGeneration = generation;
            _rowNameCache.Clear();
            _columnNameCache.Clear();
            _rowHeightCache.Clear();
        }

        void ClearContentHeightCache(int generation)
        {
            if (_heightCacheGeneration == generation)
                return;
            _heightCacheGeneration = generation;
            _contentHeightCache.Clear();
        }

        bool PreparedFor(TableContext context)
        {
            return context != null
                && _preparedGeneration == context.ContentGeneration
                && _preparedRow == context.Row
                && _preparedColumn == context.Column
                && _preparedField == context.FieldIndex;
        }

        static void CopyNames(GUIContent[] source, List<GUIContent> names)
        {
            names.Clear();
            if (source == null)
                return;
            for (int i = 0; i < source.Length; i++)
                names.Add(source[i]);
        }

        static long CellKey(int row, int column)
        {
            return CellKey(row, column, 0);
        }

        static long CellKey(int row, int column, int field)
        {
            return ((long)row << 42) | ((long)(column & 0x1FFFFF) << 21) | (uint)(field & 0x1FFFFF);
        }
    }
}
