using System.Collections.Generic;
using Framework.Table;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>把行高、列宽、详情开关、详情栏宽度、始终显示输入框和强制默认行高写进表格设置。键与表格一致，从 1 开始。</summary>
    public sealed class TableSettingsBinding
    {
        readonly Dictionary<int, float> _rows = new Dictionary<int, float>();
        readonly Dictionary<int, float> _columns = new Dictionary<int, float>();
        bool _loaded;
        int _assetId;
        float _rowDefault;
        float _columnDefault;
        bool _detailOpen;
        bool _alwaysShowFields;
        bool _forceDefaultRowHeight;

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
                    if (cell != null)
                    {
                        cell.AlwaysShowFields = false;
                        cell.ForceDefaultRowHeight = false;
                    }

                    RestoreDetailWidth(view, TableView.DetailDefaultWidth);
                }

                return;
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

            changed |= StoreExclusive(data.rowsHight, rowCount, metrics.TryGetExclusiveRowHeight);
            changed |= StoreExclusive(data.columnsWidth, columnCount, metrics.TryGetExclusiveColumnWidth);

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

            Remember(data);
            if (!changed)
                return;
            EditorUtility.SetDirty(settings);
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
            metrics.ReplaceExclusiveRows(rowCount, Copy(data.rowsHight));
            metrics.ReplaceExclusiveColumns(columnCount, Copy(data.columnsWidth));
            metrics.EnsureRows(rowCount);
            metrics.EnsureColumns(columnCount);
        }

        bool SettingsChanged(TableSettingsData data)
        {
            if (!Mathf.Approximately(_rowDefault, data.defaultRowHight))
                return true;
            if (!Mathf.Approximately(_columnDefault, data.defaultColumnWidth))
                return true;
            if (!SameMap(_rows, data.rowsHight))
                return true;
            return !SameMap(_columns, data.columnsWidth);
        }

        void Remember(TableSettingsData data)
        {
            _rowDefault = data.defaultRowHight;
            _columnDefault = data.defaultColumnWidth;
            Replace(_rows, data.rowsHight);
            Replace(_columns, data.columnsWidth);
        }

        static bool StoreExclusive(
            Framework.DictionarySerializable<int, float> values,
            int count,
            ExclusiveGetter get)
        {
            if (values == null || get == null)
                return false;

            bool changed = false;
            var keep = new HashSet<int>();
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

            var stale = new List<int>();
            foreach (KeyValuePair<int, float> pair in values)
            {
                if (!keep.Contains(pair.Key))
                    stale.Add(pair.Key);
            }

            for (int i = 0; i < stale.Count; i++)
            {
                values.Remove(stale[i]);
                changed = true;
            }

            return changed;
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
            var copy = new Dictionary<int, float>();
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
