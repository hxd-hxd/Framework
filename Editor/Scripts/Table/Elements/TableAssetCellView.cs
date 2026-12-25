using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>按格子的序列化字段绘制。叶子画自身，复合格子画其中的单值字段。属性名按最长的一条对齐，列宽不超过单元格一半。内容超出行高时在格内滚动。右键可以复制、粘贴整格，虚格也可以粘贴；点中字段时还可以复制、粘贴该属性。</summary>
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

        readonly TableAssetTableModel _model;
        readonly SerializedTableClipboard _clipboard;
        readonly List<FieldSlot> _fields = new List<FieldSlot>(4);
        readonly Dictionary<long, float> _scrollY = new Dictionary<long, float>();
        readonly Dictionary<long, ReadSnapshot> _readCache = new Dictionary<long, ReadSnapshot>();
        static GUIStyle _clipStyle;
        int _fieldCount = -1;
        int _fieldCountGeneration = -1;
        int _readGeneration = -1;

        public TableAssetCellView(TableAssetTableModel model, SerializedTableClipboard clipboard)
        {
            _model = model;
            _clipboard = clipboard;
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
        }

        sealed class ReadSnapshot
        {
            public bool Composite;
            public float LabelWidth;
            public float ViewWidth;
            public ReadLine[] Lines;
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
            get { return TableMetrics.ClampRowHeight(ContentHeight()); }
        }

        public override void SyncContent(int generation)
        {
            if (_fieldCountGeneration == generation)
                return;
            _fieldCountGeneration = generation;
            _fieldCount = -1;
            ClearReadCache(generation);
        }

        public override void Prepare(TableContext context)
        {
            CaptureShowFields();
            RememberGeneration(context);
            _fields.Clear();
            if (!ShowsEditor(context))
                return;
            SerializedProperty cell = _model != null ? _model.GetCell(context.Row, context.Column) : null;
            if (cell == null)
                return;

            float line = EditorGUIUtility.singleLineHeight;
            float bar = Overflows(context.Rect) ? ScrollBarWidth() : 0f;
            float scroll = CurrentScroll(context, context.Rect.height);
            float x = context.Rect.x + EditPad;
            float y = context.Rect.y + ContentPadTop - scroll;
            float width = Mathf.Max(0f, context.Rect.width - EditPad * 2f - bar);
            if (IsComposite(cell))
            {
                List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(cell, true);
                for (int i = 0; i < children.Count; i++)
                {
                    if (!IsSingle(children[i]))
                        continue;
                    Add(children[i], x, ref y, width, line);
                }
                return;
            }

            Add(cell, x, ref y, width, line);
        }

        public override bool PointerOnField(TableContext context)
        {
            CaptureShowFields();
            if (!ShowsEditor(context) || context == null)
                return false;
            Vector2 mouse = UnityEngine.Event.current.mousePosition;
            if (!context.Rect.Contains(mouse))
                return false;
            if (Overflows(context.Rect) && ScrollBarRect(context.Rect).Contains(mouse))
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
            if (!Overflows(context.Rect))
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
            CaptureShowFields();
            RememberGeneration(context);
            Rect rect = context.Rect;
            bool selected = context.Selection != null && context.Selection.IsCellSelected(context.Row, context.Column);
            EditorGUI.DrawRect(rect, TableChrome.CellBackground(selected, false, context.Row));

            float contentHeight = ContentHeight();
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

            if (ShowsEditor(context))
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
                EditorGUIUtility.labelWidth = ResolveFieldLabelWidth(view.width);
                try
                {
                    for (int i = 0; i < _fields.Count; i++)
                    {
                        Rect local = _fields[i].Rect;
                        local.x -= view.x;
                        local.y -= view.y;
                        EditorGUI.PropertyField(local, _fields[i].Property, _fields[i].Label);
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
            float line = EditorGUIUtility.singleLineHeight;
            float y = ContentPadTop - scroll;
            GUIStyle style = ClipStyle();

            if (!snap.Composite)
            {
                GUI.Label(new Rect(content.x, y, content.width, line), snap.Lines[0].Value ?? string.Empty, style);
                return;
            }

            for (int i = 0; i < snap.Lines.Length; i++)
            {
                DrawReadLine(content, y, line, snap.LabelWidth, snap.Lines[i].Name, snap.Lines[i].Value, style);
                y += line + FieldGap;
            }
        }

        ReadSnapshot GetReadSnapshot(TableContext context, float viewWidth)
        {
            if (context == null)
                return null;

            ClearReadCache(context.ContentGeneration);
            long key = CellKey(context.Row, context.Column);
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
                return snap;
            }

            if (!IsComposite(cell))
            {
                snap.Composite = false;
                snap.Lines = new[]
                {
                    new ReadLine { Value = Format(cell) }
                };
                return snap;
            }

            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(cell, true);
            List<ReadLine> lines = new List<ReadLine>(children.Count);
            float widest = 0f;
            for (int i = 0; i < children.Count; i++)
            {
                if (!IsSingle(children[i]))
                    continue;
                string name = LabelName(children[i]);
                float width = TableCellLayout.MeasureLabelWidth(name);
                if (width > widest)
                    widest = width;
                lines.Add(new ReadLine
                {
                    Name = name,
                    Value = Format(children[i])
                });
            }

            snap.Composite = true;
            snap.LabelWidth = TableCellLayout.ResolveAlignedLabelWidth(widest, viewWidth);
            snap.Lines = lines.ToArray();
            return snap;
        }

        void ClearReadCache(int generation)
        {
            if (_readGeneration == generation)
                return;
            _readGeneration = generation;
            _readCache.Clear();
        }

        static void DrawReadLine(Rect content, float y, float line, float labelWidth, string name, string value, GUIStyle style)
        {
            if (labelWidth > 0f && !string.IsNullOrEmpty(name))
            {
                float nameWidth = Mathf.Max(0f, labelWidth - TableCellLayout.LabelGap);
                GUI.Label(new Rect(content.x, y, nameWidth, line), name, style);
                float valueX = content.x + labelWidth;
                float valueWidth = Mathf.Max(0f, content.xMax - valueX);
                GUI.Label(new Rect(valueX, y, valueWidth, line), value ?? string.Empty, style);
                return;
            }

            GUI.Label(new Rect(content.x, y, content.width, line), value ?? string.Empty, style);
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

        void Add(SerializedProperty property, float x, ref float y, float width, float line)
        {
            if (property == null)
                return;
            string name = LabelName(property);
            _fields.Add(new FieldSlot
            {
                Rect = new Rect(x, y, width, line),
                Property = property,
                Label = string.IsNullOrEmpty(name) ? GUIContent.none : new GUIContent(name)
            });
            y += line + FieldGap;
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
            if (Overflows(context.Rect) && ScrollBarRect(context.Rect).Contains(mouse))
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
            if (_fieldCountGeneration == context.ContentGeneration)
                return;
            _fieldCountGeneration = context.ContentGeneration;
            _fieldCount = -1;
            ClearReadCache(context.ContentGeneration);
        }

        float ContentHeight()
        {
            int lines = Mathf.Max(1, DrawnFieldCount());
            float line = EditorGUIUtility.singleLineHeight;
            return ContentPadTop + lines * line + (lines - 1) * FieldGap + ContentPadBottom;
        }

        int DrawnFieldCount()
        {
            if (_fieldCount >= 0)
                return _fieldCount;

            _fieldCount = 1;
            if (_model == null)
                return _fieldCount;

            for (int row = 0; row < _model.RowCount; row++)
            {
                for (int column = 0; column < _model.ColumnCount; column++)
                {
                    if (!_model.HasCell(row, column))
                        continue;
                    SerializedProperty cell = _model.GetCell(row, column);
                    if (cell == null)
                        continue;
                    _fieldCount = CountDrawnFields(cell);
                    return _fieldCount;
                }
            }

            return _fieldCount;
        }

        static int CountDrawnFields(SerializedProperty cell)
        {
            if (!IsComposite(cell))
                return 1;

            int count = 0;
            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(cell, true);
            for (int i = 0; i < children.Count; i++)
            {
                if (IsSingle(children[i]))
                    count++;
            }

            return Mathf.Max(1, count);
        }

        bool Overflows(Rect rect)
        {
            return ContentHeight() > rect.height + 0.01f;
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
            if (!_scrollY.TryGetValue(CellKey(context.Row, context.Column), out scroll))
                return 0f;
            return ClampScroll(context, scroll, viewHeight);
        }

        float ClampScroll(TableContext context, float scroll, float viewHeight)
        {
            float max = Mathf.Max(0f, ContentHeight() - viewHeight);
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
            _scrollY[CellKey(context.Row, context.Column)] = scroll;
        }

        static long CellKey(int row, int column)
        {
            return ((long)row << 32) | (uint)column;
        }
    }
}
