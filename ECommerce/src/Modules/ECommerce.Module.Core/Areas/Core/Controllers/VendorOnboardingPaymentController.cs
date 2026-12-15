using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ECommerce.Infrastructure.Data;
using ECommerce.Module.Core.Data;
using ECommerce.Module.Core.Extensions;
using ECommerce.Module.Core.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ECommerce.Module.Core.Areas.Core.Controllers
{
    [Area("Core")]
    [ApiController]
    [Route("api/vendors/onboarding-payment")]
    public class VendorOnboardingPaymentController : ControllerBase
    {
        public const long OnboardingFeePaise = 499900;
        public const decimal OnboardingFeeInr = 4999.00m;
        public const string OnboardingCurrency = "INR";

        private static volatile bool _tableEnsured;
        private static readonly SemaphoreSlim _tableInitLock = new(1, 1);

        private readonly IRepository<VendorOnboardingPayment> _paymentRepository;
        private readonly IRepository<Vendor> _vendorRepository;
        private readonly IRepository<BusinessInformation> _businessInfoRepository;
        private readonly IWorkContext _workContext;
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly SimplDbContext _dbContext;
        private readonly ILogger<VendorOnboardingPaymentController> _logger;

        public VendorOnboardingPaymentController(
            IRepository<VendorOnboardingPayment> paymentRepository,
            IRepository<Vendor> vendorRepository,
            IRepository<BusinessInformation> businessInfoRepository,
            IWorkContext workContext,
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            SimplDbContext dbContext,
            ILogger<VendorOnboardingPaymentController> logger)
        {
            _paymentRepository = paymentRepository;
            _vendorRepository = vendorRepository;
            _businessInfoRepository = businessInfoRepository;
            _workContext = workContext;
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _dbContext = dbContext;
            _logger = logger;
        }

        private async Task EnsureTableExistsAsync()
        {
            if (_tableEnsured) return;

            await _tableInitLock.WaitAsync();
            try
            {
                if (_tableEnsured) return;

                await _dbContext.Database.ExecuteSqlRawAsync(@"
IF OBJECT_ID(N'[Core_VendorOnboardingPayment]', N'U') IS NULL
BEGIN
    CREATE TABLE [Core_VendorOnboardingPayment](
        [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [VendorId] bigint NOT NULL,
        [RazorpayOrderId] nvarchar(100) NOT NULL,
        [RazorpayPaymentId] nvarchar(100) NULL,
        [RazorpaySignature] nvarchar(256) NULL,
        [AmountPaise] bigint NOT NULL,
        [AmountInr] decimal(18,2) NOT NULL,
        [Currency] nvarchar(10) NOT NULL,
        [PaymentStatus] nvarchar(32) NOT NULL,
        [VerificationStatus] nvarchar(32) NOT NULL,
        [WebhookEventId] nvarchar(100) NULL,
        [WebhookPayload] nvarchar(max) NULL,
        [FailureReason] nvarchar(500) NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [PaidAt] datetimeoffset NULL,
        CONSTRAINT [FK_Core_VendorOnboardingPayment_Core_Vendor_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [Core_Vendor]([Id]) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX [IX_Core_VendorOnboardingPayment_RazorpayOrderId] ON [Core_VendorOnboardingPayment]([RazorpayOrderId]);
    CREATE INDEX [IX_Core_VendorOnboardingPayment_VendorId] ON [Core_VendorOnboardingPayment]([VendorId]);
END
IF COL_LENGTH(N'[Core_Vendor]', N'HasPaidOnboardingFee') IS NULL
BEGIN
    ALTER TABLE [Core_Vendor] ADD [HasPaidOnboardingFee] bit NOT NULL CONSTRAINT [DF_Core_Vendor_HasPaidOnboardingFee] DEFAULT (0);
END");

                _tableEnsured = true;
            }
            finally
            {
                _tableInitLock.Release();
            }
        }

        [HttpGet("status")]
        [Authorize]
        public async Task<IActionResult> GetStatus()
        {
            await EnsureTableExistsAsync();
            var (vendor, authError) = await ResolveAuthenticatedVendorAsync();
            if (authError != null) return authError;

            var latestVerified = await _paymentRepository.Query()
                .AsNoTracking()
                .Where(x => x.VendorId == vendor.Id && x.VerificationStatus == "Verified")
                .OrderByDescending(x => x.PaidAt ?? x.CreatedAt)
                .FirstOrDefaultAsync();

            var latestAny = latestVerified ?? await _paymentRepository.Query()
                .AsNoTracking()
                .Where(x => x.VendorId == vendor.Id)
                .OrderByDescending(x => x.CreatedAt)
                .FirstOrDefaultAsync();

            var isPaid = vendor.HasPaidOnboardingFee || latestVerified != null;

            return Ok(new
            {
                vendorId = vendor.Id,
                vendorStatus = vendor.Status,
                isActive = vendor.IsActive,
                hasPaidOnboardingFee = isPaid,
                amountInr = OnboardingFeeInr,
                amountPaise = OnboardingFeePaise,
                currency = OnboardingCurrency,
                isPaid,
                payment = latestAny == null ? null : MapPayment(latestAny)
            });
        }

        [HttpPost("create-order")]
        [Authorize]
        public async Task<IActionResult> CreateOrder()
        {
            await EnsureTableExistsAsync();
            var (vendor, currentUser, authError) = await ResolveAuthenticatedVendorWithUserAsync();
            if (authError != null) return authError;

            if (string.Equals(vendor.Status, "Active", StringComparison.OrdinalIgnoreCase) && vendor.IsActive)
            {
                return BadRequest(new { error = "Your vendor account is already active." });
            }

            var alreadyPaid = vendor.HasPaidOnboardingFee || await _paymentRepository.Query()
                .AsNoTracking()
                .AnyAsync(x => x.VendorId == vendor.Id && x.VerificationStatus == "Verified" && x.PaymentStatus == "Paid");
            if (alreadyPaid)
            {
                return BadRequest(new { error = "Onboarding fee has already been paid for this vendor." });
            }

            if (!string.Equals(vendor.Status, "Unpaid", StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    error = "Your profile must be approved by an administrator before paying the onboarding fee.",
                    vendorStatus = vendor.Status
                });
            }

            var (keyId, keySecret, _) = GetRazorpayCredentials();
            if (string.IsNullOrWhiteSpace(keyId) || string.IsNullOrWhiteSpace(keySecret))
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    error = "Razorpay test credentials are not configured on the server."
                });
            }

            var orderPayload = new
            {
                amount = OnboardingFeePaise,
                currency = OnboardingCurrency,
                receipt = $"onb_{vendor.Id}_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}",
                payment_capture = 1,
                notes = new
                {
                    vendorId = vendor.Id.ToString(),
                    purpose = "vendor_onboarding_fee"
                }
            };

            var response = await SendRazorpayRequestAsync(keyId, keySecret, HttpMethod.Post, "orders", orderPayload);
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Razorpay order creation failed for vendor {VendorId}: {Status} {Body}", vendor.Id, response.StatusCode, body);
                return BadRequest(new { error = "Failed to initiate Razorpay payment order.", details = body });
            }

            var razorpayOrder = JObject.Parse(body);
            var razorpayOrderId = razorpayOrder.Value<string>("id");
            var amount = razorpayOrder.Value<long?>("amount") ?? 0;
            var currency = razorpayOrder.Value<string>("currency");

            if (string.IsNullOrWhiteSpace(razorpayOrderId) || amount != OnboardingFeePaise || !string.Equals(currency, OnboardingCurrency, StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { error = "Razorpay returned an unexpected order configuration." });
            }

            var record = new VendorOnboardingPayment
            {
                VendorId = vendor.Id,
                RazorpayOrderId = razorpayOrderId,
                AmountPaise = OnboardingFeePaise,
                AmountInr = OnboardingFeeInr,
                Currency = OnboardingCurrency,
                PaymentStatus = "Created",
                VerificationStatus = "Pending",
                CreatedAt = DateTimeOffset.UtcNow
            };

            _paymentRepository.Add(record);
            await _paymentRepository.SaveChangesAsync();

            return Ok(new
            {
                keyId,
                orderId = razorpayOrderId,
                amount = OnboardingFeePaise,
                amountInr = OnboardingFeeInr,
                currency = OnboardingCurrency,
                vendorName = vendor.Name ?? currentUser.FullName,
                vendorEmail = vendor.Email ?? currentUser.Email,
                vendorPhone = currentUser.PhoneNumber
            });
        }

        [HttpPost("verify")]
        [Authorize]
        public async Task<IActionResult> VerifyPayment([FromBody] VerifyOnboardingPaymentRequest model)
        {
            await EnsureTableExistsAsync();
            if (model == null ||
                string.IsNullOrWhiteSpace(model.RazorpayOrderId) ||
                string.IsNullOrWhiteSpace(model.RazorpayPaymentId) ||
                string.IsNullOrWhiteSpace(model.RazorpaySignature))
            {
                return BadRequest(new { error = "RazorpayOrderId, RazorpayPaymentId, and RazorpaySignature are required." });
            }

            var (vendor, authError) = await ResolveAuthenticatedVendorAsync();
            if (authError != null) return authError;

            var (keyId, keySecret, _) = GetRazorpayCredentials();
            if (string.IsNullOrWhiteSpace(keyId) || string.IsNullOrWhiteSpace(keySecret))
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Razorpay credentials are not configured." });
            }

            var paymentRecord = await _paymentRepository.Query()
                .FirstOrDefaultAsync(x => x.RazorpayOrderId == model.RazorpayOrderId.Trim() && x.VendorId == vendor.Id);

            if (paymentRecord == null)
            {
                return NotFound(new { error = "Onboarding payment order not found for this vendor." });
            }

            if (string.Equals(paymentRecord.VerificationStatus, "Verified", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(paymentRecord.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.Equals(vendor.Status, "Active", StringComparison.OrdinalIgnoreCase) || !vendor.IsActive || !vendor.HasPaidOnboardingFee)
                {
                    vendor.Status = "Active";
                    vendor.IsActive = true;
                    vendor.HasPaidOnboardingFee = true;
                    vendor.LatestUpdatedOn = DateTimeOffset.Now;
                    await _vendorRepository.SaveChangesAsync();
                }

                return Ok(new
                {
                    success = true,
                    vendorStatus = vendor.Status,
                    isActive = vendor.IsActive,
                    payment = MapPayment(paymentRecord)
                });
            }

            var duplicatePayment = await _paymentRepository.Query()
                .AsNoTracking()
                .AnyAsync(x => x.RazorpayPaymentId == model.RazorpayPaymentId.Trim() &&
                               x.VerificationStatus == "Verified" &&
                               x.Id != paymentRecord.Id);
            if (duplicatePayment)
            {
                return BadRequest(new { error = "This Razorpay payment has already been used." });
            }

            if (!VerifyCheckoutSignature(model.RazorpayOrderId.Trim(), model.RazorpayPaymentId.Trim(), model.RazorpaySignature.Trim(), keySecret))
            {
                paymentRecord.PaymentStatus = "Failed";
                paymentRecord.VerificationStatus = "Failed";
                paymentRecord.FailureReason = "Invalid Razorpay payment signature.";
                await _paymentRepository.SaveChangesAsync();
                return BadRequest(new { error = "Invalid Razorpay payment signature." });
            }

            var gatewayCheck = await FetchAndValidatePaymentFromRazorpayAsync(
                keyId,
                keySecret,
                model.RazorpayOrderId.Trim(),
                model.RazorpayPaymentId.Trim());

            if (!gatewayCheck.Success)
            {
                paymentRecord.RazorpayPaymentId = model.RazorpayPaymentId.Trim();
                paymentRecord.PaymentStatus = "Failed";
                paymentRecord.VerificationStatus = "Failed";
                paymentRecord.FailureReason = gatewayCheck.Error;
                await _paymentRepository.SaveChangesAsync();
                return BadRequest(new { error = gatewayCheck.Error });
            }

            paymentRecord.RazorpayPaymentId = model.RazorpayPaymentId.Trim();
            paymentRecord.RazorpaySignature = model.RazorpaySignature.Trim();
            paymentRecord.PaymentStatus = "Paid";
            paymentRecord.VerificationStatus = "Verified";
            paymentRecord.FailureReason = null;
            paymentRecord.PaidAt = DateTimeOffset.UtcNow;

            vendor.Status = "Active";
            vendor.IsActive = true;
            vendor.HasPaidOnboardingFee = true;
            vendor.RejectionReason = null;
            vendor.LatestUpdatedOn = DateTimeOffset.Now;

            await _paymentRepository.SaveChangesAsync();
            await _vendorRepository.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                message = "Onboarding payment verified and vendor account activated.",
                vendorStatus = vendor.Status,
                isActive = vendor.IsActive,
                payment = MapPayment(paymentRecord)
            });
        }

        [HttpPost("mark-failed")]
        [Authorize]
        public async Task<IActionResult> MarkFailed([FromBody] MarkOnboardingPaymentFailedRequest model)
        {
            await EnsureTableExistsAsync();
            if (model == null || string.IsNullOrWhiteSpace(model.RazorpayOrderId))
            {
                return BadRequest(new { error = "RazorpayOrderId is required." });
            }

            var (vendor, authError) = await ResolveAuthenticatedVendorAsync();
            if (authError != null) return authError;

            var paymentRecord = await _paymentRepository.Query()
                .FirstOrDefaultAsync(x => x.RazorpayOrderId == model.RazorpayOrderId.Trim() && x.VendorId == vendor.Id);

            if (paymentRecord == null)
            {
                return NotFound(new { error = "Onboarding payment order not found." });
            }

            if (string.Equals(paymentRecord.VerificationStatus, "Verified", StringComparison.OrdinalIgnoreCase))
            {
                return Ok(new { success = true, vendorStatus = vendor.Status });
            }

            paymentRecord.PaymentStatus = "Failed";
            paymentRecord.VerificationStatus = "Failed";
            paymentRecord.FailureReason = string.IsNullOrWhiteSpace(model.Reason)
                ? "Payment cancelled or failed during checkout."
                : model.Reason.Trim();
            await _paymentRepository.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                vendorStatus = vendor.Status,
                payment = MapPayment(paymentRecord)
            });
        }

        [HttpPost("webhook")]
        [AllowAnonymous]
        public async Task<IActionResult> Webhook()
        {
            await EnsureTableExistsAsync();
            Request.EnableBuffering();

            string rawBody;
            using (var reader = new StreamReader(Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true))
            {
                rawBody = await reader.ReadToEndAsync();
            }

            var signature = Request.Headers["X-Razorpay-Signature"].FirstOrDefault();
            var eventId = Request.Headers["X-Razorpay-Event-Id"].FirstOrDefault();
            var (_, _, webhookSecret) = GetRazorpayCredentials();

            if (string.IsNullOrWhiteSpace(webhookSecret))
            {
                _logger.LogWarning("Razorpay webhook received but RAZORPAY_WEBHOOK_SECRET is not configured.");
                return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Webhook secret is not configured." });
            }

            if (string.IsNullOrWhiteSpace(signature) || !VerifyWebhookSignature(rawBody, signature, webhookSecret))
            {
                _logger.LogWarning("Invalid Razorpay webhook signature.");
                return Unauthorized(new { error = "Invalid webhook signature." });
            }

            if (!string.IsNullOrWhiteSpace(eventId))
            {
                var alreadyHandledEvent = await _paymentRepository.Query()
                    .AsNoTracking()
                    .AnyAsync(x => x.WebhookEventId == eventId);
                if (alreadyHandledEvent)
                {
                    return Ok(new { status = "duplicate_ignored" });
                }
            }

            JObject payload;
            try
            {
                payload = JObject.Parse(rawBody);
            }
            catch
            {
                return BadRequest(new { error = "Invalid JSON payload." });
            }

            var eventType = payload.Value<string>("event");
            if (eventType != "payment.captured" && eventType != "order.paid")
            {
                return Ok(new { status = "ignored", eventType });
            }

            var paymentEntity = payload["payload"]?["payment"]?["entity"];
            var orderEntity = payload["payload"]?["order"]?["entity"];

            var razorpayOrderId = paymentEntity?.Value<string>("order_id") ?? orderEntity?.Value<string>("id");
            var razorpayPaymentId = paymentEntity?.Value<string>("id");
            var amount = paymentEntity?.Value<long?>("amount") ?? orderEntity?.Value<long?>("amount") ?? 0;
            var currency = paymentEntity?.Value<string>("currency") ?? orderEntity?.Value<string>("currency");
            var status = paymentEntity?.Value<string>("status");

            if (string.IsNullOrWhiteSpace(razorpayOrderId))
            {
                return Ok(new { status = "ignored_no_order_id" });
            }

            var paymentRecord = await _paymentRepository.Query()
                .FirstOrDefaultAsync(x => x.RazorpayOrderId == razorpayOrderId);

            if (paymentRecord == null)
            {
                return Ok(new { status = "ignored_unknown_order" });
            }

            if (string.Equals(paymentRecord.VerificationStatus, "Verified", StringComparison.OrdinalIgnoreCase))
            {
                return Ok(new { status = "already_verified" });
            }

            if (amount != OnboardingFeePaise || !string.Equals(currency, OnboardingCurrency, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Webhook amount/currency mismatch for order {OrderId}: {Amount} {Currency}", razorpayOrderId, amount, currency);
                return BadRequest(new { error = "Payment amount or currency mismatch." });
            }

            if (eventType == "payment.captured" && !string.Equals(status, "captured", StringComparison.OrdinalIgnoreCase))
            {
                return Ok(new { status = "ignored_not_captured" });
            }

            if (!string.IsNullOrWhiteSpace(razorpayPaymentId))
            {
                var duplicatePayment = await _paymentRepository.Query()
                    .AsNoTracking()
                    .AnyAsync(x => x.RazorpayPaymentId == razorpayPaymentId &&
                                   x.VerificationStatus == "Verified" &&
                                   x.Id != paymentRecord.Id);
                if (duplicatePayment)
                {
                    return Ok(new { status = "duplicate_payment_ignored" });
                }
            }

            var vendor = await _vendorRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == paymentRecord.VendorId && !x.IsDeleted);
            if (vendor == null)
            {
                return Ok(new { status = "ignored_vendor_missing" });
            }

            paymentRecord.RazorpayPaymentId = razorpayPaymentId ?? paymentRecord.RazorpayPaymentId;
            paymentRecord.PaymentStatus = "Paid";
            paymentRecord.VerificationStatus = "Verified";
            paymentRecord.WebhookEventId = eventId;
            paymentRecord.WebhookPayload = rawBody;
            paymentRecord.FailureReason = null;
            paymentRecord.PaidAt ??= DateTimeOffset.UtcNow;

            vendor.Status = "Active";
            vendor.IsActive = true;
            vendor.HasPaidOnboardingFee = true;
            vendor.RejectionReason = null;
            vendor.LatestUpdatedOn = DateTimeOffset.Now;

            await _paymentRepository.SaveChangesAsync();
            await _vendorRepository.SaveChangesAsync();

            return Ok(new { status = "verified" });
        }

        private async Task<(Vendor vendor, IActionResult error)> ResolveAuthenticatedVendorAsync()
        {
            var (vendor, _, error) = await ResolveAuthenticatedVendorWithUserAsync();
            return (vendor, error);
        }

        private async Task<(Vendor vendor, User user, IActionResult error)> ResolveAuthenticatedVendorWithUserAsync()
        {
            var currentUser = await _workContext.GetCurrentUser();
            if (currentUser == null)
            {
                return (null, null, Unauthorized(new { error = "Authentication required." }));
            }

            long? vendorId = currentUser.VendorId;
            if (!vendorId.HasValue)
            {
                vendorId = await _businessInfoRepository.Query()
                    .AsNoTracking()
                    .Where(b => b.UserId == currentUser.Id && b.VendorId > 0)
                    .Select(b => (long?)b.VendorId)
                    .FirstOrDefaultAsync();
            }

            if (!vendorId.HasValue)
            {
                return (null, currentUser, StatusCode(StatusCodes.Status403Forbidden, new
                {
                    error = "Authenticated user is not associated with a vendor account."
                }));
            }

            var vendor = await _vendorRepository.Query()
                .FirstOrDefaultAsync(v => v.Id == vendorId.Value && !v.IsDeleted);

            if (vendor == null)
            {
                return (null, currentUser, NotFound(new { error = "Vendor account not found." }));
            }

            return (vendor, currentUser, null);
        }

        private (string keyId, string keySecret, string webhookSecret) GetRazorpayCredentials()
        {
            var keyId = FirstNonEmpty(
                Environment.GetEnvironmentVariable("RAZORPAY_KEY_ID"),
                _configuration["RAZORPAY_KEY_ID"],
                _configuration["Payments:Razorpay:KeyId"]);

            var keySecret = FirstNonEmpty(
                Environment.GetEnvironmentVariable("RAZORPAY_KEY_SECRET"),
                _configuration["RAZORPAY_KEY_SECRET"],
                _configuration["Payments:Razorpay:KeySecret"]);

            var webhookSecret = FirstNonEmpty(
                Environment.GetEnvironmentVariable("RAZORPAY_WEBHOOK_SECRET"),
                _configuration["RAZORPAY_WEBHOOK_SECRET"],
                _configuration["Payments:Razorpay:WebhookSecret"]);

            return (keyId, keySecret, webhookSecret);
        }

        private async Task<HttpResponseMessage> SendRazorpayRequestAsync(
            string keyId,
            string keySecret,
            HttpMethod method,
            string path,
            object body = null)
        {
            var client = _httpClientFactory.CreateClient();
            var request = new HttpRequestMessage(method, $"https://api.razorpay.com/v1/{path.TrimStart('/')}");
            var auth = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{keyId}:{keySecret}"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", auth);

            if (body != null)
            {
                request.Content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
            }

            return await client.SendAsync(request);
        }

        private async Task<(bool Success, string Error)> FetchAndValidatePaymentFromRazorpayAsync(
            string keyId,
            string keySecret,
            string expectedOrderId,
            string paymentId)
        {
            var response = await SendRazorpayRequestAsync(keyId, keySecret, HttpMethod.Get, $"payments/{Uri.EscapeDataString(paymentId)}");
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Razorpay payment fetch failed for {PaymentId}: {Status} {Body}", paymentId, response.StatusCode, body);
                return (false, "Unable to verify payment with Razorpay.");
            }

            var json = JObject.Parse(body);
            var orderId = json.Value<string>("order_id");
            var amount = json.Value<long?>("amount") ?? 0;
            var currency = json.Value<string>("currency");
            var status = json.Value<string>("status");

            if (!string.Equals(orderId, expectedOrderId, StringComparison.Ordinal))
            {
                return (false, "Razorpay payment does not match this order.");
            }

            if (amount != OnboardingFeePaise)
            {
                return (false, $"Payment amount mismatch. Expected {OnboardingFeePaise} paise.");
            }

            if (!string.Equals(currency, OnboardingCurrency, StringComparison.OrdinalIgnoreCase))
            {
                return (false, "Payment currency must be INR.");
            }

            if (string.Equals(status, "authorized", StringComparison.OrdinalIgnoreCase))
            {
                var captureResponse = await SendRazorpayRequestAsync(
                    keyId,
                    keySecret,
                    HttpMethod.Post,
                    $"payments/{Uri.EscapeDataString(paymentId)}/capture",
                    new { amount = OnboardingFeePaise, currency = OnboardingCurrency });
                if (!captureResponse.IsSuccessStatusCode)
                {
                    return (false, "Payment was authorized but capture failed.");
                }
                var captureJson = JObject.Parse(await captureResponse.Content.ReadAsStringAsync());
                status = captureJson.Value<string>("status");
            }

            if (!string.Equals(status, "captured", StringComparison.OrdinalIgnoreCase))
            {
                return (false, $"Payment is not captured (status: {status ?? "unknown"}).");
            }

            return (true, null);
        }

        private static bool VerifyCheckoutSignature(string orderId, string paymentId, string signature, string secret)
        {
            var payload = $"{orderId}|{paymentId}";
            return VerifyHmacSha256(payload, signature, secret);
        }

        private static bool VerifyWebhookSignature(string rawBody, string signature, string secret)
        {
            return VerifyHmacSha256(rawBody ?? string.Empty, signature, secret);
        }

        private static bool VerifyHmacSha256(string payload, string expectedHexSignature, string secret)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
            var computedHex = BitConverter.ToString(hash).Replace("-", string.Empty).ToLowerInvariant();
            var expectedBytes = Encoding.UTF8.GetBytes(expectedHexSignature.Trim().ToLowerInvariant());
            var computedBytes = Encoding.UTF8.GetBytes(computedHex);
            return CryptographicOperations.FixedTimeEquals(expectedBytes, computedBytes);
        }

        private static string FirstNonEmpty(params string[] values)
        {
            foreach (var v in values)
            {
                if (!string.IsNullOrWhiteSpace(v))
                {
                    return v.Trim();
                }
            }
            return null;
        }

        private static object MapPayment(VendorOnboardingPayment p) => new
        {
            id = p.Id,
            vendorId = p.VendorId,
            razorpayOrderId = p.RazorpayOrderId,
            razorpayPaymentId = p.RazorpayPaymentId,
            amountPaise = p.AmountPaise,
            amountInr = p.AmountInr,
            currency = p.Currency,
            paymentStatus = p.PaymentStatus,
            verificationStatus = p.VerificationStatus,
            failureReason = p.FailureReason,
            createdAt = p.CreatedAt,
            paidAt = p.PaidAt
        };
    }

    public class VerifyOnboardingPaymentRequest
    {
        public string RazorpayOrderId { get; set; }
        public string RazorpayPaymentId { get; set; }
        public string RazorpaySignature { get; set; }
    }

    public class MarkOnboardingPaymentFailedRequest
    {
        public string RazorpayOrderId { get; set; }
        public string Reason { get; set; }
    }
}
