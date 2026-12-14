using System;
using System.Collections.Generic;
using UnityEngine;

namespace ET.Client
{
    [FriendOf(typeof(InnCardItemComponent))]
    [FriendOf(typeof(Card))]
    public static partial class InnCardItemComponentSystem
    {
        /// <summary>将卡牌射线命中的根节点关联到可复用的卡面实体</summary>
        [EntitySystem]
        private static void YIUIInitialize(this InnCardItemComponent self)
        {
            self.UIBase.OwnerGameObject.GetComponent<GameObjectEntityRef>().Entity = self;
        }

        /// <summary>释放托管的交互监听</summary>
        [EntitySystem]
        private static void Destroy(this InnCardItemComponent self)
        {
            if (self.u_ComPointer != null) self.u_ComPointer.triggers.Clear();
        }

        /// <summary>在手牌和建筑槽位中显示卡面、中文类型与属性</summary>
        public static void ShowCard(this InnCardItemComponent self, Card card, bool selected, bool interactive,
            EntityRef<InnSlotItemComponent> slot = default)
        {
            self.Card = card;
            self.Slot = slot;
            var config = InnCardConfigCategory.Instance.DataMap[card.ConfigId];
            self.u_ComTitle.text = config.Name;
            string kind = config.Kind switch { InnCardKind.Person => "人物", InnCardKind.Material => "物品", _ => "家具" };
            var cell = self.u_ComArt.uvRect;
            int columns = Mathf.RoundToInt(1 / cell.width);
            int rows = Mathf.RoundToInt(1 / cell.height);
            int index = config.ArtCell - 1;
            bool illustrated = index >= 0 && index < columns * rows && self.u_ComArt.texture != null;
            self.u_ComArt.enabled = illustrated;
            self.u_ComSymbol.text = illustrated ? "" : kind;
            if (illustrated)
            {
                cell.x = index % columns * cell.width;
                cell.y = (rows - 1 - index / columns) * cell.height;
                self.u_ComArt.uvRect = cell;
            }
            string badge = kind;
            if (config.Kind != InnCardKind.Material)
            {
                int power = InnWorldHelper.Attribute(card, InnAttribute.Power);
                int repair = InnWorldHelper.Attribute(card, InnAttribute.Repair);
                badge = power != 0 ? power.ToString() : repair != 0 ? repair.ToString() : kind;
            }
            self.u_ComBadge.text = badge;
            self.SetSelected(selected);
            self.u_ComGroup.blocksRaycasts = interactive;
            self.u_ComGroup.interactable = interactive;
            self.u_ComPointer.triggers.Clear();
        }

        /// <summary>只更新卡框高亮，保留卡牌绑定和滚动监听</summary>
        internal static void SetSelected(this InnCardItemComponent self, bool selected)
        {
            self.u_ComFrame.color = selected ? new Color32(202, 108, 57, 255) : new Color32(51, 87, 68, 255);
        }

        /// <summary>展示手牌属性与结算规则中关联的修正和触发效果</summary>
        public static string Describe(Card card)
        {
            var cfg = InnCardConfigCategory.Instance.DataMap[card.ConfigId];
            List<string> lines = new() { cfg.Name };
            lines.AddRange(cfg.Tags);
            foreach (InnAttribute key in Enum.GetValues(typeof(InnAttribute)))
            {
                int value = InnWorldHelper.Attribute(card, key);
                if (value != 0) lines.Add(InnDeskUI.Attribute(key) + " " + value);
            }
            foreach (var mod in InnModifierConfigCategory.Instance.ByCard[cfg.Id])
            {
                lines.Add(InnEffectConfigCategory.Instance.DataMap[mod.EffectId].Name + mod.Delta.ToString("+#;-#;0"));
            }
            foreach (var trigger in InnCardTriggerConfigCategory.Instance.ByCard[cfg.Id])
            {
                foreach (int e in trigger.Effects)
                    lines.Add(InnActionConfigCategory.Instance.DataMap[trigger.ActionId].Name + "时获得" + InnEffectConfigCategory.Instance.DataMap[e].Name);
            }
            return string.Join("　", lines);
        }
    }
}
