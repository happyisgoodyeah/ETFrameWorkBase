namespace ET.Client
{
    [Event(SceneType.Game)]
    public sealed class InnGameReady_OpenDesk : AEvent<Scene, InnGameReady>
    {
        /// <summary>加载经营桌面并绑定已恢复的游戏局</summary>
        protected override async ETTask Run(Scene root, InnGameReady args)
        {
            var panel = await root.YIUIRoot().OpenPanelAsync<InnPanelComponent>();
            GameProgressComponent game = args.Game;
            if (game == null) return;
            if (panel == null) throw new System.InvalidOperationException("旅馆经营面板加载失败");
            panel.ShowGame(game);
            Log.Info("旅馆经营界面已打开");
        }
    }
}
