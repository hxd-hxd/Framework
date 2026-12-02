using System;

namespace Framework.InputTool
{
    /// <summary>通用输入数据
    /// <para><typeparamref name="T"/>：输入类型</para>
    /// </summary>
    public struct CommonInputData<T> : IEquatable<CommonInputData<T>>
    {
        public int id;

        public T inputType;

        public InputStateType inputState;

        public object userData;

        public CommonInputData(int id, T inputType)
        {
            this.id = id;
            this.inputType = inputType;
            this.inputState = InputStateType.Enter;
            this.userData = null;
        }

        public CommonInputData(int id, T inputType, InputStateType inputState)
        {
            this.id = id;
            this.inputType = inputType;
            this.inputState = inputState;
            this.userData = null;
        }

        public bool Equals(CommonInputData<T> other)
        {
            return id == other.id && Equals(inputType, other.inputType);
        }

        public override bool Equals(object obj)
        {
            return obj is CommonInputData<T> other && Equals(other);
        }

        public readonly override int GetHashCode()
        {
            return HashCode.Combine(id, inputType);
        }
    }
}
