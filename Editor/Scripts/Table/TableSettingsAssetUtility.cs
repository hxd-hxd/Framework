using System.Collections.Generic;
using Framework;
using Framework.Table;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>为表格资产创建并挂上设置子资产。</summary>
    public static class TableSettingsAssetUtility
    {
        public const string CreateCommandName = "创建表格设置子资产";
        public const string RenameCommandName = "重命名设置子资产";
        public const string DeleteCommandName = "删除设置子资产";

        static readonly HashSet<string> _skipEnsure = new HashSet<string>();

        /// <summary>主资产已在磁盘上且还没有设置子资产时，创建并写入引用。</summary>
        public static TableSettingsAsset Ensure(TableAssetBase table, bool recordUndo = false)
        {
            if (table == null || table.settingsAsset != null)
                return table != null ? table.settingsAsset : null;

            string path = AssetDatabase.GetAssetPath(table);
            if (string.IsNullOrEmpty(path))
                return null;

            var settings = ScriptableObject.CreateInstance<TableSettingsAsset>();
            settings.name = "settings";
            settings.settingsData = new TableSettingsData
            {
                rowsHight = new DictionarySerializable<int, float>(),
                columnsWidth = new DictionarySerializable<int, float>(),
            };

            AssetDatabase.AddObjectToAsset(settings, table);

            if (recordUndo)
            {
                Undo.RegisterCreatedObjectUndo(settings, CreateCommandName);
                Undo.RecordObject(table, CreateCommandName);
            }

            table.settingsAsset = settings;
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path);
            return settings;
        }

        /// <summary>清掉 HideInHierarchy，让已经创建的设置子资产在 Project 窗口展开。</summary>
        public static void RevealInProject(TableSettingsAsset settings)
        {
            if (settings == null || (settings.hideFlags & HideFlags.HideInHierarchy) == 0)
                return;

            settings.hideFlags &= ~HideFlags.HideInHierarchy;
            EditorUtility.SetDirty(settings);
            string path = AssetDatabase.GetAssetPath(settings);
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(path))
                AssetDatabase.ImportAsset(path);
        }

        /// <summary>修改设置子资产在 Project 窗口中显示的名字。</summary>
        public static void Rename(TableSettingsAsset settings, string newName)
        {
            if (settings == null || string.IsNullOrEmpty(newName) || newName == settings.name)
                return;

            Undo.RecordObject(settings, RenameCommandName);
            ObjectNames.SetNameSmart(settings, newName);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            string path = AssetDatabase.GetAssetPath(settings);
            if (!string.IsNullOrEmpty(path))
                AssetDatabase.ImportAsset(path);
        }

        /// <summary>当前选中项是否全部是可删除的设置子资产。</summary>
        public static bool IsDeletableSelection(Object[] objects)
        {
            if (objects == null || objects.Length == 0)
                return false;

            foreach (Object obj in objects)
            {
                if (!(obj is TableSettingsAsset settings) || !AssetDatabase.IsSubAsset(settings))
                    return false;
            }
            return true;
        }

        /// <summary>这次导入是删除子资产触发的，不要立刻再创建一个。</summary>
        internal static bool ShouldSkipEnsure(string path)
        {
            return _skipEnsure.Contains(path);
        }

        /// <summary>删除选中的设置子资产。确认后从主资产文件里移除。</summary>
        public static void Delete(Object[] objects)
        {
            if (!IsDeletableSelection(objects))
                return;

            var names = new string[objects.Length];
            for (int i = 0; i < objects.Length; i++)
                names[i] = objects[i].name;

            if (!EditorUtility.DisplayDialog(DeleteCommandName + "？", string.Join("\n", names) + "\n\n此操作不能撤销。", "删除", "取消"))
                return;

            var paths = new HashSet<string>();
            foreach (Object obj in objects)
            {
                var settings = (TableSettingsAsset)obj;
                string path = AssetDatabase.GetAssetPath(settings);
                var table = AssetDatabase.LoadMainAssetAtPath(path) as TableAssetBase;
                if (table != null && table.settingsAsset == settings)
                {
                    table.settingsAsset = null;
                    EditorUtility.SetDirty(table);
                }

                AssetDatabase.RemoveObjectFromAsset(settings);
                Object.DestroyImmediate(settings, true);
                if (!string.IsNullOrEmpty(path))
                    paths.Add(path);
            }

            foreach (string path in paths)
            {
                var table = AssetDatabase.LoadMainAssetAtPath(path) as TableAssetBase;
                if (table == null || table.settingsAsset != null)
                    continue;

                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset is TableSettingsAsset remaining)
                    {
                        table.settingsAsset = remaining;
                        EditorUtility.SetDirty(table);
                        break;
                    }
                }
            }

            _skipEnsure.UnionWith(paths);
            try
            {
                AssetDatabase.SaveAssets();
                foreach (string path in paths)
                    AssetDatabase.ImportAsset(path);
            }
            finally
            {
                _skipEnsure.Clear();
            }
        }
    }
}
