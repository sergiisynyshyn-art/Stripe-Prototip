namespace StripeSubsDemo.DTOs;

using System.ComponentModel.DataAnnotations;

public class UpdateSubscriptionPlanDto
{
    [Required, MaxLength(128)]
    public string SubscriptionId { get; set; } = string.Empty;

    [Required, MaxLength(128)]
    public string NewPriceId { get; set; } = string.Empty;

    public bool Prorate { get; set; } = true;
}

