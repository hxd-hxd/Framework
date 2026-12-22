using System;
using System.Collections;
using System.Collections.Generic;

namespace Framework.Table
{
    /// <summary>表格资产基类</summary>
    public abstract partial class TableAssetBase<T> : TableAssetBase
    {
        public override Type CellType => typeof(T);
        /// <summary>获取单元格数据
        /// <para>行、列均从 1 开始</para>
        /// </summary>
        public abstract T GetCellData(int row, int column);

        /// <summary>设置单元格数据
        /// <para>行、列均从 1 开始</para>
        /// </summary>
        public abstract void SetCellData(int row, int column, T data);

        /// <summary>尝试获取单元格数据
        /// <para>行、列均从 1 开始</para>
        /// </summary>
        public abstract bool TryGetCellData(int row, int column, out T data);

        /// <summary>创建数据</summary>
        public virtual T CreateData()
        {
            return TableCellValues.CreateEmpty<T>();
        }

        #region 泛型方法
        public override T1 GetCellData<T1>(int row, int column)
        {
            if (GetCellData(row, column) is T1 r)
                return r;
            return default;
        }

        public override void SetCellData<T1>(int row, int column, T1 data)
        {
            if (data is T r)
                SetCellData(row, column, r);
        }

        public override bool TryGetCellData<T1>(int row, int column, out T1 data)
        {
            data = default;
            if (TryGetCellData(row, column, out var str))
            {
                if (str is T1 r)
                {
                    data = r;
                    return true;
                }
            }
            return default;
        } 
        #endregion

        ///// <summary>通过 id 获取数据</summary>
        //public abstract T GetData(string id);

        ///// <summary>通过 id 设置数据</summary>
        //public abstract void SetData(string id, T data);

        ///// <summary>尝试通过 id 获取数据</summary>
        //public abstract bool TryGetData(string id, out T data);

        //public override T1 CreateData<T1>()
        //{
        //    T1 r = default;
        //    if (r is T)
        //    {
        //        var d = CreateData();
        //        if (d is T1 t1)
        //            r = t1;
        //    }
        //    return r;
        //}

        //public override T1 GetData<T1>(string id)
        //{
        //    if (GetData(id) is T1 r)
        //        return r;
        //    return default;
        //}

        //public override void SetData<T1>(string id, T1 data)
        //{
        //    if (data is T r)
        //        SetData(id, r);
        //}

        //public override bool TryGetData<T1>(string id, out T1 data)
        //{
        //    data = default;
        //    if (TryGetData(id, out var str))
        //    {
        //        if (str is T1 r)
        //        {
        //            data = r;
        //            return true;
        //        }
        //    }
        //    return default;
        //}

    }
}
