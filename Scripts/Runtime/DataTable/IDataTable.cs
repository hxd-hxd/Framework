
namespace Framework.Table
{
    /// <summary>数据表接口</summary>
    public interface IDataTable
    {
        /// <summary>通过 id 获取数据</summary>
        T GetData<T>(string id);

        /// <summary>尝试通过 id 获取数据</summary>
        bool TryGetData<T>(string id, out T data);

        /// <summary>通过 id 设置数据</summary>
        void SetData<T>(string id, T data);

        /// <summary>尝试通过 id 移除数据</summary>
        bool RemoveData<T>(string id);
    }
}
