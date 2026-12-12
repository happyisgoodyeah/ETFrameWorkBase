namespace ET.Client
{
    /// <summary>经营存档加载完成，可以绑定手牌和地图界面</summary>
    public struct InnGameReady
    {
        public EntityRef<GameProgressComponent> Game;
    }
}
