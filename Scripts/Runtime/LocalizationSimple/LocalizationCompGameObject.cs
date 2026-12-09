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

            var cur = language;

            SetItemLanguage(_item, cur);
        }

        public override void SetLanguage(ILanguageProvider languageProvider)
        {
            base.SetLanguage(languageProvider);

            var cur = _currentProvider;

            SetItemLanguage(_item, cur);
        }

    }
}