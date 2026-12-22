using System.Collections;
using System.Collections.Generic;
using Framework.Test;
using UnityEditor;
using UnityEngine;

namespace FrameworkTest.Editor
{
    [CustomEditor(typeof(TestEditorGenerics<>), true)]
    public class TestEditorGenericsInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();

            EditorGUILayout.LabelField("这是泛型基类标签");
        }
    }
}