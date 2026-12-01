using Framework.Event;

namespace Framework.UI
{
    /// <summary>事件 - UI 启用或禁用
    /// <para>参数 p1：UI</para>
    /// <para>参数 p2：启用或禁用</para>
    /// </summary>
    public class EventUIOnEnable : EventBase<EventUIOnEnable, IUI, bool>
    {
        public IUI ui { get => p1; set => p1 = value; }

        /// <summary>启用或禁用</summary>
        public bool enable { get => p2; set => p2 = value; }
    }
}
