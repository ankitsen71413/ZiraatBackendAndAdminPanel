using ECommerce.Module.Core.Models;
using MediatR;

namespace ECommerce.Module.Core.Events
{
    public class AdminMessageSent : INotification
    {
        public AdminMessageSent(AdminMessage message, long[] recipientVendorIds)
        {
            Message = message;
            RecipientVendorIds = recipientVendorIds ?? System.Array.Empty<long>();
        }

        public AdminMessage Message { get; }

        public long[] RecipientVendorIds { get; }
    }
}
