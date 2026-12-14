namespace ET.Client
{
    /// <summary>经营存档加载完成，可以绑定手牌和地图界面</summary>
    public struct InnGameReady
    {
        /// <summary>已加载且可供界面绑定的本局进度</summary>
        public EntityRef<GameProgressComponent> Game;
    }
}
