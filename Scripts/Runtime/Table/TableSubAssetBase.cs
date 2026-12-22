using Framework;

namespace Framework.Table
{
    /// <summary>
    /// 表格子资产基类。继承后，在表格上声明对应字段，即可使用创建、改名、删除等子资产处理。
    /// </summary>
    public abstract class TableSubAssetBase : SubAssetBase
    {
        /// <summary>为 true 时，表格落盘后若字段为空会自动创建该子资产。</summary>
        public virtual bool AutoCreateWithTable => true;

        /// <summary>为 true 时，主资产落盘后若字段为空会自动创建该子资产。</summary>
        public override bool AutoCreateWithHost => AutoCreateWithTable;
    }
}
