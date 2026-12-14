using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ET.Client.InnDeskUI;

namespace ET.Client
{
    [FriendOf(typeof(InnSlotItemComponent))]
    [FriendOf(typeof(InnCardItemComponent))]
    public static partial class InnSlotItemComponentSystem
    {
        /// <summary>把槽位根节点关联到当前 YIUI 实例</summary>
        [EntitySystem]
        private static void YIUIInitialize(this InnSlotItemComponent self)
        {
            self.UIBase.OwnerGameObject.GetComponent<GameObjectEntityRef>().Entity = self;
        }

        /// <summary>回收槽位时释放滚动监听</summary>
        [EntitySystem]
        private static void Destroy(this InnSlotItemComponent self)
        {
            if (self.u_ComPointer != null) self.u_ComPointer.triggers.Clear();
        }

        /// <summary>将点击和拖放统一转为槽位请求，交给展示槽位的界面处理</summary>
        internal static void ChangeCard(this InnSlotItemComponent self, long cardId)
        {
            EventSystem.Instance.Publish(self.Scene(), new InnSlotChangeRequested { Slot = self, CardId = cardId });
        }

        /// <summary>按当前槽位状态显示要求或占用卡，行动、事件与家具共用同一预制体</summary>
        public static void ShowSlot(this InnSlotItemComponent self, string title, string requirement, Card card,
            bool locked, ScrollRect scroll, Font font)
        {
            self.u_ComTitle.text = title;
            self.u_ComHint.text = card == null ? requirement : "";
            self.u_ComBorder.color = locked ? new Color32(138, 143, 124, 255) : new Color32(188, 156, 102, 255);
            self.u_ComPick.interactable = !locked;
            self.u_ComPointer.triggers.Clear();
            Pointer(self.u_ComPointer, EventTriggerType.Scroll, scroll.OnScroll);
            self.u_ComCardHost.gameObject.SetActive(card != null);
            if (card == null) return;

            var view = self.Occupant.Entity;
            if (view == null)
            {
                view = YIUIFactory.Instantiate<InnCardItemComponent>(self.Scene(), self, self.u_ComCardHost);
                self.Occupant = view;
                Stretch(RootRect(view));
                ApplyFont(RootRect(view), font);
            }
            // 槽内卡面只负责显示，空槽和已放牌的槽位始终由同一个根节点接收输入
            view.ShowCard(card, false, false, self);
        }

        #region YIUIEvent开始
        #endregion YIUIEvent结束
    }
}
