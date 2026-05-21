namespace StripeSubsDemo.DTOs;

using System.ComponentModel.DataAnnotations;

public class RetryPaymentDto
{
    [Required, MaxLength(128)]
    public string InvoiceId { get; set; } = string.Empty;
}

