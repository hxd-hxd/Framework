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
        private bool _tableDetailViewOpen;

        [SerializeField]
        private float _defaultRowHight = 46, _defaultColumnWidth = 180;

        [SerializeField]
        private DictionarySerializable<int, float> _rowsHight, _columnsWidth;

        /// <summary>详情视图是否打开</summary>
        public bool tableDetailViewOpen { get => _tableDetailViewOpen; set => _tableDetailViewOpen = value; }

        /// <summary>默认行高</summary>
        public float defaultRowHight { get => _defaultRowHight; set => _defaultRowHight = value; }

        /// <summary>默认列宽</summary>
        public float defaultColumnWidth { get => _defaultColumnWidth; set => _defaultColumnWidth = value; }

        /// <summary>已设置的行高</summary>
        public DictionarySerializable<int, float> rowsHight { get => _rowsHight; set => _rowsHight = value; }

        /// <summary>已设置的列宽</summary>
        public DictionarySerializable<int, float> columnsWidth { get => _columnsWidth; set => _columnsWidth = value; }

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
