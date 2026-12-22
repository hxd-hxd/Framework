using UnityEngine;

namespace Framework
{
    /// <summary>
    /// 子资产基类。继承后，在主资产上声明对应字段，即可使用创建、改名、删除等子资产处理。
    /// </summary>
    public abstract class SubAssetBase : ScriptableObject
    {
        /// <summary>创建时写入 Project 窗口的默认名字。</summary>
        public virtual string DefaultSubAssetName => GetType().Name;

        /// <summary>为 true 时，主资产落盘后若字段为空会自动创建该子资产。</summary>
        public virtual bool AutoCreateWithHost => true;

        /// <summary>子资产刚创建并挂到主资产后调用。可在这里写入默认数据。</summary>
        public virtual void OnCreated()
        {
        }
    }
}
