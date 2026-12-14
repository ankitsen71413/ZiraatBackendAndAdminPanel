using System.ComponentModel.DataAnnotations;

namespace ECommerce.Module.Core.Areas.Core.ViewModels
{
    public class VendorCoverageAreaRequestVm
    {
        [Required]
        [Range(-90.0, 90.0, ErrorMessage = "Latitude must be between -90 and 90.")]
        public decimal OriginLatitude { get; set; }

        [Required]
        [Range(-180.0, 180.0, ErrorMessage = "Longitude must be between -180 and 180.")]
        public decimal OriginLongitude { get; set; }

        [Required(ErrorMessage = "Origin address is required.")]
        [StringLength(500, ErrorMessage = "Origin address cannot exceed 500 characters.")]
        public string OriginAddress { get; set; }

        [Required]
        [Range(0.01, 10000.0, ErrorMessage = "Product delivery radius must be a positive number.")]
        public decimal ProductDeliveryRadiusKm { get; set; }

        [Required]
        [Range(0.01, 10000.0, ErrorMessage = "Service coverage radius must be a positive number.")]
        public decimal ServiceCoverageRadiusKm { get; set; }

        public bool? IsActive { get; set; }
    }

    public class VendorCoverageStatusRequestVm
    {
        public bool IsActive { get; set; }
    }

    public class VendorCoverageAreaResponseVm
    {
        public long Id { get; set; }
        public long VendorId { get; set; }
        public decimal OriginLatitude { get; set; }
        public decimal OriginLongitude { get; set; }
        public string OriginAddress { get; set; }
        public decimal ProductDeliveryRadiusKm { get; set; }
        public decimal ServiceCoverageRadiusKm { get; set; }
        public bool IsActive { get; set; }
        public string CreatedOn { get; set; }
        public string LatestUpdatedOn { get; set; }
    }
}
