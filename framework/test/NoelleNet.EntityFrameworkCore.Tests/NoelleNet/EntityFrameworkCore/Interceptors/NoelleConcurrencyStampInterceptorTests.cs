using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NoelleNet.Ddd.Domain.Entities;
using NoelleNet.ExceptionHandling;
using NoelleNet.Uow;

namespace NoelleNet.EntityFrameworkCore.Interceptors;

/// <summary>
/// <see cref="NoelleConcurrencyStampInterceptor"/> 的行为测试
/// </summary>
public class NoelleConcurrencyStampInterceptorTests
{
    /// <summary>
    /// 新增实体保存后应写入非空标记
    /// </summary>
    [Fact]
    public async Task SavingChangesAsync_AddedEntity_ShouldSetStamp()
    {
        await using var context = CreateContext();
        var entity = new ConcurrencyTestEntity { Name = "test" };
        context.Entities.Add(entity);

        await context.SaveChangesAsync();

        Assert.NotEqual(Guid.Empty, entity.ConcurrencyStamp);
    }

    /// <summary>
    /// 同一次保存的两个新增实体应拿到不同标记
    /// </summary>
    [Fact]
    public async Task SavingChangesAsync_TwoAddedEntities_ShouldGetDifferentStamps()
    {
        await using var context = CreateContext();
        var first = new ConcurrencyTestEntity { Name = "first" };
        var second = new ConcurrencyTestEntity { Name = "second" };
        context.Entities.AddRange(first, second);

        await context.SaveChangesAsync();

        Assert.NotEqual(Guid.Empty, first.ConcurrencyStamp);
        Assert.NotEqual(Guid.Empty, second.ConcurrencyStamp);
        Assert.NotEqual(first.ConcurrencyStamp, second.ConcurrencyStamp);
    }

    /// <summary>
    /// 修改实体应轮换标记（同步路径）
    /// </summary>
    [Fact]
    public async Task SavingChanges_ModifiedEntity_ShouldRotateStamp()
    {
        await using var context = CreateContext();
        var entity = new ConcurrencyTestEntity { Name = "test" };
        context.Entities.Add(entity);
        await context.SaveChangesAsync();
        var stampBefore = entity.ConcurrencyStamp;

        entity.Name = "updated";
        context.SaveChanges();

        Assert.NotEqual(stampBefore, entity.ConcurrencyStamp);
    }

    /// <summary>
    /// Unchanged / Deleted 实体不应轮换标记
    /// </summary>
    [Fact]
    public async Task SavingChangesAsync_UnchangedOrDeletedEntity_ShouldNotRotateStamp()
    {
        await using var context = CreateContext();
        var entity = new ConcurrencyTestEntity { Name = "test" };
        context.Entities.Add(entity);
        await context.SaveChangesAsync();
        var stampBefore = entity.ConcurrencyStamp;

        await context.SaveChangesAsync();
        Assert.Equal(stampBefore, entity.ConcurrencyStamp);

        context.Entities.Remove(entity);
        await context.SaveChangesAsync();
        Assert.Equal(stampBefore, entity.ConcurrencyStamp);
    }

    /// <summary>
    /// 未实现接口、但有同名属性的实体不应被修改
    /// </summary>
    [Fact]
    public async Task SavingChangesAsync_NonInterfaceEntity_ShouldNotBeModified()
    {
        await using var context = CreateContext();
        var entity = new PlainEntity { Name = "plain" };
        var stampBefore = entity.ConcurrencyStamp;
        context.PlainEntities.Add(entity);

        await context.SaveChangesAsync();

        Assert.Equal(stampBefore, entity.ConcurrencyStamp);
    }

    /// <summary>
    /// 显式把标记属性标脏后，保存时也应轮换（子实体变更后的补偿写法）
    /// </summary>
    [Fact]
    public async Task SavingChangesAsync_ExplicitTouch_ShouldRotateStamp()
    {
        await using var context = CreateContext();
        var entity = new ConcurrencyTestEntity { Name = "test" };
        context.Entities.Add(entity);
        await context.SaveChangesAsync();
        var stampBefore = entity.ConcurrencyStamp;

        context.Entry(entity).Property(x => x.ConcurrencyStamp).IsModified = true;
        await context.SaveChangesAsync();

        Assert.NotEqual(stampBefore, entity.ConcurrencyStamp);
    }

    /// <summary>
    /// 并发的陈旧保存应经 UnitOfWork 包装为 NoelleConcurrencyException
    /// </summary>
    [Fact]
    public async Task SavingChangesAsync_StaleStamp_ShouldThrowNoelleConcurrencyException()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        await using (var seed = CreateSqliteContext(connection))
        {
            await seed.Database.EnsureCreatedAsync();
            seed.Entities.Add(new ConcurrencyTestEntity { Name = "seed" });
            await seed.SaveChangesAsync();
        }

        await using var first = CreateSqliteContext(connection);
        await using var second = CreateSqliteContext(connection);

        var firstEntity = await first.Entities.SingleAsync();
        var secondEntity = await second.Entities.SingleAsync();

        firstEntity.Name = "first";
        secondEntity.Name = "second";

        await new UnitOfWork(first, new UnitOfWorkTransactionManager(first)).SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<NoelleConcurrencyException>(
            () => new UnitOfWork(second, new UnitOfWorkTransactionManager(second)).SaveChangesAsync());

        Assert.True(ex is IConcurrencyException);
        Assert.False(ex is IHasHttpStatusCode);
        Assert.IsAssignableFrom<DbUpdateConcurrencyException>(ex);
        Assert.IsType<DbUpdateConcurrencyException>(ex.InnerException);
        Assert.NotEmpty(ex.Entries);
    }

    private static ConcurrencyTestDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ConcurrencyTestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ConcurrencyTestDbContext(options, new NoelleConcurrencyStampInterceptor());
    }

    private static ConcurrencyTestDbContext CreateSqliteContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<ConcurrencyTestDbContext>()
            .UseSqlite(connection)
            .Options;
        return new ConcurrencyTestDbContext(options, new NoelleConcurrencyStampInterceptor());
    }
}

/// <summary>
/// 实现 <see cref="IConcurrencyStamped"/> 的测试实体
/// </summary>
public class ConcurrencyTestEntity : IConcurrencyStamped
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public Guid ConcurrencyStamp { get; private set; }
}

/// <summary>
/// 未实现 <see cref="IConcurrencyStamped"/>、但有同名属性的测试实体
/// </summary>
public class PlainEntity
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}

/// <summary>
/// 并发标记测试 DbContext
/// </summary>
public class ConcurrencyTestDbContext : DbContext
{
    private readonly NoelleConcurrencyStampInterceptor _interceptor;

    public ConcurrencyTestDbContext(DbContextOptions<ConcurrencyTestDbContext> options, NoelleConcurrencyStampInterceptor interceptor)
        : base(options)
    {
        _interceptor = interceptor;
    }

    public DbSet<ConcurrencyTestEntity> Entities => Set<ConcurrencyTestEntity>();

    public DbSet<PlainEntity> PlainEntities => Set<PlainEntity>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(_interceptor);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ConcurrencyTestEntity>().Property(x => x.ConcurrencyStamp).IsConcurrencyToken();
    }
}
