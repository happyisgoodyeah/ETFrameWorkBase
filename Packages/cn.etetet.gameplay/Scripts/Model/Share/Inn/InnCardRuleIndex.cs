using System.Linq;

namespace ET
{
    public partial class InnModifierConfigCategory
    {
        /// <summary>按卡牌配置编号分组的收益修正规则</summary>
        public ILookup<int, InnModifierConfig> ByCard { get; private set; }

        /// <summary>在配置加载和重载时按卡牌编号重建收益修正索引</summary>
        partial void EndRef()
        {
            ByCard = DataList.ToLookup(rule => rule.CardId);
        }
    }

    public partial class InnCardTriggerConfigCategory
    {
        /// <summary>按卡牌配置编号分组的触发规则</summary>
        public ILookup<int, InnCardTriggerConfig> ByCard { get; private set; }

        /// <summary>按卡牌编号分组，保留同一卡牌各条触发规则的配表顺序</summary>
        partial void EndRef()
        {
            ByCard = DataList.ToLookup(rule => rule.CardId);
        }
    }
}
