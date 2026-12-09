using System;
using System.Collections;
using System.Collections.Generic;
using Framework.Localization;
using UnityEngine;
using UnityEngine.Events;

namespace Framework.LocalizationSimple
{
    /// <summary>字符串本地化项，数据导向的</summary>
    [Serializable]
    public class LocalizationItem<Data> : LocalizationItemBase<Data>
        where Data : LocalizationDataBase
    {
        [SerializeField]
        [LocalizationDataCfg(LocalizationDataCfgMode.OnlyLang)]
        private List<Data> _datas = new List<Data>();

        [SerializeField]
        private UnityEvent<Data> _onExecute;

        public override List<Data> datas { get => _datas; set => _datas = value; }

        public UnityEvent<Data> onExecute { get => _onExecute; set => _onExecute = value; }

        protected override void Execute(Data data)
        {
            if (data != null)
            {
                _onExecute?.Invoke(data);
            }
        }
    }
}
