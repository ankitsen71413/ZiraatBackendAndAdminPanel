using System;
using System.Linq;
using System.Threading.Tasks;
using ECommerce.Infrastructure.Data;
using ECommerce.Module.Core.Models;
using ECommerce.Module.HangfireJobs.Models;
using ECommerce.Module.Notifications.Models;
using ECommerce.Module.Notifications.Services;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ECommerce.Module.Notifications.Jobs
{
    public class LicenseExpiryReminderJob : ScheduledJob
    {
        private static readonly int[] ReminderMilestones = { 30, 15, 4 };

        private readonly IRepository<License> _licenseRepository;
        private readonly IRepository<LicensingCompliance> _licensingRepository;
        private readonly IRepository<User> _userRepository;
        private readonly INotificationPublisher _notificationPublisher;

        public LicenseExpiryReminderJob(
            IRepository<License> licenseRepository,
            IRepository<LicensingCompliance> licensingRepository,
            IRepository<User> userRepository,
            INotificationPublisher notificationPublisher,
            ILogger<LicenseExpiryReminderJob> logger)
        {
            _licenseRepository = licenseRepository;
            _licensingRepository = licensingRepository;
            _userRepository = userRepository;
            _notificationPublisher = notificationPublisher;
            Logger = logger;
        }

        public override string Schedule => "0 9 * * *";

        protected override async Task ExecuteAsync(IJobCancellationToken cancellationToken)
        {
            var today = DateTime.Today;
            var maxTargetDate = today.AddDays(30);

            var candidates = await (
                from lic in _licenseRepository.Query()
                join lc in _licensingRepository.Query() on lic.LicensingComplianceId equals lc.Id
                join u in _userRepository.Query() on lc.SupplierProfileId equals u.Id
                where !u.IsDeleted
                      && lic.ExpiryDate.HasValue
                      && lic.ExpiryDate.Value.Date >= today
                      && lic.ExpiryDate.Value.Date <= maxTargetDate
                select new
                {
                    License = lic,
                    UserId = u.Id
                }
            ).ToListAsync();

            var sentCount = 0;

            foreach (var item in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var lic = item.License;
                var expiryDate = lic.ExpiryDate.Value.Date;
                var daysRemaining = (expiryDate - today).Days;

                if (!ReminderMilestones.Contains(daysRemaining))
                {
                    continue;
                }

                if (lic.LastExpiryReminderForDate == expiryDate && lic.LastExpiryReminderDays == daysRemaining)
                {
                    continue;
                }

                var licenseLabel = string.IsNullOrWhiteSpace(lic.LicenseType) ? "Shop" : lic.LicenseType;
                var numberPart = string.IsNullOrWhiteSpace(lic.LicenseNumber) ? string.Empty : $" ({lic.LicenseNumber})";

                await _notificationPublisher.PublishAsync(
                    NotificationDefinitions.Names.VendorLicenseExpiring,
                    new AlertNotificationData
                    {
                        Title = $"Licence expiring in {daysRemaining} days",
                        Message = $"Your {licenseLabel} licence{numberPart} will expire on {expiryDate:dd MMM yyyy} ({daysRemaining} days remaining). Please update it.",
                        AlertType = "license-expiry",
                        TargetApp = "vendor",
                    },
                    new EntityIdentifier(typeof(License), lic.Id),
                    daysRemaining <= 4 ? NotificationSeverity.Error : NotificationSeverity.Warn,
                    new[] { item.UserId });

                lic.LastExpiryReminderDays = daysRemaining;
                lic.LastExpiryReminderForDate = expiryDate;
                sentCount++;
            }

            if (sentCount > 0)
            {
                await _licenseRepository.SaveChangesAsync();
                Logger.LogInformation("Sent {Count} licence expiry reminder notification(s).", sentCount);
            }
        }
    }
}
