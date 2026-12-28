using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 表格上方的命令条，和行列工具头分开。
    /// 模型不允许的操作不显示；当前没有选中目标时按钮仍在，只是不可点。排不下就换行。
    /// 列宽、行高改的是默认设置：确认后清掉该轴全部专属设置，新建和虚格也用这个默认值。
    /// 显示开关收在命令条下面，默认排成一行；表格区域变窄时按剩余宽度换行。以后新增的显示开关也走同一套排版。
    /// </summary>
    public class TableToolbar
    {
        const float SizeFieldWidth = 52f;
        const float SizeLabelGap = 2f;

        static readonly GUIContent AddRowContent = new GUIContent("添加行", "在表尾新增一行，新格子填入默认项");
        static readonly GUIContent AddColumnContent = new GUIContent("添加列", "给每一行追加一格，新格子填入默认项");
        static readonly GUIContent DuplicateRowContent = new GUIContent("复制行", "复制选中行");
        static readonly GUIContent DeleteRowContent = new GUIContent("删除行", "删除选中行");
        static readonly GUIContent DeleteColumnContent = new GUIContent("删除列", "删除选中列（较短的行若没有这一列则不变）");
        static readonly GUIContent ClearCellContent = new GUIContent("清空", "清空选中实格的全部字段");
        static readonly GUIContent ColumnWidthContent = new GUIContent("列宽", "清掉各列专属列宽，并把默认列宽设成这个值");
        static readonly GUIContent RowHeightContent = new GUIContent("行高", "清掉各行专属行高，并把默认行高设成这个值");
        static readonly GUIContent ForceDefaultContent = new GUIContent(
            "强制设置",
            "勾选后没有专属行高的行使用默认行高，不再被单元格内容高度抬高。");
        static readonly GUIContent AlwaysShowContent = new GUIContent(
            "始终显示输入框",
            "打开后每个格子都显示可编辑字段。关闭后只有选中的格子显示输入框，滚动更顺。");
        static readonly GUIContent ShowFieldNamesContent = new GUIContent(
            "单元格显示字段名",
            "打开后每个格子显示字段名。关闭后字段名改到左侧固定列，格子默认只显示值。");
        static readonly GUIContent SwapRowColumnContent = new GUIContent(
            "行列互换",
            "打开后行数据按列显示，列数据按行显示。格子仍按原来的行列保存。");
        static readonly GUIContent ExpandFieldsContent = new GUIContent(
            "按列展开字段",
            "打开后每条视图列拆成字段列，字段名显示在上方固定行。行列互换后展开的是视图列。");

        enum Command
        {
            AddRow,
            AddColumn,
            DuplicateRow,
            DeleteRow,
            DeleteColumn,
            ClearCell,
        }

        struct Entry
        {
            public GUIContent Content;
            public bool Enabled;
            public Command Command;
        }

        enum DisplayToggle
        {
            AlwaysShowFields,
            ShowFieldNamesInCell,
            SwapRowColumn,
            ExpandFieldsByColumn,
        }

        struct DisplayToggleEntry
        {
            public GUIContent Content;
            public bool Value;
            public DisplayToggle Kind;
        }

        float _width;

        public virtual void OnGUI(TableContext context)
        {
            if (context == null || context.Model == null || context.View == null)
                return;

            ITableModel model = context.Model;
            TableSelection selection = context.Selection;
            int rowCount = model.RowCount;
            int columnCount = model.ColumnCount;
            int selectedRow = selection != null ? selection.FocusRow : -1;
            int selectedColumn = selection != null ? selection.FocusColumn : -1;
            bool hasRow = selectedRow >= 0 && selectedRow < rowCount;
            bool hasColumn = selectedColumn >= 0 && selectedColumn < columnCount;
            bool hasCell = selection != null && selection.CountExistingSelected(model, 1) > 0;

            Entry[] entries = Build(model, hasRow, hasColumn, hasCell);
            try
            {
                TableView view = context.View;
                string rowTitle = view != null ? view.RowAxisTitle : "行";
                string columnTitle = view != null ? view.ColumnAxisTitle : "列";
                DrawWrapping(
                    context,
                    entries,
                    new GUIContent(rowCount + " " + rowTitle + " × " + columnCount + " " + columnTitle));
                DrawDisplayToggles(context);
            }
            finally
            {
                TypePool.root.Return(entries);
            }
        }

        void DrawDisplayToggles(TableContext context)
        {
            DisplayToggleEntry[] toggles = BuildDisplayToggles(context);
            if (toggles.Length == 0)
            {
                TypePool.root.Return(toggles);
                return;
            }

            float[] widths = null;
            int[] lineOf = null;
            try
            {
                GUIStyle buttonStyle = EditorStyles.miniButton;
                float gap = buttonStyle.margin.horizontal;
                if (gap < 2f)
                    gap = 4f;
                float rowGap = buttonStyle.margin.vertical;
                if (rowGap < 2f)
                    rowGap = 2f;
                float height = EditorGUIUtility.singleLineHeight;

                int count = toggles.Length;
                widths = TypePool.root.GetArray<float>(count);
                for (int i = 0; i < count; i++)
                    widths[i] = ToggleWidth(toggles[i].Content);

                float width = _width > 1f ? _width : Mathf.Max(1f, context.ViewWidth);
                lineOf = TypePool.root.GetArray<int>(count);
                int line = 0;
                float used = 0f;
                for (int i = 0; i < count; i++)
                {
                    if (used > 0f && used + gap + widths[i] > width)
                    {
                        line++;
                        used = 0f;
                    }

                    lineOf[i] = line;
                    used += (used > 0f ? gap : 0f) + widths[i];
                }

                int lineCount = line + 1;
                float totalHeight = lineCount * height + (lineCount - 1) * rowGap;
                Rect area = GUILayoutUtility.GetRect(0f, totalHeight, GUILayout.ExpandWidth(true));
                if (UnityEngine.Event.current.type == UnityEngine.EventType.Repaint && area.width > 1f && Mathf.Abs(area.width - _width) > 1f)
                {
                    _width = area.width;
                    if (context.Repaint != null)
                        context.Repaint();
                }

                for (int i = 0; i < count; i++)
                {
                    float x = area.x;
                    for (int previous = 0; previous < i; previous++)
                    {
                        if (lineOf[previous] != lineOf[i])
                            continue;
                        x += widths[previous] + gap;
                    }

                    float drawWidth = widths[i];
                    if (x + drawWidth > area.xMax)
                        drawWidth = Mathf.Max(1f, area.xMax - x);

                    Rect rect = new Rect(x, area.y + lineOf[i] * (height + rowGap), drawWidth, height);
                    bool shown = toggles[i].Value;
                    bool next = GUI.Toggle(rect, shown, toggles[i].Content);
                    if (next == shown)
                        continue;

                    ApplyDisplayToggle(context, toggles[i].Kind, next);
                    if (context.Repaint != null)
                        context.Repaint();
                }
            }
            finally
            {
                TypePool.root.Return(toggles);
                TypePool.root.Return(widths);
                TypePool.root.Return(lineOf);
            }
        }

        static DisplayToggleEntry[] BuildDisplayToggles(TableContext context)
        {
            TableView view = context != null ? context.View : null;
            TableCellView cell = view != null ? view.Cell : null;
            int count = 0;
            if (cell != null)
                count++;
            if (view != null)
                count += 3;

            DisplayToggleEntry[] entries = TypePool.root.GetArray<DisplayToggleEntry>(count);
            int index = 0;
            if (cell != null)
            {
                entries[index++] = new DisplayToggleEntry
                {
                    Content = AlwaysShowContent,
                    Value = cell.AlwaysShowFields,
                    Kind = DisplayToggle.AlwaysShowFields,
                };
            }

            if (view != null)
            {
                entries[index++] = new DisplayToggleEntry
                {
                    Content = ShowFieldNamesContent,
                    Value = view.ShowFieldNamesInCell,
                    Kind = DisplayToggle.ShowFieldNamesInCell,
                };
                entries[index++] = new DisplayToggleEntry
                {
                    Content = SwapRowColumnContent,
                    Value = view.SwapRowColumn,
                    Kind = DisplayToggle.SwapRowColumn,
                };
                entries[index++] = new DisplayToggleEntry
                {
                    Content = ExpandFieldsContent,
                    Value = view.ExpandFieldsByColumn,
                    Kind = DisplayToggle.ExpandFieldsByColumn,
                };
            }

            return entries;
        }

        static void ApplyDisplayToggle(TableContext context, DisplayToggle kind, bool value)
        {
            TableView view = context != null ? context.View : null;
            if (view == null)
                return;

            switch (kind)
            {
                case DisplayToggle.AlwaysShowFields:
                    if (view.Cell != null)
                        view.Cell.AlwaysShowFields = value;
                    break;
                case DisplayToggle.ShowFieldNamesInCell:
                    view.ShowFieldNamesInCell = value;
                    break;
                case DisplayToggle.SwapRowColumn:
                    view.SwapRowColumn = value;
                    break;
                case DisplayToggle.ExpandFieldsByColumn:
                    view.ExpandFieldsByColumn = value;
                    break;
            }
        }

        static Entry[] Build(ITableModel model, bool hasRow, bool hasColumn, bool hasCell)
        {
            int count = 0;
            if (model.CanInsertRow)
                count++;
            if (model.CanInsertColumn)
                count++;
            if (model.CanDuplicateRow)
                count++;
            if (model.CanDeleteRow)
                count++;
            if (model.CanDeleteColumn)
                count++;
            if (model.CanClearCell)
                count++;

            Entry[] entries = TypePool.root.GetArray<Entry>(count);
            int index = 0;
            if (model.CanInsertRow)
                entries[index++] = new Entry { Content = AddRowContent, Enabled = true, Command = Command.AddRow };
            if (model.CanInsertColumn)
                entries[index++] = new Entry { Content = AddColumnContent, Enabled = model.CanInsertColumn, Command = Command.AddColumn };
            if (model.CanDuplicateRow)
                entries[index++] = new Entry { Content = DuplicateRowContent, Enabled = hasRow, Command = Command.DuplicateRow };
            if (model.CanDeleteRow)
                entries[index++] = new Entry { Content = DeleteRowContent, Enabled = hasRow, Command = Command.DeleteRow };
            if (model.CanDeleteColumn)
                entries[index++] = new Entry { Content = DeleteColumnContent, Enabled = hasColumn, Command = Command.DeleteColumn };
            if (model.CanClearCell)
                entries[index++] = new Entry { Content = ClearCellContent, Enabled = hasCell, Command = Command.ClearCell };
            return entries;
        }

        void DrawWrapping(TableContext context, Entry[] entries, GUIContent sizeLabel)
        {
            GUIStyle buttonStyle = EditorStyles.miniButton;
            GUIStyle labelStyle = EditorStyles.miniLabel;
            float gap = buttonStyle.margin.horizontal;
            if (gap < 2f)
                gap = 4f;
            float rowGap = buttonStyle.margin.vertical;
            if (rowGap < 2f)
                rowGap = 2f;
            float height = buttonStyle.fixedHeight > 1f ? buttonStyle.fixedHeight : EditorGUIUtility.singleLineHeight;

            int count = entries.Length;
            float[] widths = TypePool.root.GetArray<float>(count);
            int[] lineOf = TypePool.root.GetArray<int>(count);
            try
            {
                for (int i = 0; i < count; i++)
                    widths[i] = buttonStyle.CalcSize(entries[i].Content).x;

                float labelWidth = labelStyle.CalcSize(sizeLabel).x;
                float sizeWidth = SizeBlockWidth(labelStyle, gap);
                float width = _width > 1f ? _width : Mathf.Max(1f, context.ViewWidth);
                int line = 0;
                float used = 0f;
                for (int i = 0; i < count; i++)
                {
                    if (used > 0f && used + gap + widths[i] > width)
                    {
                        line++;
                        used = 0f;
                    }

                    lineOf[i] = line;
                    used += (used > 0f ? gap : 0f) + widths[i];
                }

                int sizeLine = line;
                float buttonUsedOnSizeLine = count > 0 ? used : 0f;
                if (buttonUsedOnSizeLine > 0f && buttonUsedOnSizeLine + gap + sizeWidth > width)
                {
                    sizeLine = line + 1;
                    buttonUsedOnSizeLine = 0f;
                }

                float sizeLineUsed = buttonUsedOnSizeLine;
                if (sizeWidth > 0f)
                    sizeLineUsed += (buttonUsedOnSizeLine > 0f ? gap : 0f) + sizeWidth;

                int labelLine = sizeLine;
                if (!LineHasRoom(lineOf, widths, gap, width, labelWidth, labelLine, sizeLine, sizeLineUsed))
                    labelLine = LineHasRoom(lineOf, widths, gap, width, labelWidth, 0, sizeLine, sizeLineUsed) ? 0 : sizeLine + 1;

                int lineCount = Mathf.Max(sizeLine, labelLine) + 1;
                float totalHeight = lineCount * height + (lineCount - 1) * rowGap;
                Rect area = GUILayoutUtility.GetRect(0f, totalHeight, GUILayout.ExpandWidth(true));
                if (UnityEngine.Event.current.type == UnityEngine.EventType.Repaint && area.width > 1f && Mathf.Abs(area.width - _width) > 1f)
                {
                    _width = area.width;
                    if (context.Repaint != null)
                        context.Repaint();
                }

                for (int i = 0; i < count; i++)
                {
                    float x = area.x;
                    for (int previous = 0; previous < i; previous++)
                    {
                        if (lineOf[previous] != lineOf[i])
                            continue;
                        x += widths[previous] + gap;
                    }

                    Rect rect = new Rect(x, area.y + lineOf[i] * (height + rowGap), widths[i], height);
                    using (new EditorGUI.DisabledScope(!entries[i].Enabled))
                    {
                        if (GUI.Button(rect, entries[i].Content, buttonStyle))
                            Run(context.View, entries[i].Command);
                    }
                }

                float sizeX = area.x + buttonUsedOnSizeLine;
                if (buttonUsedOnSizeLine > 0f)
                    sizeX += gap;
                Rect sizeRect = new Rect(sizeX, area.y + sizeLine * (height + rowGap), sizeWidth, height);
                DrawSizeBlock(context, sizeRect, labelStyle, gap);

                float labelX = area.xMax - labelWidth;
                if (labelX < area.x)
                    labelX = area.x;
                Rect labelRect = new Rect(labelX, area.y + labelLine * (height + rowGap), labelWidth, height);
                GUI.Label(labelRect, sizeLabel, labelStyle);
            }
            finally
            {
                TypePool.root.Return(widths);
                TypePool.root.Return(lineOf);
            }
        }

        static float SizeBlockWidth(GUIStyle labelStyle, float gap)
        {
            return PairWidth(labelStyle, ColumnWidthContent)
                + gap + PairWidth(labelStyle, RowHeightContent)
                + gap + ForceToggleWidth();
        }

        static float ForceToggleWidth()
        {
            return ToggleWidth(ForceDefaultContent);
        }

        static float ToggleWidth(GUIContent content)
        {
            GUIStyle style = EditorStyles.toggle;
            float width = style.CalcSize(content).x;
            if (width < 1f)
                width = style.CalcSize(GUIContent.none).x + 4f + EditorStyles.miniLabel.CalcSize(content).x;
            return width;
        }

        static float PairWidth(GUIStyle labelStyle, GUIContent content)
        {
            return labelStyle.CalcSize(content).x + SizeLabelGap + SizeFieldWidth;
        }

        static void DrawSizeBlock(TableContext context, Rect rect, GUIStyle labelStyle, float gap)
        {
            if (context.Metrics == null)
                return;

            TableMetrics metrics = context.Metrics;
            float x = rect.x;
            x = DrawSizePair(context, x, rect.y, rect.height, labelStyle, ColumnWidthContent, Mathf.RoundToInt(metrics.ToolbarColumnWidth), true);
            x = DrawSizePair(context, x + gap, rect.y, rect.height, labelStyle, RowHeightContent, Mathf.RoundToInt(metrics.ToolbarRowHeight), false);
            DrawForceDefault(context, new Rect(x + gap, rect.y, ForceToggleWidth(), rect.height));
        }

        static void DrawForceDefault(TableContext context, Rect rect)
        {
            TableCellView cell = context.View != null ? context.View.Cell : null;
            if (cell == null)
                return;

            bool shown = cell.ForceDefaultRowHeight;
            bool next = GUI.Toggle(rect, shown, ForceDefaultContent);
            if (next == shown)
                return;

            cell.ForceDefaultRowHeight = next;
            if (context.Repaint != null)
                context.Repaint();
        }

        static float DrawSizePair(
            TableContext context,
            float x,
            float y,
            float height,
            GUIStyle labelStyle,
            GUIContent content,
            int shown,
            bool column)
        {
            float labelWidth = labelStyle.CalcSize(content).x;
            GUI.Label(new Rect(x, y, labelWidth, height), content, labelStyle);
            Rect field = new Rect(x + labelWidth + SizeLabelGap, y, SizeFieldWidth, height);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            int edited = EditorGUI.DelayedIntField(field, shown, EditorStyles.miniTextField);
            EditorGUI.indentLevel = indent;
            if (edited != shown)
            {
                if (column)
                    context.Metrics.SetUniformColumnWidth(edited);
                else
                    context.Metrics.SetUniformRowHeight(edited);
                if (context.Repaint != null)
                    context.Repaint();
            }

            return field.xMax;
        }

        static void Run(TableView view, Command command)
        {
            switch (command)
            {
                case Command.AddRow:
                    view.AddRow();
                    break;
                case Command.AddColumn:
                    view.AddColumn();
                    break;
                case Command.DuplicateRow:
                    view.DuplicateFocusedRow();
                    break;
                case Command.DeleteRow:
                    view.DeleteFocusedRow();
                    break;
                case Command.DeleteColumn:
                    view.DeleteFocusedColumn();
                    break;
                case Command.ClearCell:
                    view.ClearFocusedCell();
                    break;
            }
        }

        static bool LineHasRoom(
            int[] lineOf,
            float[] widths,
            float gap,
            float width,
            float labelWidth,
            int line,
            int sizeLine,
            float sizeLineUsed)
        {
            float used = line == sizeLine ? sizeLineUsed : LineUsed(lineOf, widths, gap, line);
            return width - used >= labelWidth + (used > 0f ? gap : 0f);
        }

        static float LineUsed(int[] lineOf, float[] widths, float gap, int line)
        {
            float used = 0f;
            for (int i = 0; i < lineOf.Length; i++)
            {
                if (lineOf[i] != line)
                    continue;
                used += (used > 0f ? gap : 0f) + widths[i];
            }

            return used;
        }
    }
}
