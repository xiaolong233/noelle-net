using Microsoft.EntityFrameworkCore;
using Moq;
using NoelleNet.Auditing;
using NoelleNet.Auditing.EntityFrameworkCore;
using NoelleNet.Ddd.Domain.Entities;
using NoelleNet.Ddd.Domain.Events;
using NoelleNet.EventBus.Abstractions.Local;
using NoelleNet.Security;

namespace NoelleNet.EntityFrameworkCore.Interceptors;

/// <summary>
/// 四棒拦截器顺序的契约测试：DomainEvent → Audit → ConcurrencyStamp。
/// 处理器新增或修改实体后，审计字段与并发标记都必须被填充。
/// </summary>
public class NoelleSaveChangesInterceptorOrderTests
{
    /// <summary>
    /// 处理器新增实体时，该实体应被审计并刷新标记
    /// </summary>
    [Fact]
    public async Task SavingChangesAsync_HandlerAddsEntity_ShouldAuditAndStampIt()
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.UserId).Returns("user-001");

        OrderTestDbContext context = null!;
        var eventBus = new TestLocalEventBus(eventData =>
        {
            if (eventData is OrderCreatedTestEvent)
                context.Orders.Add(new OrderTestEntity { Title = "added-by-handler" });
        });
        context = CreateContext(currentUser.Object, eventBus);

        var root = new OrderTestEntity { Title = "original" };
        root.AddDomainEvent(new OrderCreatedTestEvent(root));
        context.Orders.Add(root);

        await context.SaveChangesAsync();

        var added = await context.Orders.SingleAsync(x => x.Title == "added-by-handler");
        Assert.NotEqual(default, added.CreatedAt);
        Assert.Equal("user-001", added.CreatedBy);
        Assert.NotEqual(Guid.Empty, added.ConcurrencyStamp);
    }

    /// <summary>
    /// 处理器修改已跟踪实体时，修改审计与并发标记都应生效
    /// </summary>
    [Fact]
    public async Task SavingChangesAsync_HandlerModifiesEntity_ShouldAuditAndRotateStamp()
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.UserId).Returns("user-001");

        var eventBus = new TestLocalEventBus(eventData =>
        {
            if (eventData is OrderUpdatedTestEvent updated)
                updated.Entity.Title = updated.NewTitle;
        });
        await using var context = CreateContext(currentUser.Object, eventBus);

        var root = new OrderTestEntity { Title = "original" };
        context.Orders.Add(root);
        await context.SaveChangesAsync();
        var stampBefore = root.ConcurrencyStamp;

        root.AddDomainEvent(new OrderUpdatedTestEvent(root, "updated-by-handler"));
        await context.SaveChangesAsync();

        Assert.Equal("updated-by-handler", root.Title);
        Assert.NotNull(root.LastModifiedAt);
        Assert.Equal("user-001", root.LastModifiedBy);
        Assert.NotEqual(stampBefore, root.ConcurrencyStamp);
    }

    private static OrderTestDbContext CreateContext(ICurrentUser currentUser, ILocalEventBus eventBus)
    {
        var options = new DbContextOptionsBuilder<OrderTestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new OrderTestDbContext(
            options,
            new NoelleDomainEventInterceptor(eventBus),
            new NoelleAuditInterceptor(currentUser),
            new NoelleConcurrencyStampInterceptor());
    }
}

/// <summary>
/// 顺序测试用本地事件总线：把事件转发给指定回调
/// </summary>
internal sealed class TestLocalEventBus : ILocalEventBus
{
    private readonly Action<object> _onPublish;

    /// <summary>
    /// 创建一个新的 <see cref="TestLocalEventBus"/> 实例
    /// </summary>
    /// <param name="onPublish">收到事件时执行的回调</param>
    public TestLocalEventBus(Action<object> onPublish)
    {
        _onPublish = onPublish;
    }

    public Task PublishAsync<TEvent>(TEvent eventData, CancellationToken cancellationToken = default)
    {
        _onPublish(eventData!);
        return Task.CompletedTask;
    }
}

/// <summary>
/// 顺序测试用实体：同时具备领域事件、审计字段与并发标记
/// </summary>
public class OrderTestEntity : Entity<Guid>, IHasDomainEvents, IAudited, IConcurrencyStamped
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public OrderTestEntity()
    {
        Id = Guid.NewGuid();
    }

    public string Title { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    public string? CreatedBy { get; set; }

    public DateTime? LastModifiedAt { get; set; }

    public string? LastModifiedBy { get; set; }

    public Guid ConcurrencyStamp { get; private set; }

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    public void AddDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}

/// <summary>
/// 顺序测试用新增事件
/// </summary>
public record OrderCreatedTestEvent : IDomainEvent
{
    /// <summary>
    /// 创建一个新的 <see cref="OrderCreatedTestEvent"/> 实例
    /// </summary>
    /// <param name="entity">创建事件的实体</param>
    public OrderCreatedTestEvent(OrderTestEntity entity)
    {
        Entity = entity;
    }

    /// <summary>
    /// 创建事件的实体
    /// </summary>
    public OrderTestEntity Entity { get; init; }
}

/// <summary>
/// 顺序测试用修改事件
/// </summary>
public record OrderUpdatedTestEvent : IDomainEvent
{
    /// <summary>
    /// 创建一个新的 <see cref="OrderUpdatedTestEvent"/> 实例
    /// </summary>
    /// <param name="entity">更新事件的实体</param>
    /// <param name="newTitle">标题的新值</param>
    public OrderUpdatedTestEvent(OrderTestEntity entity, string newTitle)
    {
        Entity = entity;
        NewTitle = newTitle;
    }

    /// <summary>
    /// 更新事件的实体
    /// </summary>
    public OrderTestEntity Entity { get; init; }

    /// <summary>
    /// 标题的新值
    /// </summary>
    public string NewTitle { get; init; }
}

/// <summary>
/// 顺序测试用 DbContext：按 DomainEvent → Audit → ConcurrencyStamp 注册
/// </summary>
public class OrderTestDbContext : DbContext
{
    private readonly NoelleDomainEventInterceptor _domainEventInterceptor;
    private readonly NoelleAuditInterceptor _auditInterceptor;
    private readonly NoelleConcurrencyStampInterceptor _concurrencyStampInterceptor;

    public OrderTestDbContext(
        DbContextOptions<OrderTestDbContext> options,
        NoelleDomainEventInterceptor domainEventInterceptor,
        NoelleAuditInterceptor auditInterceptor,
        NoelleConcurrencyStampInterceptor concurrencyStampInterceptor)
        : base(options)
    {
        _domainEventInterceptor = domainEventInterceptor;
        _auditInterceptor = auditInterceptor;
        _concurrencyStampInterceptor = concurrencyStampInterceptor;
    }

    public DbSet<OrderTestEntity> Orders => Set<OrderTestEntity>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(
            _domainEventInterceptor,
            _auditInterceptor,
            _concurrencyStampInterceptor);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OrderTestEntity>().Property(x => x.ConcurrencyStamp).IsConcurrencyToken();
    }
}
