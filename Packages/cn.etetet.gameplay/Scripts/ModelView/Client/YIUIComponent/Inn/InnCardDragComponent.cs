using UnityEngine;

namespace ET.Client
{
    /// <summary>由常驻手牌栏持有，手牌与槽内卡牌共用一次拖拽和一张预览</summary>
    [ComponentOf(typeof(InnHandPanelComponent))]
    public class InnCardDragComponent : Entity, IAwake
    {
        /// <summary>起拖时的原卡面，拖动结束后清空</summary>
        public EntityRef<InnCardItemComponent> Source;

        /// <summary>跟随指针且不拦截射线的复用卡面</summary>
        public EntityRef<InnCardItemComponent> Preview;

        /// <summary>拖拽层坐标转换使用的相机，覆盖模式下为空</summary>
        public Camera EventCamera;
    }
}
