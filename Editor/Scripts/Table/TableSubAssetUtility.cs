using Framework.Table;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>表格子资产的创建、显示、改名和删除。具体步骤转到 <see cref="SubAssetUtility"/>。</summary>
    public static class TableSubAssetUtility
    {
        public const string CreateCommandName = "创建子资产";
        public const string RenameCommandName = "重命名子资产";
        public const string DeleteCommandName = "删除子资产";
        public const string SettingsFieldName = "_settingsAsset";

        /// <summary>表格上是否还有允许自动创建、但当前为空的子资产字段。</summary>
        public static bool HasMissingAutoCreate(TableAssetBase table)
        {
            return SubAssetUtility.HasMissingAutoCreate(table);
        }

        /// <summary>主资产已在磁盘上时，补齐所有允许自动创建且当前为空的子资产字段。</summary>
        public static bool EnsureAll(TableAssetBase table, bool recordUndo = false)
        {
            return SubAssetUtility.EnsureAll(table, recordUndo);
        }

        /// <summary>创建指定字段对应的子资产。字段已有引用时直接返回。</summary>
        public static TableSubAssetBase EnsureField(TableAssetBase table, string fieldName, bool recordUndo = false)
        {
            string undoName = fieldName == SettingsFieldName ? TableSettingsAssetUtility.CreateCommandName : null;
            return SubAssetUtility.EnsureField(table, fieldName, recordUndo, undoName) as TableSubAssetBase;
        }

        /// <summary>清掉 HideInHierarchy，让已经创建的子资产在 Project 窗口展开。</summary>
        public static void RevealInProject(TableSubAssetBase subAsset)
        {
            SubAssetUtility.RevealInProject(subAsset);
        }

        /// <summary>清掉表格上所有已创建子资产的 HideInHierarchy。</summary>
        public static void RevealAll(TableAssetBase table)
        {
            SubAssetUtility.RevealAll(table);
        }

        /// <summary>修改子资产在 Project 窗口中显示的名字。</summary>
        public static void Rename(TableSubAssetBase subAsset, string newName)
        {
            SubAssetUtility.Rename(subAsset, newName);
        }

        /// <summary>对象是否是表格主资产下的受管子资产。</summary>
        public static bool IsManagedSubAsset(Object obj)
        {
            if (!(obj is TableSubAssetBase) || !SubAssetUtility.IsManagedSubAsset(obj))
                return false;

            string path = UnityEditor.AssetDatabase.GetAssetPath(obj);
            return UnityEditor.AssetDatabase.LoadMainAssetAtPath(path) is TableAssetBase;
        }

        /// <summary>当前选中项是否全部是可删除的表格子资产。</summary>
        public static bool IsDeletableSelection(Object[] objects)
        {
            if (objects == null || objects.Length == 0)
                return false;

            foreach (Object obj in objects)
            {
                if (!IsManagedSubAsset(obj))
                    return false;
            }

            return true;
        }

        /// <summary>这次导入是删除子资产触发的，不要立刻再创建。</summary>
        internal static bool ShouldSkipEnsure(string path)
        {
            return SubAssetUtility.ShouldSkipEnsure(path);
        }

        /// <summary>删除选中的表格子资产。确认后从主资产文件里移除。</summary>
        public static void Delete(Object[] objects, bool confirm = true)
        {
            if (!IsDeletableSelection(objects))
                return;
            SubAssetUtility.Delete(objects, confirm);
        }

        /// <summary>在表格检视面板上显示已有子资产，并为缺失字段提供创建按钮。</summary>
        public static void DrawInspector(TableAssetBase table, UnityEditor.SerializedObject serializedObject)
        {
            SubAssetUtility.DrawInspector(table, serializedObject, CreateButtonName);
        }

        static string CreateButtonName(string fieldName)
        {
            if (fieldName == SettingsFieldName)
                return TableSettingsAssetUtility.CreateCommandName;
            return null;
        }
    }
}
