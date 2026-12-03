using System;
using System.Linq;
using ECommerce.Module.Core.Models;

namespace ECommerce.Module.Core.Extensions
{
    /// <summary>
    /// Normalizes customer/vendor role scopes and builds role-scoped Identity queries and usernames.
    /// </summary>
    public static class RoleScopedAccountHelper
    {
        public const string CustomerRole = "customer";
        public const string VendorRole = "vendor";

        public static bool TryNormalizeRole(string role, out string normalizedRole, string defaultRole = CustomerRole)
        {
            if (string.IsNullOrWhiteSpace(role))
            {
                normalizedRole = defaultRole;
                return true;
            }

            var trimmed = role.Trim().ToLowerInvariant();
            if (trimmed == CustomerRole || trimmed == VendorRole)
            {
                normalizedRole = trimmed;
                return true;
            }

            normalizedRole = null;
            return false;
        }

        public static string BuildScopedUserName(string role, string email)
        {
            return string.IsNullOrWhiteSpace(role) ? email : $"{role}_{email}";
        }

        public static string ExtractRolePrefix(string userName)
        {
            if (string.IsNullOrWhiteSpace(userName))
            {
                return null;
            }

            if (userName.StartsWith($"{VendorRole}_", StringComparison.OrdinalIgnoreCase))
            {
                return VendorRole;
            }

            if (userName.StartsWith($"{CustomerRole}_", StringComparison.OrdinalIgnoreCase))
            {
                return CustomerRole;
            }

            return null;
        }

        public static IQueryable<User> FilterByRole(IQueryable<User> users, string normalizedRole)
        {
            if (string.IsNullOrWhiteSpace(normalizedRole))
            {
                return users;
            }

            return users.Where(u => u.Roles.Any(ur => ur.Role.Name.ToLower() == normalizedRole));
        }
    }
}
