using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Prob
{
    /// <summary>
    /// 概率生成器
    /// <para>可以这么理解原理：<see cref="ProbDevice"/> 生成器类似磁盘，<see cref="ProbBranch"/> 分支类似文件夹，<see cref="ProbItem"/> 类似各种文件</para>
    /// <para>就是随机在文件夹里找一个文件，根据你设定的 probValue 大小，其被随机到的概率也不同</para>
    /// <para><see cref="IProb.probValue"/> 概率值可以是任何大于零的数，但是推荐自己提前计算好值，然后填入，以免出现概率问题而难以追踪</para>
    /// </summary>
    [System.Serializable]
    public class ProbDevice : BaseContainer<string, ProbBranch, ProbItem>
    {
        static ProbDevice<bool> boolPd = new ProbDevice<bool>();

        [SerializeField]
        private string _containerName = "Node";

        [SerializeField]
        private bool _isDirty = true;

        private IRandomProvider _randomProvider;

        [SerializeField]
        private List<ProbItem> _items = new List<ProbItem>();
        [SerializeField]
        private List<ProbBranch> _branchs = new List<ProbBranch>();

        public override List<ProbItem> items
        {
            get => _items;
            set
            {
                if (!Equals(_items, value))
                {
                    isDirty = true;
                    isBindOwner = false;
                }
                _items = value;
            }
        }
        public override List<ProbBranch> branchs
        {
            get => _branchs;
            set
            {
                if (!Equals(_branchs, value))
                {
                    isDirty = true;
                    isBindOwner = false;
                }
                _branchs = value;
            }
        }
        public override string containerName { get => _containerName; set => _containerName = value; }

        /// <summary>随机提供者，未设置则使用 <see cref="RandomProvider.instance"/></summary>
        public override IRandomProvider randomProvider { get => _randomProvider ?? RandomProvider.instance; set { _randomProvider = value; } }

        public override bool isDirty { get => _isDirty; set => _isDirty = value; }

        /// <summary>深度克隆</summary>
        public ProbDevice Clone()
        {
            var p = TypePool.root.Get<ProbDevice>();
            foreach (var item in items)
            {
                p.AddItem(item.Clone());
            }
            foreach (var item in branchs)
            {
                p.AddBranch(item.Clone());
            }
            return p;
        }

        static ProbDevice()
        {
            boolPd.AddItem(1, true);
            boolPd.AddItem(1, false);
        }

        /// <summary>
        /// 随机 <see cref="bool"/>，概率值可以填任意正数，他们会按比例进行计算
        /// <para><paramref name="truePV"/>：true 的概率值</para>
        /// <para><paramref name="falsePV"/>：false 的概率值</para>
        /// </summary>
        public static bool RandomBool(float truePV, float falsePV)
        {
            boolPd.FindItem(true).probValue = truePV;
            boolPd.FindItem(false).probValue = falsePV;
            return boolPd.GetRandomValue();
        }

        /// <summary>
        /// 随机 <see cref="bool"/>，概率值基准为 100，true 的概率值为 <paramref name="truePV"/>，false 的概率值为 100 - <paramref name="truePV"/>
        /// </summary>
        public static bool RandomBool100(float truePV)
        {
            truePV = Mathf.Clamp(truePV, 0f, 100f);
            boolPd.FindItem(true).probValue = truePV;
            boolPd.FindItem(false).probValue = 100f - truePV;
            return boolPd.GetRandomValue();
        }
    }

    /// <summary>
    /// 概率生成器
    /// <para>可以这么理解原理：<see cref="ProbDevice"/> 生成器类似磁盘，<see cref="ProbBranch"/> 分支类似文件夹，<see cref="ProbItem"/> 类似各种文件</para>
    /// <para>就是随机在文件夹里找一个文件，根据你设定的 probValue 大小，其被随机到的概率也不同</para>
    /// <para><see cref="IProb.probValue"/> 概率值可以是任何大于零的数，但是推荐自己提前计算好值，然后填入，以免出现概率问题而难以追踪</para>
    /// </summary>
    [System.Serializable]
    public class ProbDevice<T> : BaseContainer<T, ProbBranch<T>, ProbItem<T>>
    {
        [SerializeField]
        private string _containerName = "Node";

        [SerializeField]
        private bool _isDirty = true;

        private IRandomProvider _randomProvider;

        [Header("ReadOnly")]
        [SerializeField]
        private List<ProbItem<T>> _items = new List<ProbItem<T>>();
        [SerializeField]
        private List<ProbBranch<T>> _branchs = new List<ProbBranch<T>>();

        public override List<ProbItem<T>> items
        {
            get => _items;
            set
            {
                if (!Equals(_items, value))
                {
                    isDirty = true;
                    isBindOwner = false;
                }
                _items = value;
            }
        }
        public override List<ProbBranch<T>> branchs
        {
            get => _branchs;
            set
            {
                if (!Equals(_branchs, value))
                {
                    isDirty = true;
                    isBindOwner = false;
                }
                _branchs = value;
            }
        }
        public override string containerName { get => _containerName; set => _containerName = value; }

        /// <summary>随机提供者，未设置则使用 <see cref="RandomProvider.instance"/></summary>
        public override IRandomProvider randomProvider { get => _randomProvider ?? RandomProvider.instance; set { _randomProvider = value; } }

        public override bool isDirty { get => _isDirty; set => _isDirty = value; }

        /// <summary>深度克隆</summary>
        public ProbDevice<T> Clone()
        {
            var p = TypePool.root.Get<ProbDevice<T>>();
            foreach (var item in items)
            {
                p.AddItem(item.Clone());
            }
            foreach (var item in branchs)
            {
                p.AddBranch(item.Clone());
            }
            return p;
        }

    }
}
