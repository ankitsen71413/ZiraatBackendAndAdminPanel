using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ECommerce.Infrastructure.Data;
using ECommerce.Infrastructure.Web.SmartTable;
using ECommerce.Module.Core.Events;
using ECommerce.Module.Core.Extensions;
using ECommerce.Module.Core.Models;
using ECommerce.Module.Vendors.Areas.Vendors.ViewModels;
using ECommerce.Module.Vendors.Services;
using MediatR;

namespace ECommerce.Module.Vendors.Areas.Vendors.Controllers
{
    [Area("Vendors")]
    //[Authorize(Roles = "admin")]
    [Route("api/vendors")]
    public class VendorApiController : ControllerBase
    {
        private readonly IRepository<Vendor> _vendorRepository;
        private readonly IVendorService _vendorService;
        private readonly IRepository<User> _userRepository;
        private readonly IRepository<Role> _roleRepository;
        private readonly IRepository<VendorCoverageArea> _coverageRepository;
        private readonly IRepository<BusinessInformation> _businessRepository;
        private readonly IRepository<LicensingCompliance> _licensingRepository;
        private readonly IRepository<ProductPortfolio> _productPortfolioRepository;
        private readonly IRepository<OperationalDetails> _operationalRepository;
        private readonly IRepository<FinancialPayment> _financialRepository;
        private readonly IRepository<SupportServices> _supportRepository;
        private readonly IRepository<VendorOnboardingPayment> _onboardingPaymentRepository;
        private readonly IWorkContext _workContext;
        private readonly IMediator _mediator;

        public VendorApiController(
            IRepository<Vendor> vendorRepository,
            IVendorService vendorService,
            IRepository<User> userRepository,
            IRepository<Role> roleRepository,
            IRepository<VendorCoverageArea> coverageRepository,
            IRepository<BusinessInformation> businessRepository,
            IRepository<LicensingCompliance> licensingRepository,
            IRepository<ProductPortfolio> productPortfolioRepository,
            IRepository<OperationalDetails> operationalRepository,
            IRepository<FinancialPayment> financialRepository,
            IRepository<SupportServices> supportRepository,
            IRepository<VendorOnboardingPayment> onboardingPaymentRepository,
            IWorkContext workContext,
            IMediator mediator)
        {
            _vendorRepository = vendorRepository;
            _vendorService = vendorService;
            _userRepository = userRepository;
            _roleRepository = roleRepository;
            _coverageRepository = coverageRepository;
            _businessRepository = businessRepository;
            _licensingRepository = licensingRepository;
            _productPortfolioRepository = productPortfolioRepository;
            _operationalRepository = operationalRepository;
            _financialRepository = financialRepository;
            _supportRepository = supportRepository;
            _onboardingPaymentRepository = onboardingPaymentRepository;
            _workContext = workContext;
            _mediator = mediator;
        }

        private async Task AutoEnableExpiredVendorsAsync(long? vendorId = null)
        {
            var now = DateTimeOffset.Now;
            var query = _vendorRepository.Query()
                .Where(x => !x.IsDeleted && x.Status == "Disabled" && x.DisabledUntil.HasValue && x.DisabledUntil.Value <= now);

            if (vendorId.HasValue)
            {
                query = query.Where(x => x.Id == vendorId.Value);
            }

            var expired = await query.ToListAsync();
            if (expired.Count == 0)
            {
                return;
            }

            foreach (var v in expired)
            {
                v.Status = "Active";
                v.IsActive = true;
                v.DisabledUntil = null;
                v.LatestUpdatedOn = now;
            }

            await _vendorRepository.SaveChangesAsync();
        }

