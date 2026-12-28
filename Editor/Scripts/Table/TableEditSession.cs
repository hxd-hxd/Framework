using System;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 结构修改的提交时机。先把本帧字段写回，再延到下一帧改数组，避免同一帧改布局。
    /// 撤销分组也只放在这里。
    /// </summary>
    public sealed class TableEditSession
    {
        public SerializedObject SerializedObject;
        public Action Repaint;

        /// <summary>数组已经改完、尚未 Apply 时调用，用来夹紧选区这类不进序列化的状态。</summary>
        public Action AfterMutate;

        /// <summary>
        /// 先提交本帧已经改过的字段，再延后执行。调用后会退出当前 GUI。
        /// </summary>
        public void Commit(string undoName, Action mutate)
        {
            SerializedObject serializedObject = SerializedObject;
            if (serializedObject != null && serializedObject.targetObject != null)
            {
                serializedObject.ApplyModifiedProperties();
                TableSerializedLookupCache.Invalidate();
            }
            Defer(undoName, mutate);
            GUIUtility.ExitGUI();
        }

        public void Defer(string undoName, Action mutate)
        {
            SerializedObject serializedObject = SerializedObject;
            int id = serializedObject != null && serializedObject.targetObject != null
                ? serializedObject.targetObject.GetInstanceID()
                : 0;
            EditorApplication.delayCall += () =>
            {
                SerializedObject current = SerializedObject;
                if (current == null || current.targetObject == null)
                    return;
                if (current.targetObject.GetInstanceID() != id)
                    return;
                ApplyMutation(undoName, mutate);
            };
        }

        void ApplyMutation(string undoName, Action mutate)
        {
            SerializedObject serializedObject = SerializedObject;
            if (serializedObject == null || serializedObject.targetObject == null)
                return;

            serializedObject.Update();
            TableSerializedLookupCache.Begin(serializedObject);
            Undo.IncrementCurrentGroup();
            if (mutate != null)
                mutate();
            if (AfterMutate != null)
                AfterMutate();
            if (serializedObject.ApplyModifiedProperties())
                TableSerializedLookupCache.NotifyAssetWritten();
            TableSerializedLookupCache.Invalidate();
            Undo.SetCurrentGroupName(undoName);
            if (Repaint != null)
                Repaint();
        }
    }
}
