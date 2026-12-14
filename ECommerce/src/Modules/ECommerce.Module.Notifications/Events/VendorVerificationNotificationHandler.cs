using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ECommerce.Infrastructure.Data;
using ECommerce.Module.Core.Events;
using ECommerce.Module.Core.Models;
using ECommerce.Module.Notifications.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NotificationPublisher = ECommerce.Module.Notifications.Services.INotificationPublisher;

namespace ECommerce.Module.Notifications.Events
{
    public class VendorVerificationNotificationHandler : INotificationHandler<VendorVerificationUpdated>
    {
        private readonly NotificationPublisher _notificationPublisher;
        private readonly IRepository<User> _userRepository;

        public VendorVerificationNotificationHandler(
            NotificationPublisher notificationPublisher,
            IRepository<User> userRepository)
        {
            _notificationPublisher = notificationPublisher;
            _userRepository = userRepository;
        }

        public async Task Handle(VendorVerificationUpdated notification, CancellationToken cancellationToken)
        {
            if (notification?.Vendor == null)
            {
                return;
            }

            var vendorUserIds = await _userRepository.Query()
                .Where(x => x.VendorId == notification.Vendor.Id && !x.IsDeleted)
                .Select(x => x.Id)
                .ToArrayAsync(cancellationToken);

            if (!vendorUserIds.Any())
            {
                return;
            }

            var title = notification.IsApproved
                ? "Profile Approved"
                : "Profile Verification Rejected";

            var message = notification.IsApproved
                ? $"Congratulations! Your shop \"{notification.Vendor.Name}\" is now verified and active."
                : $"Your shop \"{notification.Vendor.Name}\" verification was rejected. Reason: {notification.RejectionReason}";

            await _notificationPublisher.PublishAsync(
                NotificationDefinitions.Names.VendorVerificationStatus,
                new AlertNotificationData
                {
                    Title = title,
                    Message = message,
                    AlertType = notification.IsApproved ? "verification-approved" : "verification-rejected",
                    TargetApp = "vendor",
                    VendorId = notification.Vendor.Id,
                },
                new EntityIdentifier(typeof(Vendor), notification.Vendor.Id),
                notification.IsApproved ? NotificationSeverity.Success : NotificationSeverity.Warn,
                vendorUserIds);
        }
    }
}