        [HttpGet("verification-status")]
        [Authorize]
        public async Task<IActionResult> GetVerificationStatus()
        {
            var currentUser = await _workContext.GetCurrentUser();
            if (currentUser?.VendorId == null)
            {
                return Ok(new { vendorId = (long?)null, status = "Inactive", rejectionReason = (string)null });
            }

            await AutoEnableExpiredVendorsAsync(currentUser.VendorId.Value);

            var vendor = await _vendorRepository.Query()
                .Where(x => x.Id == currentUser.VendorId.Value && !x.IsDeleted)
                .Select(x => new { x.Id, x.Status, x.IsActive, x.HasPaidOnboardingFee, x.RejectionReason, x.DisabledUntil })
                .FirstOrDefaultAsync();

            if (vendor == null)
            {
                return NotFound(new { error = "Vendor not found." });
            }

            var status = string.IsNullOrWhiteSpace(vendor.Status)
                ? (vendor.IsActive ? "Active" : "Inactive")
                : vendor.Status;

            bool onboardingFeePaid = vendor.HasPaidOnboardingFee;
            if (!onboardingFeePaid)
            {
                try
                {
                    onboardingFeePaid = await _onboardingPaymentRepository.Query()
                        .AsNoTracking()
                        .AnyAsync(x => x.VendorId == vendor.Id && x.VerificationStatus == "Verified" && x.PaymentStatus == "Paid");
                }
                catch
                {
                    onboardingFeePaid = string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase);
                }
            }

            return Ok(new
            {
                vendorId = vendor.Id,
                status,
                isActive = vendor.IsActive,
                rejectionReason = vendor.RejectionReason,
                disabledUntil = vendor.DisabledUntil,
                onboardingFeePaid,
                onboardingAmountInr = 4999m,
                onboardingAmountPaise = 499900L
            });
        }

        [HttpPost("submit-verification")]
        [Authorize]
        public async Task<IActionResult> SubmitForVerification()
        {
            var currentUser = await _workContext.GetCurrentUser();
            if (currentUser?.VendorId == null)
            {
                return BadRequest(new { error = "Vendor account not found for current user." });
            }

            var vendor = await _vendorRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == currentUser.VendorId.Value && !x.IsDeleted);

            if (vendor == null)
            {
                return NotFound(new { error = "Vendor not found." });
            }

            if (string.Equals(vendor.Status, "Active", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(vendor.Status, "Unpaid", StringComparison.OrdinalIgnoreCase))
            {
                return Ok(new { vendorId = vendor.Id, status = vendor.Status, rejectionReason = (string)null });
            }

            var missingSections = new System.Collections.Generic.List<string>();

            var hasBusiness = await _businessRepository.Query()
                .AsNoTracking()
                .AnyAsync(x => x.UserId == currentUser.Id
                    && !string.IsNullOrWhiteSpace(x.ShopName)
                    && !string.IsNullOrWhiteSpace(x.OwnerName)
                    && !string.IsNullOrWhiteSpace(x.Village)
                    && !string.IsNullOrWhiteSpace(x.Tehsil)
                    && !string.IsNullOrWhiteSpace(x.District)
                    && !string.IsNullOrWhiteSpace(x.State)
                    && !string.IsNullOrWhiteSpace(x.Pincode));
            if (!hasBusiness) missingSections.Add("business");

            var hasLicence = await _licensingRepository.Query()
                .AsNoTracking()
                .AnyAsync(x => x.SupplierProfileId == currentUser.Id
                    && (!string.IsNullOrWhiteSpace(x.GSTNumber)
                        || !string.IsNullOrWhiteSpace(x.PANNumber)
                        || x.Licenses.Any(l => !string.IsNullOrWhiteSpace(l.LicenseType) && !string.IsNullOrWhiteSpace(l.LicenseNumber))));
            if (!hasLicence) missingSections.Add("licence");

            var hasProducts = await _productPortfolioRepository.Query()
                .AsNoTracking()
                .AnyAsync(x => x.SupplierProfileId == currentUser.Id);
            if (!hasProducts) missingSections.Add("products");

            var hasOperations = await _operationalRepository.Query()
                .AsNoTracking()
                .AnyAsync(x => x.SupplierProfileId == currentUser.Id
                    && x.YearsInBusiness.HasValue && x.YearsInBusiness.Value > 0);
            if (!hasOperations) missingSections.Add("operations");

            var hasFinancial = await _financialRepository.Query()
                .AsNoTracking()
                .AnyAsync(x => x.SupplierProfileId == currentUser.Id);
            if (!hasFinancial) missingSections.Add("financial");

            var hasSupport = await _supportRepository.Query()
                .AsNoTracking()
                .AnyAsync(x => x.SupplierProfileId == currentUser.Id
                    // && x.DeliveryRange.HasValue && x.DeliveryRange.Value > 0
                    && !string.IsNullOrWhiteSpace(x.AfterSalesService));
            if (!hasSupport) missingSections.Add("support");

            if (missingSections.Count > 0)
            {
                return BadRequest(new
                {
                    error = "Please complete all mandatory profile sections before submitting for verification.",
                    missingSections
                });
            }

            vendor.Status = "UnderVerification";
            vendor.IsActive = false;
            vendor.RejectionReason = null;
            vendor.LatestUpdatedOn = DateTimeOffset.Now;
            await _vendorService.Update(vendor);

            return Ok(new { vendorId = vendor.Id, status = vendor.Status, rejectionReason = (string)null });
        }

