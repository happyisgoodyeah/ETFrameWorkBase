using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UIEventSystem = UnityEngine.EventSystems.EventSystem;

namespace ET.Client
{
    /// <summary>
    /// 采集鼠标或触屏输入，按模式查询命中对象，再将手势事件发布到组件所在的 ET 场景
    /// </summary>
    /// <remarks>
    /// <para>有效按下后发布 PointerDown，按住期间发布 PointerHold，首次超过位移阈值时发布 PointerDragStart</para>
    /// <para>正常松开时先按条件发布 PointerDragEnd 或 PointerClick，最后发布 PointerUp</para>
    /// <para>手势中断时以 PointerCancel 结束，业务层应撤销拖拽预览等临时表现</para>
    /// </remarks>
    [EntitySystemOf(typeof(InputComponent))]
    public static partial class InputComponentSystem
    {
        /// <summary>
        /// 松开前允许被识别为点击的最大按压时长，单位秒
        /// </summary>
        private const float ClickDurationThreshold = 0.35f;

        /// <summary>
        /// 松开前允许被识别为点击的最大屏幕位移，单位像素
        /// </summary>
        private const float ClickScreenDistanceThreshold = 12f;

        /// <summary>
        /// 按压后判定为拖拽手势的最小屏幕位移，单位像素
        /// </summary>
        private const float DragStartScreenDistanceThreshold = 12f;

        /// <summary>
        /// 按启动时指定的模式初始化输入组件
        /// </summary>
        [EntitySystem]
        private static void Awake(this InputComponent self, InputMode mode)
        {
            self.MainCamera = null;
            self.Mode = mode;
            self.PhysicsLayerMask = Physics2D.AllLayers;
            self.ClearPress();
        }

        /// <summary>仅在输入模式改变时取消旧手势并切换模式</summary>
        public static void SetMode(this InputComponent self, InputMode mode)
        {
            if (self.Mode == mode) return;
            // 取消事件要携带旧模式，让发起手势的业务收到通知
            self.CancelPress();
            self.Mode = mode;
        }

        /// <summary>
        /// 清理通用输入组件缓存的运行时状态
        /// </summary>
        [EntitySystem]
        private static void Destroy(this InputComponent self)
        {
            self.MainCamera = null;
            self.UIEventSystem = null;
            self.RaycastPointer = null;
            self.ClearPress();
        }

        /// <summary>
        /// 每帧采集主触点或鼠标输入，并在失焦或暂停时取消当前手势
        /// </summary>
        [EntitySystem]
        private static void Update(this InputComponent self)
        {
        #region 失焦或暂停时取消当前手势
            if (!Application.isFocused || Time.timeScale <= 0f)
            {
                self.CancelPress();
                return;
            }
        #endregion

        #region 按 fingerId 跟踪原触点，触点丢失时取消手势
            if (self.IsPointerPressed && self.IsTouchPointer)
            {
                // 多指增减时触点下标可能变化，只按 fingerId 续接原手势
                for (int i = 0; i < Input.touchCount; ++i)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.fingerId != self.ActivePointerId)
                    {
                        continue;
                    }

                    self.ProcessPointer(touch.position, false,
                        touch.phase == TouchPhase.Ended, touch.phase == TouchPhase.Canceled, touch.fingerId);
                    return;
                }

                // 原触点消失且未收到松开事件，不能把其他手指的位置当作落点
                self.CancelPress();
                return;
            }
        #endregion

        #region 触屏优先，尝试从首个新触点发起手势
            if (Input.touchCount > 0)
            {
                // 触屏优先，结束已有的鼠标手势，并跳过本帧可能由触屏模拟的鼠标输入
                if (self.IsPointerPressed)
                {
                    self.CancelPress();
                }

                for (int i = 0; i < Input.touchCount; ++i)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.phase != TouchPhase.Began)
                    {
                        continue;
                    }

