namespace StripeSubsDemo.Models;

using System.ComponentModel.DataAnnotations;

public class PaymentRecord
{
    public int Id { get; set; }

    [MaxLength(128)]
    public string StripeEventId { get; set; } = string.Empty;

    [MaxLength(128)]
    public string StripeInvoiceId { get; set; } = string.Empty;

    [MaxLength(128)]
    public string? StripePaymentIntentId { get; set; }

    [MaxLength(128)]
    public string? StripeCustomerId { get; set; }

    [MaxLength(128)]
    public string? StripeSubscriptionId { get; set; }

    public long AmountPaid { get; set; }

    [MaxLength(16)]
    public string Currency { get; set; } = string.Empty;

    [MaxLength(64)]
    public string Status { get; set; } = string.Empty;

    [MaxLength(512)]
    public string? FailureMessage { get; set; }

    public DateTime OccurredAtUtc { get; set; }
}


