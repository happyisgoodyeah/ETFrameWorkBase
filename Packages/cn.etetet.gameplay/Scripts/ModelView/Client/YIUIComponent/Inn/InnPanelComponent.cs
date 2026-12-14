using System.Collections.Generic;
using UnityEngine;

namespace ET.Client
{
    /// <summary>社区地图及当前浮窗的交互状态</summary>
    public partial class InnPanelComponent : Entity, IYIUIClose
    {
        /// <summary>本局共用的手牌栏，关闭经营面板时保留</summary>
        public EntityRef<InnHandPanelComponent> Hand;

        /// <summary>在不同场所间复用的房间浮窗</summary>
        public EntityRef<InnRoomPopupComponent> Room;

        /// <summary>地图上复用的地点标记</summary>
        public List<EntityRef<InnPlaceItemComponent>> Pins = new();

        /// <summary>列表中复用的场所和地区入口</summary>
        public List<EntityRef<InnPlaceItemComponent>> Entries = new();

        /// <summary>当前浏览的地区配置编号</summary>
        public long DistrictId;

        /// <summary>当前打开的场所实例 ID，零表示未打开</summary>
        public long SiteId;

        /// <summary>场所列表或经营日志是否展开</summary>
        public bool DirectoryOpen;

        /// <summary>列表浮窗是否显示经营日志</summary>
        public bool JournalOpen;

        /// <summary>地图和浮窗共用的运行时字体</summary>
        public Font Font;
    }
}
