using Framework.Event;

namespace Framework
{
    /// <summary>事件 - UI 覆盖
    /// <para>参数 p1：UI</para>
    /// </summary>
    public class EventUIOnCovered : EventBase<EventUIOnCovered, IUI>
    {
        public IUI ui { get => p1; set => p1 = value; }
    }
}
