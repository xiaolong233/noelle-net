using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NoelleNet.Ddd.Domain.Entities;

namespace NoelleNet.EntityFrameworkCore.Interceptors;

/// <summary>
/// 并发标记拦截器
/// </summary>
public class NoelleConcurrencyStampInterceptor : SaveChangesInterceptor
{
    /// <inheritdoc/>
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        RefreshStamps(eventData.Context);

        return base.SavingChanges(eventData, result);
    }

    /// <inheritdoc/>
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        RefreshStamps(eventData.Context);

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    /// <summary>
    /// 刷新并发标记
    /// </summary>
    /// <param name="context">数据库上下文</param>
    private static void RefreshStamps(DbContext? context)
    {
        if (context is null)
            return;

        foreach (var entry in context.ChangeTracker.Entries<IConcurrencyStamped>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified))
                continue;

            entry.Property(nameof(IConcurrencyStamped.ConcurrencyStamp)).CurrentValue = Guid.NewGuid();
        }
    }
}
