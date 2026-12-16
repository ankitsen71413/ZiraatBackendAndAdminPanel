using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ECommerce.Infrastructure.Data;
using ECommerce.Module.Core.Extensions;
using ECommerce.Module.Core.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Module.Core.Services
{
    public interface IVendorVerificationResetService
    {
        Task ResetByVendorIdAsync(long vendorId);
    }

    public class VendorVerificationResetService : IVendorVerificationResetService
    {
        private readonly IRepository<Vendor> _vendorRepository;

        public VendorVerificationResetService(IRepository<Vendor> vendorRepository)
        {
            _vendorRepository = vendorRepository;
        }

        public async Task ResetByVendorIdAsync(long vendorId)
        {
            var vendor = await _vendorRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == vendorId && !x.IsDeleted);

            if (vendor == null)
            {
                return;
            }

            if (string.Equals(vendor.Status, "Disabled", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (string.Equals(vendor.Status, "Inactive", StringComparison.OrdinalIgnoreCase) && !vendor.IsActive && vendor.RejectionReason == null)
            {
                return;
            }

            vendor.Status = "Inactive";
            vendor.IsActive = false;
            vendor.RejectionReason = null;
            vendor.LatestUpdatedOn = DateTimeOffset.Now;
            await _vendorRepository.SaveChangesAsync();
        }
    }

    public class VendorProfileMutationFilter : IAsyncActionFilter
    {
        private static readonly HashSet<string> ProfileControllers = new(StringComparer.OrdinalIgnoreCase)
        {
            "UserProfile",
            "BusinessInformation",
            "LicensingCompliance",
            "ProductPortfolio",
            "OperationalDetails",
            "FinancialPayment",
            "BankDetails",
            "SupportServices",
            "VendorCoverage"
        };

        private static readonly HashSet<string> MutationMethods = new(StringComparer.OrdinalIgnoreCase)
        {
            HttpMethods.Post,
            HttpMethods.Put,
            HttpMethods.Patch,
            HttpMethods.Delete
        };

        private readonly IWorkContext _workContext;
        private readonly IVendorVerificationResetService _resetService;

        public VendorProfileMutationFilter(
            IWorkContext workContext,
            IVendorVerificationResetService resetService)
        {
            _workContext = workContext;
            _resetService = resetService;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var executed = await next();

            if (executed.Exception != null && !executed.ExceptionHandled)
            {
                return;
            }

            var method = context.HttpContext.Request.Method;
            if (!MutationMethods.Contains(method))
            {
                return;
            }

            if (context.ActionDescriptor is not ControllerActionDescriptor descriptor)
            {
                return;
            }

            if (!ProfileControllers.Contains(descriptor.ControllerName))
            {
                return;
            }

            if (string.Equals(descriptor.ActionName, "CheckExistingEmailandPhoneNumber", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (!IsSuccessResult(executed.Result))
            {
                return;
            }

            if (context.HttpContext.User?.IsInRole("admin") == true
                && descriptor.ActionName.Contains("VendorCoverage", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var currentUser = await _workContext.GetCurrentUser();
            if (currentUser?.VendorId != null)
            {
                await _resetService.ResetByVendorIdAsync(currentUser.VendorId.Value);
            }
        }

        private static bool IsSuccessResult(IActionResult result)
        {
            return result switch
            {
                OkResult => true,
                NoContentResult => true,
                CreatedResult => true,
                CreatedAtActionResult => true,
                CreatedAtRouteResult => true,
                AcceptedResult => true,
                ObjectResult obj => obj.StatusCode == null || (obj.StatusCode >= 200 && obj.StatusCode < 300),
                StatusCodeResult status => status.StatusCode >= 200 && status.StatusCode < 300,
                _ => false
            };
        }
    }

    public class VendorProductAccessFilter : IAsyncActionFilter
    {
        private static readonly HashSet<string> ProductControllers = new(StringComparer.OrdinalIgnoreCase)
        {
            "VendorProductAssignement",
            "ProductApi",
            "ProductsApi"
        };

        private static readonly HashSet<string> AllowedReadActions = new(StringComparer.OrdinalIgnoreCase)
        {
            "QuickSearch"
        };

        private readonly IWorkContext _workContext;
        private readonly IRepository<Vendor> _vendorRepository;
        private readonly IRepository<BusinessInformation> _businessInfoRepository;

        public VendorProductAccessFilter(
            IWorkContext workContext,
            IRepository<Vendor> vendorRepository,
            IRepository<BusinessInformation> businessInfoRepository)
        {
            _workContext = workContext;
            _vendorRepository = vendorRepository;
            _businessInfoRepository = businessInfoRepository;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (context.ActionDescriptor is not ControllerActionDescriptor descriptor ||
                !ProductControllers.Contains(descriptor.ControllerName) ||
                AllowedReadActions.Contains(descriptor.ActionName))
            {
                await next();
                return;
            }

            var user = context.HttpContext.User;
            if (user?.Identity?.IsAuthenticated != true || user.IsInRole("admin") || user.IsInRole("Admin"))
            {
                await next();
                return;
            }

            var currentUser = await _workContext.GetCurrentUser();
            if (currentUser == null)
            {
                context.Result = new UnauthorizedObjectResult(new { error = "Authentication required." });
                return;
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
                context.Result = new ObjectResult(new
                {
                    error = "Vendor account not found. Please complete your profile and onboarding payment first.",
                    vendorStatus = "Inactive"
                })
                {
                    StatusCode = StatusCodes.Status403Forbidden
                };
                return;
            }

            var vendor = await _vendorRepository.Query()
                .AsNoTracking()
                .Where(v => v.Id == vendorId.Value && !v.IsDeleted)
                .Select(v => new { v.Status, v.IsActive })
                .FirstOrDefaultAsync();

            var isDisabled = vendor != null &&
                (string.Equals(vendor.Status, "Disabled", StringComparison.OrdinalIgnoreCase) ||
                 (string.Equals(vendor.Status, "Active", StringComparison.OrdinalIgnoreCase) && !vendor.IsActive));

            if (vendor == null || (!isDisabled && (!vendor.IsActive || !string.Equals(vendor.Status, "Active", StringComparison.OrdinalIgnoreCase))))
            {
                var status = vendor?.Status ?? "Inactive";
                var message = string.Equals(status, "Unpaid", StringComparison.OrdinalIgnoreCase)
                    ? "Onboarding fee payment is required before creating, listing, or managing products."
                    : string.Equals(status, "UnderVerification", StringComparison.OrdinalIgnoreCase)
                        ? "Your profile is under verification. Product management will be available after approval and onboarding payment."
                        : "Your vendor account is not active. Complete profile verification and onboarding payment to manage products.";

                context.Result = new ObjectResult(new
                {
                    error = message,
                    vendorStatus = status
                })
                {
                    StatusCode = StatusCodes.Status403Forbidden
                };
                return;
            }

            await next();
        }
    }
}
