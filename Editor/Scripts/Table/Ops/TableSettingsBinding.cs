using System.Collections.Generic;
using Framework.Table;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>把行高、列宽、详情开关、详情栏宽度、始终显示输入框、强制默认行高、单元格字段名开关、行列互换和按列展开字段写进表格设置。键与表格一致，从 1 开始。</summary>
    public sealed class TableSettingsBinding
    {
        readonly Dictionary<int, float> _rows = new Dictionary<int, float>();
        readonly Dictionary<int, float> _columns = new Dictionary<int, float>();
        readonly Dictionary<int, float> _fieldColumns = new Dictionary<int, float>();
        bool _loaded;
        int _assetId;
        int _rowsVersion;
        int _columnsVersion;
        int _fieldColumnsVersion;
        bool _mapVersionsReady;
        float _rowDefault;
        float _columnDefault;
        bool _detailOpen;
        bool _alwaysShowFields;
        bool _forceDefaultRowHeight;
        bool _showFieldNamesInCell;
        bool _swapRowColumn;
        bool _expandFieldsByColumn;

        public void Load(TableAssetBase table, TableView view, TableMetrics metrics, TableDetailView detail, TableCellView cell, int rowCount, int columnCount)
        {
            if (table == null || metrics == null)
                return;

            int id = table.GetInstanceID();
            bool sameAsset = _loaded && _assetId == id;
            TableSettingsData data = Data(table);
            if (data == null)
            {
                if (!sameAsset)
                {
                    _loaded = true;
                    _assetId = id;
                    metrics.ClearSettingsDefaults();
                    _alwaysShowFields = false;
                    _forceDefaultRowHeight = false;
                    _showFieldNamesInCell = false;
                    _swapRowColumn = false;
                    _expandFieldsByColumn = false;
                    if (cell != null)
                    {
                        cell.AlwaysShowFields = false;
                        cell.ForceDefaultRowHeight = false;
                    }

                    if (view != null)
                    {
                        view.ShowFieldNamesInCell = false;
                        view.SwapRowColumn = false;
                        view.ExpandFieldsByColumn = false;
                    }

                    RestoreDetailWidth(view, TableView.DetailDefaultWidth);
                }

                return;
            }

            if (!sameAsset && view != null)
            {
                _swapRowColumn = data.swapRowColumn;
                view.SwapRowColumn = _swapRowColumn;
                _expandFieldsByColumn = data.expandFieldsByColumn;
                view.ExpandFieldsByColumn = _expandFieldsByColumn;
            }

            if (sameAsset && !SettingsChanged(data))
                return;

            _loaded = true;
            _assetId = id;
            ApplySizes(metrics, data, rowCount, columnCount);
            Remember(data);

            if (sameAsset)
                return;

            _detailOpen = data.tableDetailViewOpen;
            if (detail != null)
                detail.RestoreExpanded(_detailOpen);

            RestoreDetailWidth(view, EffectiveDetailWidth(data.tableDetailViewWidth));

            _alwaysShowFields = data.alwaysShowFields;
            if (cell != null)
                cell.AlwaysShowFields = _alwaysShowFields;

            _forceDefaultRowHeight = data.forceDefaultRowHeight;
            if (cell != null)
                cell.ForceDefaultRowHeight = _forceDefaultRowHeight;

            _showFieldNamesInCell = data.showFieldNamesInCell;
            if (view != null)
                view.ShowFieldNamesInCell = _showFieldNamesInCell;

            _swapRowColumn = data.swapRowColumn;
            if (view != null)
                view.SwapRowColumn = _swapRowColumn;

            _expandFieldsByColumn = data.expandFieldsByColumn;
            if (view != null)
                view.ExpandFieldsByColumn = _expandFieldsByColumn;
        }

        public void Save(TableAssetBase table, TableView view, TableMetrics metrics, TableDetailView detail, TableCellView cell, int rowCount, int columnCount)
        {
            if (!_loaded || table == null || metrics == null)
                return;
            TableSettingsAsset settings = table.settingsAsset;
            TableSettingsData data = Data(table);
            if (settings == null || data == null)
                return;

            bool changed = false;
            if (data.rowsHight == null)
                data.rowsHight = new Framework.DictionarySerializable<int, float>();
            if (data.columnsWidth == null)
                data.columnsWidth = new Framework.DictionarySerializable<int, float>();
            if (data.fieldColumnsWidth == null)
                data.fieldColumnsWidth = new Framework.DictionarySerializable<int, float>();

            if (!Mathf.Approximately(data.defaultRowHight, metrics.ToolbarRowHeight))
            {
                data.defaultRowHight = metrics.ToolbarRowHeight;
                changed = true;
            }

            if (!Mathf.Approximately(data.defaultColumnWidth, metrics.ToolbarColumnWidth))
            {
                data.defaultColumnWidth = metrics.ToolbarColumnWidth;
                changed = true;
            }

            int exclusiveRows = Mathf.Max(rowCount, metrics.ExclusiveRowCapacity);
            int exclusiveColumns = Mathf.Max(columnCount, metrics.ExclusiveColumnCapacity);
            int exclusiveFieldColumns = metrics.ExclusiveFieldColumnCapacity;
            bool mapsChanged = StoreExclusive(data.rowsHight, exclusiveRows, metrics.TryGetExclusiveRowHeight);
            mapsChanged |= StoreExclusive(data.columnsWidth, exclusiveColumns, metrics.TryGetExclusiveColumnWidth);
            mapsChanged |= StoreExclusive(data.fieldColumnsWidth, exclusiveFieldColumns, metrics.TryGetExclusiveFieldColumnWidth);
            changed |= mapsChanged;

            if (detail != null && _detailOpen != detail.Expanded)
            {
                _detailOpen = detail.Expanded;
                data.tableDetailViewOpen = _detailOpen;
                changed = true;
            }

            if (view != null && view.TakeDetailWidthSave()
                && !Mathf.Approximately(EffectiveDetailWidth(data.tableDetailViewWidth), view.DetailWidth))
            {
                data.tableDetailViewWidth = view.DetailWidth;
                changed = true;
            }

            if (cell != null && _alwaysShowFields != cell.AlwaysShowFields)
            {
                _alwaysShowFields = cell.AlwaysShowFields;
                data.alwaysShowFields = _alwaysShowFields;
                changed = true;
            }

            if (cell != null && _forceDefaultRowHeight != cell.ForceDefaultRowHeight)
            {
                _forceDefaultRowHeight = cell.ForceDefaultRowHeight;
                data.forceDefaultRowHeight = _forceDefaultRowHeight;
                changed = true;
            }

            if (view != null && _showFieldNamesInCell != view.ShowFieldNamesInCell)
            {
                _showFieldNamesInCell = view.ShowFieldNamesInCell;
                data.showFieldNamesInCell = _showFieldNamesInCell;
                changed = true;
            }

            if (view != null && _swapRowColumn != view.SwapRowColumn)
            {
                _swapRowColumn = view.SwapRowColumn;
                data.swapRowColumn = _swapRowColumn;
                changed = true;
            }

            if (view != null && _expandFieldsByColumn != view.ExpandFieldsByColumn)
            {
                _expandFieldsByColumn = view.ExpandFieldsByColumn;
                data.expandFieldsByColumn = _expandFieldsByColumn;
                changed = true;
            }

            if (changed)
                Remember(data);

            if (mapsChanged)
                settings.FlushSizeMaps();
            if (!changed)
                return;
            EditorUtility.SetDirty(settings);
            TableSerializedLookupCache.NotifyAssetWritten();
        }

        static void RestoreDetailWidth(TableView view, float width)
        {
            if (view != null)
                view.DetailWidth = width;
        }

        static float EffectiveDetailWidth(float width)
        {
            return width > 0f ? width : TableView.DetailDefaultWidth;
        }

        void ApplySizes(TableMetrics metrics, TableSettingsData data, int rowCount, int columnCount)
        {
            metrics.BindSettingsDefaults(data.defaultRowHight, data.defaultColumnWidth);
            Dictionary<int, float> rows = Copy(data.rowsHight);
            Dictionary<int, float> columns = Copy(data.columnsWidth);
            Dictionary<int, float> fieldColumns = Copy(data.fieldColumnsWidth);
            try
            {
                metrics.ReplaceExclusiveRows(rowCount, rows);
                metrics.ReplaceExclusiveColumns(columnCount, columns);
                metrics.ReplaceExclusiveFieldColumns(0, fieldColumns);
            }
            finally
            {
                TypePool.root.Return(rows);
                TypePool.root.Return(columns);
                TypePool.root.Return(fieldColumns);
            }
            metrics.EnsureRows(rowCount);
            metrics.EnsureColumns(columnCount);
        }

        bool SettingsChanged(TableSettingsData data)
        {
            if (!Mathf.Approximately(_rowDefault, data.defaultRowHight))
                return true;
            if (!Mathf.Approximately(_columnDefault, data.defaultColumnWidth))
                return true;
            if (_mapVersionsReady
                && _rowsVersion == MapVersion(data.rowsHight)
                && _columnsVersion == MapVersion(data.columnsWidth)
                && _fieldColumnsVersion == MapVersion(data.fieldColumnsWidth))
                return false;
            if (_mapVersionsReady)
                return true;
            if (!SameMap(_rows, data.rowsHight))
                return true;
            if (!SameMap(_columns, data.columnsWidth))
                return true;
            return !SameMap(_fieldColumns, data.fieldColumnsWidth);
        }

        void Remember(TableSettingsData data)
        {
            _rowDefault = data.defaultRowHight;
            _columnDefault = data.defaultColumnWidth;
            Replace(_rows, data.rowsHight);
            Replace(_columns, data.columnsWidth);
            Replace(_fieldColumns, data.fieldColumnsWidth);
            _rowsVersion = MapVersion(data.rowsHight);
            _columnsVersion = MapVersion(data.columnsWidth);
            _fieldColumnsVersion = MapVersion(data.fieldColumnsWidth);
            _mapVersionsReady = true;
        }

        static int MapVersion(Framework.DictionarySerializable<int, float> values)
        {
            return values != null ? values.Version : 0;
        }

        static bool StoreExclusive(
            Framework.DictionarySerializable<int, float> values,
            int count,
            ExclusiveGetter get)
        {
            if (values == null || get == null)
                return false;

            bool changed = false;
            HashSet<int> keep = TypePool.root.GetHashSet<int>();
            List<int> stale = TypePool.root.GetList<int>();
            try
            {
                for (int i = 0; i < count; i++)
                {
                    float size;
                    if (!get(i, out size))
                        continue;

                    int key = TableEditorIndex.ToKey(i);
                    keep.Add(key);
                    float previous;
                    if (values.TryGetValue(key, out previous) && Mathf.Approximately(previous, size))
                        continue;

                    values[key] = size;
                    changed = true;
                }

                foreach (KeyValuePair<int, float> pair in values)
                {
                    int index = TableEditorIndex.ToIndex(pair.Key);
                    if (index < 0)
                    {
                        stale.Add(pair.Key);
                        continue;
                    }

                    if (index >= count || !keep.Contains(pair.Key))
                        stale.Add(pair.Key);
                }

                for (int i = 0; i < stale.Count; i++)
                {
                    values.Remove(stale[i]);
                    changed = true;
                }

                return changed;
            }
            finally
            {
                TypePool.root.Return(keep);
                TypePool.root.Return(stale);
            }
        }

        static bool SameMap(Dictionary<int, float> seen, Framework.DictionarySerializable<int, float> values)
        {
            int count = 0;
            if (values != null)
            {
                foreach (KeyValuePair<int, float> pair in values)
                {
                    count++;
                    float previous;
                    if (!seen.TryGetValue(pair.Key, out previous) || !Mathf.Approximately(previous, pair.Value))
                        return false;
                }
            }

            return count == seen.Count;
        }

        static void Replace(Dictionary<int, float> seen, Framework.DictionarySerializable<int, float> values)
        {
            seen.Clear();
            if (values == null)
                return;
            foreach (KeyValuePair<int, float> pair in values)
                seen[pair.Key] = pair.Value;
        }

        static Dictionary<int, float> Copy(Framework.DictionarySerializable<int, float> values)
        {
            var copy = TypePool.root.GetDic<int, float>();
            if (values == null)
                return copy;
            foreach (KeyValuePair<int, float> pair in values)
                copy[pair.Key] = pair.Value;
            return copy;
        }

        static TableSettingsData Data(TableAssetBase table)
        {
            TableSettingsAsset settings = table != null ? table.settingsAsset : null;
            return settings != null ? settings.settingsData : null;
        }

        delegate bool ExclusiveGetter(int index, out float size);
    }
}
