namespace NoelleNet.Ddd.Domain.Entities;

/// <summary>
/// 定义乐观锁的并发标记
/// </summary>
public interface IConcurrencyStamped
{
    /// <summary>
    /// 并发标记
    /// </summary>
    Guid ConcurrencyStamp { get; }
}
