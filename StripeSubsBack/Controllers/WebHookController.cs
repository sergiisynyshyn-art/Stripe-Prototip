using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stripe;
using StripeSubsDemo.Models;
using StripeSubsDemo.Services;

namespace StripeSubsDemo.Controllers;

[ApiController]
[Route("api/stripe")]
public class WebhookController : ControllerBase
{
    private readonly StripeService _stripe;
    private readonly AppDbContext _db;
    private readonly string _webhookSecret;
    private readonly ILogger<WebhookController> _logger;

    public WebhookController(StripeService stripe, AppDbContext db, IConfiguration config, ILogger<WebhookController> logger)
    {
        _stripe = stripe;
        _db = db;
        _webhookSecret = config["Stripe:WebhookSecret"]
            ?? throw new InvalidOperationException("Stripe:WebhookSecret no está configurado.");
        _logger = logger;
    }

    [HttpPost("webhook")]
    public async Task<IActionResult> Webhook()
    {
        var json = await new StreamReader(Request.Body).ReadToEndAsync();
        var sigHeader = Request.Headers["Stripe-Signature"].ToString();

        if (string.IsNullOrWhiteSpace(sigHeader))
            return BadRequest();

        if (!_stripe.VerifyWebhookSignature(json, sigHeader, _webhookSecret, out var stripeEvent))
            return BadRequest();

        _logger.LogInformation("Stripe webhook recibido: {EventId} - {Type}", stripeEvent.Id, stripeEvent.Type);

        switch (stripeEvent.Type)
        {
            // ============================================
            // 1. PAGO DE SUSCRIPCIÓN CORRECTO
            // ============================================
            case "invoice.payment_succeeded":
            {
                var invoice = stripeEvent.Data.Object as Invoice;
                var subId = invoice?.Lines?.Data?.FirstOrDefault()?.Subscription?.Id;

                if (string.IsNullOrWhiteSpace(subId))
                    break;

                if (await _db.PaymentRecords.AnyAsync(x => x.StripeEventId == stripeEvent.Id))
                    return Ok();

                await UpsertPaymentRecordAsync(stripeEvent, invoice!, "paid");

                var sub = await _db.Subscriptions
                    .FirstOrDefaultAsync(s => s.StripeSubscriptionId == subId);

                if (sub != null)
                {
                    sub.Status = "active";
                    sub.LatestInvoiceId = invoice?.Id;

                    var periodEnd = invoice?.Lines?.Data?.FirstOrDefault()?.Period?.End;
                    if (periodEnd.HasValue)
                        sub.CurrentPeriodEnd = periodEnd.Value.ToUniversalTime();

                    await _db.SaveChangesAsync();
                }

                break;
            }

            // ============================================
            // 2. PAGO FALLIDO
            // ============================================
            case "invoice.payment_failed":
            {
                var invoice = stripeEvent.Data.Object as Invoice;
                var subId = invoice?.Lines?.Data?.FirstOrDefault()?.Subscription?.Id;

                if (string.IsNullOrWhiteSpace(subId))
                    break;

                if (await _db.PaymentRecords.AnyAsync(x => x.StripeEventId == stripeEvent.Id))
                    return Ok();

                await UpsertPaymentRecordAsync(stripeEvent, invoice!, "failed");

                var sub = await _db.Subscriptions
                    .FirstOrDefaultAsync(s => s.StripeSubscriptionId == subId);

                if (sub != null)
                {
                    sub.Status = "past_due";
                    await _db.SaveChangesAsync();
                }

                break;
            }

            // ============================================
            // 3. SUSCRIPCIÓN ACTUALIZADA O ELIMINADA
            // ============================================
            case "customer.subscription.updated":
            case "customer.subscription.deleted":
            {
                var subscription = stripeEvent.Data.Object as Subscription;

                if (subscription == null)
                    break;

                var periodStart = GetStripeDate(subscription, "CurrentPeriodStart", "TrialStart");
                var periodEnd = GetStripeDate(subscription, "CurrentPeriodEnd", "TrialEnd");
                var canceledAt = GetStripeDate(subscription, "CanceledAt");

                var sub = await _db.Subscriptions
                    .FirstOrDefaultAsync(s => s.StripeSubscriptionId == subscription.Id);

                if (sub == null)
                {
                    sub = new SubscriptionRecord
                    {
                        StripeSubscriptionId = subscription.Id,
                        StripeCustomerId = subscription.CustomerId ?? string.Empty,
                        StripePriceId = subscription.Items.Data.FirstOrDefault()?.Price?.Id ?? string.Empty,
                        Status = subscription.Status,
                        CancelAtPeriodEnd = subscription.CancelAtPeriodEnd,
                        CurrentPeriodStart = periodStart,
                        CurrentPeriodEnd = periodEnd,
                        CanceledAt = canceledAt ?? subscription.CanceledAt
                    };

                    _db.Subscriptions.Add(sub);
                }
                else
                {
                    sub.Status = subscription.Status;
                    sub.CancelAtPeriodEnd = subscription.CancelAtPeriodEnd;
                    sub.StripePriceId = subscription.Items.Data.FirstOrDefault()?.Price?.Id ?? sub.StripePriceId;
                    sub.CurrentPeriodStart = periodStart;
                    sub.CurrentPeriodEnd = periodEnd;
                    sub.CanceledAt = canceledAt ?? subscription.CanceledAt;


                }

                await _db.SaveChangesAsync();

                break;
            }
            default:
                _logger.LogInformation("Stripe webhook no manejado: {Type}", stripeEvent.Type);
                break;
        }

        return Ok();
    }

    private async Task UpsertPaymentRecordAsync(Event stripeEvent, Invoice invoice, string status)
    {
        var existing = await _db.PaymentRecords.FirstOrDefaultAsync(x => x.StripeEventId == stripeEvent.Id);
        if (existing != null)
            return;

        var subscriptionId = invoice.Lines?.Data?.FirstOrDefault()?.Subscription?.Id;

        var record = new StripeSubsDemo.Models.PaymentRecord
        {
            StripeEventId = stripeEvent.Id,
            StripeInvoiceId = invoice.Id,
            StripePaymentIntentId = null,
            StripeCustomerId = invoice.CustomerId,
            StripeSubscriptionId = subscriptionId,
            AmountPaid = invoice.AmountPaid,
            Currency = invoice.Currency,
            Status = status,
            OccurredAtUtc = DateTime.UtcNow
        };

        _db.PaymentRecords.Add(record);
        await _db.SaveChangesAsync();
    }

    private static DateTime? GetStripeDate(object source, params string[] propertyNames)
    {
        foreach (var propertyName in propertyNames)
        {
            var property = source.GetType().GetProperty(propertyName);
            if (property == null)
                continue;

            var value = property.GetValue(source);
            if (value == null)
                continue;

            if (value is DateTime dt)
                return DateTime.SpecifyKind(dt, DateTimeKind.Utc);

            if (value is DateTimeOffset dto)
                return dto.UtcDateTime;

            if (value is long unix)
                return DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime;
        }

        return null;
    }
}
