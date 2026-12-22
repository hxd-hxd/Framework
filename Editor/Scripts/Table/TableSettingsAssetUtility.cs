using Framework.Table;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>为表格资产创建并挂上设置子资产。具体步骤转到 <see cref="TableSubAssetUtility"/>。</summary>
    public static class TableSettingsAssetUtility
    {
        public const string CreateCommandName = "创建表格设置子资产";
        public const string RenameCommandName = "重命名设置子资产";
        public const string DeleteCommandName = "删除设置子资产";

        /// <summary>主资产已在磁盘上且还没有设置子资产时，创建并写入引用。</summary>
        public static TableSettingsAsset Ensure(TableAssetBase table, bool recordUndo = false)
        {
            if (table == null)
                return null;
            if (table.settingsAsset != null)
                return table.settingsAsset;

            TableSubAssetUtility.EnsureField(table, TableSubAssetUtility.SettingsFieldName, recordUndo);
            return table.settingsAsset;
        }

        /// <summary>清掉 HideInHierarchy，让已经创建的设置子资产在 Project 窗口展开。</summary>
        public static void RevealInProject(TableSettingsAsset settings)
        {
            TableSubAssetUtility.RevealInProject(settings);
        }

        /// <summary>修改设置子资产在 Project 窗口中显示的名字。</summary>
        public static void Rename(TableSettingsAsset settings, string newName)
        {
            TableSubAssetUtility.Rename(settings, newName);
        }

        /// <summary>当前选中项是否全部是可删除的设置子资产。</summary>
        public static bool IsDeletableSelection(Object[] objects)
        {
            if (objects == null || objects.Length == 0)
                return false;

            foreach (Object obj in objects)
            {
                if (!(obj is TableSettingsAsset) || !TableSubAssetUtility.IsManagedSubAsset(obj))
                    return false;
            }

            return true;
        }

        /// <summary>这次导入是删除子资产触发的，不要立刻再创建一个。</summary>
        internal static bool ShouldSkipEnsure(string path)
        {
            return TableSubAssetUtility.ShouldSkipEnsure(path);
        }

        /// <summary>删除选中的设置子资产。确认后从主资产文件里移除。</summary>
        public static void Delete(Object[] objects)
        {
            if (!IsDeletableSelection(objects))
                return;
            TableSubAssetUtility.Delete(objects);
        }
    }
}
