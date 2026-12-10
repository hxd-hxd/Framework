using System;
using System.Collections;
using System.Collections.Generic;
using Framework.Localization;

namespace Framework.LocalizationSimple
{
    /// <summary>游戏对象本地化组件，逻辑功能导向的</summary>
    public class LocalizationCompGameObject : LocalizationCompBase
    {
        public LocalizationItemGameObject _item;

        public override void GetAllItem(ref List<ILocalizationItem> items)
        {
            items ??= TypePool.root.GetList<ILocalizationItem>();
            if (_item != null) items.Add(_item);
        }

        public override void SetLanguage(string language)
        {
            base.SetLanguage(language);

            SetItemLanguageByLang(_item);
        }

        public override void SetLanguage(ILanguageProvider languageProvider)
        {
            base.SetLanguage(languageProvider);

            SetItemLanguageByProvider(_item);
        }

    }
}