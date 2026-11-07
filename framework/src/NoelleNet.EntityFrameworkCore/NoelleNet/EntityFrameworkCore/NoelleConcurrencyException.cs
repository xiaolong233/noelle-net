using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace NoelleNet.EntityFrameworkCore;

/// <summary>
/// 数据库并发冲突异常
/// </summary>
public class NoelleConcurrencyException : DbUpdateConcurrencyException, IConcurrencyException
{
    /// <summary>
    /// 创建一个新的 <see cref="NoelleConcurrencyException"/> 实例
    /// </summary>
    /// <param name="innerException">EF Core 抛出的并发冲突异常</param>
    public NoelleConcurrencyException(DbUpdateConcurrencyException innerException)
        : base(innerException.Message, innerException)
    {
        Entries = innerException.Entries;
    }

    /// <inheritdoc/>
    public override IReadOnlyList<EntityEntry> Entries { get; }
}
