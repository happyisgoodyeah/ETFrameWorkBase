using UnityEngine;
using UnityEngine.EventSystems;

namespace ET.Client
{
    /// <summary>
    /// 挂在 ET 场景上的输入组件，保存输入模式、射线查询缓存和当前手势的按压状态
    /// </summary>
    /// <remarks>
    /// <para>鼠标左键和触屏共用一套手势状态，同一时间只跟踪一个指针</para>
    /// <para>按下时记录起点和命中对象，移动时保留这些数据，供业务层比较拖拽起点与落点</para>
    /// <para>点击、拖拽结束、松开和取消事件发出前已清空按压状态，回调中应从事件的 <see cref="PointerInputContext"/> 读取本次手势数据</para>
    /// </remarks>
    [ComponentOf(typeof(Scene))]
    public class InputComponent : Entity, IAwake<InputMode>, IUpdate, IDestroy
    {
        /// <summary>
        /// 当前手势的命中规则，创建组件时指定，运行中通过 <c>SetMode</c> 切换以取消旧手势
        /// </summary>
        /// <remarks>
        /// <para><see cref="InputMode.UI"/> 只接受最上层 UI 命中，具体对象能否交互由业务层判断</para>
        /// <para><see cref="InputMode.Scene"/> 允许在相机视口内未被 UI 遮挡的位置按下，包括未命中碰撞体的空白处</para>
        /// </remarks>
        public InputMode Mode;

        /// <summary>
        /// UI 模式下按下时命中的对象，拖拽期间保持不变，场景模式和空闲时为空
        /// </summary>
        /// <remarks>
        /// 点击要求松开时仍命中该对象，拖拽落点则读取 <see cref="PointerInputContext.UIObject"/>
        /// </remarks>
        public GameObject PressUIObject;

        /// <summary>
        /// 上次查询 UI 时使用的 Unity 事件系统，用于判断是否需要重新创建指针参数
        /// </summary>
        public UnityEngine.EventSystems.EventSystem UIEventSystem;

        /// <summary>
        /// 与 <see cref="UIEventSystem"/> 绑定的射线查询参数，每次查询都会重设位置和指针标识
        /// </summary>
        public PointerEventData RaycastPointer;

        /// <summary>
        /// 场景模式下用于判断视口范围和生成世界射线的相机，缓存失效时重新查找 <c>Camera.main</c>
        /// </summary>
        public Camera MainCamera { get; set; }

        /// <summary>
        /// 场景射线查询二维和三维碰撞体时共用的图层掩码，默认包含全部图层，对 UI 命中无效
        /// </summary>
        public int PhysicsLayerMask { get; set; }

        /// <summary>
        /// 当前是否已接受一次按下且尚未松开或取消，进入拖拽后仍为 <c>true</c>
        /// </summary>
        public bool IsPointerPressed { get; set; }

        /// <summary>
        /// 按住期间指针离开起点的距离是否曾超过拖拽阈值
        /// </summary>
        /// <remarks>一旦进入拖拽，即使移回起点，松开时也不会触发点击</remarks>
        public bool IsPointerDragging { get; set; }

        /// <summary>
        /// 按下时的屏幕像素坐标，点击和拖拽均按当前位置到该起点的直线距离判定
        /// </summary>
        public Vector2 PressScreenPosition { get; set; }

        /// <summary>
        /// 场景按下时最近的碰撞点，未命中碰撞体时取射线与 Z = 0 平面的交点
        /// </summary>
        /// <remarks>UI 模式或射线未与平面及碰撞体相交时为零向量，判断物理命中应检查 <see cref="PressHitResults"/></remarks>
        public Vector3 PressWorldPosition { get; set; }

        /// <summary>
        /// 按下时的 <c>Time.unscaledTime</c>，单位为秒，用于计算持续时长和判定点击
        /// </summary>
        public float PressStartTime { get; set; }

        /// <summary>
        /// 按下时命中的二维和三维碰撞体，按距离从近到远排列，UI 模式或未命中时为空数组
        /// </summary>
        /// <remarks>移动时保留起点命中结果，当前位置的命中结果由 <see cref="PointerInputContext.HitResults"/> 提供</remarks>
        public InputHitResult[] PressHitResults { get; set; }

        /// <summary>
        /// 当前触点的 <c>Touch.fingerId</c>，用于跨帧跟踪同一根手指，鼠标和空闲状态均为 -1
        /// </summary>
        public int ActivePointerId { get; set; }

        /// <summary>
        /// 根据 <see cref="ActivePointerId"/> 判断当前手势是否来自触屏
        /// </summary>
        /// <remarks>返回 <c>false</c> 时，通过 <see cref="IsPointerPressed"/> 区分鼠标按压与空闲状态</remarks>
        public bool IsTouchPointer => ActivePointerId != -1;
    }
}
