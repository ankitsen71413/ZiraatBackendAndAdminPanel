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
            "SupportServices"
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
}
