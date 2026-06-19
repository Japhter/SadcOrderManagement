namespace SadcOrderManagement.Domain.Entities;

public class OutboxMessage
{
    /// <summary>
    /// 
    /// </summary>
    public Guid Id { get; set; }
    /// <summary>
    /// 
    /// </summary>
    public string EventType { get; set; } = string.Empty;
    /// <summary>
    /// 
    /// </summary>
    public string Payload { get; set; } = string.Empty;
    /// <summary>
    /// 
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>
    /// 
    /// </summary>
    public DateTime? ProcessedAt { get; set; }
    /// <summary>
    /// 
    /// </summary>
    public int RetryCount { get; set; }
    /// <summary>
    /// 
    /// </summary>
    public string? Error { get; set; }
}
