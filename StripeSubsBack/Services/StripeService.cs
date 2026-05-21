using Stripe;

namespace StripeSubsDemo.Services;

public class StripeService
{
    private readonly ILogger<StripeService> _logger;

    public StripeService(ILogger<StripeService> logger)
    {
        _logger = logger;
    }

    public async Task<Customer> CreateCustomerAsync(string email)
    {
        var service = new CustomerService();
        _logger.LogInformation("Creating Stripe customer for {Email}", email);

        return await service.CreateAsync(new CustomerCreateOptions { Email = email });
    }

    public async Task<Subscription> CreateSubscriptionAsync(string customerId, string priceId, string? paymentMethodId = null)
    {
        var service = new SubscriptionService();

        if (!string.IsNullOrWhiteSpace(paymentMethodId))
        {
            var paymentMethodService = new PaymentMethodService();
            await paymentMethodService.AttachAsync(paymentMethodId, new PaymentMethodAttachOptions
            {
                Customer = customerId
            });

            var customerService = new CustomerService();
            await customerService.UpdateAsync(customerId, new CustomerUpdateOptions
            {
                InvoiceSettings = new CustomerInvoiceSettingsOptions
                {
                    DefaultPaymentMethod = paymentMethodId
                }
            });
        }
        else
        {
            // If customer already has a saved default card, reuse it.
            paymentMethodId = await GetCustomerDefaultPaymentMethodIdAsync(customerId);
        }

        var options = new SubscriptionCreateOptions
        {
            Customer = customerId,
            Items = new List<SubscriptionItemOptions>
            {
                new() { Price = priceId }
            },
            TrialPeriodDays = 14,
            PaymentBehavior = "default_incomplete",
            DefaultPaymentMethod = paymentMethodId,
            Expand = new List<string> { "latest_invoice.payment_intent" }
        };

        _logger.LogInformation("Creating Stripe subscription for customer {CustomerId} and price {PriceId}", customerId, priceId);
        return await service.CreateAsync(options);
    }

    public async Task<SavedCardInfo?> GetSavedCardAsync(string customerId)
    {
        var paymentMethodId = await GetCustomerDefaultPaymentMethodIdAsync(customerId);
        if (string.IsNullOrWhiteSpace(paymentMethodId))
            return null;

        var paymentMethodService = new PaymentMethodService();
        var paymentMethod = await paymentMethodService.GetAsync(paymentMethodId);

        if (paymentMethod?.Card == null)
            return null;

        return new SavedCardInfo
        {
            PaymentMethodId = paymentMethod.Id,
            Brand = paymentMethod.Card.Brand,
            Last4 = paymentMethod.Card.Last4,
            ExpMonth = paymentMethod.Card.ExpMonth,
            ExpYear = paymentMethod.Card.ExpYear
        };
    }

    private async Task<string?> GetCustomerDefaultPaymentMethodIdAsync(string customerId)
    {
        var customerService = new CustomerService();
        var customer = await customerService.GetAsync(customerId, new CustomerGetOptions
        {
            Expand = new List<string> { "invoice_settings.default_payment_method" }
        });

        if (!string.IsNullOrWhiteSpace(customer?.InvoiceSettings?.DefaultPaymentMethodId))
            return customer.InvoiceSettings.DefaultPaymentMethodId;

        if (customer?.InvoiceSettings?.DefaultPaymentMethod is PaymentMethod expandedPaymentMethod &&
            !string.IsNullOrWhiteSpace(expandedPaymentMethod.Id))
        {
            return expandedPaymentMethod.Id;
        }

        var paymentMethodService = new PaymentMethodService();
        var paymentMethods = await paymentMethodService.ListAsync(new PaymentMethodListOptions
        {
            Customer = customerId,
            Type = "card"
        });

        return paymentMethods.Data.FirstOrDefault()?.Id;
    }

    public async Task<Subscription> GetSubscriptionAsync(string subscriptionId)
    {
        var service = new SubscriptionService();
        return await service.GetAsync(subscriptionId, new SubscriptionGetOptions
        {
            Expand = new List<string> { "latest_invoice.payment_intent" }
        });
    }

    public async Task<Subscription> CancelSubscriptionAsync(string subscriptionId, bool atPeriodEnd)
    {
        var service = new SubscriptionService();

        _logger.LogInformation("Cancelling subscription {SubscriptionId} atPeriodEnd={AtPeriodEnd}", subscriptionId, atPeriodEnd);

        if (atPeriodEnd)
        {
            return await service.UpdateAsync(subscriptionId, new SubscriptionUpdateOptions
            {
                CancelAtPeriodEnd = true
            });
        }

        return await service.CancelAsync(subscriptionId, new SubscriptionCancelOptions());
    }

    public async Task<Subscription> UpdateSubscriptionPriceAsync(string subscriptionId, string newPriceId, bool prorate)
    {
        var subscription = await GetSubscriptionAsync(subscriptionId);
        var subscriptionItemId = subscription.Items.Data.FirstOrDefault()?.Id
            ?? throw new InvalidOperationException("No se encontró ningún item en la suscripción.");

        var service = new SubscriptionService();
        _logger.LogInformation("Updating subscription {SubscriptionId} to price {NewPriceId}", subscriptionId, newPriceId);

        return await service.UpdateAsync(subscriptionId, new SubscriptionUpdateOptions
        {
            Items = new List<SubscriptionItemOptions>
            {
                new() { Id = subscriptionItemId, Price = newPriceId }
            },
            ProrationBehavior = prorate ? "create_prorations" : "none",
            Expand = new List<string> { "latest_invoice.payment_intent" }
        });
    }

    public async Task<IReadOnlyList<Invoice>> GetInvoicesByCustomerAsync(string customerId, int limit = 20)
    {
        var service = new InvoiceService();

        var invoices = await service.ListAsync(new InvoiceListOptions
        {
            Customer = customerId,
            Limit = limit,
            Expand = new List<string> { "data.payment_intent" }
        });

        return invoices.Data;
    }

    public async Task<Invoice> RetryInvoicePaymentAsync(string invoiceId)
    {
        var service = new InvoiceService();
        _logger.LogInformation("Retrying payment for invoice {InvoiceId}", invoiceId);

        return await service.PayAsync(invoiceId);
    }

    public bool VerifyWebhookSignature(string json, string sigHeader, string webhookSecret, out Event stripeEvent)
    {
        stripeEvent = null!;

        try
        {
            stripeEvent = EventUtility.ConstructEvent(json, sigHeader, webhookSecret);
            return true;
        }
        catch (StripeException ex)
        {
            _logger.LogWarning(ex, "Invalid Stripe webhook signature");
            return false;
        }
    }

}

public class SavedCardInfo
{
    public string PaymentMethodId { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string Last4 { get; set; } = string.Empty;
    public long ExpMonth { get; set; }
    public long ExpYear { get; set; }
}