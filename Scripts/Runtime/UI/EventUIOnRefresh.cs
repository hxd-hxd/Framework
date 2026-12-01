using Framework.Event;

namespace Framework
{
    /// <summary>事件 - UI 刷新
    /// <para>参数 p1：UI</para>
    /// </summary>
    public class EventUIOnRefresh : EventBase<EventUIOnRefresh, IUI>
    {
        public IUI ui { get => p1; set => p1 = value; }
    }
}
