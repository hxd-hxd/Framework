using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>主资产落盘后补上缺失的子资产。</summary>
    public class SubAssetPostprocessor : AssetPostprocessor
    {
        static readonly List<string> _pending = new List<string>();
        static bool _scheduled;

        static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            foreach (string path in importedAssets)
            {
                if (!path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (SubAssetUtility.ShouldSkipEnsure(path))
                    continue;

                var main = AssetDatabase.LoadMainAssetAtPath(path);
                if (main is ScriptableObject host && SubAssetUtility.HasMissingAutoCreate(host) && !_pending.Contains(path))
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
                var host = AssetDatabase.LoadMainAssetAtPath(path) as ScriptableObject;
                SubAssetUtility.EnsureAll(host);
            }
        }
    }
}
