namespace StripeSubsDemo.DTOs;

using System.ComponentModel.DataAnnotations;

public class CreateSubscriptionDto
{
    [Range(1, int.MaxValue)]
    public int UserId { get; set; }

    [Required, MaxLength(128)]
    public string StripeCustomerId { get; set; } = string.Empty;

    [Required, MaxLength(128)]
    public string PriceId { get; set; } = string.Empty;

    [MaxLength(128)]
    public string? PaymentMethodId { get; set; }
}