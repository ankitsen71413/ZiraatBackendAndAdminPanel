using System;
using System.ComponentModel.DataAnnotations;
using ECommerce.Infrastructure.Models;

namespace ECommerce.Module.Core.Models
{
    public class VendorOnboardingPayment : EntityBase
    {
        public long VendorId { get; set; }

        public Vendor Vendor { get; set; }

        [Required]
        [StringLength(100)]
        public string RazorpayOrderId { get; set; }

        [StringLength(100)]
        public string RazorpayPaymentId { get; set; }

        [StringLength(256)]
        public string RazorpaySignature { get; set; }

        public long AmountPaise { get; set; }

        public decimal AmountInr { get; set; }

        [Required]
        [StringLength(10)]
        public string Currency { get; set; } = "INR";

        [Required]
        [StringLength(32)]
        public string PaymentStatus { get; set; } = "Created";

        [Required]
        [StringLength(32)]
        public string VerificationStatus { get; set; } = "Pending";

        [StringLength(100)]
        public string WebhookEventId { get; set; }

        public string WebhookPayload { get; set; }

        [StringLength(500)]
        public string FailureReason { get; set; }

        public DateTimeOffset CreatedAt { get; set; }

        public DateTimeOffset? PaidAt { get; set; }
    }
}
