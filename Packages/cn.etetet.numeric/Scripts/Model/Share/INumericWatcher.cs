namespace ET
{
	public interface INumericWatcher
	{
		/// <summary>处理指定实体的一次数值变化</summary>
		void Run(NumbericChange args);
	}
}
