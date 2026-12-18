using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 详情栏列出的属性。外壳只按序号询问，不接收 SerializedProperty，也不认识具体字段。
    /// 嵌套字段要分开比较时，由实现按子属性返回多条；外壳不会把这些子属性再合成一次父属性比较。
    /// Draw 负责把 <see cref="GetLabel"/> 画进给定矩形。矩形高度来自 <see cref="GetHeight"/>。
    /// </summary>
    public interface ITableDetailPropertySource
    {
        int Count { get; }

        GUIContent GetLabel(int index);

        /// <summary>这一条本帧要占的高度。外壳用它分配 <see cref="Draw"/> 的矩形。</summary>
        float GetHeight(int index, TableContext context);

        bool IsMixed(int index, TableContext context);

        /// <summary>画出这一条。这一帧改了该属性则返回 true。</summary>
        bool Draw(Rect rect, int index, bool mixed, TableContext context);

        /// <summary>把这一条的当前编辑结果写到指定坐标。只应写这一条，不要写整格。</summary>
        void Apply(int index, int row, int column, TableContext context);
    }
}
