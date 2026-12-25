using System;
using System.Collections;
using System.Collections.Generic;
using Framework;
using UnityEngine;

namespace Framework.Table
{
    /// <summary>表格资产基类</summary>
    public abstract partial class TableAssetBase : ScriptableObject, ITable, ISubAssetHost
    {
        [SerializeField]
        internal TableSettingsAsset _settingsAsset;

        /// <summary>设置资产</summary>
        public virtual TableSettingsAsset settingsAsset { get => _settingsAsset; set => _settingsAsset = value; }

        /// <summary>创建设置子资产时使用的类型。自定义表格可改为 <see cref="TableSettingsAsset"/> 的子类。</summary>
        public virtual Type SettingsAssetType => typeof(TableSettingsAsset);

        /// <summary>设置字段按 <see cref="SettingsAssetType"/> 创建，其它字段按声明类型创建。</summary>
        public virtual Type GetSubAssetCreateType(string fieldName)
        {
            if (fieldName != nameof(_settingsAsset))
                return null;

            Type type = SettingsAssetType;
            if (type == null || type.IsAbstract || !typeof(TableSettingsAsset).IsAssignableFrom(type))
            {
                if (type != typeof(TableSettingsAsset))
                    Debug.LogWarning("表格 " + name + " 的 SettingsAssetType 无效，改用 TableSettingsAsset。");
                return typeof(TableSettingsAsset);
            }

            return type;
        }

        public abstract int rowCount { get; }

        public abstract int columnCount { get; }

        public abstract int minRow { get; }

        public abstract int maxRow { get; }

        public abstract int minColumn { get; }

        public abstract int maxColumn { get; }

        /// <summary>格子值类型。非泛型表没有具体值类型。</summary>
        public virtual Type CellType => null;

        /// <summary>为 false 时，通用表格窗口不打开此表，留给专用编辑器。</summary>
        public virtual bool UsesDefaultTableEditor => true;

        public abstract void CollectRowKeys(List<int> keys);

        public abstract void CollectColumnKeys(int row, List<int> keys);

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
            return TableCellValues.CreateEmpty<T>();
        }
    }
}
