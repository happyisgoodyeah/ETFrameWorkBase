using UnityEngine;
using static ET.Client.InnDeskUI;

namespace ET.Client
{
    public static partial class InnPanelComponentSystem
    {
        /// <summary>点选手牌查看详情，点选槽内卡牌则交给对应槽位处理</summary>
        internal static void ClickCard(this InnPanelComponent self, GameObject source)
        {
            if (self.Busy || source.layer != self.CardLayer) return;
            var view = (InnCardItemComponent)source.GetComponent<GameObjectEntityRef>().Entity;
            var slot = view.Slot.Entity;
            if (slot != null)
            {
                ChangeSlot(self, slot, self.SelectedCardId);
                return;
            }

            var card = view.Card.Entity;
            self.SelectedCardId = self.SelectedCardId == card.Id ? 0 : card.Id;
            self.u_ComNotice.text = self.SelectedCardId == 0 ? "已取消选择。" : InnCardItemComponentSystem.Describe(card);
            Refresh(self);
        }

        /// <summary>复用一张穿透射线的卡面作为预览，原卡保留布局位置</summary>
        internal static void BeginCardDrag(this InnPanelComponent self, PointerInputContext context)
        {
            if (self.Busy || self.Game.Entity.Phase != InnTurnPhase.Planning || context.PressUIObject.layer != self.CardLayer) return;
            var source = (InnCardItemComponent)context.PressUIObject.GetComponent<GameObjectEntityRef>().Entity;
            var preview = self.DragPreview.Entity;
            if (preview == null)
            {
                preview = YIUIFactory.Instantiate<InnCardItemComponent>(self.Scene(), self, self.u_ComDragLayer);
                self.DragPreview = preview;
                ApplyFont(RootRect(preview), self.Font);
            }
            var rect = RootRect(preview);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = self.Room.Entity.u_ComSlotGrid.cellSize;
            preview.ShowCard(source.Card.Entity, false, false);
            rect.gameObject.SetActive(true);
            self.MoveCardDrag(context.ScreenPosition);
        }

        /// <summary>将屏幕坐标转换为拖拽层的局部位置</summary>
        internal static void MoveCardDrag(this InnPanelComponent self, Vector2 position)
        {
            var preview = self.DragPreview.Entity;
            if (preview == null || !preview.u_ComGroup.gameObject.activeSelf) return;
            var canvas = self.u_ComMapArt.canvas.rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(self.u_ComDragLayer, position, camera, out var point))
                RootRect(preview).localPosition = point;
        }

        /// <summary>先收起预览，再按最上层落点的图层判断能否读取目标实体</summary>
        internal static void EndCardDrag(this InnPanelComponent self, PointerInputContext context, bool cancelled)
        {
            var preview = self.DragPreview.Entity;
            if (preview == null || !preview.u_ComGroup.gameObject.activeSelf) return;
            RootRect(preview).gameObject.SetActive(false);
            var target = context.UIObject;
            if (cancelled || self.Busy || target == null) return;
            int layer = target.layer;
            if (layer != self.SlotLayer && layer != self.HandLayer && layer != self.CardLayer) return;

            var source = (InnCardItemComponent)context.PressUIObject.GetComponent<GameObjectEntityRef>().Entity;
            var origin = source.Slot.Entity;
            InnSlotItemComponent destination = null;
            if (layer == self.SlotLayer)
            {
                destination = (InnSlotItemComponent)target.GetComponent<GameObjectEntityRef>().Entity;
            }
            else if (layer == self.CardLayer)
            {
                // 落在另一张牌上时按该牌所在区域处理，手牌铺满时也能撤回
                var other = (InnCardItemComponent)target.GetComponent<GameObjectEntityRef>().Entity;
                destination = other.Slot.Entity;
            }

            if (origin == null && destination != null)
                ChangeSlot(self, destination, source.Card.Entity.Id);
            else if (origin != null && destination == null)
                ChangeSlot(self, origin, 0);
        }
    }

    [Event(SceneType.Game)]
    public sealed class PointerClick_SelectInnCard : AEvent<Scene, PointerClick>
    {
        /// <summary>响应输入组件判定的卡牌点击</summary>
        protected override async ETTask Run(Scene scene, PointerClick args)
        {
            if (args.Context.Mode == InputMode.UI)
                scene.YIUIMgr().GetPanel<InnPanelComponent>()?.ClickCard(args.Context.PressUIObject);
            await ETTask.CompletedTask;
        }
    }

    [Event(SceneType.Game)]
    public sealed class PointerDragStart_ShowInnCard : AEvent<Scene, PointerDragStart>
    {
        /// <summary>在超过拖拽阈值时显示卡面预览</summary>
        protected override async ETTask Run(Scene scene, PointerDragStart args)
        {
            if (args.Context.Mode == InputMode.UI)
                scene.YIUIMgr().GetPanel<InnPanelComponent>()?.BeginCardDrag(args.Context);
            await ETTask.CompletedTask;
        }
    }

    [Event(SceneType.Game)]
    public sealed class PointerDrag_MoveInnCard : AEvent<Scene, PointerDrag>
    {
        /// <summary>移动经营界面的拖拽预览</summary>
        protected override async ETTask Run(Scene scene, PointerDrag args)
        {
            if (args.Context.Mode == InputMode.UI)
                scene.YIUIMgr().GetPanel<InnPanelComponent>()?.MoveCardDrag(args.Context.ScreenPosition);
            await ETTask.CompletedTask;
        }
    }

    [Event(SceneType.Game)]
    public sealed class PointerDragEnd_DropInnCard : AEvent<Scene, PointerDragEnd>
    {
        /// <summary>正常释放时提交一次拖放</summary>
        protected override async ETTask Run(Scene scene, PointerDragEnd args)
        {
            if (args.Context.Mode == InputMode.UI)
                scene.YIUIMgr().GetPanel<InnPanelComponent>()?.EndCardDrag(args.Context, false);
            await ETTask.CompletedTask;
        }
    }

    [Event(SceneType.Game)]
    public sealed class PointerCancel_HideInnCard : AEvent<Scene, PointerCancel>
    {
        /// <summary>取消手势只收起预览</summary>
        protected override async ETTask Run(Scene scene, PointerCancel args)
        {
            if (args.Context.Mode == InputMode.UI)
                scene.YIUIMgr().GetPanel<InnPanelComponent>()?.EndCardDrag(args.Context, true);
            await ETTask.CompletedTask;
        }
    }
}
