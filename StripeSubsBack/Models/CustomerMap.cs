namespace StripeSubsDemo.Models;

public class CustomerMap
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string StripeCustomerId { get; set; } = string.Empty;
}
