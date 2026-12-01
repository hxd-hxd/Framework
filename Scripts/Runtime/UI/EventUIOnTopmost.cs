using Framework.Event;

namespace Framework
{
    /// <summary>事件 - UI 置顶
    /// <para>参数 p1：UI</para>
    /// </summary>
    public class EventUIOnTopmost : EventBase<EventUIOnTopmost, IUI>
    {
        public IUI ui { get => p1; set => p1 = value; }
    }
}
