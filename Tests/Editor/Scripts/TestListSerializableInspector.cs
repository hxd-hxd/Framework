using System.Collections;
using System.Collections.Generic;
using Framework.Test;
using UnityEditor;
using UnityEngine;

namespace FrameworkTest.Editor
{
    [CustomEditor(typeof(TestListSerializable), true)]
    public class TestListSerializableInspector : UnityEditor.Editor
    {
        TestListSerializable my => target as TestListSerializable;

        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();

            if (GUILayout.Button("清除列表"))
            {
                my.list.Clear();
            }

            if (GUILayout.Button("添加 5 个 null 到列表"))
            {
                for (int i = 0; i < 5; i++)
                {
                    my.list.Add(null);
                }
            }
        }
    }
}