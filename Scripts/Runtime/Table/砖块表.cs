using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Table
{
    /// <summary>表格设置资产基类</summary>
    public abstract partial class TableSettingsAssetBase : TableSubAssetBase
    {
        /// <summary>创建时写入 Project 窗口的默认名字。</summary>
        public override string DefaultSubAssetName => "设置";
    }
}
