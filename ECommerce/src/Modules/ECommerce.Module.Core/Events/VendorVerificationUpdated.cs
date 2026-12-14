using ECommerce.Module.Core.Models;
using MediatR;

namespace ECommerce.Module.Core.Events
{
    public class VendorVerificationUpdated : INotification
    {
        public VendorVerificationUpdated(Vendor vendor, bool isApproved, string rejectionReason)
        {
            Vendor = vendor;
            IsApproved = isApproved;
            RejectionReason = rejectionReason;
        }

        public Vendor Vendor { get; }

        public bool IsApproved { get; }

        public string RejectionReason { get; }
    }
}
