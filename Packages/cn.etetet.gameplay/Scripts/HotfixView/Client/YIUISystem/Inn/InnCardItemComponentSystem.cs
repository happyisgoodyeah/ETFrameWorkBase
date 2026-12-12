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
            self.u_ComFrame.GetComponent<GameObjectEntityRef>().Entity = self;
        }

        /// <summary>释放托管的交互监听</summary>
        [EntitySystem]
        private static void Destroy(this InnCardItemComponent self)
        {
            if (self.u_ComPointer != null) self.u_ComPointer.triggers.Clear();
        }

        /// <summary>在手牌和建筑槽位中呈现同一个卡牌实例</summary>
        public static void ShowCard(this InnCardItemComponent self, Card card, bool selected, bool interactive,
            EntityRef<InnSlotItemComponent> slot = default)
        {
            self.Card = card;
            self.Slot = slot;
            var config = InnCardConfigCategory.Instance.DataMap[card.ConfigId];
            self.u_ComTitle.text = config.Name;
            string kind = config.Kind switch { InnCardKind.Person => "人", InnCardKind.Material => "物品", _ => "具" };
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
            self.u_ComFrame.color = selected ? new Color32(202, 108, 57, 255) : new Color32(51, 87, 68, 255);
            self.u_ComGroup.blocksRaycasts = interactive;
            self.u_ComGroup.interactable = interactive;
            self.u_ComPointer.triggers.Clear();
        }

        /// <summary>展示所选手牌的属性和行动收益</summary>
        public static string Describe(Card card)
        {
            var cfg = InnCardConfigCategory.Instance.DataMap[card.ConfigId];
            List<string> lines = new() { cfg.Name };
            foreach (string tag in cfg.Tags) lines.Add(InnDeskUI.Term(tag));
            foreach (InnAttribute key in Enum.GetValues(typeof(InnAttribute)))
            {
                int value = InnWorldHelper.Attribute(card, key);
                if (value != 0) lines.Add(InnDeskUI.Attribute(key) + " " + value);
            }
            foreach (int id in cfg.Modifiers)
            {
                var mod = InnModifierConfigCategory.Instance.DataMap[id];
                lines.Add(InnEffectConfigCategory.Instance.DataMap[mod.EffectId].Name + mod.Delta.ToString("+#;-#;0"));
            }
            foreach (int id in cfg.Triggers)
            {
                var trigger = InnCardTriggerConfigCategory.Instance.DataMap[id];
                foreach (int e in trigger.Effects)
                    lines.Add(InnActionConfigCategory.Instance.DataMap[trigger.ActionId].Name + "时获得" + InnEffectConfigCategory.Instance.DataMap[e].Name);
            }
            return string.Join("　", lines);
        }
    }
}
