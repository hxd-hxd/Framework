using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 表格窗口的打开方式。默认仍是每张表一扇独立浮窗。
    /// 打开标签归类后，新开的表格窗口会加成已有表格窗口的标签。
    /// </summary>
    public static class TableAssetEditorWindowOpenSettings
    {
        const string PrefsKey = "Framework.Table.OpenWindowsAsTabs";
        const string MenuPath = "Tools/Framework/表格窗口以标签打开";

        static readonly GUIContent OpenAsTabsContent = new GUIContent(
            "新窗口以标签打开",
            "关闭时每张表各自打开独立窗口。打开后，新开的表格窗口会归到已有表格窗口的标签里。只影响之后打开的窗口。");

        static readonly FieldInfo ParentField = typeof(EditorWindow).GetField(
            "m_Parent",
            BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>打开后，新开的表格窗口归到已有表格窗口的标签组。</summary>
        public static bool OpenAsTabs
        {
            get { return EditorPrefs.GetBool(PrefsKey, false); }
            set { EditorPrefs.SetBool(PrefsKey, value); }
        }

        /// <summary>在表格窗口里画出打开方式开关。</summary>
        public static void DrawToggle()
        {
            bool openAsTabs = OpenAsTabs;
            bool next = EditorGUILayout.ToggleLeft(OpenAsTabsContent, openAsTabs);
            if (next != openAsTabs)
                OpenAsTabs = next;
        }

        /// <summary>找出可停靠的已有表格窗口。优先当前焦点窗口。</summary>
        public static TableAssetEditorWindowBase FindTabHostWindow()
        {
            EditorWindow focused = EditorWindow.focusedWindow;
            TableAssetEditorWindowBase focusedTable = focused as TableAssetEditorWindowBase;
            if (IsShown(focusedTable))
                return focusedTable;

            TableAssetEditorWindowBase[] windows = Resources.FindObjectsOfTypeAll<TableAssetEditorWindowBase>();
            for (int i = 0; i < windows.Length; i++)
            {
                if (IsShown(windows[i]))
                    return windows[i];
            }

            return null;
        }

        /// <summary>当前已打开表格窗口的实际类型。焦点窗口的类型排在前面。</summary>
        public static Type[] CollectOpenTableWindowTypes()
        {
            List<Type> types = TypePool.root.GetList<Type>();
            try
            {
                TableAssetEditorWindowBase host = FindTabHostWindow();
                if (host != null)
                    types.Add(host.GetType());

                TableAssetEditorWindowBase[] windows = Resources.FindObjectsOfTypeAll<TableAssetEditorWindowBase>();
                for (int i = 0; i < windows.Length; i++)
                {
                    TableAssetEditorWindowBase window = windows[i];
                    if (!IsShown(window))
                        continue;

                    Type type = window.GetType();
                    if (!types.Contains(type))
                        types.Add(type);
                }

                return types.ToArray();
            }
            finally
            {
                TypePool.root.Return(types);
            }
        }

        /// <summary>把新窗口加成宿主窗口所在标签组。成功返回 true。</summary>
        public static bool TryDockAsTab(EditorWindow host, EditorWindow window)
        {
            if (host == null || window == null || ParentField == null)
                return false;

            object dockArea = ParentField.GetValue(host);
            if (dockArea == null)
                return false;

            MethodInfo addTab = dockArea.GetType().GetMethod(
                "AddTab",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new[] { typeof(EditorWindow), typeof(bool) },
                null);
            if (addTab == null)
                return false;

            try
            {
                addTab.Invoke(dockArea, new object[] { window, true });
            }
            catch (Exception)
            {
                return false;
            }

            return ParentField.GetValue(window) != null;
        }

        [MenuItem(MenuPath, false, 101)]
        static void ToggleOpenAsTabs()
        {
            OpenAsTabs = !OpenAsTabs;
        }

        [MenuItem(MenuPath, true)]
        static bool ToggleOpenAsTabsValidate()
        {
            Menu.SetChecked(MenuPath, OpenAsTabs);
            return true;
        }

        static bool IsShown(TableAssetEditorWindowBase window)
        {
            if (window == null)
                return false;
            if (ParentField == null)
                return true;
            return ParentField.GetValue(window) != null;
        }
    }
}
