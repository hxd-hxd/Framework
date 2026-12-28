using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 格子详情的通用内容：标题、展开收起、滚动、选中说明、创建焦点虚格、清空删除选中实格，以及可选的属性列表。
    /// 不认识具体字段。左右或上下的位置、分隔线拖拽由 <see cref="TableView"/> 负责。
    /// 属性名列宽按当前显示文字收紧，不超过原来的标签列宽，也不窄于两个字。内容区用剩下的宽度。
    /// 默认收起。结构修改走 <see cref="TableEditSession"/> 的延迟提交。
    /// </summary>
    public class TableDetailView
    {
        /// <summary>大约两个汉字加一点空隙。明显小于原来的标签列宽（独立窗口里是 150）。</summary>
        const float PropertyLabelMinWidth = 28f;

        /// <summary>前缀标签和输入框之间现有的空隙。和 EditorGUI 的前缀间距一致。</summary>
        const float PropertyLabelGap = 2f;

        /// <summary>EditorGUILayout 控件最小宽度里，标签和字段之间的间距。</summary>
        const float DetailControlSpacing = 5f;

        /// <summary>详情栏 helpBox 左右内边距的大约合计。</summary>
        const float DetailBoxPad = 12f;

        /// <summary>窄栏时仍留给输入框的最小宽度。</summary>
        const float DetailFieldMinWidth = 16f;

        /// <summary>展开且带滚动条时，从面板宽度里扣掉的滚动条宽度。</summary>
        const float DetailScrollBarWidth = 16f;

        /// <summary>检视面板详情正文左侧留给折页三角的宽度。和 Unity 一级缩进相同。</summary>
        const float InspectorFoldoutPad = 15f;

        static readonly GUIContent CollapseContent = new GUIContent("▼", "收起格子详情");
        static readonly GUIContent ExpandContent = new GUIContent("▶", "展开格子详情");
        static readonly GUIContent CreateContent = new GUIContent("创建此格");
        static readonly GUIContent ClearContent = new GUIContent("清空");
        static readonly GUIContent DeleteContent = new GUIContent("删除");
        static GUIStyle _collapsedStyle;

        Vector2 _scroll;
        bool _expanded;
        Action _deferred;
        float _panelWidth;
        float _savedLabelWidth;
        float _savedFieldWidth;
        bool _detailLayoutPushed;
        bool _inspectorInset;

        public ITableDetailPropertySource Properties { get; set; }

        /// <summary>默认属性列表画完后追加界面。和表格上的 onSelectionChanged 一样，使用小写 on 前缀。</summary>
        public event Action<TableContext> onDetailGUI;

        public bool Expanded
        {
            get { return _expanded; }
        }

        /// <summary>当前详情栏的布局宽度。属性名列宽按这块宽度的一半封顶。</summary>
        protected float PanelWidth
        {
            get { return _panelWidth; }
        }

        /// <summary>恢复保存过的展开状态，不触发重绘。</summary>
        public void RestoreExpanded(bool expanded)
        {
            _expanded = expanded;
        }

        public void ResetScroll()
        {
            _scroll = Vector2.zero;
        }

        public void DrawBeside(TableContext context, bool expand, float width)
        {
            _deferred = null;
            _inspectorInset = !expand;
            float layoutWidth = DetailLayoutWidth(width);
            _panelWidth = layoutWidth;
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            try
            {
                if (!_expanded)
                {
                    EditorGUILayout.BeginVertical(CollapsedStyle(), GUILayout.Width(width), GUILayout.ExpandHeight(expand));
                    if (GUILayout.Button(ExpandContent, EditorStyles.miniButton, GUILayout.Height(EditorGUIUtility.singleLineHeight)))
                        SetExpanded(true, context);
                    if (expand)
                        GUILayout.FlexibleSpace();
                    EditorGUILayout.EndVertical();
                }
                else
                {
                    PushDetailLayoutWidths(layoutWidth, expand);
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(width), GUILayout.MaxWidth(width), GUILayout.ExpandHeight(expand));
                    DrawHeader(context);
                    if (expand)
                        _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
                    DrawBody(context);
                    if (expand)
                        EditorGUILayout.EndScrollView();
                    EditorGUILayout.EndVertical();
                }

            }
            finally
            {
                PopDetailLayoutWidths();
                EditorGUI.indentLevel = indent;
                _inspectorInset = false;
            }
        }

        /// <summary>窄屏时铺满宽度，跟着内容增高，不占表格的纵向剩余空间。</summary>
        public void DrawBelow(TableContext context, float width, bool expand)
        {
            _deferred = null;
            _inspectorInset = !expand;
            float layoutWidth = DetailLayoutWidth(width);
            _panelWidth = layoutWidth;
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            try
            {
                PushDetailLayoutWidths(layoutWidth, false);
                EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.ExpandWidth(true));
                DrawHeader(context);
                if (_expanded)
                    DrawBody(context);
                EditorGUILayout.EndVertical();
            }
            finally
            {
                PopDetailLayoutWidths();
                EditorGUI.indentLevel = indent;
                _inspectorInset = false;
            }
        }

        float DetailLayoutWidth(float width)
        {
            if (!_inspectorInset)
                return width;
            return Mathf.Max(1f, width - InspectorFoldoutPad);
        }

        /// <summary>
        /// EditorGUILayout 的标签控件最小宽度是 labelWidth + fieldWidth + 间距。
        /// 独立窗口里默认大约 205，详情栏再窄也会被撑住。按当前面板宽度收紧这两项。
        /// </summary>
        void PushDetailLayoutWidths(float width, bool scroll)
        {
            _savedLabelWidth = EditorGUIUtility.labelWidth;
            _savedFieldWidth = EditorGUIUtility.fieldWidth;
            _detailLayoutPushed = true;

            float inner = Mathf.Max(0f, width - DetailBoxPad - (scroll ? DetailScrollBarWidth : 0f));
            float label = Mathf.Min(_savedLabelWidth, inner * 0.5f);
            float field = Mathf.Min(_savedFieldWidth, Mathf.Max(DetailFieldMinWidth, inner - label - DetailControlSpacing));
            EditorGUIUtility.labelWidth = Mathf.Max(0f, label);
            EditorGUIUtility.fieldWidth = Mathf.Max(1f, field);
        }

        void PopDetailLayoutWidths()
        {
            if (!_detailLayoutPushed)
                return;

            _detailLayoutPushed = false;
            EditorGUIUtility.labelWidth = _savedLabelWidth;
            EditorGUIUtility.fieldWidth = _savedFieldWidth;
        }

        /// <summary>布局组都结束后再执行创建、清空、删除或需要扩容的属性写入。</summary>
        public void FlushDeferred()
        {
            InvokeDeferred();
        }

        /// <summary>默认属性列表之前。子类可在这里加内容。</summary>
        protected virtual void DrawBeforeProperties(TableContext context)
        {
        }

        /// <summary>默认属性列表和结构按钮之后。子类可在这里加内容。</summary>
        protected virtual void DrawExtra(TableContext context)
        {
        }

        /// <summary>每帧画详情正文之前调用，用来绑定当前焦点格。</summary>
        protected virtual void PrepareDetail(TableContext context)
        {
        }

        void DrawHeader(TableContext context)
        {
            EditorGUILayout.BeginHorizontal();
            GUIContent toggle = _expanded ? CollapseContent : ExpandContent;
            if (GUILayout.Button(toggle, EditorStyles.miniButton, GUILayout.Width(22f), GUILayout.Height(EditorGUIUtility.singleLineHeight)))
                SetExpanded(!_expanded, context);
            EditorGUILayout.LabelField("格子详情", EditorStyles.boldLabel);
            EditorGUILayout.EndHorizontal();
        }

        void DrawBody(TableContext context)
        {
            if (_inspectorInset)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(InspectorFoldoutPad);
                EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            }

            try
            {
                DrawBodyContent(context);
            }
            finally
            {
                if (_inspectorInset)
                {
                    EditorGUILayout.EndVertical();
                    EditorGUILayout.EndHorizontal();
                }
            }
        }

        void DrawBodyContent(TableContext context)
        {
            PrepareDetail(context);
            TableSelection selection = context != null ? context.Selection : null;
            int row = selection != null ? selection.FocusRow : -1;
            int column = selection != null ? selection.FocusColumn : -1;
            if (context == null || context.Model == null || selection == null || row < 0 || column < 0)
            {
                EditorGUILayout.HelpBox("选中格子后，可以在这里编辑字段，或清空、删除选中的实格。", MessageType.Info);
                return;
            }

            string selectionLabel = selection.FormatSelectionLabel();
            if (string.IsNullOrEmpty(selectionLabel))
            {
                string rowTitle = context.View != null ? context.View.RowAxisTitle : "行";
                string columnTitle = context.View != null ? context.View.ColumnAxisTitle : "列";
                selectionLabel = rowTitle + " " + (row + 1) + "    " + columnTitle + " " + (column + 1);
            }
            EditorGUILayout.LabelField(selectionLabel, EditorStyles.miniBoldLabel);
            if (context.Model != null && selection.HasUnboundedMarks &&
                selection.CountExistingSelected(context.Model, TableSelection.BulkEditLimit + 1) > TableSelection.BulkEditLimit)
            {
                EditorGUILayout.HelpBox("选中的实格超过 " + TableSelection.BulkEditLimit + " 个，详情栏只改焦点格。", MessageType.Info);
            }

            DrawBeforeProperties(context);
            DrawProperties(context);
            DrawStructure(context, row, column);
            DrawExtra(context);
            if (onDetailGUI != null)
                onDetailGUI(context);
        }

        void DrawProperties(TableContext context)
        {
            ITableDetailPropertySource source = Properties;
            if (source == null || source.Count <= 0)
                return;

            EditorGUILayout.Space(2f);
            float previousLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = ResolvePropertyLabelWidth(source, context, previousLabelWidth);
            try
            {
                int count = source.Count;
                for (int i = 0; i < count; i++)
                {
                    float height = source.GetHeight(i, context);
                    if (height < 1f)
                        continue;

                    Rect rect = EditorGUILayout.GetControlRect(true, height);
                    bool mixed = source.IsMixed(i, context);
                    EditorGUI.showMixedValue = mixed;
                    bool changed;
                    try
                    {
                        changed = source.Draw(rect, i, mixed, context);
                    }
                    finally
                    {
                        EditorGUI.showMixedValue = false;
                    }

                    if (!changed || _deferred != null)
                        continue;

                    if (SelectedNeedsCreate(context))
                    {
                        int index = i;
                        _deferred = () => CommitProperties(index, context);
                    }
                    else
                    {
                        ApplyExisting(i, context);
                    }
                }
            }
            finally
            {
                EditorGUIUtility.labelWidth = previousLabelWidth;
            }
        }

        /// <summary>
        /// 同一面板里的属性名对齐到最宽的那一条，再夹到最小宽度和当前标签列宽之间。
        /// 当前列宽就是原来的固定宽度，这里不会把它加大。
        /// </summary>
        float ResolvePropertyLabelWidth(ITableDetailPropertySource source, TableContext context, float currentWidth)
        {
            float maxWidth = currentWidth > 1f ? currentWidth : 150f;
            float widest = 0f;
            int count = source.Count;
            for (int i = 0; i < count; i++)
            {
                float width = MeasurePropertyLabel(source.GetLabel(i));
                if (width > widest)
                    widest = width;
            }

            float extra = ExtraPropertyLabelWidth(context);
            if (extra > widest)
                widest = extra;

            float minWidth = PropertyLabelMinWidth;
            if (minWidth > maxWidth)
                minWidth = maxWidth;
            if (widest < minWidth)
                widest = minWidth;
            if (widest > maxWidth)
                widest = maxWidth;
            return widest;
        }

        /// <summary>展开后才出现的子属性名。顶层名字由外壳按 <see cref="ITableDetailPropertySource.GetLabel"/> 测量。</summary>
        protected virtual float ExtraPropertyLabelWidth(TableContext context)
        {
            return 0f;
        }

        /// <summary>CalcSize 已含样式内边距，再加标签和输入框之间现有的空隙。</summary>
        protected static float MeasurePropertyLabel(GUIContent label)
        {
            if (label == null || string.IsNullOrEmpty(label.text))
                return 0f;
            return EditorStyles.label.CalcSize(label).x + PropertyLabelGap;
        }

        void DrawStructure(TableContext context, int row, int column)
        {
            ITableModel model = context.Model;
            if (model == null)
                return;

            TableSelection selection = context.Selection;
            bool exists = model.HasCell(row, column);
            int selectedCount = selection != null ? selection.CountExistingSelected(model, 0) : 0;
            bool canCreate = !exists && model.CanCreateCell;
            bool clear = selectedCount > 0 && model.CanClearCell;
            bool delete = selectedCount > 0 && model.CanDeleteCell;
            if (!canCreate && !clear && !delete)
                return;

            EditorGUILayout.Space(4f);
            TableView owner = context.View;
            if (canCreate && GUILayout.Button(CreateContent) && _deferred == null)
            {
                _deferred = () =>
                {
                    if (owner != null)
                        owner.CreateCell(row, column, "创建格子", false);
                };
            }

            if (!clear && !delete)
                return;

            string clearUndo = selectedCount > 1 ? "清空选中格" : "清空格子";
            string deleteUndo = selectedCount > 1 ? "删除选中格" : "删除格子";
            if (clear && delete)
            {
                EditorGUILayout.BeginHorizontal();
                bool clearClicked = GUILayout.Button(ClearContent);
                bool deleteClicked = GUILayout.Button(DeleteContent);
                EditorGUILayout.EndHorizontal();
                if (_deferred != null)
                    return;
                if (clearClicked)
                    _deferred = () =>
                    {
                        if (owner != null)
                            owner.ClearSelectedCells(clearUndo, false);
                    };
                else if (deleteClicked)
                    _deferred = () =>
                    {
                        if (owner != null)
                            owner.DeleteSelectedCells(deleteUndo, false);
                    };
                return;
            }

            if (clear && GUILayout.Button(ClearContent) && _deferred == null)
                _deferred = () =>
                {
                    if (owner != null)
                        owner.ClearSelectedCells(clearUndo, false);
                };
            if (delete && GUILayout.Button(DeleteContent) && _deferred == null)
                _deferred = () =>
                {
                    if (owner != null)
                        owner.DeleteSelectedCells(deleteUndo, false);
                };
        }

        void CommitProperties(int index, TableContext context)
        {
            int[] rows;
            int[] columns;
            TableEditSession session = context != null ? context.Session : null;
            // 延迟提交会把数组捕获进 delayCall，这条路径继续用普通数组，避免提前还池。
            bool pooled = session == null;
            CopySelected(context, pooled, out rows, out columns);
            if (session == null)
            {
                try
                {
                    CreateAndApply(index, rows, columns, context);
                }
                finally
                {
                    ReturnSelected(rows, columns);
                }

                return;
            }

            session.Commit("编辑格子", () => CreateAndApply(index, rows, columns, context));
        }

        void ApplyExisting(int index, TableContext context)
        {
            int[] rows;
            int[] columns;
            CopySelected(context, true, out rows, out columns);
            try
            {
                ITableModel model = context.Model;
                ITableDetailPropertySource source = Properties;
                if (model == null || source == null || rows == null)
                    return;

                int count = rows.Length < columns.Length ? rows.Length : columns.Length;
                for (int i = 0; i < count; i++)
                {
                    if (model.HasCell(rows[i], columns[i]))
                        source.Apply(index, rows[i], columns[i], context);
                }
            }
            finally
            {
                ReturnSelected(rows, columns);
            }
        }

        void CreateAndApply(int index, int[] rows, int[] columns, TableContext context)
        {
            ITableModel model = context != null ? context.Model : null;
            ITableDetailPropertySource source = Properties;
            if (model == null || source == null || rows == null || columns == null)
                return;

            int count = rows.Length < columns.Length ? rows.Length : columns.Length;
            if (model.CanCreateCell)
            {
                for (int i = 0; i < count; i++)
                {
                    if (!model.HasCell(rows[i], columns[i]))
                        model.CreateCell(rows[i], columns[i]);
                }
            }

            for (int i = 0; i < count; i++)
            {
                if (model.HasCell(rows[i], columns[i]))
                    source.Apply(index, rows[i], columns[i], context);
            }
        }

        static bool SelectedNeedsCreate(TableContext context)
        {
            ITableModel model = context != null ? context.Model : null;
            TableSelection selection = context != null ? context.Selection : null;
            if (model == null || selection == null || !model.CanCreateCell)
                return false;
            if (selection.HasUnboundedMarks)
                return false;

            List<int> selectedRows = TypePool.root.GetList<int>();
            List<int> selectedColumns = TypePool.root.GetList<int>();
            try
            {
                selection.CollectFiniteSelected(selectedRows, selectedColumns);
                for (int i = 0; i < selectedRows.Count; i++)
                {
                    if (!model.HasCell(selectedRows[i], selectedColumns[i]))
                        return true;
                }

                return false;
            }
            finally
            {
                TypePool.root.Return(selectedRows);
                TypePool.root.Return(selectedColumns);
            }
        }

        void CopySelected(TableContext context, bool pooled, out int[] rows, out int[] columns)
        {
            TableSelection selection = context != null ? context.Selection : null;
            ITableModel model = context != null ? context.Model : null;
            List<int> selectedRows = TypePool.root.GetList<int>();
            List<int> selectedColumns = TypePool.root.GetList<int>();
            try
            {
                if (selection != null)
                {
                    if (selection.HasUnboundedMarks)
                        selection.CollectExistingSelected(model, selectedRows, selectedColumns, TableSelection.BulkEditLimit);
                    else
                        selection.CollectFiniteSelected(selectedRows, selectedColumns);
                }

                if (pooled)
                {
                    rows = TypePool.root.ToArray(selectedRows);
                    columns = TypePool.root.ToArray(selectedColumns);
                }
                else
                {
                    rows = selectedRows.ToArray();
                    columns = selectedColumns.ToArray();
                }
            }
            finally
            {
                TypePool.root.Return(selectedRows);
                TypePool.root.Return(selectedColumns);
            }
        }

        static void ReturnSelected(int[] rows, int[] columns)
        {
            TypePool.root.Return(rows);
            TypePool.root.Return(columns);
        }

        static GUIStyle CollapsedStyle()
        {
            if (_collapsedStyle == null)
            {
                _collapsedStyle = new GUIStyle(EditorStyles.helpBox);
                _collapsedStyle.padding = new RectOffset(1, 1, 3, 3);
                _collapsedStyle.margin = new RectOffset(
                    EditorStyles.helpBox.margin.left,
                    EditorStyles.helpBox.margin.right,
                    EditorStyles.helpBox.margin.top,
                    EditorStyles.helpBox.margin.bottom);
            }

            return _collapsedStyle;
        }

        void SetExpanded(bool expanded, TableContext context)
        {
            _expanded = expanded;
            if (context != null && context.Repaint != null)
                context.Repaint();
        }

        void InvokeDeferred()
        {
            Action deferred = _deferred;
            _deferred = null;
            if (deferred != null)
                deferred();
        }
    }
}
