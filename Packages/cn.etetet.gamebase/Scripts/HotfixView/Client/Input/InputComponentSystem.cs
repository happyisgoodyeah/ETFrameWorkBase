using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UIEventSystem = UnityEngine.EventSystems.EventSystem;

namespace ET.Client
{
    /// <summary>
    /// 按当前模式采集 UI 或场景输入，共用按压、点击与拖拽判定
    /// </summary>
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
        /// 初始化通用输入组件的默认状态
        /// </summary>
        [EntitySystem]
        private static void Awake(this InputComponent self)
        {
            self.MainCamera = null;
            self.Mode = InputMode.Scene;
            self.UIPressLayerMask = 0;
            self.PhysicsLayerMask = Physics2D.AllLayers;
            self.ClearPress();
        }

        /// <summary>切换输入模式前先结束旧手势，UI 层掩码仅用于筛选按下对象</summary>
        public static void SetMode(this InputComponent self, InputMode mode, int uiPressLayerMask = ~0)
        {
            int mask = mode == InputMode.UI ? uiPressLayerMask : 0;
            if (self.Mode == mode && self.UIPressLayerMask == mask) return;
            self.CancelPress();
            self.Mode = mode;
            self.UIPressLayerMask = mask;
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
            if (!Application.isFocused || Time.timeScale <= 0f)
            {
                self.CancelPress();
                return;
            }

            if (self.IsPointerPressed && self.IsTouchPointer)
            {
                for (int i = 0; i < Input.touchCount; ++i)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.fingerId != self.ActivePointerId)
                    {
                        continue;
                    }

                    self.ProcessPointer(touch.position, false,
                        touch.phase == TouchPhase.Ended, touch.phase == TouchPhase.Canceled, true, touch.fingerId);
                    return;
                }

                self.CancelPress();
                return;
            }

            if (Input.touchCount > 0)
            {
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

                    self.ProcessPointer(touch.position, true, false, false, true, touch.fingerId);
                    break;
                }

                return;
            }

            bool down = Input.GetMouseButtonDown(0);
            bool released = Input.GetMouseButtonUp(0);
            bool cancelled = self.IsPointerPressed && !Input.GetMouseButton(0) && !released;
            self.ProcessPointer(Input.mousePosition, down, released, cancelled, false, -1);
        }

        /// <summary>
        /// 跟踪同一指针，按下决定来源，松手时保留最上层命中供业务判断
        /// </summary>
        /// <param name="self">输入组件</param>
        /// <param name="screenPosition">当前指针屏幕坐标</param>
        /// <param name="down">本帧是否刚按下</param>
        /// <param name="released">本帧是否正常释放</param>
        /// <param name="cancelled">当前指针是否被取消</param>
        /// <param name="isTouch">当前指针是否来自触屏</param>
        /// <param name="pointerId">触点标识，鼠标使用 -1</param>
        private static void ProcessPointer(this InputComponent self, Vector2 screenPosition,
            bool down, bool released, bool cancelled, bool isTouch, int pointerId)
        {
            if (self.IsPointerPressed && (pointerId != self.ActivePointerId || down)) return;
            if (cancelled || (self.IsPointerPressed && self.Mode == InputMode.UI &&
                (self.PressUIObject == null || !self.PressUIObject.activeInHierarchy)))
            {
                self.CancelPress();
                return;
            }

            if (!down && !self.IsPointerPressed)
            {
                return;
            }

            var hit = self.Raycast(screenPosition, pointerId);
            if (down)
            {
                if (self.Mode == InputMode.UI)
                {
                    if (hit.UIObject == null || (self.UIPressLayerMask & (1 << hit.UIObject.layer)) == 0) return;
                    self.PressUIObject = hit.UIObject;
                }
                else if (hit.Kind == InputHitKind.UI || self.MainCamera == null || !self.MainCamera.pixelRect.Contains(screenPosition))
                {
                    return;
                }
                self.BeginPress(screenPosition, hit.WorldPosition, hit.SceneHits);
                self.ActivePointerId = pointerId;
                self.IsTouchPointer = isTouch;
                EventSystem.Instance.Publish(self.Scene(), new PointerDown { Context = self.CreatePointerContext(screenPosition, hit) });
                return;
            }

            var pointerContext = self.CreatePointerContext(screenPosition, hit);
            if (self.Mode == InputMode.Scene && (self.MainCamera == null || (released && hit.Kind == InputHitKind.UI)))
            {
                self.ClearPress();
                EventSystem.Instance.Publish(self.Scene(), new PointerCancel { Context = pointerContext });
                return;
            }

            if (!released)
            {
                if (!self.IsPointerDragging && self.HasExceededDragStartThreshold(screenPosition))
                {
                    self.IsPointerDragging = true;
                    EventSystem.Instance.Publish(self.Scene(), new PointerDragStart() { Context = pointerContext });
                }
                else if (self.IsPointerDragging)
                {
                    EventSystem.Instance.Publish(self.Scene(), new PointerDrag() { Context = pointerContext });
                }

                if (self.IsPointerPressed) EventSystem.Instance.Publish(self.Scene(), new PointerHold { Context = pointerContext });
                return;
            }

            bool dragging = self.IsPointerDragging;
            bool click = !dragging && self.IsClick(screenPosition) &&
                (self.Mode == InputMode.Scene || hit.UIObject == self.PressUIObject);
            // 回调可能重绘界面或切换模式，先结束手势以免重复触发取消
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
        }

        /// <summary>优先查询最上层图形，仅场景模式继续进行物理命中检测</summary>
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
            var plane = new Plane(Vector3.forward, Vector3.zero);
            if (plane.Raycast(ray, out float enter)) hit.WorldPosition = ray.GetPoint(enter);
            if (ui != null) return hit;

            float depth = (camera.farClipPlane - camera.nearClipPlane) / Vector3.Dot(ray.direction, camera.transform.forward);
            hit.SceneHits = BuildHitResults(ray, depth, self.PhysicsLayerMask);
            if (hit.SceneHits.Length > 0)
            {
                hit.Kind = InputHitKind.Scene;
                hit.WorldPosition = hit.SceneHits[0].Point;
            }
            return hit;
        }

        /// <summary>沿用 Unity 对 Canvas 的射线排序，屏蔽层与其他可接收射线的图形同样阻挡世界输入</summary>
        private static GameObject RaycastUI(this InputComponent self, Vector2 screenPosition, int pointerId)
        {
            var current = UIEventSystem.current;
            if (current == null) return null;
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
                // 只检查首个命中，禁止按 Layer 向后寻找被遮挡的目标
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
        /// 记录一次新的按压开始状态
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
        /// 清理一次按压结束后的状态缓存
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
            self.IsTouchPointer = false;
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

            PointerInputContext context = self.CreatePointerContext(self.PressScreenPosition,
                new PointerHit { WorldPosition = self.PressWorldPosition, SceneHits = Array.Empty<InputHitResult>() });
            self.ClearPress();
            EventSystem.Instance.Publish(self.Scene(), new PointerCancel() { Context = context });
        }

        /// <summary>
        /// 根据当前组件状态与命中结果组装通用输入上下文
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

        /// <summary>按距离合并射线上的二维和三维碰撞体，同距时按碰撞体实例标识排序</summary>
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

        /// <summary>从命中物体及其父级查找 ET 桥接并记录物理命中位置</summary>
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
