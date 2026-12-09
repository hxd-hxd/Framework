
namespace Framework.Localization
{
    /// <summary>语言名映射提供者接口</summary>
    public interface ILangNameMappingProvider
    {
        /// <summary>尝试获取映射后的目标名称</summary>
        bool TryGetLangName(string mappingName, out string targetName);
    }
}
