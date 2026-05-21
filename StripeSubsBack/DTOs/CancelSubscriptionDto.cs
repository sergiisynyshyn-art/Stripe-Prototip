namespace StripeSubsDemo.DTOs;

using System.ComponentModel.DataAnnotations;

public class CancelSubscriptionDto
{
    [Required, MaxLength(128)]
    public string SubscriptionId { get; set; } = string.Empty;

    public bool AtPeriodEnd { get; set; } = true;
}