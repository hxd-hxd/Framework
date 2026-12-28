using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 通用表格外壳。负责冻结区、滚动、网格线、详情栏布局，以及把各部件拼起来。
    /// 不认识 SerializedProperty，也不画字段。单元格内容由 <see cref="TableCellView"/> 提供。
    /// 列号行固定在上方，只跟横向滚动。左侧固定列贴在数据区左边，只跟纵向滚动。
    /// 数据范围之外仍画出虚格，铺满滚动区域，并至少多留一行、一列。滚到下边缘或右边缘时再追加约一屏。
    /// 回到起点，或往回滚超过一条后，视口用不到的虚格收掉，只留看得到的再加一条缓冲。横轴和纵轴同一套规则。
    /// 虚格可以选中。第一次点击只选中；再次点击已选中的焦点虚格才创建。复制只取焦点格，清空和删除作用于已有实格。粘贴整格时，虚格会先创建再写入。只选中 1 格时粘贴焦点格；多选时把这一份剪贴板写到全部选中格。
    /// 连续选中的格子只在最外围画包围框。矩形选区可以从边框拖走：默认移动，按住 Ctrl 复制；目标已有数据时先确认再替换。
    /// 每个表格默认带详情栏。不需要时把 <see cref="Detail"/> 设为 null。
    /// 视图宽度达到 760 时详情在右侧，否则在下方。展开且在右侧时，可拖拽分隔线改变详情宽度。
    /// </summary>
    public class TableView
    {
        static GUIStyle _gridScrollStyle;

        readonly TableContext _context = new TableContext();
        Vector2 _scroll;
        Rect _scrollViewRect;
        bool _storeFrozenRects;
        int _viewRowCount;
        int _viewColumnCount;
        int _rowExtent;
        int _columnExtent;
        float _viewportWidth;
        float _viewportHeight;
        float _rowExtendScroll = -1f;
        float _columnExtendScroll = -1f;
        float _rowPeakScroll;
        float _columnPeakScroll;
        bool _rowExtendArmed = true;
        bool _columnExtendArmed = true;

        /// <summary>视口外多画几行几列，滚轮一格之内仍落在同一批控件上。</summary>
        const int VisibleOverscan = 4;
        int _visibleRowStart;
        int _visibleRowEnd;
        int _visibleColumnStart;
        int _visibleColumnEnd;
        bool _visibleRangeReady;
        int _editRow = -1;
        int _editColumn = -1;
        bool _editReady;
        int _contentGeneration;
        Rect _bodyArea;
        readonly List<int> _selectedRows = new List<int>();
        readonly List<int> _selectedColumns = new List<int>();
        readonly List<TableFixedColumn> _fixedColumns = new List<TableFixedColumn>(4);
        readonly List<TableFixedColumn> _visibleFixedColumns = new List<TableFixedColumn>(4);
        readonly List<float> _fixedColumnWidths = new List<float>(4);
        readonly List<Rect> _fixedColumnStrips = new List<Rect>(4);
        readonly List<Rect> _fixedColumnHeaderStrips = new List<Rect>(4);
        readonly TableFieldNameColumn _fieldNameColumn = new TableFieldNameColumn();
        readonly TableColumnLayout _columnLayout = new TableColumnLayout();
        Rect _fixedColumnsView;
        Rect _fieldNameView;

        const float DetailSideBySideWidth = 760f;
        public const float DetailDefaultWidth = 200f;
        public const float DetailMinWidth = 100f;
        const float DetailTableReserve = 160f;
        const float DetailCollapsedWidth = 22f;
        const float DetailSplitterThickness = 6f;
        const float DetailSplitterHotPad = 4f;

        float _detailWidth = DetailDefaultWidth;
        bool _detailWidthNeedsSave;
        bool _detailSplitterHover;
        bool _detailSplitterDragging;
        int _detailSplitterId;
        float _detailSplitterMouse;
        float _detailSplitterDragWidth;
        Rect _detailSplitterRect;

        public TableView()
        {
            Metrics = new TableMetrics();
            Selection = new TableSelection(Metrics);
            Pointer = new TablePointer(Metrics);
            Session = new TableEditSession();
            SelectionChrome = new TableSelectionChrome();
            RangeDrag = new TableRangeDrag(Selection, Metrics, SelectionChrome);

            Action repaint = () =>
            {
                if (Repaint != null)
                    Repaint();
            };
            Selection.Repaint = repaint;
            Pointer.Repaint = repaint;
            RangeDrag.Repaint = repaint;
            Selection.Changed += HandleSelectionChanged;
            Session.AfterMutate = AfterSessionMutate;
            Session.Repaint = repaint;
            Detail = new TableDetailView();
        }

        public ITableModel Model { get; set; }
        public TableDetailView Detail { get; set; }
        public TableCellView Cell { get; set; }
        public TableRowHeader RowHeader { get; set; }
        public TableColumnHeader ColumnHeader { get; set; }
        public TableCornerHeader CornerHeader { get; set; }
        public TableToolHeader RowTool { get; set; }
        public TableToolHeader ColumnTool { get; set; }
        public TableToolbar Toolbar { get; set; }
        public ITableClipboard Clipboard { get; set; }
        public ITableCellTransfer Transfer { get; set; }

        public TableMetrics Metrics { get; private set; }
        public TableSelection Selection { get; private set; }
        public TablePointer Pointer { get; private set; }
        public TableEditSession Session { get; private set; }
        public TableSelectionChrome SelectionChrome { get; set; }
        public TableRangeDrag RangeDrag { get; private set; }

        /// <summary>打开后每个格子显示字段名。关闭后字段名改到左侧固定列，格子默认只显示值。</summary>
        public bool ShowFieldNamesInCell { get; set; }

        bool _expandFieldsByColumn;

        /// <summary>打开后每条视图列拆成字段列。行列互换后展开的是当前视图列。</summary>
        public bool ExpandFieldsByColumn
        {
            get { return _expandFieldsByColumn; }
            set { SetExpandFieldsByColumn(value); }
        }

        public TableColumnLayout ColumnLayout
        {
            get { return _columnLayout; }
        }

        bool _swapRowColumn;

        /// <summary>打开后行显示成列、列显示成行。只改列表映射，不改资产里的行列数据。</summary>
        public bool SwapRowColumn
        {
            get { return _swapRowColumn; }
            set { SetSwapRowColumn(value); }
        }

        /// <summary>左侧行头当前使用的轴名称。互换后显示“列”。</summary>
        public string RowAxisTitle
        {
            get { return _swapRowColumn ? "列" : "行"; }
        }

        /// <summary>上方列头当前使用的轴名称。互换后显示“行”。</summary>
        public string ColumnAxisTitle
        {
            get { return _swapRowColumn ? "行" : "列"; }
        }

        /// <summary>右侧详情栏宽度。绘制时仍按当前窗口夹到最小宽度和上限之间。</summary>
        public float DetailWidth
        {
            get { return _detailWidth; }
            set { _detailWidth = value < DetailMinWidth ? DetailMinWidth : value; }
        }

        /// <summary>拖动分隔线结束后取走一次保存请求。没有待保存的宽度时返回 false。</summary>
        public bool TakeDetailWidthSave()
        {
            if (!_detailWidthNeedsSave)
                return false;
            _detailWidthNeedsSave = false;
            return true;
        }

        public Action Repaint { get; set; }

        public event Action onSelectionChanged;
        public event Action<GenericMenu, TableContext> onCellMenuPopulated;
        public event Action<GenericMenu, TableContext> onRowMenuPopulated;
        public event Action<GenericMenu, TableContext> onColumnMenuPopulated;

        /// <summary>格子上显示的文字和图标可以继续用。数据写回、撤销或换资产时再让它们失效。</summary>
        public void NotifyContentChanged()
        {
            _contentGeneration++;
        }

        /// <summary>鼠标在表头、行头或详情分隔线上时才需要跟着移动重画。</summary>
        public bool NeedsMouseMove(Vector2 mouse)
        {
            if (PointerOverHeaders || PointerOverResize)
                return true;
            if (Pointer != null)
            {
                if (Pointer.HeaderBandRect.height > 1f && Pointer.HeaderBandRect.Contains(mouse))
                    return true;
                if (Pointer.RowSlotRect.width > 1f && Pointer.RowSlotRect.Contains(mouse))
                    return true;
            }

            if (RangeDrag != null && RangeDrag.Active)
                return true;
            if (PointerOverSelectionBorder(mouse))
                return true;

            return _detailSplitterRect.height > 1f && _detailSplitterRect.Contains(mouse);
        }

        /// <summary>指针在表头上时需要连续重绘，工具内容才能跟着鼠标立刻出现。</summary>
        public bool PointerOverHeaders
        {
            get { return Pointer != null && Pointer.OverHeaders; }
        }

        /// <summary>指针在可拖拽的分割线上，或正在拖这条线改尺寸时，需要连续重绘。含行头、列头分隔线和详情栏竖线。</summary>
        public bool PointerOverResize
        {
            get { return _detailSplitterHover || _detailSplitterDragging || (Pointer != null && Pointer.OverResize); }
        }

        public void ClearSelection()
        {
            _scroll = Vector2.zero;
            _scrollViewRect = default(Rect);
            _rowExtent = 0;
            _columnExtent = 0;
            _rowExtendScroll = -1f;
            _columnExtendScroll = -1f;
            _rowPeakScroll = 0f;
            _columnPeakScroll = 0f;
            _rowExtendArmed = true;
            _columnExtendArmed = true;
            _visibleRangeReady = false;
            _editReady = false;
            if (Selection != null)
                Selection.Clear();
            if (Pointer != null)
                Pointer.EndDrag();
            if (RangeDrag != null)
                RangeDrag.EndDrag();
            ReleaseDetailSplitter();
            if (Detail != null)
                Detail.ResetScroll();
        }

        public void Draw(float viewWidth, bool expand)
        {
            if (Model == null || Cell == null)
                return;

            if (ColumnHeader == null)
                ColumnHeader = new TableColumnHeader();
            if (RowHeader == null)
                RowHeader = new TableRowHeader();
            EnsureFixedColumns();
            if (CornerHeader == null)
                CornerHeader = new TableCornerHeader();
            if (ColumnTool == null)
                ColumnTool = new TableToolHeader(TableAxis.Column);
            if (RowTool == null)
                RowTool = new TableToolHeader(TableAxis.Row);
            if (Toolbar == null)
                Toolbar = new TableToolbar();

            SyncDisplaySwap();
            Cell.ExpandFieldsByColumn = _expandFieldsByColumn;
            Cell.SyncContent(_contentGeneration);
            if (Cell.DeclaresContentRowHeight)
                Metrics.SetDeclaredRowHeight(Cell.PreferredRowHeight, Cell.ContentRowHeightAsFloor);
            else
                Metrics.ClearDeclaredRowHeight();
            Metrics.SetForceDefaultRowHeight(Cell.ForceDefaultRowHeight);
            int dataRowCount = Model.RowCount;
            int dataColumnCount = Model.ColumnCount;
            _viewRowCount = HoldFill(_viewRowCount, CommittedLineCount(dataRowCount, _viewportHeight, Metrics.UniformRowHeight, _rowExtent));
            _viewColumnCount = HoldFill(_viewColumnCount, CommittedLineCount(dataColumnCount, _viewportWidth, Metrics.DefaultViewColumnWidth, _columnExtent));
            Selection.Clamp(_viewRowCount, _viewColumnCount);
            Selection.SetViewSize(_viewRowCount, _viewColumnCount);
            Metrics.EnsureColumns(dataColumnCount);
            Metrics.EnsureRows(dataRowCount);
            RebuildColumnLayout();
            RefreshHoleOnlyRows();
            if (RowHeader != null)
                RowHeader.AxisTitleText = RowAxisTitle;
            ApplyFixedColumnWidths();
            BindContext(viewWidth);
            DrawArranged(viewWidth, expand);
        }

        /// <summary>按当前可见固定列申报宽度。行头始终占第一条。</summary>
        void EnsureFixedColumns()
        {
            _fixedColumns.Clear();
            if (RowHeader != null)
                _fixedColumns.Add(RowHeader);
            _fieldNameColumn.Bind(this);
            _fixedColumns.Add(_fieldNameColumn);
        }

        void ApplyFixedColumnWidths()
        {
            _visibleFixedColumns.Clear();
            _fixedColumnWidths.Clear();
            for (int i = 0; i < _fixedColumns.Count; i++)
            {
                TableFixedColumn column = _fixedColumns[i];
                if (column == null || !column.Visible)
                    continue;
                _visibleFixedColumns.Add(column);
                _fixedColumnWidths.Add(column.PreferredWidth(Model, _viewRowCount));
            }

            Metrics.SetFixedColumnWidths(_fixedColumnWidths);
        }

        public void AddRow()
        {
            int index = Model != null ? Model.RowCount : 0;
            InsertRow(index, "添加行", false);
        }

        public void AddColumn()
        {
            int index = Model != null ? Model.ColumnCount : 0;
            InsertColumn(index, "添加列", false);
        }

        public void DuplicateFocusedRow()
        {
            if (Selection == null || Selection.FocusRow < 0)
                return;
            DuplicateRow(Selection.FocusRow, "复制行", false);
        }

        public void DeleteFocusedRow()
        {
            if (Selection == null || Selection.FocusRow < 0)
                return;
            DeleteRow(Selection.FocusRow, "删除行", false);
        }

        public void DeleteFocusedColumn()
        {
            if (Selection == null || Selection.FocusColumn < 0)
                return;
            DeleteColumn(Selection.FocusColumn, "删除列", false);
        }

        public void ClearFocusedCell()
        {
            ClearSelectedCells("清空格子", false);
        }

        public void InsertRow(int index, string undoName, bool defer)
        {
            Mutate(undoName, defer, () =>
            {
                if (Model == null || !Model.CanInsertRow)
                    return;
                if (index < 0)
                    index = 0;
                if (index > Model.RowCount)
                    return;
                int focusColumn = Selection.FocusColumn;
                Model.InsertRow(index);
                Metrics.InsertRowSize(index);
                int columns = Model.ColumnCount;
                if (focusColumn < 0 || focusColumn >= columns)
                    focusColumn = columns > 0 ? 0 : -1;
                Selection.SetOnlyCell(index, focusColumn);
            });
        }

        public void InsertColumn(int index, string undoName, bool defer)
        {
            Mutate(undoName, defer, () =>
            {
                if (Model == null || !Model.CanInsertColumn)
                    return;
                if (index < 0)
                    index = 0;
                if (index > Model.ColumnCount)
                    return;
                int focusRow = Selection.FocusRow >= 0 ? Selection.FocusRow : 0;
                Model.InsertColumn(index);
                Metrics.InsertColumnSize(index);
                Metrics.InsertFieldColumnGroup(_columnLayout.StoredViewStart(index), FieldGroupCountForInsert(index));
                RebuildColumnLayout();
                Selection.SetOnlyCell(focusRow, index);
            });
        }

        public void DeleteRow(int row, string undoName, bool defer)
        {
            Mutate(undoName, defer, () =>
            {
                if (Model == null || !Model.CanDeleteRow || row < 0 || row >= Model.RowCount)
                    return;
                Model.DeleteRow(row);
                Metrics.RemoveRowSize(row);
                Selection.AfterDeleteRow(row, ViewRowCountNow());
            });
        }

        public void DeleteColumn(int column, string undoName, bool defer)
        {
            Mutate(undoName, defer, () =>
            {
                if (Model == null || !Model.CanDeleteColumn || column < 0 || column >= Model.ColumnCount)
                    return;
                Model.DeleteColumn(column);
                Metrics.RemoveColumnSize(column);
                Metrics.RemoveFieldColumnGroup(_columnLayout.StoredViewStart(column), _columnLayout.StoredFieldCount(column));
                RebuildColumnLayout();
                Selection.AfterDeleteColumn(column, ViewColumnCountNow());
            });
        }

        public void DuplicateRow(int row, string undoName, bool defer)
        {
            Mutate(undoName, defer, () =>
            {
                if (Model == null || !Model.CanDuplicateRow || row < 0 || row >= Model.RowCount)
                    return;
                int column = Selection.FocusColumn;
                Model.DuplicateRow(row);
                Metrics.DuplicateRowSize(row);
                Selection.SetOnlyCell(row, column);
            });
        }

        public void MoveRow(int from, int to, string undoName, bool defer)
        {
            Mutate(undoName, defer, () =>
            {
                if (Model == null || !Model.CanMoveRow)
                    return;
                if (from == to || from < 0 || to < 0 || from >= Model.RowCount || to >= Model.RowCount)
                    return;
                Model.MoveRow(from, to);
                Metrics.MoveRowSize(from, to);
                Selection.AfterMoveRow(from, to);
            });
        }

        public void MoveColumn(int from, int to, string undoName, bool defer)
        {
            Mutate(undoName, defer, () =>
            {
                if (Model == null || !Model.CanMoveColumn)
                    return;
                int count = Model.ColumnCount;
                if (from == to || from < 0 || to < 0 || from >= count || to >= count)
                    return;
                Model.MoveColumn(from, to);
                Metrics.MoveColumnSize(from, to);
                Metrics.MoveFieldColumnGroup(from, to, _columnLayout);
                RebuildColumnLayout();
                Selection.AfterMoveColumn(from, to);
            });
        }

        public void CreateCell(int row, int column, string undoName, bool defer)
        {
            Mutate(undoName, defer, () =>
            {
                if (Model == null || !Model.CanCreateCell)
                    return;
                Model.CreateCell(row, column);
                Selection.SetOnlyCell(row, column);
            });
        }

        public void ClearCell(int row, int column, string undoName, bool defer)
        {
            Mutate(undoName, defer, () =>
            {
                if (Model == null || !Model.CanClearCell)
                    return;
                Model.ClearCell(row, column);
            });
        }

        public void DeleteCell(int row, int column, string undoName, bool defer)
        {
            Mutate(undoName, defer, () =>
            {
                if (Model == null || !Model.CanDeleteCell)
                    return;
                Model.DeleteCell(row, column);
            });
        }

        /// <summary>清空当前选中的全部实格。虚格跳过。</summary>
        public void ClearSelectedCells(string undoName, bool defer)
        {
            Mutate(undoName, defer, ClearSelectedCellsNow);
        }

        /// <summary>删除当前选中的全部实格。虚格跳过。列表格子从右往左删，避免列号被挤乱。</summary>
        public void DeleteSelectedCells(string undoName, bool defer)
        {
            Mutate(undoName, defer, DeleteSelectedCellsNow);
        }

        void ClearSelectedCellsNow()
        {
            if (Model == null || Selection == null || !Model.CanClearCell)
                return;

            Selection.CollectExistingSelected(Model, _selectedRows, _selectedColumns, 0);
            for (int i = 0; i < _selectedRows.Count; i++)
                Model.ClearCell(_selectedRows[i], _selectedColumns[i]);
        }

        void DeleteSelectedCellsNow()
        {
            if (Model == null || Selection == null || !Model.CanDeleteCell)
                return;

            Selection.CollectExistingSelected(Model, _selectedRows, _selectedColumns, 0);
            for (int i = _selectedRows.Count - 1; i >= 0; i--)
                Model.DeleteCell(_selectedRows[i], _selectedColumns[i]);
        }

        bool PointerOverSelectionBorder(Vector2 mouse)
        {
            if (RangeDrag == null || SelectionChrome == null || Transfer == null)
                return false;
            if (!RangeDrag.CanStart(true))
                return false;

            Rect viewport = Pointer != null ? Pointer.ScrollViewport : default(Rect);
            if (viewport.width <= 1f || viewport.height <= 1f || !viewport.Contains(mouse))
                return false;

            Rect origin = new Rect(
                viewport.x - _scroll.x + _bodyArea.x,
                viewport.y - _scroll.y + _bodyArea.y,
                _bodyArea.width,
                _bodyArea.height);
            return RangeDrag.HitBorder(mouse, origin);
        }

        void ApplyRangeDrop(TableRangeDrag.Drop drop)
        {
            if (Model == null || Transfer == null || Selection == null || Session == null)
                return;

            SerializedObject serializedObject = Session.SerializedObject;
            if (serializedObject != null && serializedObject.targetObject != null)
            {
                serializedObject.ApplyModifiedProperties();
                TableSerializedLookupCache.Invalidate();
            }

            string undoName = drop.Copy ? "复制格子" : "移动格子";
            Session.Defer(undoName, () =>
            {
                if (Model == null || Transfer == null || Selection == null)
                    return;
                if (DestHasForeignData(drop) &&
                    !EditorUtility.DisplayDialog("替换格子", "此处已有数据，是否替换它？", "确定", "取消"))
                    return;
                ApplyRangeDropNow(drop);
            });
        }

        bool DestHasForeignData(TableRangeDrag.Drop drop)
        {
            for (int row = drop.DestRowMin; row <= drop.DestRowMax; row++)
            {
                for (int column = drop.DestColumnMin; column <= drop.DestColumnMax; column++)
                {
                    if (!Model.HasCell(row, column))
                        continue;
                    if (row >= drop.SrcRowMin && row <= drop.SrcRowMax &&
                        column >= drop.SrcColumnMin && column <= drop.SrcColumnMax)
                        continue;
                    return true;
                }
            }

            return false;
        }

        void ApplyRangeDropNow(TableRangeDrag.Drop drop)
        {
            int rows = drop.SrcRowMax - drop.SrcRowMin + 1;
            int columns = drop.SrcColumnMax - drop.SrcColumnMin + 1;
            if (rows <= 0 || columns <= 0)
                return;

            int span = rows * columns;
            object[] snapshots = TypePool.root.GetArray<object>(span);
            bool[] hadCell = TypePool.root.GetArray<bool>(span);
            try
            {
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < columns; c++)
                    {
                        int srcRow = drop.SrcRowMin + r;
                        int srcColumn = drop.SrcColumnMin + c;
                        int index = r * columns + c;
                        hadCell[index] = Model.HasCell(srcRow, srcColumn);
                        if (hadCell[index] && Transfer.CanTransfer(srcRow, srcColumn))
                            snapshots[index] = Transfer.Capture(srcRow, srcColumn);
                    }
                }

                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < columns; c++)
                    {
                        int destRow = drop.DestRowMin + r;
                        int destColumn = drop.DestColumnMin + c;
                        int index = r * columns + c;
                        if (hadCell[index] && !Model.HasCell(destRow, destColumn) && Model.CanCreateCell)
                            Model.CreateCell(destRow, destColumn);
                    }
                }

                if (!drop.Copy)
                {
                    for (int r = 0; r < rows; r++)
                    {
                        for (int c = 0; c < columns; c++)
                        {
                            int srcRow = drop.SrcRowMin + r;
                            int srcColumn = drop.SrcColumnMin + c;
                            if (srcRow >= drop.DestRowMin && srcRow <= drop.DestRowMax &&
                                srcColumn >= drop.DestColumnMin && srcColumn <= drop.DestColumnMax)
                                continue;
                            ClearDroppedSource(srcRow, srcColumn);
                        }
                    }
                }

                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < columns; c++)
                    {
                        int destRow = drop.DestRowMin + r;
                        int destColumn = drop.DestColumnMin + c;
                        int index = r * columns + c;
                        if (!hadCell[index])
                            ClearDroppedSource(destRow, destColumn);
                    }
                }

                if (Session != null && Session.SerializedObject != null)
                    Session.SerializedObject.Update();

                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < columns; c++)
                    {
                        int destRow = drop.DestRowMin + r;
                        int destColumn = drop.DestColumnMin + c;
                        int index = r * columns + c;
                        if (hadCell[index] && snapshots[index] != null && Model.HasCell(destRow, destColumn))
                            Transfer.Apply(destRow, destColumn, snapshots[index]);
                    }
                }

                Selection.SelectRange(
                    drop.DestRowMin,
                    drop.DestColumnMin,
                    drop.DestRowMax,
                    drop.DestColumnMax,
                    drop.FocusRow,
                    drop.FocusColumn);
                NotifyContentChanged();
            }
            finally
            {
                TypePool.root.Return(snapshots);
                TypePool.root.Return(hadCell);
            }
        }

        void ClearDroppedSource(int row, int column)
        {
            if (!Model.HasCell(row, column))
                return;
            if (Model.CanClearCell)
                Model.ClearCell(row, column);
            else if (Model.CanDeleteCell)
                Model.DeleteCell(row, column);
        }

        /// <summary>记下哪些行至少有一个实格。整行都是虚格时，行高改走默认设置。</summary>
        void RefreshHoleOnlyRows()
        {
            if (Metrics == null || Model == null)
                return;

            int rowCount = Model.RowCount;
            int columnCount = Model.ColumnCount;
            Metrics.EnsureRows(rowCount);
            for (int row = 0; row < rowCount; row++)
            {
                bool hasReal = false;
                for (int column = 0; column < columnCount; column++)
                {
                    if (!Model.HasCell(row, column))
                        continue;
                    hasReal = true;
                    break;
                }

                Metrics.SetRowHasRealCell(row, hasReal);
            }
        }

        void BindContext(float viewWidth)
        {
            _context.View = this;
            _context.Model = Model;
            _context.Metrics = Metrics;
            _context.Selection = Selection;
            _context.Pointer = Pointer;
            _context.Session = Session;
            _context.Repaint = Repaint;
            _context.ViewWidth = viewWidth;
            _context.ViewRowCount = _viewRowCount;
            if (UnityEngine.Event.current.type == UnityEngine.EventType.Layout || !_editReady)
            {
                _editRow = Selection != null ? Selection.FocusRow : -1;
                _editColumn = Selection != null ? Selection.FocusColumn : -1;
                _editReady = true;
            }

            _context.EditRow = _editRow;
            _context.EditColumn = _editColumn;
            _context.ContentGeneration = _contentGeneration;
            if (Repaint != null)
                Session.Repaint = Repaint;
        }

        void AfterSessionMutate()
        {
            ClampSelection();
            // 粘贴、清空这类延后写入发生在绘制之后。窗口末尾的 Apply 这时已经看不到改动，必须主动让只读格子的显示缓存失效。
            NotifyContentChanged();
        }

        void ClampSelection()
        {
            Selection.Clamp(ViewRowCountNow(), ViewColumnCountNow());
        }

        void SetSwapRowColumn(bool swap)
        {
            if (_swapRowColumn == swap)
                return;

            // 工具栏在网格前面绘制。这一帧先记下开关，下一帧再改映射，避免同一帧里行列数量对不上。
            _swapRowColumn = swap;
            ResetViewAfterAxisChange();
        }

        void SetExpandFieldsByColumn(bool expand)
        {
            if (_expandFieldsByColumn == expand)
                return;

            _expandFieldsByColumn = expand;
            ResetViewAfterAxisChange();
        }

        void ResetViewAfterAxisChange()
        {
            if (Selection != null)
                Selection.Clear();

            _viewRowCount = 0;
            _viewColumnCount = 0;
            _rowExtent = 0;
            _columnExtent = 0;
            _visibleRangeReady = false;

            NotifyContentChanged();
            if (Repaint != null)
                Repaint();
        }

        void RebuildColumnLayout()
        {
            int viewColumns = _viewColumnCount > 0 ? _viewColumnCount : (Model != null ? Model.ColumnCount + 1 : 1);
            _columnLayout.Rebuild(_expandFieldsByColumn, viewColumns, Cell);
            if (Metrics != null)
            {
                Metrics.BindLayout(_columnLayout, _expandFieldsByColumn);
                Metrics.EnsureFieldColumns(Mathf.Max(_columnLayout.LayoutCount, _columnLayout.StoredLayoutCount));
            }
        }

        int FieldGroupCountForInsert(int index)
        {
            if (_columnLayout.ViewCount <= 0)
                return 1;
            if (index >= 0 && index < _columnLayout.ViewCount)
                return _columnLayout.StoredFieldCount(index);
            return _columnLayout.TypicalStoredFieldCount();
        }

        void SyncDisplaySwap()
        {
            TableDisplayModel display = Model as TableDisplayModel;
            if (display != null)
                display.Swapped = _swapRowColumn;
            if (Selection != null)
                Selection.SwapRowColumn = _swapRowColumn;
        }

        ITablePadRows PadRowsSource()
        {
            TableDisplayModel display = Model as TableDisplayModel;
            if (display != null)
                return display.Source as ITablePadRows;
            return Model as ITablePadRows;
        }

        int ViewRowCountNow()
        {
            if (_viewRowCount > 0)
                return _viewRowCount;
            return Model != null ? Model.RowCount + 1 : 1;
        }

        int ViewColumnCountNow()
        {
            if (_viewColumnCount > 0)
                return _viewColumnCount;
            return Model != null ? Model.ColumnCount + 1 : 1;
        }

        /// <summary>
        /// 可见区域刚好差一行时保持当前数量，避免滚动条出现后又缩回去、来回重绘。
        /// </summary>
        static int HoldFill(int current, int desired)
        {
            if (current > desired && current - desired == 1)
                return current;
            return desired;
        }

        void NoteViewport(Rect scrollRect, int rowCount, int columnCount)
        {
            // 行高已经含正文末尾那 4 像素。再加一次会让算出的底边比真实滚动尽头远，纵轴永远触不到边缘。
            float contentWidth = Metrics.ColumnContentWidth(columnCount);
            float contentHeight = Metrics.RowsContentHeight(rowCount);
            float clientWidth;
            float clientHeight;
            ScrollClientSize(scrollRect, contentWidth, contentHeight, out clientWidth, out clientHeight);
            if (clientWidth > 1f)
                _viewportWidth = clientWidth;
            if (clientHeight > 1f)
                _viewportHeight = clientHeight;

            ConsiderEdgeExtend(clientWidth, clientHeight, contentWidth, contentHeight, rowCount, columnCount);
            int nextRows = HoldFill(_viewRowCount, CommittedLineCount(Model.RowCount, _viewportHeight, Metrics.UniformRowHeight, _rowExtent));
            int nextColumns = HoldFill(_viewColumnCount, CommittedLineCount(Model.ColumnCount, _viewportWidth, Metrics.DefaultViewColumnWidth, _columnExtent));
            if ((nextRows != _viewRowCount || nextColumns != _viewColumnCount) && Repaint != null)
                Repaint();
        }

        /// <summary>
        /// 铺满视口、并至少比数据多一格。滚到边缘后记在 extent 里的行数或列数可以更多。
        /// </summary>
        static int CommittedLineCount(int dataCount, float viewport, float defaultSize, int extent)
        {
            int minimum = TableMetrics.ViewLineCount(dataCount, viewport, defaultSize);
            if (extent > minimum)
                return extent;
            return minimum;
        }

        /// <summary>
        /// 只有用户把滚动推到当前内容边缘才追加约一屏。追加后先解除武装，内容变长后不再算在边缘，避免每帧继续加长。
        /// 往回滚超过一条时，把视口外用不到的虚格收掉，只留看得见的再加一条缓冲。
        /// </summary>
        void ConsiderEdgeExtend(
            float clientWidth,
            float clientHeight,
            float contentWidth,
            float contentHeight,
            int rowCount,
            int columnCount)
        {
            ConsiderAxis(
                true,
                Model.RowCount,
                rowCount,
                clientHeight,
                contentHeight,
                _scroll.y,
                Metrics.UniformRowHeight,
                ref _rowExtent,
                ref _rowExtendArmed,
                ref _rowExtendScroll,
                ref _rowPeakScroll);
            ConsiderAxis(
                false,
                Model.ColumnCount,
                columnCount,
                clientWidth,
                contentWidth,
                _scroll.x,
                Metrics.DefaultViewColumnWidth,
                ref _columnExtent,
                ref _columnExtendArmed,
                ref _columnExtendScroll,
                ref _columnPeakScroll);
        }

        void ConsiderAxis(
            bool rows,
            int dataCount,
            int viewCount,
            float client,
            float content,
            float scroll,
            float defaultSize,
            ref int extent,
            ref bool armed,
            ref float extendScroll,
            ref float peakScroll)
        {
            if (client <= 1f)
                return;

            float stride = defaultSize + TableMetrics.GridLine;
            int cover = 0;
            if (stride > 1f)
                cover = Mathf.CeilToInt(client / stride);
            int page = Mathf.Max(1, cover);
            int minimum = TableMetrics.ViewLineCount(dataCount, client, defaultSize);
            if (viewCount < minimum)
                viewCount = minimum;

            // 回到起点一定收。中途往回超过一条再收，避免滚动条抖动一两像素就把刚加上的一屏清掉。
            bool reduced = false;
            bool atStart = scroll <= 0.5f;
            bool retreated = stride > 1f && peakScroll - scroll >= stride;
            if (atStart || retreated)
            {
                int needed = LinesNeeded(rows, dataCount, client, defaultSize, scroll);
                if (viewCount > needed)
                {
                    extent = needed;
                    armed = true;
                    extendScroll = scroll;
                    reduced = true;
                }

                peakScroll = scroll;
            }
            else if (scroll > peakScroll)
            {
                peakScroll = scroll;
            }

            if (reduced)
                return;

            float maxScroll = content - client;
            bool atEnd = maxScroll > 1f && scroll >= maxScroll - 2f && scroll > 0.5f;
            if (!atEnd)
                armed = true;
            else if (armed && scroll > extendScroll + 0.5f)
            {
                extent = viewCount + page;
                armed = false;
                extendScroll = scroll;
            }
        }

        /// <summary>
        /// 当前滚动位置下要保留的行数或列数：视口能看到的，再加一条缓冲。不少于铺满视口且比数据多一格。
        /// </summary>
        int LinesNeeded(bool rows, int dataCount, float viewport, float defaultSize, float scroll)
        {
            int minimum = TableMetrics.ViewLineCount(dataCount, viewport, defaultSize);
            if (viewport <= 1f || scroll <= 0.5f)
                return minimum;

            float stride = defaultSize + TableMetrics.GridLine;
            if (stride <= 1f)
                return minimum;

            float keepThrough = scroll + viewport + stride;
            int count = minimum;
            float content = AxisContent(rows, count);
            int limit = count + 100000;
            while (count < limit && content + 0.5f < keepThrough)
            {
                float size = rows ? Metrics.RowHeight(count) : Metrics.ColumnWidth(count);
                content += size + TableMetrics.GridLine;
                count++;
            }

            return count;
        }

        float AxisContent(bool rows, int count)
        {
            if (rows)
                return Metrics.RowsContentHeight(count);
            return Metrics.ColumnContentWidth(count);
        }

        void HandleSelectionChanged()
        {
            if (onSelectionChanged != null)
                onSelectionChanged();
        }

        void Mutate(string undoName, bool defer, Action mutate)
        {
            if (Session == null)
                return;
            if (defer)
                Session.Defer(undoName, mutate);
            else
                Session.Commit(undoName, mutate);
        }

        void DrawGrid(bool expand)
        {
            if (Cell != null)
                Cell.ExpandFieldsByColumn = _expandFieldsByColumn;
            RebuildColumnLayout();
            ApplyFixedColumnWidths();
            int rowCount = _viewRowCount;
            int columnCount = _viewColumnCount;
            Pointer.EnsureHeaderRects(rowCount, columnCount);
            Pointer.RefreshHover(UnityEngine.Event.current.mousePosition, _scroll, rowCount, columnCount);
            Pointer.HandleWheel(ref _scroll);
            HandleCellWheel(rowCount, columnCount);
            Pointer.BeginResizeHoverScan();
            Pointer.BeginInsertHoverScan();

            float bodyHeight = Metrics.RowsContentHeight(rowCount);
            float frozenHeight = Metrics.CurrentFrozenHeight;
            float scrollHeight = Mathf.Max(60f, Mathf.Clamp(frozenHeight + bodyHeight + 8f, 150f, 460f) - frozenHeight);
            bool live = UnityEngine.Event.current.type != UnityEngine.EventType.Layout && UnityEngine.Event.current.type != UnityEngine.EventType.Used;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(expand));
            Rect headerBand = GUILayoutUtility.GetRect(0f, 100000f, frozenHeight, frozenHeight, GUILayout.ExpandWidth(true));
            EditorGUILayout.BeginHorizontal(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(expand));
            Rect rowSlot = expand
                ? GUILayoutUtility.GetRect(Metrics.FrozenWidth, Metrics.FrozenWidth, 60f, 100000f, GUILayout.ExpandHeight(true))
                : GUILayoutUtility.GetRect(Metrics.FrozenWidth, scrollHeight, GUILayout.Width(Metrics.FrozenWidth), GUILayout.Height(scrollHeight));

            // IMGUI 滚动条不区分左右键。横条、竖条上的右键必须在 BeginScrollView 之前吃掉，否则会被当成左键拖动或翻页。
            if (_scrollViewRect.width > 2f && _scrollViewRect.height > 2f)
                HandleScrollbarMenu(_scrollViewRect, rowCount, columnCount);

            if (expand)
            {
                _scroll = GUILayout.BeginScrollView(
                    _scroll,
                    false,
                    false,
                    GUI.skin.horizontalScrollbar,
                    GUI.skin.verticalScrollbar,
                    GridScrollStyle(),
                    GUILayout.ExpandWidth(true),
                    GUILayout.ExpandHeight(true));
            }
            else
            {
                _scroll = GUILayout.BeginScrollView(
                    _scroll,
                    false,
                    false,
                    GUI.skin.horizontalScrollbar,
                    GUI.skin.verticalScrollbar,
                    GridScrollStyle(),
                    GUILayout.ExpandWidth(true),
                    GUILayout.Height(scrollHeight));
            }

            DrawBody(rowCount, columnCount);
            GUILayout.EndScrollView();

            Rect scrollRect = default(Rect);
            bool haveScrollRect = live && UnityEngine.Event.current.type != UnityEngine.EventType.Used;
            if (haveScrollRect)
            {
                scrollRect = GUILayoutUtility.GetLastRect();
                haveScrollRect = scrollRect.width > 2f && scrollRect.height > 2f;
                if (haveScrollRect)
                {
                    _scrollViewRect = scrollRect;
                    Pointer.ScrollViewport = scrollRect;
                    NoteViewport(scrollRect, rowCount, columnCount);
                    HandleCornerMenu(scrollRect, rowCount, columnCount);
                }
            }
            else if (UnityEngine.Event.current.type == UnityEngine.EventType.Layout)
            {
                Rect layoutRect = GUILayoutUtility.GetLastRect();
                if (layoutRect.width > 2f && layoutRect.height > 2f)
                    _scrollViewRect = layoutRect;
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();

            DrawFrozenHeaders(rowCount, columnCount, headerBand, rowSlot, scrollRect, haveScrollRect, live);
            Selection.SetHitGeometry(_scroll, Pointer.ColumnHeaderView, Pointer.RowHeaderView, Pointer.ScrollViewport);
            if (RangeDrag != null)
            {
                RangeDrag.Update(ref _scroll);
                TableRangeDrag.Drop drop;
                if (RangeDrag.TryTakeDrop(out drop))
                    ApplyRangeDrop(drop);
            }

            Pointer.UpdateReorder((column, from, to) =>
            {
                if (Model == null || from < 0 || to < 0)
                    return;
                if (column)
                {
                    if (from < Model.ColumnCount && to < Model.ColumnCount)
                        MoveColumn(from, to, "移动列", false);
                }
                else if (from < Model.RowCount && to < Model.RowCount)
                {
                    MoveRow(from, to, "移动行", false);
                }
            });
            if (RangeDrag == null || !RangeDrag.Active)
                Selection.UpdateDrag(Model, (row, column) => CreateCell(row, column, "创建格子", false));
            Pointer.EndResizeHoverScan();
            Pointer.EndInsertHoverScan();
        }

        void DrawBody(int rowCount, int columnCount)
        {
            UpdateVisibleRange(rowCount, columnCount);
            float stripWidth = Metrics.ColumnContentWidth(columnCount);
            float contentHeight = Metrics.RowsContentHeight(rowCount);
            Rect area = GUILayoutUtility.GetRect(
                stripWidth,
                contentHeight,
                GUILayout.Width(stripWidth),
                GUILayout.Height(contentHeight));
            _bodyArea = area;
            if (RangeDrag != null)
            {
                RangeDrag.AllocateControl();
                RangeDrag.HandlePress(area, RangeDrag.CanStart(Transfer != null));
            }

            int rowStart = _visibleRowStart;
            int rowEnd = _visibleRowEnd;
            int columnStart = _visibleColumnStart;
            int columnEnd = _visibleColumnEnd;
            if (rowStart >= rowEnd || columnStart >= columnEnd)
                return;

            float columnsFrom = Metrics.ColumnOffset(columnStart);
            float columnsTo = Metrics.ColumnOffset(columnEnd);
            float xOrigin = area.x + columnsFrom;
            float visibleWidth = Mathf.Max(0f, columnsTo - columnsFrom);
            float y = area.y + Metrics.RowOffset(rowStart);
            Rect emphasizedHorizontal = default(Rect);
            bool hasEmphasizedHorizontal = false;
            for (int r = rowStart; r < rowEnd; r++)
            {
                float rowHeight = Metrics.RowHeight(r);
                float x = xOrigin;
                Rect emphasizedVertical = default(Rect);
                bool hasEmphasizedVertical = false;
                for (int c = columnStart; c < columnEnd; c++)
                {
                    bool exists = Model.HasCell(r, c);
                    int fieldStart = _columnLayout.ViewStart(c);
                    int fieldCount = _columnLayout.MappedFieldCount(c);
                    for (int field = 0; field < fieldCount; field++)
                    {
                        int layoutColumn = fieldStart + field;
                        float columnWidth = Metrics.FieldColumnWidth(layoutColumn);
                        DrawDataCell(r, c, field, new Rect(x, y, columnWidth, rowHeight), exists);
                        x += columnWidth;
                        Rect line = new Rect(x, y, TableMetrics.GridLine, rowHeight);
                        PaintVerticalGridLine(line, layoutColumn, false);
                        if (Pointer.IsResizeDividerDragging(layoutColumn, true))
                        {
                            emphasizedVertical = line;
                            hasEmphasizedVertical = true;
                        }

                        x += TableMetrics.GridLine;
                    }
                }

                if (hasEmphasizedVertical)
                    DrawEmphasizedDivider(emphasizedVertical, true);
                y += rowHeight;
                if (visibleWidth > 0f)
                {
                    Rect rowLine = new Rect(xOrigin, y, visibleWidth, TableMetrics.GridLine);
                    PaintHorizontalGridLine(rowLine, r, false);
                    if (Pointer.IsResizeDividerDragging(r, false))
                    {
                        emphasizedHorizontal = rowLine;
                        hasEmphasizedHorizontal = true;
                    }
                }

                y += TableMetrics.GridLine;
            }

            if (hasEmphasizedHorizontal)
                DrawEmphasizedDivider(emphasizedHorizontal, false);

            DrawSelectionChrome(area, rowStart, rowEnd, columnStart, columnEnd);
        }

        void DrawSelectionChrome(Rect area, int rowStart, int rowEnd, int columnStart, int columnEnd)
        {
            if (SelectionChrome == null || Selection == null)
                return;

            SelectionChrome.DrawSelection(Selection, Metrics, area, rowStart, rowEnd, columnStart, columnEnd);
            if (RangeDrag != null && RangeDrag.CanStart(Transfer != null))
            {
                Rect bounds;
                if (RangeDrag.TrySelectionBounds(area, out bounds))
                    SelectionChrome.AddBorderCursor(bounds);
            }

            if (RangeDrag == null || !RangeDrag.Dragging)
                return;

            Rect dest;
            if (RangeDrag.TryDestBounds(area, out dest))
                SelectionChrome.DrawDropPreview(dest);
            SelectionChrome.DrawTooltip(UnityEngine.Event.current.mousePosition, RangeDrag.Tooltip);
        }

        /// <summary>
        /// 只在 Layout 时按滚动位置重算可见范围。同一帧后面的滚轮、重绘沿用这份范围，控件编号才不会错位。
        /// </summary>
        void UpdateVisibleRange(int rowCount, int columnCount)
        {
            if (UnityEngine.Event.current.type != UnityEngine.EventType.Layout && _visibleRangeReady)
                return;

            _visibleRowStart = 0;
            _visibleColumnStart = 0;
            _visibleRowEnd = rowCount;
            _visibleColumnEnd = columnCount;
            if (rowCount > 0 && columnCount > 0 && _viewportWidth > 1f && _viewportHeight > 1f)
            {
                int rowAt = LineIndexAt(_scroll.y, rowCount, false);
                int rowAtEnd = LineIndexAt(_scroll.y + _viewportHeight, rowCount, false);
                int columnAt = LineIndexAt(_scroll.x, columnCount, true);
                int columnAtEnd = LineIndexAt(_scroll.x + _viewportWidth, columnCount, true);
                _visibleRowStart = Mathf.Max(0, rowAt - VisibleOverscan);
                _visibleRowEnd = Mathf.Min(rowCount, rowAtEnd + 1 + VisibleOverscan);
                _visibleColumnStart = Mathf.Max(0, columnAt - VisibleOverscan);
                _visibleColumnEnd = Mathf.Min(columnCount, columnAtEnd + 1 + VisibleOverscan);
            }

            _visibleRangeReady = true;
        }

        int LineIndexAt(float position, int count, bool column)
        {
            if (count <= 0)
                return 0;
            if (position <= 0f)
                return 0;

            float cursor = 0f;
            for (int i = 0; i < count; i++)
            {
                float size = column ? Metrics.ColumnWidth(i) : Metrics.RowHeight(i);
                cursor += size + TableMetrics.GridLine;
                if (position < cursor)
                    return i;
            }

            return count - 1;
        }

        /// <summary>指针停在内容溢出的默认格子上时，滚轮只滚格子，不带动整张表。</summary>
        void HandleCellWheel(int rowCount, int columnCount)
        {
            UnityEngine.Event current = UnityEngine.Event.current;
            if (current == null || current.type != UnityEngine.EventType.ScrollWheel)
                return;
            if (Cell == null || Model == null)
                return;

            Rect viewport = Pointer.ScrollViewport;
            if (viewport.width <= 1f || viewport.height <= 1f || !viewport.Contains(current.mousePosition))
                return;

            float localX = current.mousePosition.x - viewport.x + _scroll.x;
            float localY = current.mousePosition.y - viewport.y + _scroll.y;
            int layoutColumn = _expandFieldsByColumn
                ? _columnLayout.LayoutColumnAt(localX, Metrics)
                : LineIndexAt(localX, columnCount, true);
            int column = _expandFieldsByColumn ? _columnLayout.ViewColumnOf(layoutColumn) : layoutColumn;
            int fieldIndex = _expandFieldsByColumn ? _columnLayout.FieldIndexOf(layoutColumn) : 0;
            int row = LineIndexAt(localY, rowCount, false);
            if (row < 0 || column < 0 || row >= rowCount || column >= columnCount)
                return;
            if (!Model.HasCell(row, column))
                return;

            Rect rect = new Rect(
                viewport.x - _scroll.x + (_expandFieldsByColumn ? Metrics.FieldColumnOffset(layoutColumn) : Metrics.ColumnOffset(column)),
                viewport.y - _scroll.y + Metrics.RowOffset(row),
                _expandFieldsByColumn ? Metrics.FieldColumnWidth(layoutColumn) : Metrics.ColumnWidth(column),
                Metrics.RowHeight(row));
            if (!rect.Contains(current.mousePosition))
                return;

            _context.Row = row;
            _context.Column = column;
            _context.FieldIndex = fieldIndex;
            _context.Rect = rect;
            _context.Exists = true;
            Cell.TryHandleWheel(_context);
        }

        void DrawDataCell(int row, int column, int fieldIndex, Rect rect, bool exists)
        {
            _context.Row = row;
            _context.Column = column;
            _context.FieldIndex = fieldIndex;
            _context.Rect = rect;
            _context.Exists = exists;

            if (exists)
                Cell.Prepare(_context);

            bool blocked = Cell.BlocksSelection(_context);
            bool onField = exists && Cell.PointerOnField(_context);
            if (RangeDrag == null || !RangeDrag.Active)
                Selection.PressCell(rect, row, column, blocked, onField);

            UnityEngine.Event current = UnityEngine.Event.current;
            if (current.type == UnityEngine.EventType.MouseDown && rect.Contains(current.mousePosition))
            {
                SerializedTableClipboard serialClipboard = Clipboard as SerializedTableClipboard;
                if (serialClipboard != null)
                    serialClipboard.ClearDetailField();
            }

            if (current.type == UnityEngine.EventType.MouseDown && current.button == 1 && rect.Contains(current.mousePosition))
            {
                ShowCellMenu(row, column);
                current.Use();
            }
            else if (exists && current.type == UnityEngine.EventType.ContextClick && rect.Contains(current.mousePosition))
            {
                // 格子菜单已在右键按下时弹出，吃掉 ContextClick，避免字段再弹出一套菜单。
                current.Use();
            }

            if (exists)
                Cell.OnGUI(_context);
            else
                Cell.OnGUIEmpty(_context);
        }

        void DrawFrozenHeaders(
            int rowCount,
            int columnCount,
            Rect headerBand,
            Rect rowSlot,
            Rect scrollRect,
            bool haveScrollRect,
            bool live)
        {
            Rect scrollSlot = haveScrollRect
                ? scrollRect
                : new Rect(
                    rowSlot.xMax,
                    rowSlot.y,
                    Mathf.Max(1f, headerBand.xMax - rowSlot.xMax),
                    Mathf.Max(1f, rowSlot.height));
            float clientWidth;
            float clientHeight;
            ScrollClientSize(scrollSlot, Metrics.ColumnContentWidth(columnCount), Metrics.RowsContentHeight(rowCount), out clientWidth, out clientHeight);

            float toolBand = TableMetrics.GridLine + TableMetrics.ToolSize;
            float nameBandY = headerBand.y + toolBand;
            float nameBandHeight = Mathf.Max(TableMetrics.GridLine, headerBand.yMax - nameBandY);
            float columnHeaderBandHeight = _expandFieldsByColumn
                ? TableMetrics.GridLine + TableMetrics.ColHeaderHeight
                : nameBandHeight;
            float fieldNameBandY = nameBandY + columnHeaderBandHeight;
            float fieldNameBandHeight = _expandFieldsByColumn
                ? Mathf.Max(0f, headerBand.yMax - fieldNameBandY)
                : 0f;
            float rowToolWidth = TableMetrics.GridLine + TableMetrics.ToolSize;
            Rect columnToolView = new Rect(scrollSlot.x, headerBand.y, clientWidth, toolBand);
            Rect columnView = new Rect(scrollSlot.x, nameBandY, clientWidth, columnHeaderBandHeight);
            _fieldNameView = _expandFieldsByColumn
                ? new Rect(scrollSlot.x, fieldNameBandY, clientWidth, fieldNameBandHeight)
                : default(Rect);
            Rect rowToolView = new Rect(rowSlot.x, scrollSlot.y, rowToolWidth, clientHeight);
            Rect toolCorner = new Rect(rowSlot.x, headerBand.y, rowToolWidth, toolBand);
            Rect rowHead = new Rect(rowSlot.x, nameBandY, rowToolWidth, nameBandHeight);
            LayoutFixedColumnRects(rowSlot, headerBand, scrollSlot, clientHeight, toolBand, nameBandY, nameBandHeight);
            Rect rowView = FindRowHeaderStrip();
            Rect fixedView = _fixedColumnsView.width > 1f ? _fixedColumnsView : rowView;
            _storeFrozenRects = live;
            if (live)
            {
                Pointer.ColumnHeaderView = columnView;
                Pointer.RowHeaderView = rowView;
                Pointer.FixedColumnsView = fixedView;
                Pointer.ColumnToolView = columnToolView;
                Pointer.RowToolView = rowToolView;
                Pointer.HeaderBandRect = headerBand;
                Pointer.RowSlotRect = rowSlot;
            }

            float extraWidth = headerBand.xMax - columnView.xMax;
            if (extraWidth > 0.5f)
                EditorGUI.DrawRect(new Rect(columnView.xMax, headerBand.y, extraWidth, headerBand.height), TableChrome.HeaderColor());
            float extraHeight = rowSlot.yMax - fixedView.yMax;
            if (extraHeight > 0.5f)
            {
                EditorGUI.DrawRect(
                    new Rect(rowSlot.x, fixedView.yMax, Mathf.Max(rowSlot.width, fixedView.xMax - rowSlot.x), extraHeight),
                    TableChrome.HeaderColor());
            }

            DrawFrozenFixedHeaders(toolCorner, rowHead);
            float scrollX = Mathf.Round(_scroll.x);
            float scrollY = Mathf.Round(_scroll.y);

            GUI.BeginGroup(columnToolView);
            try
            {
                DrawColumnToolStrip(columnCount, scrollX);
            }
            finally
            {
                GUI.EndGroup();
            }

            GUI.BeginGroup(columnView);
            try
            {
                DrawColumnHeaderStrip(columnCount, scrollX);
            }
            finally
            {
                GUI.EndGroup();
            }

            if (_expandFieldsByColumn && _fieldNameView.height > 1f)
            {
                GUI.BeginGroup(_fieldNameView);
                try
                {
                    DrawFieldNameStrip(columnCount, scrollX);
                }
                finally
                {
                    GUI.EndGroup();
                }
            }

            GUI.BeginGroup(rowToolView);
            try
            {
                DrawRowToolStrip(rowCount, scrollY);
            }
            finally
            {
                GUI.EndGroup();
            }

            for (int i = 0; i < _visibleFixedColumns.Count; i++)
            {
                Rect strip = _fixedColumnStrips[i];
                GUI.BeginGroup(strip);
                try
                {
                    DrawFixedColumnStrip(_visibleFixedColumns[i], i, rowCount, scrollY, strip.width);
                }
                finally
                {
                    GUI.EndGroup();
                }
            }

            DrawInsertDividerHighlight(columnView, fixedView, rowCount, columnCount, scrollX, scrollY);
            DrawHotColumnAddButtons(columnToolView, Model.ColumnCount, scrollX, Model.CanInsertColumn);
            DrawHotRowAddButtons(rowToolView, Model.RowCount, scrollY);
        }

        void LayoutFixedColumnRects(
            Rect rowSlot,
            Rect headerBand,
            Rect scrollSlot,
            float clientHeight,
            float toolBand,
            float nameBandY,
            float nameBandHeight)
        {
            _fixedColumnStrips.Clear();
            _fixedColumnHeaderStrips.Clear();
            float x = rowSlot.x + TableMetrics.GridLine + TableMetrics.ToolSize;
            int count = _visibleFixedColumns.Count;
            for (int i = 0; i < count; i++)
            {
                float width = Metrics.FixedColumnWidth(i);
                float stripWidth = TableMetrics.GridLine + width + TableMetrics.GridLine;
                _fixedColumnStrips.Add(new Rect(x, scrollSlot.y, stripWidth, clientHeight));
                _fixedColumnHeaderStrips.Add(new Rect(x, nameBandY, stripWidth, nameBandHeight));
                x += TableMetrics.GridLine + width;
            }

            if (count > 0)
            {
                Rect first = _fixedColumnStrips[0];
                Rect last = _fixedColumnStrips[count - 1];
                _fixedColumnsView = new Rect(first.x, first.y, last.xMax - first.x, first.height);
            }
            else
                _fixedColumnsView = default(Rect);
        }

        Rect FindRowHeaderStrip()
        {
            for (int i = 0; i < _visibleFixedColumns.Count; i++)
            {
                if (_visibleFixedColumns[i] == RowHeader)
                    return _fixedColumnStrips[i];
            }

            return _fixedColumnsView;
        }

        void DrawFrozenFixedHeaders(Rect toolCorner, Rect rowHead)
        {
            EditorGUI.DrawRect(toolCorner, TableChrome.HeaderColor());
            EditorGUI.DrawRect(rowHead, TableChrome.HeaderColor());

            for (int i = 0; i < _visibleFixedColumns.Count; i++)
            {
                TableFixedColumn column = _visibleFixedColumns[i];
                Rect headerStrip = _fixedColumnHeaderStrips[i];
                Rect toolStrip = new Rect(headerStrip.x, toolCorner.y, headerStrip.width, toolCorner.height);
                EditorGUI.DrawRect(toolStrip, TableChrome.HeaderColor());
                if (column.UsesCornerHeader)
                {
                    DrawFrozenCorner(headerStrip);
                    continue;
                }

                Rect inner = new Rect(
                    headerStrip.x + TableMetrics.GridLine,
                    headerStrip.y + TableMetrics.GridLine,
                    Mathf.Max(0f, Metrics.FixedColumnWidth(i)),
                    Mathf.Max(0f, headerStrip.height - TableMetrics.GridLine * 2f));
                _context.Row = -1;
                _context.Column = -1;
                _context.Rect = inner.width > 1f && inner.height > 1f ? inner : headerStrip;
                column.OnHeaderGUI(_context);
                PaintFixedHeaderGrid(headerStrip);
            }
        }

        void DrawFrozenCorner(Rect nameCorner)
        {
            Rect inner = new Rect(
                nameCorner.x + TableMetrics.GridLine,
                nameCorner.y + TableMetrics.GridLine,
                Mathf.Max(0f, nameCorner.width - TableMetrics.GridLine * 2f),
                Mathf.Max(0f, nameCorner.height - TableMetrics.GridLine * 2f));
            _context.Row = -1;
            _context.Column = -1;
            _context.Rect = inner.width > 1f && inner.height > 1f ? inner : nameCorner;
            if (CornerHeader != null)
            {
                bool blocked = CornerHeader.BlocksSelection(_context);
                if (Selection != null)
                    Selection.PressAll(nameCorner, blocked);
                CornerHeader.OnGUI(_context);
            }
            else
                EditorGUI.DrawRect(nameCorner, TableChrome.HeaderColor());

            PaintFixedHeaderGrid(nameCorner);
        }

        static void PaintFixedHeaderGrid(Rect nameCorner)
        {
            EditorGUI.DrawRect(new Rect(nameCorner.x, nameCorner.y, nameCorner.width, TableMetrics.GridLine), TableChrome.GridLineColor());
            EditorGUI.DrawRect(new Rect(nameCorner.x, nameCorner.yMax - TableMetrics.GridLine, nameCorner.width, TableMetrics.GridLine), TableChrome.GridLineColor());
            EditorGUI.DrawRect(new Rect(nameCorner.x, nameCorner.y, TableMetrics.GridLine, nameCorner.height), TableChrome.GridLineColor());
            EditorGUI.DrawRect(new Rect(nameCorner.xMax - TableMetrics.GridLine, nameCorner.y, TableMetrics.GridLine, nameCorner.height), TableChrome.GridLineColor());
        }

        void DrawColumnToolStrip(int columnCount, float scrollX)
        {
            EditorGUI.DrawRect(new Rect(0f, 0f, 100000f, TableMetrics.GridLine + TableMetrics.ToolSize), TableChrome.HeaderColor());
            int start = Mathf.Clamp(_visibleColumnStart, 0, columnCount);
            int end = Mathf.Clamp(_visibleColumnEnd, start, columnCount);
            float x = -scrollX + Metrics.ColumnOffset(start);
            for (int c = start; c < end; c++)
            {
                float columnWidth = Metrics.ColumnWidth(c);
                _context.Row = -1;
                _context.Column = c;
                _context.Rect = new Rect(x, TableMetrics.GridLine, columnWidth, TableMetrics.ToolSize);
                ColumnTool.OnGUI(_context);
                x += columnWidth + TableMetrics.GridLine;
            }
        }

        void DrawRowToolStrip(int rowCount, float scrollY)
        {
            EditorGUI.DrawRect(new Rect(0f, 0f, TableMetrics.GridLine + TableMetrics.ToolSize, 100000f), TableChrome.HeaderColor());
            int start = Mathf.Clamp(_visibleRowStart, 0, rowCount);
            int end = Mathf.Clamp(_visibleRowEnd, start, rowCount);
            float y = -scrollY + Metrics.RowOffset(start);
            for (int r = start; r < end; r++)
            {
                float rowHeight = Metrics.RowHeight(r);
                _context.Row = r;
                _context.Column = -1;
                _context.Rect = new Rect(TableMetrics.GridLine, y, TableMetrics.ToolSize, rowHeight);
                RowTool.OnGUI(_context);
                y += rowHeight + TableMetrics.GridLine;
            }
        }

        void DrawHotColumnAddButtons(Rect columnToolView, int columnCount, float scrollX, bool rowsExist)
        {
            if (!Model.CanInsertColumn || ColumnTool == null)
                return;
            int hot = Pointer.HotColumn;
            if (hot < 0 || hot >= columnCount)
                return;

            float x = -scrollX;
            for (int c = 0; c < hot; c++)
                x += Metrics.ColumnWidth(c) + TableMetrics.GridLine;

            float width = Metrics.ColumnWidth(hot);
            float size = TableMetrics.ToolButtonSize;
            float leftLine = x - TableMetrics.GridLine * 0.5f;
            float rightLine = leftLine + width + TableMetrics.GridLine;
            float y = TableMetrics.GridLine + (TableMetrics.ToolSize - size) * 0.5f;
            int index = hot;
            // 右缘裁在列表内，避免加号画进滚动条。左缘留出半个按钮，让它完整落在冻结表头上。
            float overhang = size * 0.5f + TableMetrics.GridLine;
            Rect clip = columnToolView;
            clip.x -= overhang;
            clip.width += overhang;
            GUI.BeginGroup(clip);
            try
            {
                Rect before = new Rect(leftLine - size * 0.5f + overhang, y, size, size);
                Rect after = new Rect(rightLine - size * 0.5f + overhang, y, size, size);
                Pointer.ConsiderInsertDivider(before, index - 1, true);
                Pointer.ConsiderInsertDivider(after, index, true);
                ColumnTool.DrawInsertButton(
                    before,
                    ColumnTool.InsertBeforeContent,
                    rowsExist,
                    () => InsertColumn(index, "插入列", false));
                ColumnTool.DrawInsertButton(
                    after,
                    ColumnTool.InsertAfterContent,
                    rowsExist,
                    () => InsertColumn(index + 1, "插入列", false));
            }
            finally
            {
                GUI.EndGroup();
            }
        }

        void DrawHotRowAddButtons(Rect rowToolView, int rowCount, float scrollY)
        {
            if (!Model.CanInsertRow || RowTool == null)
                return;
            int hot = Pointer.HotRow;
            if (hot < 0 || hot >= rowCount)
                return;

            float y = -scrollY;
            for (int r = 0; r < hot; r++)
                y += Metrics.RowHeight(r) + TableMetrics.GridLine;

            float rowHeight = Metrics.RowHeight(hot);
            float size = TableMetrics.ToolButtonSize;
            float x = (rowToolView.width - size) * 0.5f;
            float topLine = y - TableMetrics.GridLine * 0.5f;
            float bottomLine = y + rowHeight + TableMetrics.GridLine * 0.5f;
            int index = hot;
            float overhang = size * 0.5f + TableMetrics.GridLine;
            Rect clip = rowToolView;
            clip.y -= overhang;
            clip.height += overhang;
            GUI.BeginGroup(clip);
            try
            {
                Rect before = new Rect(x, topLine - size * 0.5f + overhang, size, size);
                Rect after = new Rect(x, bottomLine - size * 0.5f + overhang, size, size);
                Pointer.ConsiderInsertDivider(before, index - 1, false);
                Pointer.ConsiderInsertDivider(after, index, false);
                RowTool.DrawInsertButton(
                    before,
                    RowTool.InsertBeforeContent,
                    true,
                    () => InsertRow(index, "插入行", false));
                RowTool.DrawInsertButton(
                    after,
                    RowTool.InsertAfterContent,
                    true,
                    () => InsertRow(index + 1, "插入行", false));
            }
            finally
            {
                GUI.EndGroup();
            }
        }

        void DrawColumnHeaderStrip(int columnCount, float scrollX)
        {
            float width = Metrics.ColumnContentWidth(columnCount);
            int start = Mathf.Clamp(_visibleColumnStart, 0, columnCount);
            int end = Mathf.Clamp(_visibleColumnEnd, start, columnCount);
            float x = -scrollX + Metrics.ColumnOffset(start);
            EditorGUI.DrawRect(new Rect(-scrollX, 0f, width, TableMetrics.GridLine), TableChrome.GridLineColor());
            Rect emphasizedVertical = default(Rect);
            bool hasEmphasizedVertical = false;
            bool allowResize = !_expandFieldsByColumn;
            for (int c = start; c < end; c++)
            {
                float columnWidth = Metrics.ColumnWidth(c);
                Rect rect = new Rect(x, TableMetrics.GridLine, columnWidth, TableMetrics.ColHeaderHeight);
                if (_storeFrozenRects)
                    Pointer.SetColumnHeaderRect(c, ToFrozenSpace(Pointer.ColumnHeaderView, rect));

                _context.Row = 0;
                _context.Column = c;
                _context.FieldIndex = 0;
                _context.Rect = rect;
                UnityEngine.Event current = UnityEngine.Event.current;
                if (current.type == UnityEngine.EventType.MouseDown && current.button == 1 && rect.Contains(current.mousePosition))
                {
                    ShowColumnMenu(c);
                    current.Use();
                }

                bool blocked = ColumnHeader.BlocksSelection(_context);
                Selection.PressColumn(rect, c, blocked);
                ColumnHeader.OnGUI(_context);
                Pointer.DrawDragMarker(rect, c, true);

                x += columnWidth;
                Rect line = new Rect(x, TableMetrics.GridLine, TableMetrics.GridLine, TableMetrics.ColHeaderHeight);
                PaintVerticalGridLine(line, c, allowResize);
                if (allowResize && Pointer.IsResizeDividerDragging(c, true))
                {
                    emphasizedVertical = line;
                    hasEmphasizedVertical = true;
                }

                x += TableMetrics.GridLine;
            }

            if (!_expandFieldsByColumn)
                EditorGUI.DrawRect(new Rect(-scrollX, TableMetrics.GridLine + TableMetrics.ColHeaderHeight, width, TableMetrics.GridLine), TableChrome.GridLineColor());
            if (hasEmphasizedVertical)
                DrawEmphasizedDivider(emphasizedVertical, true);
        }

        void DrawFieldNameStrip(int columnCount, float scrollX)
        {
            float width = Metrics.FieldColumnContentWidth(_columnLayout.LayoutCount);
            int startView = Mathf.Clamp(_visibleColumnStart, 0, columnCount);
            int endView = Mathf.Clamp(_visibleColumnEnd, startView, columnCount);
            int start = _columnLayout.ViewStart(startView);
            int end = endView < columnCount ? _columnLayout.ViewStart(endView) : _columnLayout.LayoutCount;
            float x = -scrollX + Metrics.FieldColumnOffset(start);
            EditorGUI.DrawRect(new Rect(-scrollX, 0f, width, TableMetrics.GridLine), TableChrome.GridLineColor());
            Rect emphasizedVertical = default(Rect);
            bool hasEmphasizedVertical = false;
            GUIStyle style = FieldNameHeaderStyle();
            for (int layout = start; layout < end; layout++)
            {
                int view = _columnLayout.ViewColumnOf(layout);
                int field = _columnLayout.FieldIndexOf(layout);
                float columnWidth = Metrics.FieldColumnWidth(layout);
                Rect rect = new Rect(x, TableMetrics.GridLine, columnWidth, TableMetrics.FieldNameRowHeight);
                EditorGUI.DrawRect(rect, TableChrome.HeaderColor());
                GUI.Label(rect, _columnLayout.FieldName(view, field), style);

                UnityEngine.Event current = UnityEngine.Event.current;
                if (current.type == UnityEngine.EventType.MouseDown && current.button == 1 && rect.Contains(current.mousePosition))
                {
                    ShowFieldColumnMenu(layout);
                    current.Use();
                }

                x += columnWidth;
                Rect line = new Rect(x, TableMetrics.GridLine, TableMetrics.GridLine, TableMetrics.FieldNameRowHeight);
                PaintFieldVerticalGridLine(line, layout, true);
                if (Pointer.IsResizeDividerDragging(layout, true))
                {
                    emphasizedVertical = line;
                    hasEmphasizedVertical = true;
                }

                x += TableMetrics.GridLine;
            }

            EditorGUI.DrawRect(new Rect(-scrollX, TableMetrics.GridLine + TableMetrics.FieldNameRowHeight, width, TableMetrics.GridLine), TableChrome.GridLineColor());
            if (hasEmphasizedVertical)
                DrawEmphasizedDivider(emphasizedVertical, true);
        }

        static GUIStyle _fieldNameHeaderStyle;

        static GUIStyle FieldNameHeaderStyle()
        {
            if (_fieldNameHeaderStyle == null)
            {
                _fieldNameHeaderStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    clipping = TextClipping.Clip
                };
            }

            return _fieldNameHeaderStyle;
        }

        void DrawFixedColumnStrip(TableFixedColumn column, int visibleIndex, int rowCount, float scrollY, float viewWidth)
        {
            if (column == null)
                return;

            bool rowHeader = column == RowHeader;
            int start = Mathf.Clamp(_visibleRowStart, 0, rowCount);
            int end = Mathf.Clamp(_visibleRowEnd, start, rowCount);
            float y = -scrollY + Metrics.RowOffset(start);
            float contentWidth = Metrics.FixedColumnWidth(visibleIndex);
            float right = TableMetrics.GridLine + contentWidth;
            Rect emphasizedHorizontal = default(Rect);
            bool hasEmphasizedHorizontal = false;
            for (int r = start; r < end; r++)
            {
                float rowHeight = Metrics.RowHeight(r);
                PaintVerticalGridLine(new Rect(0f, y, TableMetrics.GridLine, rowHeight), -1, false);
                Rect rect = new Rect(TableMetrics.GridLine, y, contentWidth, rowHeight);
                if (rowHeader && _storeFrozenRects)
                    Pointer.SetRowHeaderRect(r, ToFrozenSpace(Pointer.RowHeaderView, rect));

                _context.Row = r;
                _context.Column = 0;
                _context.Rect = rect;
                if (rowHeader)
                {
                    UnityEngine.Event current = UnityEngine.Event.current;
                    if (current.type == UnityEngine.EventType.MouseDown && current.button == 1 && rect.Contains(current.mousePosition))
                    {
                        ShowRowMenu(r);
                        current.Use();
                    }

                    bool blocked = column.BlocksSelection(_context);
                    Selection.PressRow(rect, r, blocked);
                    column.OnGUI(_context);
                    Pointer.DrawDragMarker(rect, r, false);
                }
                else
                    column.OnGUI(_context);

                PaintVerticalGridLine(new Rect(right, y, TableMetrics.GridLine, rowHeight), -1, false);
                y += rowHeight;
                Rect line = new Rect(0f, y, viewWidth, TableMetrics.GridLine);
                PaintHorizontalGridLine(line, r, rowHeader);
                if (rowHeader && Pointer.IsResizeDividerDragging(r, false))
                {
                    emphasizedHorizontal = line;
                    hasEmphasizedHorizontal = true;
                }

                y += TableMetrics.GridLine;
            }

            if (hasEmphasizedHorizontal)
                DrawEmphasizedDivider(emphasizedHorizontal, false);
        }

        void PaintVerticalGridLine(Rect rect, int resizeColumn, bool allowResize)
        {
            EditorGUI.DrawRect(rect, TableChrome.GridLineColor());
            if (resizeColumn >= 0 && Pointer.IsResizeDividerDragging(resizeColumn, true))
                DrawEmphasizedDivider(rect, true);
            if (allowResize && resizeColumn >= 0)
                Pointer.HandleResize(rect, resizeColumn, true, TableMetrics.MinColumnWidth, TableMetrics.MaxColumnWidth);
        }

        void PaintFieldVerticalGridLine(Rect rect, int layoutColumn, bool allowResize)
        {
            EditorGUI.DrawRect(rect, TableChrome.GridLineColor());
            if (layoutColumn >= 0 && Pointer.IsResizeDividerDragging(layoutColumn, true))
                DrawEmphasizedDivider(rect, true);
            if (allowResize && layoutColumn >= 0)
                Pointer.HandleFieldResize(rect, layoutColumn, TableMetrics.MinColumnWidth, TableMetrics.MaxColumnWidth);
        }

        void PaintHorizontalGridLine(Rect rect, int resizeRow, bool allowResize)
        {
            EditorGUI.DrawRect(rect, TableChrome.GridLineColor());
            if (resizeRow >= 0 && Pointer.IsResizeDividerDragging(resizeRow, false))
                DrawEmphasizedDivider(rect, false);
            if (allowResize && resizeRow >= 0)
                Pointer.HandleResize(rect, resizeRow, false, TableMetrics.MinRowHeight, TableMetrics.MaxRowHeight);
        }

        void DrawEmphasizedDivider(Rect line, bool vertical)
        {
            EditorGUI.DrawRect(EmphasizeDivider(line, vertical), TableChrome.ResizeHoverColor());
        }

        /// <summary>
        /// 指针停在工具头加号上时，把该加号对准的分割线画成高亮。
        /// 只覆盖列头、行头和格子，不进入工具头。
        /// </summary>
        void DrawInsertDividerHighlight(
            Rect columnView,
            Rect rowView,
            int rowCount,
            int columnCount,
            float scrollX,
            float scrollY)
        {
            if (UnityEngine.Event.current.type != UnityEngine.EventType.Repaint)
                return;
            if (columnView.width < 1f || rowView.height < 1f)
                return;

            int index;
            bool column;
            if (!Pointer.TryGetInsertDivider(out index, out column))
                return;

            if (column)
            {
                if (index >= columnCount)
                    return;

                float localX = index < 0
                    ? -TableMetrics.GridLine
                    : Metrics.ColumnOffset(index) + Metrics.ColumnWidth(index);
                float lineX = columnView.x - scrollX + localX;
                if (lineX >= columnView.xMax || lineX + TableMetrics.GridLine <= columnView.x - TableMetrics.GridLine)
                    return;

                float height = rowView.yMax - columnView.y;
                if (height > 1f)
                    DrawEmphasizedDivider(new Rect(lineX, columnView.y, TableMetrics.GridLine, height), true);
                return;
            }

            if (index >= rowCount)
                return;

            float localY = index < 0
                ? -TableMetrics.GridLine
                : Metrics.RowOffset(index) + Metrics.RowHeight(index);
            float lineY = rowView.y - scrollY + localY;
            if (lineY >= rowView.yMax || lineY + TableMetrics.GridLine <= rowView.y - TableMetrics.GridLine)
                return;

            float contentRight = columnView.x - scrollX + Metrics.ColumnContentWidth(columnCount);
            float right = Mathf.Min(columnView.xMax, contentRight);
            float width = right - rowView.x;
            if (width > 1f)
                DrawEmphasizedDivider(new Rect(rowView.x, lineY, width, TableMetrics.GridLine), false);
        }

        static Rect EmphasizeDivider(Rect line, bool vertical)
        {
            float thickness = TableChrome.ResizeHoverThickness;
            if (vertical)
            {
                float extraWidth = (thickness - line.width) * 0.5f;
                return new Rect(line.x - extraWidth, line.y, thickness, line.height);
            }

            float extra = (thickness - line.height) * 0.5f;
            return new Rect(line.x, line.y - extra, line.width, thickness);
        }

        void ShowCellMenu(int row, int column)
        {
            Selection.FocusPointerCell(row, column);
            _context.Row = row;
            _context.Column = column;
            _context.Exists = Model.HasCell(row, column);
            GenericMenu menu = new GenericMenu();
            bool any = Cell != null && Cell.PopulateMenu(menu, _context);
            any = AddCellStructure(menu, row, column, _context.Exists, any);
            any = AddColumnStructure(menu, column, any);
            AddRowStructure(menu, row, any, false);
            if (onCellMenuPopulated != null)
                onCellMenuPopulated(menu, _context);
            AddPadRows(menu);
            menu.ShowAsContext();
        }

        void ShowColumnMenu(int column)
        {
            Selection.FocusPointerColumn(column);
            _context.Row = 0;
            _context.Column = column;
            GenericMenu menu = new GenericMenu();
            bool any = ColumnHeader != null && ColumnHeader.PopulateMenu(menu, _context);
            any = AddColumnStructure(menu, column, any);
            if (!_expandFieldsByColumn)
                AddColumnSizeMenu(menu, column, any);
            if (onColumnMenuPopulated != null)
                onColumnMenuPopulated(menu, _context);
            AddPadRows(menu);
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("设置列宽"));
            menu.ShowAsContext();
        }

        void ShowRowMenu(int row)
        {
            Selection.FocusPointerRow(row);
            _context.Row = row;
            _context.Column = 0;
            GenericMenu menu = new GenericMenu();
            bool any = RowHeader != null && RowHeader.PopulateMenu(menu, _context);
            any = AddRowStructure(menu, row, any, true);
            AddRowSizeMenu(menu, row, any);
            if (onRowMenuPopulated != null)
                onRowMenuPopulated(menu, _context);
            AddPadRows(menu);
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("设置行高"));
            menu.ShowAsContext();
        }

        bool AddCellStructure(GenericMenu menu, int row, int column, bool exists, bool any)
        {
            bool canCreate = Model.CanCreateCell;
            bool canClear = Model.CanClearCell;
            bool canDelete = Model.CanDeleteCell;
            int selectedCount = Selection != null ? Selection.CountExistingSelected(Model, 0) : 0;
            bool multi = selectedCount > 1;
            GUIContent clearContent = new GUIContent(multi ? "清空选中格" : "清空此格");
            GUIContent deleteContent = new GUIContent(multi ? "删除选中格" : "删除此格");
            string clearUndo = multi ? "清空选中格" : "清空格子";
            string deleteUndo = multi ? "删除选中格" : "删除格子";

            if (exists)
            {
                if (!canClear && !canDelete)
                    return any;
                if (any)
                    menu.AddSeparator("");
                if (canClear)
                    menu.AddItem(clearContent, false, () => ClearSelectedCells(clearUndo, true));
                if (canDelete)
                    menu.AddItem(deleteContent, false, () => DeleteSelectedCells(deleteUndo, true));
                return true;
            }

            if (!canCreate && !canClear && !canDelete)
                return any;
            if (any)
                menu.AddSeparator("");
            if (canCreate)
                menu.AddItem(new GUIContent("创建此格"), false, () => CreateCell(row, column, "创建格子", true));
            if (canClear)
            {
                if (selectedCount > 0)
                    menu.AddItem(clearContent, false, () => ClearSelectedCells(clearUndo, true));
                else
                    menu.AddDisabledItem(clearContent);
            }

            if (canDelete)
            {
                if (selectedCount > 0)
                    menu.AddItem(deleteContent, false, () => DeleteSelectedCells(deleteUndo, true));
                else
                    menu.AddDisabledItem(deleteContent);
            }

            return true;
        }

        bool AddColumnStructure(GenericMenu menu, int column, bool any)
        {
            if (Model == null || column < 0 || column >= Model.ColumnCount)
                return any;

            bool canInsert = Model.CanInsertColumn;
            bool canDelete = Model.CanDeleteColumn;
            if (!canInsert && !canDelete)
                return any;
            if (any)
                menu.AddSeparator("");
            if (canInsert)
            {
                menu.AddItem(new GUIContent("在左侧插入列"), false, () => InsertColumn(column, "插入列", true));
                menu.AddItem(new GUIContent("在右侧插入列"), false, () => InsertColumn(column + 1, "插入列", true));
            }

            if (canDelete)
                menu.AddItem(new GUIContent("删除此列"), false, () => DeleteColumn(column, "删除列", true));
            return true;
        }

        bool AddRowStructure(GenericMenu menu, int row, bool any, bool asRowMenu)
        {
            if (Model == null || row < 0 || row >= Model.RowCount)
                return any;

            bool canInsert = Model.CanInsertRow;
            bool canDuplicate = Model.CanDuplicateRow;
            bool canDelete = Model.CanDeleteRow;
            bool canMove = asRowMenu && Model.CanMoveRow;

            if (!asRowMenu)
            {
                if (!canInsert && !canDuplicate && !canDelete)
                    return any;
                if (any)
                    menu.AddSeparator("");
                if (canInsert)
                {
                    menu.AddItem(new GUIContent("在上方插入行"), false, () => InsertRow(row, "插入行", true));
                    menu.AddItem(new GUIContent("在下方插入行"), false, () => InsertRow(row + 1, "插入行", true));
                }

                if (canDuplicate)
                    menu.AddItem(new GUIContent("复制此行"), false, () => DuplicateRow(row, "复制行", true));
                if (canDelete)
                    menu.AddItem(new GUIContent("删除此行"), false, () => DeleteRow(row, "删除行", true));
                return true;
            }

            if (canInsert || canDuplicate)
            {
                if (any)
                    menu.AddSeparator("");
                any = true;
                if (canInsert)
                {
                    menu.AddItem(new GUIContent("在上方插入行"), false, () => InsertRow(row, "插入行", true));
                    menu.AddItem(new GUIContent("在下方插入行"), false, () => InsertRow(row + 1, "插入行", true));
                }

                if (canDuplicate)
                    menu.AddItem(new GUIContent("复制此行"), false, () => DuplicateRow(row, "复制行", true));
            }

            if (canMove)
            {
                if (any)
                    menu.AddSeparator("");
                any = true;
                int rowCount = Model.RowCount;
                if (row > 0)
                    menu.AddItem(new GUIContent("上移"), false, () => MoveRow(row, row - 1, "上移行", true));
                else
                    menu.AddDisabledItem(new GUIContent("上移"));
                if (row < rowCount - 1)
                    menu.AddItem(new GUIContent("下移"), false, () => MoveRow(row, row + 1, "下移行", true));
                else
                    menu.AddDisabledItem(new GUIContent("下移"));
            }

            if (canDelete)
            {
                if (any)
                    menu.AddSeparator("");
                menu.AddItem(new GUIContent("删除此行"), false, () => DeleteRow(row, "删除行", true));
                any = true;
            }

            return any;
        }

        void AddRowSizeMenu(GenericMenu menu, int row, bool any)
        {
            if (menu == null || Metrics == null || row < 0)
                return;
            if (any)
                menu.AddSeparator("");
            menu.AddItem(new GUIContent("设置行高"), false, () => OpenRowHeightWindow(row));
            if (Metrics.HasExclusiveRowHeight(row))
                menu.AddItem(new GUIContent("清除行高"), false, () => ClearExclusiveRowHeight(row));
            else
                menu.AddDisabledItem(new GUIContent("清除行高"));
        }

        void AddColumnSizeMenu(GenericMenu menu, int column, bool any)
        {
            if (menu == null || Metrics == null || column < 0)
                return;
            if (any)
                menu.AddSeparator("");
            menu.AddItem(new GUIContent("设置列宽"), false, () => OpenColumnWidthWindow(column));
            if (Metrics.HasExclusiveColumnWidth(column))
                menu.AddItem(new GUIContent("清除列宽"), false, () => ClearExclusiveColumnWidth(column));
            else
                menu.AddDisabledItem(new GUIContent("清除列宽"));
        }

        void OpenRowHeightWindow(int row)
        {
            if (Metrics == null || row < 0)
                return;
            float current = Metrics.RowHeight(row);
            TableSizeEditWindow.Open("设置行高", "行高", current, TableMetrics.MinRowHeight, TableMetrics.MaxRowHeight, height =>
            {
                if (Metrics == null)
                    return;
                Metrics.SetRowHeight(row, height);
                if (Repaint != null)
                    Repaint();
            });
        }

        void ShowFieldColumnMenu(int layoutColumn)
        {
            GenericMenu menu = new GenericMenu();
            AddFieldColumnSizeMenu(menu, layoutColumn, false);
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("设置列宽"));
            menu.ShowAsContext();
        }

        void AddFieldColumnSizeMenu(GenericMenu menu, int layoutColumn, bool any)
        {
            if (menu == null || Metrics == null || layoutColumn < 0)
                return;
            if (any)
                menu.AddSeparator("");
            menu.AddItem(new GUIContent("设置列宽"), false, () => OpenFieldColumnWidthWindow(layoutColumn));
            if (Metrics.HasExclusiveFieldColumnWidth(layoutColumn))
                menu.AddItem(new GUIContent("清除列宽"), false, () => ClearExclusiveFieldColumnWidth(layoutColumn));
            else
                menu.AddDisabledItem(new GUIContent("清除列宽"));
        }

        void OpenColumnWidthWindow(int column)
        {
            if (Metrics == null || column < 0)
                return;
            float current = Metrics.ColumnWidth(column);
            TableSizeEditWindow.Open("设置列宽", "列宽", current, TableMetrics.MinColumnWidth, TableMetrics.MaxColumnWidth, width =>
            {
                if (Metrics == null)
                    return;
                Metrics.SetColumnWidth(column, width);
                if (Repaint != null)
                    Repaint();
            });
        }

        void OpenFieldColumnWidthWindow(int layoutColumn)
        {
            if (Metrics == null || layoutColumn < 0)
                return;
            float current = Metrics.FieldColumnWidth(layoutColumn);
            TableSizeEditWindow.Open("设置列宽", "列宽", current, TableMetrics.MinColumnWidth, TableMetrics.MaxColumnWidth, width =>
            {
                if (Metrics == null)
                    return;
                Metrics.SetFieldColumnWidth(layoutColumn, width);
                if (Repaint != null)
                    Repaint();
            });
        }

        void ClearExclusiveFieldColumnWidth(int layoutColumn)
        {
            if (Metrics == null)
                return;
            Metrics.ClearFieldColumnWidth(layoutColumn);
            if (Repaint != null)
                Repaint();
        }

        void ClearExclusiveRowHeight(int row)
        {
            if (Metrics == null)
                return;
            Metrics.ClearRowHeight(row);
            if (Repaint != null)
                Repaint();
        }

        void ClearExclusiveColumnWidth(int column)
        {
            if (Metrics == null)
                return;
            Metrics.ClearColumnWidth(column);
            if (Repaint != null)
                Repaint();
        }

        /// <summary>锯齿列表长短不一时，右键可以补齐较短的行。别的模型没有这一项。</summary>
        void AddPadRows(GenericMenu menu)
        {
            ITablePadRows list = PadRowsSource();
            if (list == null || menu == null || _swapRowColumn)
                return;

            if (menu.GetItemCount() > 0)
                menu.AddSeparator("");
            if (Model.RowCount > 0 && !list.IsRectangular())
                menu.AddItem(new GUIContent("补齐较短的行"), false, () => Session.Defer("补齐行", list.PadRows));
            else
                menu.AddDisabledItem(new GUIContent("补齐较短的行"));
        }

        void HandleKeys()
        {
            UnityEngine.Event current = UnityEngine.Event.current;
            if (Clipboard != null &&
                (current.type == UnityEngine.EventType.ValidateCommand || current.type == UnityEngine.EventType.ExecuteCommand) &&
                (current.commandName == "Copy" || current.commandName == "Paste"))
            {
                // 详情栏字段有焦点时留给 Unity 自己的复制粘贴。格子上的字段仍走整格复制粘贴，并吃掉命令，避免字段把刚复制的整格覆盖掉。
                if (!DetailFieldHasKeyboard())
                    current.Use();
                return;
            }

            if ((current.type == UnityEngine.EventType.ValidateCommand || current.type == UnityEngine.EventType.ExecuteCommand) &&
                current.commandName == "SelectAll")
            {
                if (GUIUtility.keyboardControl != 0)
                    return;
                if (current.type == UnityEngine.EventType.ExecuteCommand && Selection != null)
                {
                    Selection.SelectAll();
                    if (Repaint != null)
                        Repaint();
                }

                current.Use();
                return;
            }

            if (current.type != UnityEngine.EventType.KeyDown)
                return;

            if (IsArrowKey(current.keyCode) && !current.alt)
            {
                Selection.Move(current.keyCode, _viewRowCount, _viewColumnCount, current.control || current.command, current.shift);
                RevealSelection();
                GUIUtility.keyboardControl = 0;
                EditorGUIUtility.editingTextField = false;
                current.Use();
                if (Repaint != null)
                    Repaint();
                return;
            }

            if ((current.control || current.command) && !current.alt && !current.shift)
            {
                // 详情栏字段有焦点时，Ctrl+C、Ctrl+V、Ctrl+A 由 Unity 的属性控件处理。格子里的字段不拦截整格复制粘贴。多选时粘贴写到全部选中格。
                if (DetailFieldHasKeyboard())
                    return;

                if (current.keyCode == KeyCode.A && Selection != null && GUIUtility.keyboardControl == 0)
                {
                    Selection.SelectAll();
                    current.Use();
                    if (Repaint != null)
                        Repaint();
                    return;
                }

                int row = Selection.FocusRow;
                int column = Selection.FocusColumn;
                if (current.keyCode == KeyCode.C && Clipboard != null && Clipboard.CanCopy(row, column))
                {
                    ReleaseFieldFocus();
                    Clipboard.Copy(row, column);
                    current.Use();
                    return;
                }

                string undoName;
                if (current.keyCode == KeyCode.V && Clipboard != null && row >= 0 && column >= 0 &&
                    Clipboard.CanPasteSelection(row, column, out undoName))
                {
                    ReleaseFieldFocus();
                    current.Use();
                    Session.Commit(undoName, () => Clipboard.PasteSelection(row, column));
                    return;
                }
            }

            if (GUIUtility.keyboardControl != 0)
                return;

            if ((current.control || current.command) && current.keyCode == KeyCode.D &&
                Model.CanDuplicateRow && Selection.FocusRow >= 0 && Selection.FocusRow < Model.RowCount)
            {
                int row = Selection.FocusRow;
                current.Use();
                DuplicateRow(row, "复制行", false);
                return;
            }

            if (current.alt || current.control || current.command || current.shift)
                return;

            // 退格清空选中实格，Delete 删除选中实格。格子里的输入框有焦点时不会走到这里。
            if (current.keyCode == KeyCode.Backspace && Model.CanClearCell)
            {
                int count = Selection.CountExistingSelected(Model, 0);
                if (count <= 0)
                    return;
                current.Use();
                ClearSelectedCells(count > 1 ? "清空选中格" : "清空格子", false);
                return;
            }

            if (current.keyCode == KeyCode.Delete && Model.CanDeleteCell)
            {
                int count = Selection.CountExistingSelected(Model, 0);
                if (count <= 0)
                    return;
                current.Use();
                DeleteSelectedCells(count > 1 ? "删除选中格" : "删除格子", false);
            }
        }

        bool DetailFieldHasKeyboard()
        {
            if (GUIUtility.keyboardControl == 0)
                return false;
            SerializedTableClipboard clipboard = Clipboard as SerializedTableClipboard;
            return clipboard != null && clipboard.DetailFieldActive;
        }

        static void ReleaseFieldFocus()
        {
            GUIUtility.keyboardControl = 0;
            EditorGUIUtility.editingTextField = false;
        }

        void RevealSelection()
        {
            const float padding = 6f;
            int row = Selection.FocusRow;
            Rect rowView = Pointer.RowHeaderView;
            if (row >= 0 && rowView.height > 1f)
            {
                float top = rowView.y - _scroll.y + Metrics.RowOffset(row);
                float bottom = top + Metrics.RowHeight(row);
                if (bottom > rowView.yMax - padding)
                    _scroll.y += bottom - (rowView.yMax - padding);
                if (top < rowView.y + padding)
                    _scroll.y -= (rowView.y + padding) - top;
            }

            int column = Selection.FocusColumn;
            Rect columnView = Pointer.ColumnHeaderView;
            if (column >= 0 && columnView.width > 1f)
            {
                float left = columnView.x - _scroll.x + Metrics.ColumnOffset(column);
                float right = left + Metrics.ColumnWidth(column);
                if (right > columnView.xMax - padding)
                    _scroll.x += right - (columnView.xMax - padding);
                if (left < columnView.x + padding)
                    _scroll.x -= (columnView.x + padding) - left;
            }

            if (_scroll.x < 0f)
                _scroll.x = 0f;
            if (_scroll.y < 0f)
                _scroll.y = 0f;
        }

        static readonly GUIContent CornerMenuTip = new GUIContent(string.Empty, "右键打开定位菜单");

        /// <summary>
        /// 右下角交叉块右键弹出定位菜单，并画出三点标识。交叉块不属于 IMGUI 滚动条控件。
        /// 横条、竖条上的右键菜单走 <see cref="HandleScrollbarMenu"/>。
        /// </summary>
        void HandleCornerMenu(Rect scrollRect, int rowCount, int columnCount)
        {
            UnityEngine.Event current = UnityEngine.Event.current;
            if (current == null)
                return;

            bool hasHorizontal;
            bool hasVertical;
            Rect horizontalBar;
            Rect verticalBar;
            Rect corner;
            GetScrollBarRects(
                scrollRect,
                Metrics.ColumnContentWidth(columnCount),
                Metrics.RowsContentHeight(rowCount),
                out hasHorizontal,
                out hasVertical,
                out horizontalBar,
                out verticalBar,
                out corner);

            if (!hasHorizontal || !hasVertical || corner.width < 2f || corner.height < 2f)
                return;

            DrawCornerMark(corner, current.mousePosition);

            bool rightDown = current.type == UnityEngine.EventType.MouseDown && current.button == 1;
            bool contextClick = current.type == UnityEngine.EventType.ContextClick;
            if (!rightDown && !contextClick)
                return;
            if (!corner.Contains(current.mousePosition))
                return;

            if (rightDown)
                ShowScrollbarMenu(true, true);

            current.Use();
        }

        /// <summary>在滚动条交叉块上画三点，提示这里可以右键定位。</summary>
        static void DrawCornerMark(Rect corner, Vector2 mouse)
        {
            bool hover = corner.Contains(mouse);
            Color fill = EditorGUIUtility.isProSkin
                ? new Color(1f, 1f, 1f, hover ? 0.16f : 0.08f)
                : new Color(0f, 0f, 0f, hover ? 0.14f : 0.07f);
            EditorGUI.DrawRect(corner, fill);

            Color dot = EditorGUIUtility.isProSkin
                ? new Color(0.82f, 0.82f, 0.82f, hover ? 0.95f : 0.70f)
                : new Color(0.22f, 0.22f, 0.22f, hover ? 0.90f : 0.65f);
            float size = Mathf.Max(1.5f, Mathf.Min(2.5f, Mathf.Min(corner.width, corner.height) * 0.16f));
            float gap = size + 1f;
            float total = size * 3f + 2f;
            float x = corner.x + (corner.width - total) * 0.5f;
            float y = corner.y + (corner.height - size) * 0.5f;
            for (int i = 0; i < 3; i++)
                EditorGUI.DrawRect(new Rect(x + i * gap, y, size, size), dot);

            GUI.Label(corner, CornerMenuTip);
        }

        /// <summary>
        /// 横竖滚动条右键定位菜单。必须在 BeginScrollView 之前调用：
        /// IMGUI 滚动条不区分左右键，MouseDown 点中滚动条就会 Use 事件，并按左键拖滑块或翻页。
        /// 竖条出上下定位，横条出左右定位。右下角交叉块由 <see cref="HandleCornerMenu"/> 处理。
        /// </summary>
        void HandleScrollbarMenu(Rect scrollRect, int rowCount, int columnCount)
        {
            UnityEngine.Event current = UnityEngine.Event.current;
            if (current == null)
                return;

            bool rightDown = current.type == UnityEngine.EventType.MouseDown && current.button == 1;
            bool contextClick = current.type == UnityEngine.EventType.ContextClick;
            if (!rightDown && !contextClick)
                return;

            bool hasHorizontal;
            bool hasVertical;
            Rect horizontalBar;
            Rect verticalBar;
            Rect corner;
            GetScrollBarRects(
                scrollRect,
                Metrics.ColumnContentWidth(columnCount),
                Metrics.RowsContentHeight(rowCount),
                out hasHorizontal,
                out hasVertical,
                out horizontalBar,
                out verticalBar,
                out corner);

            Vector2 mouse = current.mousePosition;
            bool onVertical = hasVertical && verticalBar.Contains(mouse);
            bool onHorizontal = hasHorizontal && horizontalBar.Contains(mouse);
            if (!onVertical && !onHorizontal)
                return;

            if (rightDown)
                ShowScrollbarMenu(onVertical, onHorizontal);

            current.Use();
        }

        void ShowScrollbarMenu(bool rowMenu, bool columnMenu)
        {
            int firstRow;
            int lastRow;
            int firstColumn;
            int lastColumn;
            bool hasData = TryDataBounds(out firstRow, out lastRow, out firstColumn, out lastColumn);

            GenericMenu menu = new GenericMenu();
            if (rowMenu)
            {
                menu.AddItem(new GUIContent("顶部"), false, ScrollToTop);
                if (hasData)
                {
                    int topRow = firstRow;
                    int bottomRow = lastRow;
                    menu.AddItem(new GUIContent("顶部数据"), false, () => ScrollToFirstDataRow(topRow));
                    menu.AddItem(new GUIContent("底部数据"), false, () => ScrollToLastDataRow(bottomRow));
                }
                else
                {
                    menu.AddDisabledItem(new GUIContent("顶部数据"));
                    menu.AddDisabledItem(new GUIContent("底部数据"));
                }
            }

            if (columnMenu)
            {
                if (rowMenu)
                    menu.AddSeparator("");
                menu.AddItem(new GUIContent("左边缘"), false, ScrollToLeft);
                if (hasData)
                {
                    int leftColumn = firstColumn;
                    int rightColumn = lastColumn;
                    menu.AddItem(new GUIContent("左边数据"), false, () => ScrollToFirstDataColumn(leftColumn));
                    menu.AddItem(new GUIContent("右边数据"), false, () => ScrollToLastDataColumn(rightColumn));
                }
                else
                {
                    menu.AddDisabledItem(new GUIContent("左边数据"));
                    menu.AddDisabledItem(new GUIContent("右边数据"));
                }
            }

            menu.ShowAsContext();
        }

        /// <summary>资产范围内最上、最下、最左、最右至少有一个实格的行列。没有实格时返回 false。</summary>
        bool TryDataBounds(out int firstRow, out int lastRow, out int firstColumn, out int lastColumn)
        {
            firstRow = -1;
            lastRow = -1;
            firstColumn = -1;
            lastColumn = -1;
            if (Model == null)
                return false;

            int rowCount = Model.RowCount;
            int columnCount = Model.ColumnCount;
            for (int row = 0; row < rowCount; row++)
            {
                for (int column = 0; column < columnCount; column++)
                {
                    if (!Model.HasCell(row, column))
                        continue;

                    if (firstRow < 0)
                        firstRow = row;
                    lastRow = row;
                    if (firstColumn < 0 || column < firstColumn)
                        firstColumn = column;
                    if (column > lastColumn)
                        lastColumn = column;
                }
            }

            return firstRow >= 0;
        }

        void ScrollToTop()
        {
            _scroll.y = 0f;
            ClampScroll();
            RequestRepaint();
        }

        void ScrollToLeft()
        {
            _scroll.x = 0f;
            ClampScroll();
            RequestRepaint();
        }

        void ScrollToFirstDataRow(int row)
        {
            if (row < 0)
                return;
            _scroll.y = Metrics.RowOffset(row);
            ClampScroll();
            RequestRepaint();
        }

        void ScrollToLastDataRow(int row)
        {
            if (row < 0)
                return;
            float bottom = Metrics.RowOffset(row) + Metrics.RowHeight(row);
            _scroll.y = bottom - _viewportHeight;
            ClampScroll();
            RequestRepaint();
        }

        void ScrollToFirstDataColumn(int column)
        {
            if (column < 0)
                return;
            _scroll.x = Metrics.ColumnOffset(column);
            ClampScroll();
            RequestRepaint();
        }

        void ScrollToLastDataColumn(int column)
        {
            if (column < 0)
                return;
            float right = Metrics.ColumnOffset(column) + Metrics.ColumnWidth(column);
            _scroll.x = right - _viewportWidth;
            ClampScroll();
            RequestRepaint();
        }

        void ClampScroll()
        {
            float maxX = Mathf.Max(0f, Metrics.ColumnContentWidth(_viewColumnCount) - _viewportWidth);
            float maxY = Mathf.Max(0f, Metrics.RowsContentHeight(_viewRowCount) - _viewportHeight);
            if (_scroll.x < 0f)
                _scroll.x = 0f;
            else if (_scroll.x > maxX)
                _scroll.x = maxX;
            if (_scroll.y < 0f)
                _scroll.y = 0f;
            else if (_scroll.y > maxY)
                _scroll.y = maxY;
        }

        void RequestRepaint()
        {
            if (Repaint != null)
                Repaint();
        }

        static bool IsArrowKey(KeyCode keyCode)
        {
            return keyCode == KeyCode.LeftArrow ||
                keyCode == KeyCode.RightArrow ||
                keyCode == KeyCode.UpArrow ||
                keyCode == KeyCode.DownArrow;
        }

        static Rect ToFrozenSpace(Rect view, Rect local)
        {
            return new Rect(view.x + local.x, view.y + local.y, local.width, local.height);
        }

        static void ScrollClientSize(Rect scrollSlot, float contentWidth, float contentHeight, out float clientWidth, out float clientHeight)
        {
            GUIStyle horizontal = GUI.skin.horizontalScrollbar;
            GUIStyle vertical = GUI.skin.verticalScrollbar;
            float horizontalSize = horizontal.fixedHeight + horizontal.margin.top;
            float verticalSize = vertical.fixedWidth + vertical.margin.left;
            if (horizontalSize < 1f)
                horizontalSize = 13f;
            if (verticalSize < 1f)
                verticalSize = 13f;

            clientWidth = scrollSlot.width;
            clientHeight = scrollSlot.height;
            bool needsHorizontal = contentWidth > clientWidth;
            if (needsHorizontal)
                clientHeight -= horizontalSize;
            bool needsVertical = contentHeight > clientHeight;
            if (needsVertical)
            {
                clientWidth -= verticalSize;
                if (!needsHorizontal && contentWidth > clientWidth)
                    clientHeight -= horizontalSize;
            }

            clientWidth = Mathf.Clamp(clientWidth, 1f, Mathf.Max(1f, scrollSlot.width));
            clientHeight = Mathf.Clamp(clientHeight, 1f, Mathf.Max(1f, scrollSlot.height));
        }

        static void ScrollBarThickness(out float horizontalSize, out float verticalSize)
        {
            GUIStyle horizontal = GUI.skin.horizontalScrollbar;
            GUIStyle vertical = GUI.skin.verticalScrollbar;
            horizontalSize = horizontal.fixedHeight + horizontal.margin.top;
            verticalSize = vertical.fixedWidth + vertical.margin.left;
            if (horizontalSize < 1f)
                horizontalSize = 13f;
            if (verticalSize < 1f)
                verticalSize = 13f;
        }

        /// <summary>与 ScrollClientSize 同一套规则，判断当前内容是否需要横条、竖条。</summary>
        static void ScrollBarVisibility(
            Rect scrollSlot,
            float contentWidth,
            float contentHeight,
            out bool needsHorizontal,
            out bool needsVertical,
            out float horizontalSize,
            out float verticalSize)
        {
            ScrollBarThickness(out horizontalSize, out verticalSize);
            needsHorizontal = contentWidth > scrollSlot.width;
            float clientHeight = scrollSlot.height;
            if (needsHorizontal)
                clientHeight -= horizontalSize;
            needsVertical = contentHeight > clientHeight;
            if (needsVertical && !needsHorizontal && contentWidth > scrollSlot.width - verticalSize)
                needsHorizontal = true;
        }

        static void GetScrollBarRects(
            Rect scrollSlot,
            float contentWidth,
            float contentHeight,
            out bool hasHorizontal,
            out bool hasVertical,
            out Rect horizontalBar,
            out Rect verticalBar,
            out Rect corner)
        {
            float horizontalSize;
            float verticalSize;
            ScrollBarVisibility(
                scrollSlot,
                contentWidth,
                contentHeight,
                out hasHorizontal,
                out hasVertical,
                out horizontalSize,
                out verticalSize);

            horizontalBar = default(Rect);
            verticalBar = default(Rect);
            corner = default(Rect);
            if (hasVertical)
            {
                float height = hasHorizontal ? scrollSlot.height - horizontalSize : scrollSlot.height;
                verticalBar = new Rect(
                    scrollSlot.xMax - verticalSize,
                    scrollSlot.y,
                    verticalSize,
                    Mathf.Max(0f, height));
            }

            if (hasHorizontal)
            {
                float width = hasVertical ? scrollSlot.width - verticalSize : scrollSlot.width;
                horizontalBar = new Rect(
                    scrollSlot.x,
                    scrollSlot.yMax - horizontalSize,
                    Mathf.Max(0f, width),
                    horizontalSize);
            }

            if (hasHorizontal && hasVertical)
            {
                corner = new Rect(
                    scrollSlot.xMax - verticalSize,
                    scrollSlot.yMax - horizontalSize,
                    verticalSize,
                    horizontalSize);
            }
        }

        static GUIStyle GridScrollStyle()
        {
            if (_gridScrollStyle == null)
            {
                _gridScrollStyle = new GUIStyle(GUI.skin.scrollView);
                _gridScrollStyle.padding = new RectOffset(0, 0, 0, 0);
                _gridScrollStyle.margin = new RectOffset(0, 0, 0, 0);
                _gridScrollStyle.border = new RectOffset(0, 0, 0, 0);
                _gridScrollStyle.overflow = new RectOffset(0, 0, 0, 0);
                _gridScrollStyle.contentOffset = Vector2.zero;
            }

            return _gridScrollStyle;
        }

        void DrawArranged(float viewWidth, bool expand)
        {
            bool beside = Detail != null && viewWidth >= DetailSideBySideWidth;
            if (!beside)
            {
                ReleaseDetailSplitter();
                _context.ViewWidth = viewWidth;
                Toolbar.OnGUI(_context);
                HandleKeys();
                EditorGUILayout.Space(4f);
                DrawGrid(expand);
                if (Detail != null)
                {
                    EditorGUILayout.Space(6f);
                    Detail.DrawBelow(_context, viewWidth, expand);
                }

                if (Detail != null)
                    Detail.FlushDeferred();
                return;
            }

            if (!Detail.Expanded)
                ReleaseDetailSplitter();

            float detailWidth = Detail.Expanded ? ClampDetailWidth(viewWidth) : DetailCollapsedWidth;
            float splitter = Detail.Expanded ? DetailSplitterThickness : 0f;
            float tableWidth = Mathf.Max(1f, viewWidth - detailWidth - splitter);
            EditorGUILayout.BeginHorizontal(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(expand));
            EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(expand));
            _context.ViewWidth = tableWidth;
            Toolbar.OnGUI(_context);
            HandleKeys();
            EditorGUILayout.Space(4f);
            DrawGrid(expand);
            EditorGUILayout.EndVertical();
            if (Detail.Expanded)
                DrawDetailSplitter(viewWidth);
            Detail.DrawBeside(_context, expand, detailWidth);
            EditorGUILayout.EndHorizontal();
            Detail.FlushDeferred();
        }

        float ClampDetailWidth(float viewWidth)
        {
            float max = DetailMaxWidth(viewWidth);
            if (max < DetailMinWidth)
                max = DetailMinWidth;
            return Mathf.Clamp(_detailWidth, DetailMinWidth, max);
        }

        float DetailMaxWidth(float viewWidth)
        {
            return viewWidth - Metrics.FrozenWidth - DetailTableReserve;
        }

        void DrawDetailSplitter(float viewWidth)
        {
            Rect slot = GUILayoutUtility.GetRect(
                DetailSplitterThickness,
                1f,
                GUILayout.Width(DetailSplitterThickness),
                GUILayout.ExpandHeight(true));
            Rect hot = slot;
            hot.x -= DetailSplitterHotPad;
            hot.width += DetailSplitterHotPad * 2f;
            _detailSplitterRect = hot;

            int id = GUIUtility.GetControlID(FocusType.Passive);
            UnityEngine.Event current = UnityEngine.Event.current;
            bool owns = GUIUtility.hotControl == id || (_detailSplitterId != 0 && GUIUtility.hotControl == _detailSplitterId);
            if (_detailSplitterDragging && !owns)
            {
                _detailSplitterDragging = false;
                _detailWidthNeedsSave = true;
            }

            bool pointerDown = current.type == UnityEngine.EventType.MouseDown || current.rawType == UnityEngine.EventType.MouseDown;
            bool pointerDrag = current.type == UnityEngine.EventType.MouseDrag || current.rawType == UnityEngine.EventType.MouseDrag;
            bool pointerUp = current.rawType == UnityEngine.EventType.MouseUp;
            if (pointerDown && current.button == 0 && GUIUtility.hotControl == 0 && hot.Contains(current.mousePosition))
            {
                GUIUtility.hotControl = id;
                _detailSplitterId = id;
                _detailSplitterDragging = true;
                _detailSplitterMouse = current.mousePosition.x;
                _detailSplitterDragWidth = ClampDetailWidth(viewWidth);
                current.Use();
                if (Repaint != null)
                    Repaint();
            }
            else if (_detailSplitterDragging && owns && pointerDrag)
            {
                float max = DetailMaxWidth(viewWidth);
                if (max < DetailMinWidth)
                    max = DetailMinWidth;
                float delta = current.mousePosition.x - _detailSplitterMouse;
                _detailWidth = Mathf.Clamp(_detailSplitterDragWidth - delta, DetailMinWidth, max);
                current.Use();
                if (Repaint != null)
                    Repaint();
            }
            else if (_detailSplitterDragging && owns && pointerUp && current.button == 0)
            {
                if (GUIUtility.hotControl == id || GUIUtility.hotControl == _detailSplitterId)
                    GUIUtility.hotControl = 0;
                _detailSplitterDragging = false;
                _detailWidthNeedsSave = true;
                current.Use();
                if (Repaint != null)
                    Repaint();
            }

            if (TracksPointer(current))
            {
                bool hover = _detailSplitterDragging || hot.Contains(current.mousePosition);
                if (hover != _detailSplitterHover)
                {
                    _detailSplitterHover = hover;
                    if (Repaint != null)
                        Repaint();
                }
            }

            if (_detailSplitterDragging)
            {
                Vector2 pointer = current.mousePosition;
                EditorGUIUtility.AddCursorRect(new Rect(pointer.x - 2000f, pointer.y - 2000f, 4000f, 4000f), MouseCursor.ResizeHorizontal);
            }
            else
            {
                EditorGUIUtility.AddCursorRect(hot, MouseCursor.ResizeHorizontal);
            }

            if (current.type == UnityEngine.EventType.Repaint)
                PaintDetailSplitter(slot, _detailSplitterHover || _detailSplitterDragging);
        }

        void ReleaseDetailSplitter()
        {
            if (_detailSplitterId != 0 && GUIUtility.hotControl == _detailSplitterId)
                GUIUtility.hotControl = 0;
            bool wasHot = _detailSplitterHover || _detailSplitterDragging;
            if (_detailSplitterDragging)
                _detailWidthNeedsSave = true;
            _detailSplitterDragging = false;
            _detailSplitterHover = false;
            _detailSplitterId = 0;
            _detailSplitterRect = default(Rect);
            if (wasHot && Repaint != null)
                Repaint();
        }

        static void PaintDetailSplitter(Rect slot, bool hot)
        {
            if (slot.height < 1f || slot.width < 1f)
                return;

            const float thickness = 2f;
            float x = slot.x + (slot.width - thickness) * 0.5f;
            EditorGUI.DrawRect(new Rect(x, slot.y, thickness, slot.height), DetailSplitterColor(hot));
        }

        static Color DetailSplitterColor(bool hot)
        {
            if (hot)
                return new Color(0.35f, 0.55f, 0.85f, 1f);
            if (EditorGUIUtility.isProSkin)
                return new Color(0.62f, 0.62f, 0.62f, 0.95f);
            return new Color(0.30f, 0.30f, 0.30f, 0.9f);
        }

        static bool TracksPointer(UnityEngine.Event current)
        {
            if (current == null)
                return false;

            UnityEngine.EventType type = current.type;
            UnityEngine.EventType raw = current.rawType;
            return type == UnityEngine.EventType.Repaint
                || type == UnityEngine.EventType.MouseMove
                || type == UnityEngine.EventType.MouseDrag
                || type == UnityEngine.EventType.MouseDown
                || type == UnityEngine.EventType.MouseUp
                || raw == UnityEngine.EventType.MouseMove
                || raw == UnityEngine.EventType.MouseDrag
                || raw == UnityEngine.EventType.MouseDown
                || raw == UnityEngine.EventType.MouseUp;
        }
    }

    /// <summary>表头、网格和格子共用的颜色。角落四块底色由 <see cref="TableView"/> 直接画。</summary>
    public static class TableChrome
    {
        public static Color HeaderColor()
        {
            return EditorGUIUtility.isProSkin
                ? new Color(1f, 1f, 1f, 0.04f)
                : new Color(0f, 0f, 0f, 0.05f);
        }

        public static Color HeaderSelectedColor()
        {
            return EditorGUIUtility.isProSkin
                ? new Color(0.25f, 0.48f, 0.86f, 0.45f)
                : new Color(0.25f, 0.48f, 0.86f, 0.30f);
        }

        public static Color HeaderPartialColor()
        {
            return EditorGUIUtility.isProSkin
                ? new Color(0.25f, 0.48f, 0.86f, 0.22f)
                : new Color(0.25f, 0.48f, 0.86f, 0.16f);
        }

        public static Color HeaderMarkColor(HeaderMark mark)
        {
            if (mark == HeaderMark.Full)
                return HeaderSelectedColor();
            if (mark == HeaderMark.Partial)
                return HeaderPartialColor();
            return HeaderColor();
        }

        public const float ResizeHoverThickness = 4f;

        public static Color GridLineColor()
        {
            return EditorGUIUtility.isProSkin
                ? new Color(0.82f, 0.82f, 0.82f, 0.50f)
                : new Color(0.22f, 0.22f, 0.22f, 0.50f);
        }

        public static Color ResizeHoverColor()
        {
            return new Color(0.25f, 0.85f, 0.35f, 1f);
        }

        public static Color HoleColor()
        {
            return EditorGUIUtility.isProSkin
                ? new Color(1f, 1f, 1f, 0.015f)
                : new Color(0f, 0f, 0f, 0.03f);
        }

        public static Color CellBackground(bool selected, bool hasAsset, int row)
        {
            if (selected)
            {
                return EditorGUIUtility.isProSkin
                    ? new Color(0.25f, 0.48f, 0.86f, 0.40f)
                    : new Color(0.25f, 0.48f, 0.86f, 0.28f);
            }

            if (hasAsset)
            {
                return EditorGUIUtility.isProSkin
                    ? new Color(0.86f, 0.62f, 0.16f, 0.22f)
                    : new Color(0.92f, 0.72f, 0.22f, 0.28f);
            }

            bool alt = (row & 1) == 1;
            if (EditorGUIUtility.isProSkin)
                return alt ? new Color(1f, 1f, 1f, 0.045f) : new Color(1f, 1f, 1f, 0.02f);
            return alt ? new Color(0f, 0f, 0f, 0.045f) : new Color(0f, 0f, 0f, 0.015f);
        }

        public static void DrawBorder(Rect rect, Color color)
        {
            const float thickness = 2f;
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, thickness), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, thickness, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }
    }
}
