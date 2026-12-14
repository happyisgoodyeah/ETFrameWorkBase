using System;
using UnityEngine;
using UnityEngine.EventSystems;
using static ET.Client.InnDeskUI;

namespace ET.Client
{
    [FriendOf(typeof(InnHandPanelComponent))]
    [FriendOf(typeof(InnCardItemComponent))]
    [FriendOf(typeof(InnSlotItemComponent))]
    [FriendOf(typeof(GameProgressComponent))]
    [FriendOf(typeof(Card))]
    [FriendOf(typeof(InputComponent))]
    public static partial class InnHandPanelComponentSystem
    {
        /// <summary>初始化手牌区独立的翻页、字体和拖拽能力</summary>
        [EntitySystem]
        private static void YIUIInitialize(this InnHandPanelComponent self)
        {
            self.CardLayer = LayerMask.NameToLayer("Card");
            self.SlotLayer = LayerMask.NameToLayer("CardSlot");
            if (self.CardLayer < 0 || self.SlotLayer < 0) throw new InvalidOperationException("卡牌交互需要 Card 和 CardSlot 图层");

            self.Font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 26);
            ApplyFont(self.UIBase.OwnerRectTransform, self.Font);
            Click(self.u_ComPrev, () => ScrollHand(self, -1));
            Click(self.u_ComNext, () => ScrollHand(self, 1));
            self.AddComponent<InnCardDragComponent>();
        }

        /// <summary>随常驻界面释放手牌和预览共用的字体</summary>
        [EntitySystem]
        private static void Destroy(this InnHandPanelComponent self)
        {
            if (self.Font != null) UnityEngine.Object.Destroy(self.Font);
        }

        /// <summary>打开手牌层，手牌数据在经营局就绪后绑定</summary>
        [EntitySystem]
        private static async ETTask<bool> YIUIOpen(this InnHandPanelComponent self)
        {
            await ETTask.CompletedTask;
            return true;
        }

        /// <summary>切换经营局时丢弃旧选择并将新局手牌滚至起点</summary>
        internal static void BindGame(this InnHandPanelComponent self, GameProgressComponent game)
        {
            self.Game = game;
            self.RefreshHand();
            self.u_ComHandScroll.horizontalNormalizedPosition = 0;
        }

        /// <summary>刷新手牌前结束旧卡面上的操作，防止重用后一次手势指向两张牌</summary>
        internal static void CancelCardPress(this InnHandPanelComponent self)
        {
            var input = self.Root().GetComponent<InputComponent>();
            var source = input.PressUIObject;
            if (source != null && (source.layer == self.CardLayer || source.layer == self.SlotLayer)) input.CancelPress();
        }

        /// <summary>提交操作后清空选中项，按当前未占用卡牌重用手牌实例</summary>
        internal static void RefreshHand(this InnHandPanelComponent self)
        {
            self.CancelCardPress();
            self.SelectedCardId = 0;
            var cards = InnWorldHelper.Hand(self.Game.Entity);
            self.u_ComHandCount.text = $"手牌 {cards.Count}";
            for (int i = 0; i < cards.Count; ++i)
            {
                var item = Item(self, self.HandCards, i, self.u_ComHandScroll.content, self.Font);
                var rect = RootRect(item);
                rect.anchorMin = rect.anchorMax = Vector2.up;
                item.ShowCard(cards[i], false, true);
                Pointer(item.u_ComPointer, EventTriggerType.Scroll, self.u_ComHandScroll.OnScroll);
            }
            HideAfter(self.HandCards, cards.Count);
        }

        /// <summary>点击手牌切换高亮，点击可操作的槽位提交所选手牌或取回占用卡</summary>
        internal static void ClickCard(this InnHandPanelComponent self, GameObject source)
        {
            if (self.Busy) return;
            if (source.layer == self.SlotLayer)
            {
                var slot = BoundView<InnSlotItemComponent>(source);
                if (slot.u_ComPick.interactable) slot.ChangeCard(self.SelectedCardId);
                return;
            }

            if (source.layer != self.CardLayer) return;
            var view = BoundView<InnCardItemComponent>(source);
            var card = view.Card.Entity;
            self.SelectedCardId = self.SelectedCardId == card.Id ? 0 : card.Id;
            foreach (var itemRef in self.HandCards)
            {
                var item = itemRef.Entity;
                if (item.UIBase.ActiveSelf) item.SetSelected(item.Card.Entity.Id == self.SelectedCardId);
            }
            EventSystem.Instance.Publish(self.Scene(), new InnHandSelectionChanged
            {
                Card = self.SelectedCardId == 0 ? default : view.Card
            });
        }

        /// <summary>根据手牌布局与视口宽度同步两侧翻页按钮</summary>
        [EntitySystem]
        private static void LateUpdate(this InnHandPanelComponent self)
        {
            if (self.Game.Entity == null) return;
            var scroll = self.u_ComHandScroll;
            bool overflow = scroll.content.rect.width > scroll.viewport.rect.width;
            if (self.u_ComPrev.gameObject.activeSelf == overflow) return;
            self.u_ComPrev.gameObject.SetActive(overflow);
            self.u_ComNext.gameObject.SetActive(overflow);
        }

        /// <summary>沿指定方向滚动一个手牌视口宽度</summary>
        private static void ScrollHand(InnHandPanelComponent self, int direction)
        {
            var scroll = self.u_ComHandScroll;
            float overflow = scroll.content.rect.width - scroll.viewport.rect.width;
            if (overflow > 0) scroll.horizontalNormalizedPosition = Mathf.Clamp01(scroll.horizontalNormalizedPosition + direction * scroll.viewport.rect.width / overflow);
        }

        #region YIUIEvent开始
        #endregion YIUIEvent结束
    }
}
