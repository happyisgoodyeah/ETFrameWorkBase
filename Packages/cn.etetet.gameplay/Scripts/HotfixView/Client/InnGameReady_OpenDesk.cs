namespace ET.Client
{
    [Event(SceneType.Game)]
    public sealed class InnGameReady_OpenDesk : AEvent<Scene, InnGameReady>
    {
        /// <summary>先绑定常驻手牌层，再打开可切换的经营桌面</summary>
        protected override async ETTask Run(Scene root, InnGameReady args)
        {
            EntityRef<Scene> rootRef = root;
            var hand = root.YIUIMgr().GetPanel<InnHandPanelComponent>() ??
                await root.YIUIRoot().OpenPanelAsync<InnHandPanelComponent>();
            root = rootRef;
            GameProgressComponent game = args.Game;
            if (root == null || game == null) return;
            if (hand == null) throw new System.InvalidOperationException("常驻手牌界面加载失败");
            hand.BindGame(game);

            var panel = await root.YIUIRoot().OpenPanelAsync<InnPanelComponent>();
            if (panel == null) throw new System.InvalidOperationException("旅馆经营面板加载失败");
            Log.Info("旅馆经营界面已打开");
        }
    }
}
