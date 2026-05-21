using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StripeSubsDemo.DTOs;
using StripeSubsDemo.Models;
using StripeSubsDemo.Services;

namespace StripeSubsDemo.Controllers;

[ApiController]
[Route("api/stripe")]
public class StripeController : ControllerBase
{
    private readonly StripeService _stripe;
    private readonly AppDbContext _db;
    private readonly ILogger<StripeController> _logger;

    public StripeController(StripeService stripe, AppDbContext db, ILogger<StripeController> logger)
    {
        _stripe = stripe;
        _db = db;
        _logger = logger;
    }

    [HttpPost("create-customer")]
    public async Task<IActionResult> CreateCustomer([FromBody] CreateCustomerDto dto)
    {
        var existingMap = await _db.CustomerMaps.FirstOrDefaultAsync(x => x.UserId == dto.UserId);
        if (existingMap != null)
        {
            return Conflict(new
            {
                message = "El usuario ya tiene un customer de Stripe.",
                stripeCustomerId = existingMap.StripeCustomerId
            });
        }

        var customer = await _stripe.CreateCustomerAsync(dto.Email);

        var map = new CustomerMap
        {
            UserId = dto.UserId,
            StripeCustomerId = customer.Id
        };

        _db.CustomerMaps.Add(map);
        await _db.SaveChangesAsync();

        return Ok(new { customer.Id });
    }

    [HttpGet("customer/{userId:int}")]
    public async Task<IActionResult> GetCustomer(int userId)
    {
        var existingMap = await _db.CustomerMaps.FirstOrDefaultAsync(x => x.UserId == userId);
        if (existingMap == null)
        {
            return NotFound(new
            {
                message = "No se encontró un customer asociado a ese usuario."
            });
        }

        return Ok(new
        {
            userId = existingMap.UserId,
            stripeCustomerId = existingMap.StripeCustomerId
        });
    }

    [HttpPost("create-subscription")]
    public async Task<IActionResult> CreateSubscription([FromBody] CreateSubscriptionDto dto)
    {
        if (dto.UserId <= 0 || string.IsNullOrWhiteSpace(dto.StripeCustomerId) || string.IsNullOrWhiteSpace(dto.PriceId))
            return BadRequest("userId, stripeCustomerId y priceId son obligatorios.");

        var customerMap = await _db.CustomerMaps.FirstOrDefaultAsync(x => x.UserId == dto.UserId && x.StripeCustomerId == dto.StripeCustomerId);
        if (customerMap == null)
            return NotFound("No se encontró un customer asociado a ese usuario.");

        var existingActive = await _db.Subscriptions.AnyAsync(x => x.StripeCustomerId == dto.StripeCustomerId && (x.Status == "active" || x.Status == "incomplete" || x.Status == "past_due"));
        if (existingActive)
            return Conflict("El customer ya tiene una suscripción activa o pendiente.");

        try
        {
            var subscription = await _stripe.CreateSubscriptionAsync(dto.StripeCustomerId, dto.PriceId, dto.PaymentMethodId);
            var periodStart = GetStripeDate(subscription, "CurrentPeriodStart", "TrialStart");
            var periodEnd = GetStripeDate(subscription, "CurrentPeriodEnd", "TrialEnd");
            var canceledAt = GetStripeDate(subscription, "CanceledAt");

            var record = new SubscriptionRecord
            {
                UserId = dto.UserId,
                StripeCustomerId = dto.StripeCustomerId,
                StripeSubscriptionId = subscription.Id,
                StripePriceId = dto.PriceId,
                Status = subscription.Status,
                CancelAtPeriodEnd = subscription.CancelAtPeriodEnd,
                CurrentPeriodStart = periodStart,
                CurrentPeriodEnd = periodEnd,
                CanceledAt = canceledAt ?? subscription.CanceledAt
            };

            _db.Subscriptions.Add(record);
            await _db.SaveChangesAsync();

            return Ok(new
            {
                subscriptionId = subscription.Id,
                status = subscription.Status,
                currentPeriodStart = periodStart,
                currentPeriodEnd = periodEnd
            });
        }
        catch (Stripe.StripeException ex)
        {
            return BadRequest(new
            {
                message = ex.StripeError?.Message ?? ex.Message,
                type = ex.StripeError?.Type,
                code = ex.StripeError?.Code
            });
        }
    }

    [HttpPost("cancel-subscription")]
    public async Task<IActionResult> CancelSubscription([FromBody] CancelSubscriptionDto dto)
    {
        var sub = await _db.Subscriptions.FirstOrDefaultAsync(x => x.StripeSubscriptionId == dto.SubscriptionId);
        if (sub == null)
            return NotFound("Suscripción no encontrada.");

        try
        {
            var updated = await _stripe.CancelSubscriptionAsync(dto.SubscriptionId, dto.AtPeriodEnd);
            sub.Status = updated.Status;
            sub.CancelAtPeriodEnd = updated.CancelAtPeriodEnd;
            sub.CanceledAt = updated.CanceledAt;
            await _db.SaveChangesAsync();

            return Ok(new { subscriptionId = updated.Id, status = updated.Status, cancelAtPeriodEnd = updated.CancelAtPeriodEnd });
        }
        catch (Stripe.StripeException ex)
        {
            return StripeError(ex);
        }
    }

