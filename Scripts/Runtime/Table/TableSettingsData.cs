using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Table
{
    /// <summary>表格设置数据</summary>
    [Serializable]
    public partial class TableSettingsData
    {
        [SerializeField]
        private bool _tableDetailViewOpen = true;

        [SerializeField]
        private float _tableDetailViewWidth = 200;

        [SerializeField]
        private bool _alwaysShowFields;

        [SerializeField]
        private bool _forceDefaultRowHeight;

        [SerializeField]
        private bool _showFieldNamesInCell;

        [SerializeField]
        private bool _swapRowColumn;

        [SerializeField]
        private bool _expandFieldsByColumn;

        [SerializeField]
        private float _defaultRowHight = 46, _defaultColumnWidth = 80;

        [SerializeField]
        private DictionarySerializable<int, float> _rowsHight, _columnsWidth, _fieldColumnsWidth;

        /// <summary>详情视图是否打开</summary>
        public bool tableDetailViewOpen { get => _tableDetailViewOpen; set => _tableDetailViewOpen = value; }

        /// <summary>详情栏宽度。旧设置没有这项时为 0，编辑器按默认宽度处理。</summary>
        public float tableDetailViewWidth { get => _tableDetailViewWidth; set => _tableDetailViewWidth = value; }

        /// <summary>是否始终显示格子输入框</summary>
        public bool alwaysShowFields { get => _alwaysShowFields; set => _alwaysShowFields = value; }

        /// <summary>勾选后默认行高优先于单元格内容高度</summary>
        public bool forceDefaultRowHeight { get => _forceDefaultRowHeight; set => _forceDefaultRowHeight = value; }

        /// <summary>打开后每个格子显示字段名。关闭后字段名改到左侧固定列。缺这项的旧设置按关闭处理。</summary>
        public bool showFieldNamesInCell { get => _showFieldNamesInCell; set => _showFieldNamesInCell = value; }

        /// <summary>打开后列表按互换后的行列显示。格子数据仍按原来的行列键存储。缺这项的旧设置按关闭处理。</summary>
        public bool swapRowColumn { get => _swapRowColumn; set => _swapRowColumn = value; }

        /// <summary>打开后每条视图列按字段拆成字段列。缺这项的旧设置按关闭处理。</summary>
        public bool expandFieldsByColumn { get => _expandFieldsByColumn; set => _expandFieldsByColumn = value; }

        /// <summary>默认行高</summary>
        public float defaultRowHight { get => _defaultRowHight; set => _defaultRowHight = value; }

        /// <summary>默认列宽</summary>
        public float defaultColumnWidth { get => _defaultColumnWidth; set => _defaultColumnWidth = value; }

        /// <summary>已设置的行高</summary>
        public DictionarySerializable<int, float> rowsHight { get => _rowsHight; set => _rowsHight = value; }

        /// <summary>已设置的列宽</summary>
        public DictionarySerializable<int, float> columnsWidth { get => _columnsWidth; set => _columnsWidth = value; }

        /// <summary>展开后已设置的字段列宽。键从 1 开始，对应当前布局列。</summary>
        public DictionarySerializable<int, float> fieldColumnsWidth { get => _fieldColumnsWidth; set => _fieldColumnsWidth = value; }

        /// <summary>获取行高</summary>
        public float GetRowHight(int row)
        {
            if (_rowsHight.TryGetValue(row, out var r))
                return r;
            return _defaultRowHight;
        }

        /// <summary>设置行高</summary>
        public void SetRowHight(int row, float v)
        {
            _rowsHight[row] = v;
        }

        /// <summary>移除设置的行高</summary>
        public void RemoveRowHight(int row)
        {
            _rowsHight.Remove(row);
        }

        /// <summary>获取列宽</summary>
        public float GetColumnWidth(int column)
        {
            if (_columnsWidth.TryGetValue(column, out var r))
                return r;
            return _defaultColumnWidth;
        }

        /// <summary>设置列宽</summary>
        public void SetColumnWidth(int column, float v)
        {
            _columnsWidth[column] = v;
        }

        /// <summary>移除设置的列宽</summary>
        public void RemoveColumnWidth(int column)
        {
            _columnsWidth.Remove(column);
        }
    }
}
