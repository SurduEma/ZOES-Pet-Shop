using Microsoft.AspNetCore.Mvc;
using Stripe.Checkout;
using ZoesPetShop.Services;

namespace ZoesPetShop.Controllers
{
    [ApiController]
    [Route("webhooks")]
    public class WebhooksController : ControllerBase
    {
        private readonly OrderService _orderService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<WebhooksController> _logger;

        public WebhooksController(
            OrderService orderService,
            IConfiguration configuration,
            ILogger<WebhooksController> logger)
        {
            _orderService = orderService;
            _configuration = configuration;
            _logger = logger;
        }

        [HttpPost("stripe")]
        public async Task<IActionResult> StripeWebhook()
        {
            var json = await new StreamReader(HttpContext.Request.Body).ReadToEndAsync();
            var signatureHeader = Request.Headers["Stripe-Signature"];
            var webhookSecret = _configuration["Stripe:WebhookSecret"];

            if (string.IsNullOrWhiteSpace(webhookSecret))
            {
                _logger.LogError("Stripe:WebhookSecret is not configured.");
                return StatusCode(500, "Webhook secret is not configured.");
            }

            Stripe.Event stripeEvent;
            try
            {
                stripeEvent = Stripe.EventUtility.ConstructEvent(
                    json,
                    signatureHeader,
                    webhookSecret,
                    throwOnApiVersionMismatch: false);
            }
            catch (Stripe.StripeException ex)
            {
                _logger.LogWarning(ex, "Invalid Stripe webhook signature.");
                return BadRequest("Invalid signature.");
            }

            switch (stripeEvent.Type)
            {
                case "checkout.session.completed":
                case "checkout.session.async_payment_succeeded":
                    {
                        var session = stripeEvent.Data.Object as Session;
                        if (session != null &&
                            session.PaymentStatus == "paid" &&
                            TryGetOrderId(session.Metadata, out int orderId))
                        {
                            var (success, error) = await _orderService.ConfirmPaymentAsync(
                                orderId, session.PaymentIntentId);

                            if (!success)
                            {
                                _logger.LogWarning("Order {OrderId} payment confirmation failed: {Error}", orderId, error);
                            }
                        }
                        break;
                    }

                case "checkout.session.async_payment_failed":
                case "checkout.session.expired":
                    {
                        var session = stripeEvent.Data.Object as Session;
                        if (session != null && TryGetOrderId(session.Metadata, out int orderId))
                        {
                            await _orderService.MarkPaymentFailedAsync(orderId);
                        }
                        break;
                    }

                case "payment_intent.payment_failed":
                    {
                        var paymentIntent = stripeEvent.Data.Object as Stripe.PaymentIntent;
                        if (paymentIntent != null && TryGetOrderId(paymentIntent.Metadata, out int orderId))
                        {
                            await _orderService.MarkPaymentFailedAsync(orderId);
                        }
                        break;
                    }
            }

            return Ok();
        }

        private static bool TryGetOrderId(IDictionary<string, string>? metadata, out int orderId)
        {
            orderId = 0;
            return metadata != null
                && metadata.TryGetValue("orderId", out var raw)
                && int.TryParse(raw, out orderId);
        }
    }
}