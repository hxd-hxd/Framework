using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Table
{
    /// <summary>表格资产基类</summary>
    public abstract partial class TableAssetBase : ScriptableObject, ITable
    {
        [SerializeField]
        internal TableSettingsAsset _settingsAsset;

        /// <summary>设置资产</summary>
        public virtual TableSettingsAsset settingsAsset { get => _settingsAsset; set => _settingsAsset = value; }

        public abstract T GetCellData<T>(int row, int column);

        public abstract void SetCellData<T>(int row, int column, T data);

        public abstract bool TryGetCellData<T>(int row, int column, out T data);

        public abstract bool RemoveCellData(int row, int column);

        public abstract bool RemoveRowData(int row);

        public abstract bool RemoveColumnData(int column);

        public abstract bool RemoveCell(int row, int column);

        public abstract bool RemoveRow(int row);

        public abstract bool RemoveColumn(int column);

        public abstract bool HasCell(int row, int column);

        public abstract bool HasCellData(int row, int column);

        public virtual T CreateData<T>()
        {
            return Activator.CreateInstance<T>();
        }
    }
}
