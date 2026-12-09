using System;
using System.Collections;
using System.Collections.Generic;
using Framework.Localization;
using UnityEngine;
using UnityEngine.Events;

namespace Framework.LocalizationSimple
{
    using LocalizationData = LocalizationData<UnityEvent>;

    /// <summary>事件本地化项，数据导向的</summary>
    [Serializable]
    public class LocalizationItemEvent : LocalizationItemBase<LocalizationData>
    {
        [SerializeField]
        [LocalizationDataCfg(LocalizationDataCfgMode.OnlyLang)]
        private List<LocalizationData> _datas = new List<LocalizationData>();

        public override List<LocalizationData> datas { get => _datas; set => _datas = value; }

        protected override void Execute(LocalizationData data)
        {
            if (data != null)
            {
                data._data?.Invoke();
            }
        }
    }
}
