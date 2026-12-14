using UnityEngine;
using UnityEngine.UI;
using static ET.Client.InnDeskUI;

namespace ET.Client
{
    [EntitySystemOf(typeof(InnCardDragComponent))]
    [FriendOf(typeof(InnCardDragComponent))]
    [FriendOf(typeof(InnHandPanelComponent))]
    [FriendOf(typeof(InnCardItemComponent))]
    [FriendOf(typeof(InnSlotItemComponent))]
    [FriendOf(typeof(GameProgressComponent))]
    public static partial class InnCardDragComponentSystem
    {
        /// <summary>在手牌滚动区域外创建整局复用的拖拽预览</summary>
        [EntitySystem]
        private static void Awake(this InnCardDragComponent self)
        {
            var hand = self.GetParent<InnHandPanelComponent>();
            var preview = YIUIFactory.Instantiate<InnCardItemComponent>(hand.Scene(), hand, hand.u_ComDragLayer);
            preview.UIBase.OwnerGameObject.SetActive(false);
            ApplyFont(RootRect(preview), hand.Font);
            self.Preview = preview;
        }

        /// <summary>从手牌或未锁定的占用槽开始拖动，原卡留在原位直到松手</summary>
        internal static void BeginDrag(this InnCardDragComponent self, PointerInputContext context)
        {
            var hand = self.GetParent<InnHandPanelComponent>();
            var pressed = context.PressUIObject;
            if (pressed.layer != hand.CardLayer && pressed.layer != hand.SlotLayer) return;
            if (hand.Busy || hand.Game.Entity.Phase != InnTurnPhase.Planning) return;
            InnCardItemComponent source;
            if (pressed.layer == hand.CardLayer)
            {
                source = BoundView<InnCardItemComponent>(pressed);
            }
            else
            {
                var slot = BoundView<InnSlotItemComponent>(pressed);
                // 空槽也可能缓存上次的卡面，只有当前显示且未确认的牌可以取回
                if (!slot.u_ComPick.interactable || !slot.u_ComCardHost.gameObject.activeSelf) return;
                source = slot.Occupant.Entity;
            }

            var preview = self.Preview.Entity;
            var canvas = hand.u_ComDragLayer.GetComponentInParent<Canvas>().rootCanvas;
            self.EventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            self.Source = source;
            preview.ShowCard(source.Card.Entity, false, false);
            preview.UIBase.OwnerGameObject.SetActive(true);
            self.MoveDrag(context.ScreenPosition);
        }

        /// <summary>将指针位置转换为常驻拖拽层的局部坐标</summary>
        internal static void MoveDrag(this InnCardDragComponent self, Vector2 position)
        {
            if (self.Source.Entity == null) return;
            var layer = self.GetParent<InnHandPanelComponent>().u_ComDragLayer;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, position, self.EventCamera, out var point))
                RootRect(self.Preview.Entity).localPosition = point;
        }

        /// <summary>先释放来源并隐藏预览，只有有效落点才交给槽位处理</summary>
        internal static void EndDrag(this InnCardDragComponent self, GameObject target)
        {
            var source = self.Source.Entity;
            self.Source = default;
            self.Preview.Entity.UIBase.OwnerGameObject.SetActive(false);
            var hand = self.GetParent<InnHandPanelComponent>();
            if (source == null || target == null || hand.Busy) return;

            var origin = source.Slot.Entity;
            if (target.layer == hand.SlotLayer)
            {
                if (origin != null) return;
                var destination = BoundView<InnSlotItemComponent>(target);
                if (destination.u_ComPick.interactable) destination.ChangeCard(source.Card.Entity.Id);
                return;
            }

            if (origin == null) return;
            // 手牌栏整块区域和来源房间的空白处均可收回，其他槽位、按钮和遮挡界面不触发取回
            bool onHand = target.transform.IsChildOf(hand.UIBase.OwnerRectTransform);
            bool onBackground = target.transform.IsChildOf(origin.ReturnArea) && !target.TryGetComponent<Button>(out _);
            if (onHand || onBackground) origin.ChangeCard(0);
        }
    }
}