    [HttpGet("subscriptions/{subscriptionId}")]
    public async Task<IActionResult> GetSubscriptionStatus(string subscriptionId)
    {
        var sub = await _db.Subscriptions.FirstOrDefaultAsync(x => x.StripeSubscriptionId == subscriptionId);
        if (sub == null)
            return NotFound();

        try
        {
            var live = await _stripe.GetSubscriptionAsync(subscriptionId);
            var livePeriodStart = GetStripeDate(live, "CurrentPeriodStart", "TrialStart");
            var livePeriodEnd = GetStripeDate(live, "CurrentPeriodEnd", "TrialEnd");
            var liveCanceledAt = GetStripeDate(live, "CanceledAt");

            sub.Status = live.Status;
            sub.CancelAtPeriodEnd = live.CancelAtPeriodEnd;
            sub.CurrentPeriodStart = livePeriodStart;
            sub.CurrentPeriodEnd = livePeriodEnd;
            sub.CanceledAt = liveCanceledAt ?? live.CanceledAt;
            sub.StripePriceId = live.Items.Data.FirstOrDefault()?.Price?.Id ?? sub.StripePriceId;
            await _db.SaveChangesAsync();
        }
        catch (Stripe.StripeException ex)
        {
            return StripeError(ex);
        }

        return Ok(new
        {
            subscriptionId = sub.StripeSubscriptionId,
            customerId = sub.StripeCustomerId,
            priceId = sub.StripePriceId,
            status = sub.Status,
            cancelAtPeriodEnd = sub.CancelAtPeriodEnd,
            currentPeriodStart = sub.CurrentPeriodStart,
            currentPeriodEnd = sub.CurrentPeriodEnd,
            canceledAt = sub.CanceledAt
        });
    }

    [HttpGet("customers/{customerId}/payments")]
    public async Task<IActionResult> GetPaymentHistory(string customerId, [FromQuery] int limit = 20)
    {
        IReadOnlyList<Stripe.Invoice> invoices;
        try
        {
            invoices = await _stripe.GetInvoicesByCustomerAsync(customerId, limit);
        }
        catch (Stripe.StripeException ex)
        {
            return StripeError(ex);
        }

        var result = invoices.Select(invoice => new
        {
            invoiceId = invoice.Id,
            status = invoice.Status,
            amountPaid = invoice.AmountPaid,
            currency = invoice.Currency,
            paidAtUtc = invoice.StatusTransitions?.PaidAt,
            hostedInvoiceUrl = invoice.HostedInvoiceUrl
        });

        return Ok(result);
    }

    [HttpGet("customers/{customerId}/saved-card")]
    public async Task<IActionResult> GetSavedCard(string customerId)
    {
        try
        {
            var savedCard = await _stripe.GetSavedCardAsync(customerId);
            if (savedCard == null)
            {
                return NotFound(new
                {
                    message = "No hay una tarjeta guardada para este cliente."
                });
            }

            return Ok(savedCard);
        }
        catch (Stripe.StripeException ex)
        {
            return StripeError(ex);
        }
    }

    [HttpPut("subscription/plan")]
    public async Task<IActionResult> UpdateSubscriptionPlan([FromBody] UpdateSubscriptionPlanDto dto)
    {
        var sub = await _db.Subscriptions.FirstOrDefaultAsync(x => x.StripeSubscriptionId == dto.SubscriptionId);
        if (sub == null)
            return NotFound("Suscripción no encontrada.");

        try
        {
            var updated = await _stripe.UpdateSubscriptionPriceAsync(dto.SubscriptionId, dto.NewPriceId, dto.Prorate);
            sub.Status = updated.Status;
            sub.StripePriceId = dto.NewPriceId;
            await _db.SaveChangesAsync();

            return Ok(new { subscriptionId = updated.Id, status = updated.Status, priceId = dto.NewPriceId });
        }
        catch (Stripe.StripeException ex)
        {
            return StripeError(ex);
        }
    }

    [HttpPost("invoices/retry-payment")]
    public async Task<IActionResult> RetryPayment([FromBody] RetryPaymentDto dto)
    {
        try
        {
            var invoice = await _stripe.RetryInvoicePaymentAsync(dto.InvoiceId);
            return Ok(new
            {
                invoiceId = invoice.Id,
                status = invoice.Status,
                amountPaid = invoice.AmountPaid,
                currency = invoice.Currency
            });
        }
        catch (Stripe.StripeException ex)
        {
            return StripeError(ex);
        }
    }

    private IActionResult StripeError(Stripe.StripeException ex)
    {
        _logger.LogWarning(ex, "Stripe error {Type} {Code}", ex.StripeError?.Type, ex.StripeError?.Code);
        return BadRequest(new
        {
            message = ex.StripeError?.Message ?? ex.Message,
            type = ex.StripeError?.Type,
            code = ex.StripeError?.Code
        });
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