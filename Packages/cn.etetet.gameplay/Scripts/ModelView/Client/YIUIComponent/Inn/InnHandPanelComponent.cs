using System.Collections.Generic;
using UnityEngine;

namespace ET.Client
{
    /// <summary>随经营局常驻的手牌栏，切换普通面板时保留选中项和滚动位置</summary>
    public partial class InnHandPanelComponent : Entity, ILateUpdate
    {
        /// <summary>当前手牌所属的经营进度</summary>
        public EntityRef<GameProgressComponent> Game;

        /// <summary>按显示顺序复用的卡面，尾部可能包含隐藏项</summary>
        public List<EntityRef<InnCardItemComponent>> HandCards = new();

        /// <summary>选中手牌的实例 ID，零表示未选中</summary>
        public long SelectedCardId;

        /// <summary>保存、结算或重开期间暂停交互</summary>
        public bool Busy;

        /// <summary>手牌卡面所在的 Unity 图层编号</summary>
        public int CardLayer;

        /// <summary>行动槽和家具格所在的 Unity 图层编号</summary>
        public int SlotLayer;

        /// <summary>手牌和拖拽预览共用的运行时字体</summary>
        public Font Font;
    }

    /// <summary>手牌选择发生变化，取消选中时卡牌引用为空</summary>
    public struct InnHandSelectionChanged
    {
        /// <summary>当前选中的卡牌，取消选择时为空</summary>
        public EntityRef<Card> Card;
    }
}
