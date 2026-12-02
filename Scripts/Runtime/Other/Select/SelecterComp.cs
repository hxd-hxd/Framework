using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework
{
#if UNITY_EDITOR
    using UnityEditor;

    [CustomEditor(typeof(SelecterComp))]
    public class SelecterCompInspector : UnityEditor.Editor
    {
        SelecterComp my => (SelecterComp)target;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            //EditorGUILayout.LabelField("监视器", EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {

            }
        }
    }
#endif

    public class SelecterComp : MonoBehaviour
    {
        //public int _defaultSelect = 0;

        public Selecter _selecter;

        void Start()
        {
            _selecter.Init();

            bool hasSelect = false;
            // 检查是否有选中的 
            if (_selecter.curItem == null)
            {
                for (int i = 0; i < _selecter.Count; i++)
                {
                    if (_selecter[i].isSelect)
                    {
                        _selecter.curItem = _selecter[i];
                        hasSelect = true;
                        break;
                    }
                }
            }

            if (!hasSelect)
            {
                // 单选
                if (!_selecter.allowMultipleSelections)
                {
                    // 不可取消
                    if (!_selecter.allowCancelSelections)
                    {
                        _selecter.curItem = _selecter.GetCanSelectItem(0);
                    }
                }
            }
        }

        /// <summary>选择当前项的偏移项</summary>
        public void SelectAdd(int offset)
        {
            _selecter.SelectAdd(offset);
        }

        /// <summary>切换指定索引选项的选中状态</summary>
        public void SelectChange(int offset)
        {
            _selecter.SelectChange(offset);
        }

        /// <summary>执行当前项</summary>
        public void ExecuteCurItem()
        {
            //var curItem = _selecter.curItem;
            //if (curItem != null) curItem.Execute();

            foreach (var curItem in _selecter.curItems)
            {
                if (curItem != null) curItem.Execute();
            }
        }
    }
}