                    self.ProcessPointer(touch.position, true, false, false, touch.fingerId);
                    break;
                }

                return;
            }
        #endregion

        #region 无触屏输入时处理鼠标左键
            bool down = Input.GetMouseButtonDown(0);
            bool released = Input.GetMouseButtonUp(0);
            // 按键状态已松开却没有收到抬起事件，按中断处理以免误触点击或提交拖放
            bool cancelled = self.IsPointerPressed && !Input.GetMouseButton(0) && !released;
            self.ProcessPointer(Input.mousePosition, down, released, cancelled, -1);
        #endregion
        }

        /// <summary>
        /// 跟踪同一指针，保留 UI 按下对象与当前命中供业务层筛选
        /// </summary>
        /// <param name="self">输入组件</param>
        /// <param name="screenPosition">当前指针屏幕坐标</param>
        /// <param name="down">本帧是否刚按下</param>
        /// <param name="released">本帧是否正常释放</param>
        /// <param name="cancelled">当前指针是否被取消</param>
        /// <param name="pointerId">触点标识，鼠标使用 -1</param>
        private static void ProcessPointer(this InputComponent self, Vector2 screenPosition,
            bool down, bool released, bool cancelled, int pointerId)
        {
        #region 过滤空闲输入、其他指针和重复按下
            if (!down && !self.IsPointerPressed) return;
            if (self.IsPointerPressed && (pointerId != self.ActivePointerId || down)) return;
        #endregion

        #region 取消被中断或按下对象已失效的手势
            // 允许指针移出按下对象，但对象被销毁或隐藏后原手势失去来源
            if (cancelled || (self.IsPointerPressed && self.Mode == InputMode.UI &&
                (self.PressUIObject == null || !self.PressUIObject.activeInHierarchy)))
            {
                self.CancelPress();
                return;
            }
        #endregion

        #region 射线检测，获取指针当前位置的命中结果
            var hit = self.Raycast(screenPosition, pointerId);
        #endregion

        #region 检查按下位置并记录手势起点
            if (down)
            {
                // UI 手势必须有起点对象，场景手势允许从视口内未被 UI 遮挡的空白处开始
                if (self.Mode == InputMode.UI)
                {
                    if (hit.UIObject == null) return;
                    self.PressUIObject = hit.UIObject;
                }
                else if (hit.Kind == InputHitKind.UI ||
                         self.MainCamera == null ||
                         !self.MainCamera.pixelRect.Contains(screenPosition))
                {
                    return;
                }
                self.BeginPress(screenPosition, hit.WorldPosition, hit.SceneHits);
                self.ActivePointerId = pointerId;
                EventSystem.Instance.Publish(self.Scene(), new PointerDown { Context = self.CreatePointerContext(screenPosition, hit) });
                return;
            }
        #endregion

        #region 组装输入上下文并检查场景手势是否需要取消
            var pointerContext = self.CreatePointerContext(screenPosition, hit);
            // 场景拖拽可以经过 UI，但在 UI 上松开时取消手势，避免操作落到被遮挡的场景中
            if (self.Mode == InputMode.Scene && (self.MainCamera == null || (released && hit.Kind == InputHitKind.UI)))
            {
                self.ClearPress();
                EventSystem.Instance.Publish(self.Scene(), new PointerCancel { Context = pointerContext });
                return;
            }
        #endregion

        #region 处理持续按压、开始拖拽和拖拽更新
            if (!released)
            {
                // 首次越过阈值只发拖拽开始，后续帧才发拖拽更新
                if (!self.IsPointerDragging && self.HasExceededDragStartThreshold(screenPosition))
                {
                    self.IsPointerDragging = true;
                    EventSystem.Instance.Publish(self.Scene(), new PointerDragStart() { Context = pointerContext });
                }
                else if (self.IsPointerDragging)
                {
                    EventSystem.Instance.Publish(self.Scene(), new PointerDrag() { Context = pointerContext });
                }

                // 拖拽回调可能已取消手势，此时不能再发按住事件
                if (self.IsPointerPressed) EventSystem.Instance.Publish(self.Scene(), new PointerHold { Context = pointerContext });
                return;
            }
        #endregion

        #region 松开时判定点击或拖拽结束并发布事件
            bool dragging = self.IsPointerDragging;
            bool click = !dragging && self.IsClick(screenPosition) &&
                (self.Mode == InputMode.Scene || hit.UIObject == self.PressUIObject);

            // 先清理按压状态，避免事件回调刷新界面时对已松开的手势再发 PointerCancel
            self.ClearPress();
            if (dragging)
            {
                EventSystem.Instance.Publish(self.Scene(), new PointerDragEnd { Context = pointerContext });
            }
            else if (click)
            {
                EventSystem.Instance.Publish(self.Scene(), new PointerClick { Context = pointerContext });
            }
            EventSystem.Instance.Publish(self.Scene(), new PointerUp { Context = pointerContext });
        #endregion
        }

        /// <summary>查询指针位置的 UI 命中，仅在场景模式且未被 UI 遮挡时查询物理碰撞体</summary>
        /// <param name="self">当前客户端的输入组件</param>
        /// <param name="screenPosition">以屏幕像素为单位的指针位置</param>
        /// <param name="pointerId">鼠标为 -1，触屏为手指标识</param>
        /// <returns>命中类型、UI 对象或按距离从近到远排列的场景命中</returns>
        public static PointerHit Raycast(this InputComponent self, Vector2 screenPosition, int pointerId = -1)
        {
            GameObject ui = self.RaycastUI(screenPosition, pointerId);
            var hit = new PointerHit
            {
                Kind = ui != null ? InputHitKind.UI : InputHitKind.None,
                UIObject = ui,
                SceneHits = Array.Empty<InputHitResult>(),
            };
            if (self.Mode == InputMode.UI || !self.TryGetMainCamera(out Camera camera) || !camera.pixelRect.Contains(screenPosition)) return hit;

            Ray ray = camera.ScreenPointToRay(screenPosition);
            // 先计算场景空白处的世界坐标，命中碰撞体时再用最近的实际碰撞点覆盖
            var plane = new Plane(Vector3.forward, Vector3.zero);
            if (plane.Raycast(ray, out float enter)) hit.WorldPosition = ray.GetPoint(enter);
            if (ui != null) return hit;

            // 裁剪面间距沿相机前向测量，除以射线在前向上的投影才能得到沿射线的检测长度
            float depth = (camera.farClipPlane - camera.nearClipPlane) / Vector3.Dot(ray.direction, camera.transform.forward);
            hit.SceneHits = BuildHitResults(ray, depth, self.PhysicsLayerMask);
            if (hit.SceneHits.Length > 0)
            {
                hit.Kind = InputHitKind.Scene;
                hit.WorldPosition = hit.SceneHits[0].Point;
            }
            return hit;
        }

        /// <summary>按 Unity 事件系统的命中顺序查找可接收射线的 UI 图形</summary>
        /// <returns>UI 模式只接受首个结果中的图形，场景模式返回首个遮挡场景的图形，无匹配时返回空</returns>
        private static GameObject RaycastUI(this InputComponent self, Vector2 screenPosition, int pointerId)
        {
            var current = UIEventSystem.current;
            if (current == null) return null;
            // PointerEventData 在构造时绑定事件系统，只能在同一事件系统内复用
            if (self.UIEventSystem != current)
            {
                self.UIEventSystem = current;
                self.RaycastPointer = new PointerEventData(current);
            }
            var pointer = self.RaycastPointer;
            pointer.Reset();
            pointer.position = screenPosition;
            pointer.pointerId = pointerId;
            using var hits = ListComponent<RaycastResult>.Create();
            current.RaycastAll(pointer, hits);
            if (self.Mode == InputMode.UI)
            {
                // 即使业务层忽略最上层对象，也不能穿透它去操作下方的 UI
                return hits.Count > 0 && hits[0].module is GraphicRaycaster ? hits[0].gameObject : null;
            }
            foreach (RaycastResult result in hits)
            {
                if (result.module is GraphicRaycaster) return result.gameObject;
            }
            return null;
        }

        /// <summary>
        /// 获取当前可用于输入转换的主相机
        /// </summary>
        /// <param name="self">输入组件自身</param>
        /// <param name="mainCamera">返回找到的主相机</param>
        /// <returns>是否成功找到可用主相机</returns>
        private static bool TryGetMainCamera(this InputComponent self, out Camera mainCamera)
        {
            mainCamera = self.MainCamera;
            if (mainCamera != null && mainCamera.isActiveAndEnabled)
            {
                return true;
            }

            mainCamera = Camera.main;
            self.MainCamera = mainCamera;
            return mainCamera != null && mainCamera.isActiveAndEnabled;
        }

        /// <summary>
        /// 固定按下时的位置、时间与场景命中，作为后续点击和拖拽判定的起点
        /// </summary>
        /// <param name="self">输入组件自身</param>
        /// <param name="screenPosition">本次按压开始时的屏幕坐标</param>
        /// <param name="worldPosition">本次按压开始时的世界坐标</param>
        /// <param name="hitResults">本次按压开始时命中的全部结果数组</param>
        private static void BeginPress(this InputComponent self, Vector2 screenPosition, Vector3 worldPosition, InputHitResult[] hitResults)
        {
            self.IsPointerPressed = true;
            self.IsPointerDragging = false;
            self.PressScreenPosition = screenPosition;
            self.PressWorldPosition = worldPosition;
            self.PressStartTime = Time.unscaledTime;
            self.PressHitResults = hitResults;
        }

        /// <summary>
        /// 重置当前手势，保留输入模式、相机和射线查询缓存，不发布事件
        /// </summary>
        /// <param name="self">输入组件自身</param>
        private static void ClearPress(this InputComponent self)
        {
            self.PressUIObject = null;
            self.IsPointerPressed = false;
            self.IsPointerDragging = false;
            self.PressScreenPosition = Vector2.zero;
            self.PressWorldPosition = Vector3.zero;
            self.PressStartTime = 0f;
            self.PressHitResults = Array.Empty<InputHitResult>();
            self.ActivePointerId = -1;
        }

        /// <summary>
        /// 取消未完成的按压并通知业务层回退拖拽和选中表现
        /// </summary>
        /// <param name="self">输入组件</param>
        public static void CancelPress(this InputComponent self)
        {
            if (!self.IsPointerPressed)
            {
                return;
            }

            // 主动取消时没有有效落点，沿用按下坐标并将当前命中留空
            PointerInputContext context = self.CreatePointerContext(self.PressScreenPosition,
                new PointerHit { WorldPosition = self.PressWorldPosition, SceneHits = Array.Empty<InputHitResult>() });
            self.ClearPress();
            EventSystem.Instance.Publish(self.Scene(), new PointerCancel() { Context = context });
        }

        /// <summary>
        /// 将固定的按下信息和本次查询结果放入同一事件上下文，供业务层区分来源与落点
        /// </summary>
        /// <param name="self">输入组件自身</param>
        /// <param name="screenPosition">当前屏幕坐标</param>
        /// <param name="hit">当前指针的 UI 或场景命中</param>
        /// <returns>可直接发布给业务层的输入上下文</returns>
        private static PointerInputContext CreatePointerContext(this InputComponent self, Vector2 screenPosition, PointerHit hit)
        {
            return new PointerInputContext()
            {
                Button = PointerButton.Left,
                Mode = self.Mode,
                PressUIObject = self.PressUIObject,
                ScreenPosition = screenPosition,
                WorldPosition = hit.WorldPosition,
                PointerId = self.ActivePointerId,
                UIObject = hit.UIObject,
                PressScreenPosition = self.PressScreenPosition,
                PressWorldPosition = self.PressWorldPosition,
                Duration = self.IsPointerPressed ? Time.unscaledTime - self.PressStartTime : 0f,
                HitResults = hit.SceneHits,
                PressHitResults = self.PressHitResults,
            };
        }

        /// <summary>
        /// 判断当前按压是否已经超过通用拖拽起始阈值
        /// </summary>
        /// <param name="self">输入组件自身</param>
        /// <param name="screenPosition">当前指针屏幕坐标</param>
        /// <returns>当前按压是否应进入拖拽手势</returns>
        private static bool HasExceededDragStartThreshold(this InputComponent self, Vector2 screenPosition)
        {
            return Vector2.Distance(self.PressScreenPosition, screenPosition) > DragStartScreenDistanceThreshold;
        }

        /// <summary>
        /// 判断本次按压抬起是否满足点击阈值
        /// </summary>
        /// <param name="self">输入组件自身</param>
        /// <param name="releaseScreenPosition">抬起时的屏幕坐标</param>
        /// <returns>是否应视为一次点击</returns>
        private static bool IsClick(this InputComponent self, Vector2 releaseScreenPosition)
        {
            float duration = Time.unscaledTime - self.PressStartTime;
            float distance = Vector2.Distance(self.PressScreenPosition, releaseScreenPosition);
            return duration <= ClickDurationThreshold && distance <= ClickScreenDistanceThreshold;
        }

        /// <summary>合并同一条射线上的二维和三维命中，距离相同时按碰撞体实例标识排序</summary>
        /// <param name="ray">从相机近裁剪面出发的世界射线</param>
        /// <param name="distance">沿射线允许检测的最大距离</param>
        /// <param name="layerMask">参与两种物理查询的图层掩码</param>
        /// <returns>由近到远排列的命中数组，无命中时返回空数组</returns>
        private static InputHitResult[] BuildHitResults(Ray ray, float distance, int layerMask)
        {
            var hits2D = Physics2D.GetRayIntersectionAll(ray, distance, layerMask);
            var hits3D = Physics.RaycastAll(ray, distance, layerMask);
            int count = hits2D.Length + hits3D.Length;
            if (count == 0) return Array.Empty<InputHitResult>();

            var hits = new InputHitResult[count];
            int index = 0;
            foreach (var hit in hits2D)
            {
                var entry = CreateSceneHit(hit.collider.gameObject, ray.GetPoint(hit.distance), hit.distance);
                entry.Collider2D = hit.collider;
                hits[index++] = entry;
            }
            foreach (var hit in hits3D)
            {
                var entry = CreateSceneHit(hit.collider.gameObject, hit.point, hit.distance);
                entry.Collider = hit.collider;
                hits[index++] = entry;
            }
            // 两种物理查询的结果需要统一排序，首项决定指针的世界坐标
            Array.Sort(hits, (left, right) =>
            {
                int order = left.Distance.CompareTo(right.Distance);
                if (order != 0) return order;
                Component a = left.Collider2D != null ? (Component)left.Collider2D : left.Collider;
                Component b = right.Collider2D != null ? (Component)right.Collider2D : right.Collider;
                return a.GetInstanceID().CompareTo(b.GetInstanceID());
            });
            return hits;
        }

        /// <summary>保留实际命中的物体和碰撞点，沿父级查找关联的 ET 实体</summary>
        /// <returns>未挂接实体时仍保留物理命中，业务层可按物体、图层或标签处理</returns>
        private static InputHitResult CreateSceneHit(GameObject target, Vector3 point, float distance)
        {
            var link = target.GetComponentInParent<GameObjectEntityRef>();
            return new InputHitResult
            {
                GameObject = target,
                Transform = target.transform,
                Tag = target.tag,
                Entity = link != null ? link.Entity : null,
                Point = point,
                Distance = distance,
            };
        }
    }
}
