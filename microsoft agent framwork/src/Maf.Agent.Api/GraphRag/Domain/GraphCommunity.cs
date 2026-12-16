namespace Maf.Agent.Api.GraphRag.Domain;

/// <summary>
/// یک جامعهٔ گراف: مجموعه‌ای از گره‌ها که می‌تواند یک خلاصه (Community Report) داشته
/// باشد. جوامع تخت‌اند (بدون سلسله‌مراتب).
/// </summary>
public sealed class GraphCommunity
{
    private readonly List<Guid> _memberNodeIds = [];

    private GraphCommunity()
    {
    }

    private GraphCommunity(Guid id, DateTimeOffset createdAt)
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        Version = 1;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public CommunityReport? Report { get; private set; }
    public int Version { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyCollection<Guid> MemberNodeIds => _memberNodeIds;

    public static GraphCommunity Create(Guid id, DateTimeOffset createdAt) =>
        new(id, createdAt);

    public void AddMember(Guid nodeId, DateTimeOffset occurredAt)
    {
        if (nodeId == Guid.Empty)
        {
            throw new ArgumentException("A node identifier is required.", nameof(nodeId));
        }

        if (_memberNodeIds.Contains(nodeId))
        {
            return;
        }

        _memberNodeIds.Add(nodeId);
        Touch(occurredAt);
    }

    public void RemoveMember(Guid nodeId, DateTimeOffset occurredAt)
    {
        if (_memberNodeIds.Remove(nodeId))
        {
            Touch(occurredAt);
        }
    }

    public void SetReport(CommunityReport report, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(report);
        Report = report;
        Touch(occurredAt);
    }

    private void Touch(DateTimeOffset occurredAt)
    {
        Version++;
        UpdatedAt = occurredAt;
    }
}
