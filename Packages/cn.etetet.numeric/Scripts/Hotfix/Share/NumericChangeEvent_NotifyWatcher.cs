namespace ET
{
	// 分发数值监听
	[Event(SceneType.All)]  // 服务端Map需要分发, 客户端CurrentScene也要分发
	public class NumericChangeEvent_NotifyWatcher: AEvent<Scene, NumbericChange>
	{
		/// <summary>将实体的属性变化交给监听器分发</summary>
		protected override async ETTask Run(Scene scene, NumbericChange args)
		{
			NumericWatcherComponent.Instance.Run(args);
			await ETTask.CompletedTask;
		}
	}
}
