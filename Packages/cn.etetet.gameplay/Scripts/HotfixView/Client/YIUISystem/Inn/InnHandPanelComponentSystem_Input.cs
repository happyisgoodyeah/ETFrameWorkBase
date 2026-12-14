namespace ET.Client
{
    [Event(SceneType.Game)]
    public sealed class PointerClick_SelectInnCard : AEvent<Scene, PointerClick>
    {
        /// <summary>响应输入组件判定的卡牌点击</summary>
        protected override async ETTask Run(Scene scene, PointerClick args)
        {
            if (args.Context.Mode == InputMode.UI)
                scene.YIUIMgr().GetPanel<InnHandPanelComponent>()?.ClickCard(args.Context.PressUIObject);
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
                scene.YIUIMgr().GetPanel<InnHandPanelComponent>()?.GetComponent<InnCardDragComponent>().BeginDrag(args.Context);
            await ETTask.CompletedTask;
        }
    }

    [Event(SceneType.Game)]
    public sealed class PointerDrag_MoveInnCard : AEvent<Scene, PointerDrag>
    {
        /// <summary>移动常驻层的拖拽预览</summary>
        protected override async ETTask Run(Scene scene, PointerDrag args)
        {
            if (args.Context.Mode == InputMode.UI)
                scene.YIUIMgr().GetPanel<InnHandPanelComponent>()?.GetComponent<InnCardDragComponent>().MoveDrag(args.Context.ScreenPosition);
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
                scene.YIUIMgr().GetPanel<InnHandPanelComponent>()?.GetComponent<InnCardDragComponent>().EndDrag(args.Context.UIObject);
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
                scene.YIUIMgr().GetPanel<InnHandPanelComponent>()?.GetComponent<InnCardDragComponent>().EndDrag(null);
            await ETTask.CompletedTask;
        }
    }
}
