using System;
using System.IO;
using Framework.Editor;
using Framework.Table;
using Framework.Test;
using UnityEditor;
using UnityEngine;

namespace FrameworkTestEditor
{
    /// <summary>验证通用表格子资产：额外字段、替换设置类型、改名和删除。</summary>
    public static class TestCustomSubAssetTableVerify
    {
        const string TempFolder = "Assets/Framework/Tests/Table";
        const string TempPath = TempFolder + "/_tmp_custom_subasset_table.asset";
        const string GenericTempPath = TempFolder + "/_tmp_generic_subasset_host.asset";
        const string ExistingTablePath = TempFolder + "/测试表格.asset";
        const string ResultPath = "Temp/TestCustomSubAssetTableVerify.txt";

        [MenuItem("Tools/Framework/验证自定义表格子资产")]
        public static void RunFromMenu()
        {
            Run();
        }

        public static void Run()
        {
            string result;
            try
            {
                VerifyExistingTable();
                VerifyCustomTable();
                VerifyGenericHost();
                result = "PASS";
                Debug.Log("自定义表格子资产验证通过。");
            }
            catch (Exception ex)
            {
                result = "FAIL\n" + ex;
                Debug.LogError("自定义表格子资产验证失败。\n" + ex);
            }
            finally
            {
                CleanupTempAsset();
            }

            Directory.CreateDirectory("Temp");
            File.WriteAllText(ResultPath, result);
            if (Application.isBatchMode)
                EditorApplication.Exit(result.StartsWith("PASS", StringComparison.Ordinal) ? 0 : 1);
        }

        static void VerifyExistingTable()
        {
            var table = AssetDatabase.LoadAssetAtPath<TableAsset>(ExistingTablePath);
            if (table == null)
                throw new InvalidOperationException("找不到已有测试表格：" + ExistingTablePath);
            if (table.settingsAsset == null)
                throw new InvalidOperationException("已有测试表格缺少设置子资产。");
            if (table.settingsAsset.GetType() != typeof(TableSettingsAsset))
                throw new InvalidOperationException("已有测试表格的设置子资产类型被改掉了。");
            if (table.settingsAsset.name != "设置")
                throw new InvalidOperationException("已有测试表格的设置子资产名字不是「设置」。");
            if (table.settingsAsset.settingsData == null)
                throw new InvalidOperationException("已有测试表格的设置数据丢失。");
        }

        static void VerifyCustomTable()
        {
            CleanupTempAsset();

            var table = ScriptableObject.CreateInstance<TestCustomSubAssetTable>();
            AssetDatabase.CreateAsset(table, TempPath);
            AssetDatabase.SaveAssets();

            table = AssetDatabase.LoadAssetAtPath<TestCustomSubAssetTable>(TempPath);
            if (table == null)
                throw new InvalidOperationException("测试表格创建失败。");

            TableSubAssetUtility.EnsureAll(table);
            table = AssetDatabase.LoadAssetAtPath<TestCustomSubAssetTable>(TempPath);

            if (!(table.settingsAsset is TestCustomTableSettings))
                throw new InvalidOperationException("替换设置类型后没有生成 TestCustomTableSettings。");
            if (table.settingsAsset.name != "设置")
                throw new InvalidOperationException("替换后的设置子资产默认名不是「设置」。");
            if (table.settingsAsset.settingsData == null)
                throw new InvalidOperationException("替换后的设置子资产没有初始化 settingsData。");
            if (table.extraSettings == null)
                throw new InvalidOperationException("额外子资产没有自动创建。");
            if (table.extraSettings.GetType() != typeof(TestCustomTableExtraSettings))
                throw new InvalidOperationException("额外子资产类型不正确。");
            if (table.extraSettings.name != "扩展设置")
                throw new InvalidOperationException("额外子资产默认名不是「扩展设置」。");

            TableSubAssetUtility.Rename(table.extraSettings, "自定义扩展");
            table = AssetDatabase.LoadAssetAtPath<TestCustomSubAssetTable>(TempPath);
            if (table.extraSettings == null || table.extraSettings.name != "自定义扩展")
                throw new InvalidOperationException("额外子资产改名失败。");

            TableSubAssetUtility.Rename(table.settingsAsset, "自定义设置");
            table = AssetDatabase.LoadAssetAtPath<TestCustomSubAssetTable>(TempPath);
            if (table.settingsAsset == null || table.settingsAsset.name != "自定义设置")
                throw new InvalidOperationException("替换后的设置子资产改名失败。");

            TableSubAssetUtility.Delete(new UnityEngine.Object[] { table.extraSettings }, false);
            table = AssetDatabase.LoadAssetAtPath<TestCustomSubAssetTable>(TempPath);
            if (table.extraSettings != null)
                throw new InvalidOperationException("额外子资产删除后引用还在。");
            if (table.settingsAsset == null)
                throw new InvalidOperationException("删除额外子资产时误删了设置子资产。");

            TableSubAssetUtility.Delete(new UnityEngine.Object[] { table.settingsAsset }, false);
            table = AssetDatabase.LoadAssetAtPath<TestCustomSubAssetTable>(TempPath);
            if (table.settingsAsset != null)
                throw new InvalidOperationException("设置子资产删除后引用还在。");
        }

        static void VerifyGenericHost()
        {
            CleanupGenericTempAsset();

            var host = ScriptableObject.CreateInstance<TestGenericSubAssetHost>();
            AssetDatabase.CreateAsset(host, GenericTempPath);
            AssetDatabase.SaveAssets();

            host = AssetDatabase.LoadAssetAtPath<TestGenericSubAssetHost>(GenericTempPath);
            if (host == null)
                throw new InvalidOperationException("通用子资产宿主创建失败。");

            SubAssetUtility.EnsureAll(host);
            host = AssetDatabase.LoadAssetAtPath<TestGenericSubAssetHost>(GenericTempPath);
            if (host.extraSettings == null)
                throw new InvalidOperationException("通用宿主的子资产没有自动创建。");
            if (host.extraSettings.GetType() != typeof(TestGenericSubAsset))
                throw new InvalidOperationException("通用宿主的子资产类型不正确。");
            if (host.extraSettings.name != "通用设置")
                throw new InvalidOperationException("通用宿主的子资产默认名不是「通用设置」。");

            SubAssetUtility.Rename(host.extraSettings, "自定义通用设置");
            host = AssetDatabase.LoadAssetAtPath<TestGenericSubAssetHost>(GenericTempPath);
            if (host.extraSettings == null || host.extraSettings.name != "自定义通用设置")
                throw new InvalidOperationException("通用宿主的子资产改名失败。");

            SubAssetUtility.Delete(new UnityEngine.Object[] { host.extraSettings }, false);
            host = AssetDatabase.LoadAssetAtPath<TestGenericSubAssetHost>(GenericTempPath);
            if (host.extraSettings != null)
                throw new InvalidOperationException("通用宿主的子资产删除后引用还在。");
        }

        static void CleanupTempAsset()
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(TempPath) != null)
                AssetDatabase.DeleteAsset(TempPath);
            CleanupGenericTempAsset();
        }

        static void CleanupGenericTempAsset()
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(GenericTempPath) != null)
                AssetDatabase.DeleteAsset(GenericTempPath);
        }
    }
}
