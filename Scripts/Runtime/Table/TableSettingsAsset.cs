using System.Collections;
using System.Collections.Generic;
using Framework;
using UnityEngine;

namespace Framework.Table
{
    /// <summary>表格设置资产</summary>
    public partial class TableSettingsAsset : TableSettingsAssetBase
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
            };
        }
    }
}