        [HttpPost("{id}/approve")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> Approve(long id)
        {
            var vendor = await _vendorRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

            if (vendor == null)
            {
                return NotFound(new { error = "Vendor not found." });
            }

            bool alreadyPaid = vendor.HasPaidOnboardingFee;
            if (!alreadyPaid)
            {
                try
                {
                    alreadyPaid = await _onboardingPaymentRepository.Query()
                        .AsNoTracking()
                        .AnyAsync(x => x.VendorId == vendor.Id && x.VerificationStatus == "Verified" && x.PaymentStatus == "Paid");
                }
                catch
                {
                    alreadyPaid = false;
                }
            }

            if (alreadyPaid)
            {
                vendor.HasPaidOnboardingFee = true;
                vendor.Status = "Active";
                vendor.IsActive = true;
            }
            else
            {
                vendor.Status = "Unpaid";
                vendor.IsActive = false;
            }
            vendor.RejectionReason = null;
            vendor.LatestUpdatedOn = DateTimeOffset.Now;
            await _vendorService.Update(vendor);

            await _mediator.Publish(new VendorVerificationUpdated(vendor, true, null));

            return Ok(new { vendorId = vendor.Id, status = vendor.Status, isActive = vendor.IsActive });
        }

        [HttpPost("{id}/reject")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> Reject(long id, [FromBody] RejectVendorRequest model)
        {
            if (model == null || string.IsNullOrWhiteSpace(model.Reason))
            {
                return BadRequest(new { error = "Rejection reason is required." });
            }

            var vendor = await _vendorRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

            if (vendor == null)
            {
                return NotFound(new { error = "Vendor not found." });
            }

            vendor.Status = "Rejected";
            vendor.IsActive = false;
            vendor.RejectionReason = model.Reason.Trim();
            vendor.LatestUpdatedOn = DateTimeOffset.Now;
            await _vendorService.Update(vendor);

            await _mediator.Publish(new VendorVerificationUpdated(vendor, false, vendor.RejectionReason));

            return Ok(new
            {
                vendorId = vendor.Id,
                status = vendor.Status,
                isActive = vendor.IsActive,
                rejectionReason = vendor.RejectionReason
            });
        }

        [HttpPost("{id}/disable")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> Disable(long id, [FromBody] DisableVendorRequest model)
        {
            var vendor = await _vendorRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

            if (vendor == null)
            {
                return NotFound(new { error = "Vendor not found." });
            }

            var now = DateTimeOffset.Now;
            vendor.Status = "Disabled";
            vendor.IsActive = false;
            vendor.DisabledUntil = model?.Days != null && model.Days.Value > 0
                ? now.AddDays(model.Days.Value)
                : null;
            vendor.LatestUpdatedOn = now;
            await _vendorService.Update(vendor);

            return Ok(new
            {
                vendorId = vendor.Id,
                status = vendor.Status,
                isActive = vendor.IsActive,
                disabledUntil = vendor.DisabledUntil
            });
        }

        [HttpPost("{id}/enable")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> Enable(long id)
        {
            var vendor = await _vendorRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

            if (vendor == null)
            {
                return NotFound(new { error = "Vendor not found." });
            }

            vendor.Status = "Active";
            vendor.IsActive = true;
            vendor.DisabledUntil = null;
            vendor.RejectionReason = null;
            vendor.LatestUpdatedOn = DateTimeOffset.Now;
            await _vendorService.Update(vendor);

            return Ok(new
            {
                vendorId = vendor.Id,
                status = vendor.Status,
                isActive = vendor.IsActive
            });
        }

        [HttpPost("grid")]
        public async Task<ActionResult> List([FromBody] SmartTableParam param)
        {
            await AutoEnableExpiredVendorsAsync();

            var query = _vendorRepository.Query()
                .Where(x => !x.IsDeleted && x.Status != "Inactive" && x.Status != "NotSubmitted");

            if (param.Search.PredicateObject != null)
            {
                dynamic search = param.Search.PredicateObject;

                if (search.Email != null)
                {
                    string email = search.Email;
                    query = query.Where(x => x.Email.Contains(email));
                }

                if (search.Status != null)
                {
                    string statusFilter = search.Status;
                    if (!string.IsNullOrWhiteSpace(statusFilter))
                    {
                        query = query.Where(x => x.Status == statusFilter);
                    }
                }

                if (search.CreatedOn != null)
                {
                    if (search.CreatedOn.before != null)
                    {
                        DateTimeOffset before = search.CreatedOn.before;
                        query = query.Where(x => x.CreatedOn <= before);
                    }

                    if (search.CreatedOn.after != null)
                    {
                        DateTimeOffset after = search.CreatedOn.after;
                        query = query.Where(x => x.CreatedOn >= after);
                    }
                }
            }

            var vendors = query.ToSmartTableResult(
                param,
                x => new
                {
                    Id = x.Id,
                    UserId = x.Users
                        .Where(u => !u.IsDeleted)
                        .Select(u => (long?)u.Id)
                        .FirstOrDefault(),
                    Name = x.Name,
                    Email = x.Email,
                    PhoneNumber = x.Users
                        .Where(u => !u.IsDeleted && !string.IsNullOrEmpty(u.PhoneNumber))
                        .Select(u => u.PhoneNumber)
                        .FirstOrDefault(),
                    IsActive = x.IsActive,
                    Status = string.IsNullOrEmpty(x.Status) ? (x.IsActive ? "Active" : "Disabled") : x.Status,
                    DisabledUntil = x.DisabledUntil,
                    Slug = x.Slug,
                    CreatedOn = x.CreatedOn
                });

            return new JsonResult(vendors);
        }

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            var vendors = await _vendorRepository.Query().Select(x => new
            {
                Id = x.Id,
                Name = x.Name,
                Slug = x.Slug
            }).ToListAsync();

            return new JsonResult(vendors);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> Get(long id)
        {
            var vendor = await _vendorRepository.Query().Include(x => x.Users).FirstOrDefaultAsync(x => x.Id == id);
            if (vendor == null)
            {
                return NotFound();
            }

            var model = new VendorForm
            {
                Id = vendor.Id,
                Name = vendor.Name,
                Slug = vendor.Slug,
                Email = vendor.Email,
                Description = vendor.Description,
                IsActive = vendor.IsActive,
                Managers = vendor.Users.Select(x => new VendorManager { UserId = x.Id, Email = x.Email }).ToList()
            };

            return new JsonResult(model);
        }

        [HttpPost]
        public async Task<IActionResult> Post([FromBody] VendorForm model)
        {
            if (ModelState.IsValid)
            {
                var vendor = new Vendor
                {
                    Name = model.Name,
                    Slug = model.Slug,
                    Email = model.Email,
                    Description = model.Description,
                    IsActive = model.IsActive
                };

                await _vendorService.Create(vendor);

                // Update user record with vendor ID and assign vendor role
                if (model.Managers != null && model.Managers.Count > 0)
                {
                    var user = await _userRepository.Query()
                        .Include(x => x.Roles)
                        .FirstOrDefaultAsync(x => x.Id == model.Managers.FirstOrDefault().UserId);

                    if (user != null)
                    {
                        user.VendorId = vendor.Id;

                        // Get or find the vendor role
                        var vendorRole = await _roleRepository.Query()
                            .FirstOrDefaultAsync(x => x.Name == "vendor");

                        if (vendorRole != null)
                        {
                            // Check if user already has the vendor role
                            var hasVendorRole = user.Roles.Any(x => x.RoleId == vendorRole.Id);
                            if (!hasVendorRole)
                            {
                                var userRole = new UserRole
                                {
                                    UserId = user.Id,
                                    RoleId = vendorRole.Id
                                };
                                user.Roles.Add(userRole);
                            }
                        }

                        await _userRepository.SaveChangesAsync();
                    }
                }

                return CreatedAtAction(nameof(Get), new { id = vendor.Id }, null);
            }
            return BadRequest(ModelState);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Put(long id, [FromBody] VendorForm model)
        {
            if (ModelState.IsValid)
            {
                var vendor = _vendorRepository.Query().FirstOrDefault(x => x.Id == id);
                vendor.Name = model.Name;
                vendor.Slug = model.Slug;
                vendor.Email = model.Email;
                vendor.Description = model.Description;
                vendor.IsActive = model.IsActive;
                vendor.LatestUpdatedOn = DateTimeOffset.Now;

                await _vendorService.Update(vendor);

                if (!string.IsNullOrWhiteSpace(model.Name))
                {
                    var linkedUserIds = await _userRepository.Query()
                        .Where(u => u.VendorId == vendor.Id && !u.IsDeleted)
                        .Select(u => u.Id)
                        .ToListAsync();

                    var linkedBusinesses = await _businessRepository.Query()
                        .Where(b => b.VendorId == vendor.Id || linkedUserIds.Contains(b.UserId))
                        .ToListAsync();

                    if (linkedBusinesses.Count > 0)
                    {
                        var trimmedName = model.Name.Trim();
                        foreach (var business in linkedBusinesses)
                        {
                            business.ShopName = trimmedName;
                        }
                        await _businessRepository.SaveChangesAsync();
                    }
                }

                return Accepted();
            }

            return BadRequest(ModelState);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(long id)
        {
            var vendor = await _vendorRepository.Query().FirstOrDefaultAsync(x => x.Id == id);
            if (vendor == null)
            {
                return NotFound();
            }

            await _vendorService.Delete(vendor);

            var linkedUsers = await _userRepository.Query()
                .Where(u => u.VendorId == vendor.Id && !u.IsDeleted)
                .ToListAsync();

            foreach (var user in linkedUsers)
            {
                var deletedSuffix = $"_deleted_{user.Id}";
                user.IsDeleted = true;
                user.LockoutEnabled = true;
                user.LockoutEnd = DateTimeOffset.Now.AddYears(200);
                user.LatestUpdatedOn = DateTimeOffset.Now;

                if (!string.IsNullOrEmpty(user.UserName) && !user.UserName.EndsWith(deletedSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    user.UserName += deletedSuffix;
                }
                if (!string.IsNullOrEmpty(user.NormalizedUserName) && !user.NormalizedUserName.EndsWith(deletedSuffix.ToUpperInvariant(), StringComparison.Ordinal))
                {
                    user.NormalizedUserName += deletedSuffix.ToUpperInvariant();
                }
            }

            if (linkedUsers.Count > 0)
            {
                await _userRepository.SaveChangesAsync();
            }

            return NoContent();
        }
    }

    public class RejectVendorRequest
    {
        public string Reason { get; set; }
    }

    public class DisableVendorRequest
    {
        public int? Days { get; set; }
    }
}
