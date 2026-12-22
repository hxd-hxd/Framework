using System;

namespace Framework
{
    /// <summary>主资产可实现此接口，覆盖某个子资产字段的创建类型。</summary>
    public interface ISubAssetHost
    {
        /// <summary>返回指定字段的创建类型。返回 null 时按字段声明类型创建。</summary>
        Type GetSubAssetCreateType(string fieldName);
    }
}
