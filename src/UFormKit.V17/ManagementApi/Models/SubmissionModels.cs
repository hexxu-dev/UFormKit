namespace UFormKit.ManagementApi.Models;

public class SubmissionResponseModel
{
    public Guid Id { get; set; }
    public Guid FormId { get; set; }

    /// <summary>When the submission was stored (UTC).</summary>
    public DateTime CreateDate { get; set; }

    /// <summary>The sent time recorded by UFormKit (<c>dateAndTimeOfAMessage</c>) as <c>yyyy-MM-dd HH:mm:ss</c>, in the server's local time.</summary>
    public string? SentAt { get; set; }

    /// <summary>The email body as stored, with line breaks as <c>&lt;br /&gt;</c>.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>The email body with <c>&lt;br /&gt;</c> turned back into line breaks.</summary>
    public string MessageText { get; set; } = string.Empty;
}

public class PurgeSubmissionsRequestModel
{
    /// <summary>Delete submissions stored before this moment. Required, so a purge never empties a form by accident.</summary>
    [System.ComponentModel.DataAnnotations.Required]
    public DateTimeOffset? OlderThan { get; set; }

    /// <summary>Only count what would be deleted.</summary>
    public bool DryRun { get; set; }
}

public class PurgeSubmissionsResponseModel
{
    public Guid FormId { get; set; }
    public int Count { get; set; }
    public bool DryRun { get; set; }
}
