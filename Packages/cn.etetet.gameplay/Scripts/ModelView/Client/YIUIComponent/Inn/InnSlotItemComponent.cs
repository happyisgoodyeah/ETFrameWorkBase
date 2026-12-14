namespace ET.Client
{
    /// <summary>槽位显示其当前占用卡的通用卡面</summary>
    public partial class InnSlotItemComponent : Entity
    {
        /// <summary>本次操作对应的场所实例</summary>
        public EntityRef<ActionSite> Site;

        /// <summary>行动槽配置编号或从零开始的家具格下标</summary>
        public int Key;

        /// <summary>为真时按家具格规则处理放入和取回</summary>
        public bool IsFurniture;

        /// <summary>允许松手取回卡牌的来源窗口范围</summary>
        public UnityEngine.RectTransform ReturnArea;

        /// <summary>复用的槽内卡面，空槽会隐藏并保留该实例</summary>
        public EntityRef<InnCardItemComponent> Occupant;
    }

    /// <summary>由槽位所属界面处理的放牌请求，卡牌编号为零时取回</summary>
    public struct InnSlotChangeRequested
    {
        /// <summary>接收本次操作的槽位</summary>
        public EntityRef<InnSlotItemComponent> Slot;

        /// <summary>待放入的卡牌实例 ID，零表示取回</summary>
        public long CardId;
    }
}
