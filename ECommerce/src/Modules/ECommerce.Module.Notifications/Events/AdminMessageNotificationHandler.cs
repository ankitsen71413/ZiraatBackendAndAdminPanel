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
    public class AdminMessageNotificationHandler : INotificationHandler<AdminMessageSent>
    {
        private readonly NotificationPublisher _notificationPublisher;
        private readonly IRepository<User> _userRepository;

        public AdminMessageNotificationHandler(
            NotificationPublisher notificationPublisher,
            IRepository<User> userRepository)
        {
            _notificationPublisher = notificationPublisher;
            _userRepository = userRepository;
        }

        public async Task Handle(AdminMessageSent notification, CancellationToken cancellationToken)
        {
            if (notification?.Message == null || notification.RecipientVendorIds == null || !notification.RecipientVendorIds.Any())
            {
                return;
            }

            var vendorUserIds = await _userRepository.Query()
                .Where(x => x.VendorId.HasValue && notification.RecipientVendorIds.Contains(x.VendorId.Value) && !x.IsDeleted)
                .Select(x => x.Id)
                .ToArrayAsync(cancellationToken);

            if (!vendorUserIds.Any())
            {
                return;
            }

            await _notificationPublisher.PublishAsync(
                NotificationDefinitions.Names.VendorAdminMessage,
                new AlertNotificationData
                {
                    Title = $"New message: {notification.Message.Subject}",
                    Message = notification.Message.Content,
                    AlertType = "admin-message",
                    TargetApp = "vendor",
                },
                new EntityIdentifier(typeof(AdminMessage), notification.Message.Id),
                severity: NotificationSeverity.Info,
                userIds: vendorUserIds);
        }
    }
}
