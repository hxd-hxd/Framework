using System;
using System.Collections;
using System.Collections.Generic;
using Framework.Localization;

namespace Framework.LocalizationSimple
{
    /// <summary>字符串本地化组件，数据导向的</summary>
    public class LocalizationCompSprite : LocalizationCompBase
    {
        public LocalizationItemSprite _item;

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