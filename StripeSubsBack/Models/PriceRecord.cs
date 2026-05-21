namespace StripeSubsDemo.Models;

public class PriceRecord
{
    public int Id { get; set; }
    public string StripePriceId { get; set; } = string.Empty; // price created in Stripe dashboard
    public string Interval { get; set; } = string.Empty; // monthly or yearly
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
}
