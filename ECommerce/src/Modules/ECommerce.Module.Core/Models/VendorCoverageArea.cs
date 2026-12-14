using System;
using System.ComponentModel.DataAnnotations;
using ECommerce.Infrastructure.Models;

namespace ECommerce.Module.Core.Models
{
    public class VendorCoverageArea : EntityBase
    {
        public VendorCoverageArea()
        {
            CreatedOn = DateTimeOffset.UtcNow;
            LatestUpdatedOn = DateTimeOffset.UtcNow;
        }

        public long VendorId { get; set; }

        public Vendor Vendor { get; set; }

        public decimal OriginLatitude { get; set; }

        public decimal OriginLongitude { get; set; }

        [Required]
        [StringLength(500)]
        public string OriginAddress { get; set; }

        public decimal ProductDeliveryRadiusKm { get; set; }

        public decimal ServiceCoverageRadiusKm { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTimeOffset CreatedOn { get; set; }

        public DateTimeOffset LatestUpdatedOn { get; set; }
    }
}
