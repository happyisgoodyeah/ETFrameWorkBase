using UnityEngine;
using UnityEngine.EventSystems;

namespace ET.Client
{
    /// <summary>
    /// 场景级通用输入组件，负责维护指针按压状态与基础输入配置
    /// </summary>
    [ComponentOf(typeof(Scene))]
    public class InputComponent : Entity, IAwake, IUpdate, IDestroy
    {
        /// <summary>通过 SetMode 切换输入模式与可发起手势的 UI 层</summary>
        public InputMode Mode;
        public int UIPressLayerMask;
        public GameObject PressUIObject;

        /// <summary>缓存 UGUI 射线查询的事件系统和指针参数</summary>
        public UnityEngine.EventSystems.EventSystem UIEventSystem;
        public PointerEventData RaycastPointer;

        /// <summary>
        /// 当前用于屏幕坐标转世界坐标的主相机
        /// </summary>
        public Camera MainCamera { get; set; }

        /// <summary>
        /// 指针命中检测使用的 LayerMask
        /// </summary>
        public int PhysicsLayerMask { get; set; }

        /// <summary>
        /// 当前是否处于按压状态
        /// </summary>
        public bool IsPointerPressed { get; set; }

        /// <summary>
        /// 当前按压是否已经进入通用拖拽手势
        /// </summary>
        public bool IsPointerDragging { get; set; }

        /// <summary>
        /// 本次按压开始时的屏幕坐标
        /// </summary>
        public Vector2 PressScreenPosition { get; set; }

        /// <summary>
        /// 本次按压开始时的世界坐标
        /// </summary>
        public Vector3 PressWorldPosition { get; set; }

        /// <summary>
        /// 本次按压开始时的未缩放时间
        /// </summary>
        public float PressStartTime { get; set; }

        /// <summary>
        /// 本次按压开始时命中的全部结果数组
        /// </summary>
        public InputHitResult[] PressHitResults { get; set; }

        /// <summary>
        /// 当前手势所属指针，鼠标使用 -1
        /// </summary>
        public int ActivePointerId { get; set; }

        /// <summary>
        /// 当前手势是否来自触屏
        /// </summary>
        public bool IsTouchPointer { get; set; }
    }
}
