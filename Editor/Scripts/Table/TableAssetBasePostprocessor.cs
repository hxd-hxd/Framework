using System;
using System.Collections.Generic;
using Framework.Table;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>表格资产落盘后补上缺失的设置子资产。</summary>
    public class TableAssetBasePostprocessor : AssetPostprocessor
    {
        static readonly List<string> _pending = new List<string>();
        static bool _scheduled;

        static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            foreach (string path in importedAssets)
            {
                if (!path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (TableSettingsAssetUtility.ShouldSkipEnsure(path))
                    continue;

                var main = AssetDatabase.LoadMainAssetAtPath(path);
                if (main is TableAssetBase table && table.settingsAsset == null && !_pending.Contains(path))
                    _pending.Add(path);
            }

            if (_pending.Count == 0 || _scheduled)
                return;

            _scheduled = true;
            EditorApplication.delayCall += Flush;
        }

        static void Flush()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += Flush;
                return;
            }

            _scheduled = false;
            if (_pending.Count == 0)
                return;

            string[] paths = _pending.ToArray();
            _pending.Clear();
            foreach (string path in paths)
            {
                var table = AssetDatabase.LoadMainAssetAtPath(path) as TableAssetBase;
                TableSettingsAssetUtility.Ensure(table);
            }
        }
    }
}
