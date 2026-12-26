using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 表格的显示映射。不改资产里的行列数据，只把视图坐标转到数据坐标。
    /// 打开互换后，视图行对应数据列，视图列对应数据行。
    /// </summary>
    public sealed class TableDisplayModel : ITableModel, ISerializedCellSource, ISerializedTableViewModel
    {
        static readonly TableField[] NoFields = new TableField[0];

        readonly ITableModel _source;
        readonly ISerializedCellSource _cells;
        readonly ISerializedTableViewModel _view;
        readonly TableAssetTableModel _asset;

        public TableDisplayModel(ITableModel source)
        {
            _source = source;
            _cells = source as ISerializedCellSource;
            _view = source as ISerializedTableViewModel;
            _asset = source as TableAssetTableModel;
        }

        /// <summary>为 true 时，视图行显示数据列，视图列显示数据行。</summary>
        public bool Swapped { get; set; }

        public ITableModel Source
        {
            get { return _source; }
        }

        public int RowCount
        {
            get
            {
                if (_source == null)
                    return 0;
                return Swapped ? _source.ColumnCount : _source.RowCount;
            }
        }

        public int ColumnCount
        {
            get
            {
                if (_source == null)
                    return 0;
                return Swapped ? _source.RowCount : _source.ColumnCount;
            }
        }

        public bool CreateCellMaterializesPrefix
        {
            get { return _source != null && _source.CreateCellMaterializesPrefix; }
        }

        public bool CanInsertRow
        {
            get
            {
                if (_source == null)
                    return false;
                if (!Swapped)
                    return _source.CanInsertRow;
                return _source.CanInsertColumn && _source.RowCount > 0;
            }
        }

        public bool CanDeleteRow
        {
            get { return _source != null && (Swapped ? _source.CanDeleteColumn : _source.CanDeleteRow); }
        }

        public bool CanMoveRow
        {
            get { return _source != null && (Swapped ? _source.CanMoveColumn : _source.CanMoveRow); }
        }

        public bool CanDuplicateRow
        {
            get
            {
                if (_source == null)
                    return false;
                if (!Swapped)
                    return _source.CanDuplicateRow;
                return _asset != null && _asset.CanDuplicateColumn;
            }
        }

        public bool CanInsertColumn
        {
            get
            {
                if (_source == null)
                    return false;
                if (!Swapped)
                    return _source.CanInsertColumn && _source.RowCount > 0;
                return _source.CanInsertRow;
            }
        }

        public bool CanDeleteColumn
        {
            get { return _source != null && (Swapped ? _source.CanDeleteRow : _source.CanDeleteColumn); }
        }

        public bool CanMoveColumn
        {
            get { return _source != null && (Swapped ? _source.CanMoveRow : _source.CanMoveColumn); }
        }

        public bool CanCreateCell
        {
            get { return _source != null && _source.CanCreateCell; }
        }

        public bool CanClearCell
        {
            get { return _source != null && _source.CanClearCell; }
        }

        public bool CanDeleteCell
        {
            get { return _source != null && _source.CanDeleteCell; }
        }

        public bool HasCell(int row, int column)
        {
            int dataRow;
            int dataColumn;
            Map(row, column, out dataRow, out dataColumn);
            return _source != null && _source.HasCell(dataRow, dataColumn);
        }

        public SerializedProperty GetCell(int row, int column)
        {
            if (_cells == null)
                return null;
            int dataRow;
            int dataColumn;
            Map(row, column, out dataRow, out dataColumn);
            return _cells.GetCell(dataRow, dataColumn);
        }

        public void InsertRow(int index)
        {
            if (_source == null)
                return;
            if (Swapped)
                _source.InsertColumn(index);
            else
                _source.InsertRow(index);
        }

        public void DeleteRow(int row)
        {
            if (_source == null)
                return;
            if (Swapped)
                _source.DeleteColumn(row);
            else
                _source.DeleteRow(row);
        }

        public void MoveRow(int from, int to)
        {
            if (_source == null)
                return;
            if (Swapped)
                _source.MoveColumn(from, to);
            else
                _source.MoveRow(from, to);
        }

        public void DuplicateRow(int row)
        {
            if (_source == null)
                return;
            if (Swapped)
            {
                if (_asset != null)
                    _asset.DuplicateColumn(row);
                return;
            }

            _source.DuplicateRow(row);
        }

        public void InsertColumn(int index)
        {
            if (_source == null)
                return;
            if (Swapped)
                _source.InsertRow(index);
            else
                _source.InsertColumn(index);
        }

        public void DeleteColumn(int column)
        {
            if (_source == null)
                return;
            if (Swapped)
                _source.DeleteRow(column);
            else
                _source.DeleteColumn(column);
        }

        public void MoveColumn(int from, int to)
        {
            if (_source == null)
                return;
            if (Swapped)
                _source.MoveRow(from, to);
            else
                _source.MoveColumn(from, to);
        }

        public void CreateCell(int row, int column)
        {
            if (_source == null)
                return;
            int dataRow;
            int dataColumn;
            Map(row, column, out dataRow, out dataColumn);
            _source.CreateCell(dataRow, dataColumn);
        }

        public void ClearCell(int row, int column)
        {
            if (_source == null)
                return;
            int dataRow;
            int dataColumn;
            Map(row, column, out dataRow, out dataColumn);
            _source.ClearCell(dataRow, dataColumn);
        }

        public void DeleteCell(int row, int column)
        {
            if (_source == null)
                return;
            int dataRow;
            int dataColumn;
            Map(row, column, out dataRow, out dataColumn);
            _source.DeleteCell(dataRow, dataColumn);
        }

        public IList<TableField> Fields
        {
            get { return _view != null ? _view.Fields : NoFields; }
        }

        public int CellFieldCount
        {
            get { return _view != null ? _view.CellFieldCount : 0; }
        }

        public float CellLabelWidth
        {
            get { return _view != null ? _view.CellLabelWidth : 0f; }
        }

        public void Bind(SerializedObject serializedObject)
        {
            if (_view != null)
                _view.Bind(serializedObject);
            else if (_asset != null)
                _asset.Bind(serializedObject);
        }

        public void RefreshFields()
        {
            if (_view != null)
                _view.RefreshFields();
        }

        public SerializedProperty GetTemplate()
        {
            return _view != null ? _view.GetTemplate() : null;
        }

        public SerializedProperty FindSchemaField(SerializedProperty item, string name)
        {
            return _view != null ? _view.FindSchemaField(item, name) : null;
        }

        public string FieldNameForObject(UnityEngine.Object obj)
        {
            return _view != null ? _view.FieldNameForObject(obj) : null;
        }

        void Map(int viewRow, int viewColumn, out int dataRow, out int dataColumn)
        {
            if (Swapped)
            {
                dataRow = viewColumn;
                dataColumn = viewRow;
                return;
            }

            dataRow = viewRow;
            dataColumn = viewColumn;
        }
    }
}
