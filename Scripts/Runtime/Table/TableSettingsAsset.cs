using System.Collections;
using System.Collections.Generic;
using Framework;
using UnityEngine;

namespace Framework.Table
{
    /// <summary>表格设置资产</summary>
    public partial class TableSettingsAsset : TableSettingsAssetBase, ISerializationCallbackReceiver
    {
        public TableSettingsData settingsData;

        /// <summary>创建后补齐设置数据和行高列宽字典。</summary>
        public override void OnCreated()
        {
            if (settingsData != null)
                return;

            settingsData = new TableSettingsData
            {
                rowsHight = new DictionarySerializable<int, float>(),
                columnsWidth = new DictionarySerializable<int, float>(),
                fieldColumnsWidth = new DictionarySerializable<int, float>(),
            };
        }

        /// <summary>序列化前把专属行高、列宽字典刷进列表。嵌套设置数据里的字典不一定能单独收到回调。</summary>
        public void OnBeforeSerialize()
        {
            FlushSizeMaps();
        }

        public void OnAfterDeserialize()
        {
        }

        /// <summary>把行高、列宽字典立刻写入序列化列表。</summary>
        public void FlushSizeMaps()
        {
            if (settingsData == null)
                return;
            if (settingsData.rowsHight != null)
                settingsData.rowsHight.FlushSerializedEntries();
            if (settingsData.columnsWidth != null)
                settingsData.columnsWidth.FlushSerializedEntries();
            if (settingsData.fieldColumnsWidth != null)
                settingsData.fieldColumnsWidth.FlushSerializedEntries();
        }
    }
}
