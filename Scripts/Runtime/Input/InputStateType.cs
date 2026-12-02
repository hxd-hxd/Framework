
namespace Framework.InputTool
{
    /// <summary>输入状态</summary>
    public enum InputStateType : byte
    {
        None = 0,
        /// <summary>进入</summary>
        Enter,
        /// <summary>持续</summary>
        Holding,
        /// <summary>退出</summary>
        Exit,
    }
}