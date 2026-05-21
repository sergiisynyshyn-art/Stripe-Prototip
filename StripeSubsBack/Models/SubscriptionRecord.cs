namespace StripeSubsDemo.Models;

using System.ComponentModel.DataAnnotations;

public class SubscriptionRecord
{
    public int Id { get; set; }
    public int UserId { get; set; }

    [MaxLength(128)]
    public string StripeCustomerId { get; set; } = string.Empty;

    [MaxLength(128)]
    public string StripeSubscriptionId { get; set; } = string.Empty;

    [MaxLength(128)]
    public string StripePriceId { get; set; } = string.Empty;

    [MaxLength(64)]
    public string Status { get; set; } = "incomplete";

    public bool CancelAtPeriodEnd { get; set; }
    public DateTime? CurrentPeriodStart { get; set; }
    public DateTime? CurrentPeriodEnd { get; set; }
    public DateTime? CanceledAt { get; set; }

    [MaxLength(128)]
    public string? LatestInvoiceId { get; set; }

}