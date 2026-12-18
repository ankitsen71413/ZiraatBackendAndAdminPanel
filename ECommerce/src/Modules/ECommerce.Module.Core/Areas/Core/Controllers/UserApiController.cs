using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ECommerce.Infrastructure.Data;
using ECommerce.Infrastructure.Web.SmartTable;
using ECommerce.Module.Core.Areas.Core.ViewModels;
using ECommerce.Module.Core.Models;
using ECommerce.Module.Core.Services;

namespace ECommerce.Module.Core.Areas.Core.Controllers
{
    [Area("Core")]
    [Route("api/users")]
    public class UserApiController : ControllerBase
    {
        private readonly IRepository<User> _userRepository;
        private readonly IUserService _userService;
        private readonly UserManager<User> _userManager;
        private readonly IRepository<Vendor> _vendorRepository;
        private readonly IRepository<Profile> _profileRepository;
        private readonly IRepository<BusinessInformation> _businessRepository;
        private readonly IRepository<LicensingCompliance> _licensingRepository;
        private readonly IRepository<OperationalDetails> _operationalRepository;
        private readonly IRepository<FinancialPayment> _financialRepository;
        private readonly IRepository<SupportServices> _supportRepository;
        private readonly IRepository<VendorOnboardingPayment> _onboardingPaymentRepository;
        private readonly IEntityService _entityService;
        private readonly IRepository<BankDetails> _bankDetailsRepository;
        private readonly IRepository<ServiceArea> _serviceAreaRepository;
        private readonly IRepository<CompanyTieup> _companyTieupRepository;
        private readonly IRepository<License> _licenseRepository;
        private readonly IRepository<AdditionalDocument> _additionalDocumentRepository;

        public UserApiController(
            IRepository<User> userRepository,
            IUserService userService,
            UserManager<User> userManager,
            IRepository<Vendor> vendorRepository,
            IRepository<Profile> profileRepository,
            IRepository<BusinessInformation> businessRepository,
            IRepository<LicensingCompliance> licensingRepository,
            IRepository<OperationalDetails> operationalRepository,
            IRepository<FinancialPayment> financialRepository,
            IRepository<SupportServices> supportRepository,
            IRepository<VendorOnboardingPayment> onboardingPaymentRepository,
            IEntityService entityService,
            IRepository<BankDetails> bankDetailsRepository,
            IRepository<ServiceArea> serviceAreaRepository,
            IRepository<CompanyTieup> companyTieupRepository,
            IRepository<License> licenseRepository,
            IRepository<AdditionalDocument> additionalDocumentRepository)
        {
            _userRepository = userRepository;
            _userService = userService;
            _userManager = userManager;
            _vendorRepository = vendorRepository;
            _profileRepository = profileRepository;
            _businessRepository = businessRepository;
            _licensingRepository = licensingRepository;
            _operationalRepository = operationalRepository;
            _financialRepository = financialRepository;
            _supportRepository = supportRepository;
            _onboardingPaymentRepository = onboardingPaymentRepository;
            _entityService = entityService;
            _bankDetailsRepository = bankDetailsRepository;
            _serviceAreaRepository = serviceAreaRepository;
            _companyTieupRepository = companyTieupRepository;
            _licenseRepository = licenseRepository;
            _additionalDocumentRepository = additionalDocumentRepository;
        }

        [Authorize(Roles = "admin")]
        [HttpGet("{id}/details")]
        public async Task<IActionResult> GetUserDetails(long id)
        {
            var user = await _userRepository.Query()
                .AsNoTracking()
                .Include(x => x.Roles).ThenInclude(r => r.Role)
                .Include(x => x.CustomerGroups).ThenInclude(g => g.CustomerGroup)
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

            if (user == null)
            {
                return NotFound(new { error = "User not found." });
            }

            var vendor = user.VendorId.HasValue
                ? await _vendorRepository.Query()
                    .AsNoTracking()
                    .Where(x => x.Id == user.VendorId.Value && !x.IsDeleted)
                    .Select(x => new
                    {
                        x.Id,
                        x.Name,
                        x.Slug,
                        x.Email,
                        x.Description,
                        x.IsActive,
                        x.HasPaidOnboardingFee,
                        x.Status,
                        x.RejectionReason,
                        x.CreatedOn
                    })
                    .FirstOrDefaultAsync()
                : null;

            var profile = await _profileRepository.Query()
                .AsNoTracking()
                .Where(x => x.CoreUserId == id)
                .Select(x => new
                {
                    x.Id,
                    x.FullName,
                    x.Email,
                    x.Phone,
                    x.Age,
                    x.Gender,
                    x.ProfilePic,
                    x.CreatedOn
                })
                .FirstOrDefaultAsync();

            var business = await _businessRepository.Query()
                .AsNoTracking()
                .Where(x => x.UserId == id)
                .OrderByDescending(x => x.Id)
                .Select(x => new
                {
                    x.Id,
                    x.VendorId,
                    x.ShopName,
                    x.OwnerName,
                    x.ContactNumberPrimary,
                    x.ContactNumberAlternate,
                    x.Email,
                    x.Village,
                    x.Tehsil,
                    x.District,
                    x.State,
                    x.Pincode,
                    x.Latitude,
                    x.Longitude
                })
                .FirstOrDefaultAsync();

            var licensing = await _licensingRepository.Query()
                .AsNoTracking()
                .Where(x => x.SupplierProfileId == id)
                .Include(x => x.Licenses).ThenInclude(l => l.LicenseDocument)
                .Include(x => x.Licenses).ThenInclude(l => l.AdditionalDocuments)
                .Select(x => new
                {
                    x.Id,
                    x.GSTNumber,
                    x.PANNumber,
                    licenses = x.Licenses.Select(l => new
                    {
                        l.Id,
                        l.LicenseType,
                        l.LicenseNumber,
                        l.StartDate,
                        l.ExpiryDate,
                        licenseDocument = l.LicenseDocument == null ? null : new
                        {
                            l.LicenseDocument.Id,
                            l.LicenseDocument.FileName,
                            l.LicenseDocument.FileUrl
                        },
                        additionalDocuments = l.AdditionalDocuments.Select(d => new
                        {
                            d.Id,
                            d.DocumentType,
                            d.FileName,
                            d.FileUrl
                        }).ToList()
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            var operational = await _operationalRepository.Query()
                .AsNoTracking()
                .Where(x => x.SupplierProfileId == id)
                .Include(x => x.ServiceAreas)
                .Include(x => x.CompanyTieups)
                .Select(x => new
                {
                    x.Id,
                    x.YearsInBusiness,
                    x.DeliveryServiceAvailable,
                    x.AvgMonthlySalesVolume,
                    serviceAreas = x.ServiceAreas.Select(s => s.PlaceName).ToList(),
                    companyTieups = x.CompanyTieups.Select(c => c.Name).ToList()
                })
                .FirstOrDefaultAsync();

            var financial = await _financialRepository.Query()
                .AsNoTracking()
                .Where(x => x.SupplierProfileId == id)
                .Include(x => x.BankDetails)
                .Select(x => new
                {
                    x.Id,
                    x.UpiAvailable,
                    x.CreditFacility,
                    x.SellingViaZiraat,
                    bankDetails = x.BankDetails.Select(b => new
                    {
                        b.Id,
                        b.BankName,
                        b.AccountHolderName,
                        b.AccountNumber,
                        b.IFSCCode,
                        b.BranchName,
                        b.IsActive
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            var support = await _supportRepository.Query()
                .AsNoTracking()
                .Where(x => x.SupplierProfileId == id)
                .Select(x => new
                {
                    x.Id,
                    x.AdvisorySupport,
                    x.FieldStaffAvailable,
                    x.FieldStaffCount,
                    x.AfterSalesService,
                    x.DeliveryRange,
                    x.ComputerAvailable
                })
                .FirstOrDefaultAsync();

            object onboardingPayment = null;
            var effectiveVendorId = vendor?.Id ?? business?.VendorId;
            if (effectiveVendorId.HasValue && effectiveVendorId.Value > 0)
            {
                try
                {
                    var verifiedPayment = await _onboardingPaymentRepository.Query()
                        .AsNoTracking()
                        .Where(p => p.VendorId == effectiveVendorId.Value && p.VerificationStatus == "Verified")
                        .OrderByDescending(p => p.PaidAt ?? p.CreatedAt)
                        .FirstOrDefaultAsync();

                    var latestPayment = verifiedPayment ?? await _onboardingPaymentRepository.Query()
                        .AsNoTracking()
                        .Where(p => p.VendorId == effectiveVendorId.Value)
                        .OrderByDescending(p => p.CreatedAt)
                        .FirstOrDefaultAsync();

                    if (latestPayment != null)
                    {
                        onboardingPayment = new
                        {
                            latestPayment.Id,
                            latestPayment.VendorId,
                            latestPayment.RazorpayOrderId,
                            latestPayment.RazorpayPaymentId,
                            latestPayment.AmountPaise,
                            latestPayment.AmountInr,
                            latestPayment.Currency,
                            latestPayment.PaymentStatus,
                            latestPayment.VerificationStatus,
                            latestPayment.FailureReason,
                            latestPayment.CreatedAt,
                            latestPayment.PaidAt
                        };
                    }
                }
                catch
                {
                    onboardingPayment = null;
                }
            }

            return Ok(new
            {
                user = new
                {
                    user.Id,
                    user.FullName,
                    user.Email,
                    user.PhoneNumber,
                    user.VendorId,
                    user.CreatedOn,
                    roles = user.Roles.Select(r => r.Role.Name).ToList(),
                    roleIds = user.Roles.Select(r => r.RoleId).ToList(),
                    customerGroups = user.CustomerGroups.Select(g => g.CustomerGroup.Name).ToList(),
                    customerGroupIds = user.CustomerGroups.Select(g => g.CustomerGroupId).ToList()
                },
                vendor,
                onboardingPayment,
                profile,
                business,
                licensing,
                operational,
                financial,
                support
            });
        }

        [Authorize(Roles = "admin")]
        [HttpPut("{id}/details")]
        public async Task<IActionResult> UpdateUserDetails(long id, [FromBody] AdminUpdateUserDetailsRequest model)
        {
            if (model == null)
            {
                return BadRequest(new { error = "Invalid payload." });
            }

            var user = await _userRepository.Query()
                .Include(x => x.Roles)
                .Include(x => x.CustomerGroups)
                .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);

            if (user == null)
            {
                return NotFound(new { error = "User not found." });
            }

            using var transaction = _userRepository.BeginTransaction();
            try
            {
            if (model.User != null)
            {
                user.FullName = model.User.FullName ?? user.FullName;
                user.Email = model.User.Email ?? user.Email;
                user.NormalizedEmail = string.IsNullOrWhiteSpace(user.Email) ? user.NormalizedEmail : user.Email.ToUpperInvariant();
                user.PhoneNumber = model.User.PhoneNumber;
                user.VendorId = model.User.VendorId;
                user.LatestUpdatedOn = DateTimeOffset.Now;

                var roleIds = model.User.RoleIds ?? new System.Collections.Generic.List<long>();
                var groupIds = model.User.CustomerGroupIds ?? new System.Collections.Generic.List<long>();
                AddOrDeleteRoles(new UserForm { RoleIds = roleIds }, user);
                AddOrDeleteCustomerGroups(new UserForm { CustomerGroupIds = groupIds }, user);
                await _userRepository.SaveChangesAsync();
            }

            if (model.Profile != null)
            {
                var profile = await _profileRepository.Query().FirstOrDefaultAsync(x => x.CoreUserId == id);
                if (profile == null)
                {
                    profile = new Profile
                    {
                        CoreUserId = id,
                        CreatedOn = DateTime.UtcNow
                    };
                    _profileRepository.Add(profile);
                }

                profile.FullName = model.Profile.FullName ?? model.User?.FullName ?? profile.FullName;
                profile.Email = model.Profile.Email ?? model.User?.Email ?? profile.Email;
                profile.Phone = model.Profile.Phone ?? model.User?.PhoneNumber ?? profile.Phone;
                profile.Age = model.Profile.Age;
                profile.Gender = model.Profile.Gender;
                if (model.Profile.ProfilePic != null)
                {
                    profile.ProfilePic = model.Profile.ProfilePic;
                }
                await _profileRepository.SaveChangesAsync();
            }

            if (model.Vendor != null && user.VendorId.HasValue)
            {
                var vendor = await _vendorRepository.Query()
                    .FirstOrDefaultAsync(x => x.Id == user.VendorId.Value && !x.IsDeleted);
                if (vendor != null)
                {
                    vendor.Name = string.IsNullOrWhiteSpace(model.Vendor.Name) ? vendor.Name : model.Vendor.Name.Trim();
                    vendor.Email = model.Vendor.Email;
                    if (!string.IsNullOrWhiteSpace(model.Vendor.Status))
                    {
                        vendor.Status = model.Vendor.Status.Trim();
                        vendor.IsActive = string.Equals(vendor.Status, "Active", StringComparison.OrdinalIgnoreCase);
                    }
                    vendor.RejectionReason = string.Equals(vendor.Status, "Rejected", StringComparison.OrdinalIgnoreCase)
                        ? model.Vendor.RejectionReason
                        : null;
                    vendor.LatestUpdatedOn = DateTimeOffset.Now;
                    await _vendorRepository.SaveChangesAsync();
                }
            }

            if (model.Business != null)
            {
                string NullIfBlank(string v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

                if (string.IsNullOrWhiteSpace(model.Business.ShopName) ||
                    string.IsNullOrWhiteSpace(model.Business.OwnerName) ||
                    string.IsNullOrWhiteSpace(model.Business.Village) ||
                    string.IsNullOrWhiteSpace(model.Business.Tehsil) ||
                    string.IsNullOrWhiteSpace(model.Business.District) ||
                    string.IsNullOrWhiteSpace(model.Business.State) ||
                    string.IsNullOrWhiteSpace(model.Business.Pincode))
                {
                    return BadRequest(new { error = "Please fill all required Shop & Business Details fields." });
                }

                var business = await _businessRepository.Query()
                    .OrderByDescending(x => x.Id)
                    .FirstOrDefaultAsync(x => x.UserId == id);
                if (business == null)
                {
                    business = new BusinessInformation
                    {
                        UserId = id,
                        VendorId = user.VendorId ?? 0
                    };
                    _businessRepository.Add(business);
                }

                business.ShopName = NullIfBlank(model.Business.ShopName);
                business.OwnerName = NullIfBlank(model.Business.OwnerName);
                business.ContactNumberPrimary = NullIfBlank(model.Business.ContactNumberPrimary);
                business.ContactNumberAlternate = NullIfBlank(model.Business.ContactNumberAlternate);
                business.Email = NullIfBlank(model.Business.Email);
                business.Village = NullIfBlank(model.Business.Village);
                business.Tehsil = NullIfBlank(model.Business.Tehsil);
                business.District = NullIfBlank(model.Business.District);
                business.State = NullIfBlank(model.Business.State);
                business.Pincode = NullIfBlank(model.Business.Pincode);
                await _businessRepository.SaveChangesAsync();

                var effectiveVendorId = user.VendorId ?? (business.VendorId > 0 ? (long?)business.VendorId : null);
                if (effectiveVendorId.HasValue && effectiveVendorId.Value > 0 && (model.Vendor == null || string.IsNullOrWhiteSpace(model.Vendor.Name)))
                {
                    var vendor = await _vendorRepository.Query()
                        .FirstOrDefaultAsync(x => x.Id == effectiveVendorId.Value && !x.IsDeleted);
                    if (vendor != null)
                    {
                        if (!string.IsNullOrWhiteSpace(business.ShopName))
                        {
                            vendor.Name = business.ShopName;
                            vendor.Slug = _entityService.ToSafeSlug(vendor.Name.ToLowerInvariant().Replace(" ", "-"), vendor.Id, "Vendor");
                            _entityService.Update(vendor.Name, vendor.Slug, vendor.Id, "Vendor");
                        }
                        if (!string.IsNullOrWhiteSpace(business.Email))
                        {
                            vendor.Email = business.Email;
                        }
                        vendor.LatestUpdatedOn = DateTimeOffset.Now;
                        await _vendorRepository.SaveChangesAsync();
                    }
                }
            }

            if (model.Licensing != null)
            {
                var licensing = await _licensingRepository.Query()
                    .Include(x => x.Licenses).ThenInclude(l => l.LicenseDocument)
                    .Include(x => x.Licenses).ThenInclude(l => l.AdditionalDocuments)
                    .FirstOrDefaultAsync(x => x.SupplierProfileId == id);

                if (licensing == null)
                {
                    licensing = new LicensingCompliance { SupplierProfileId = id };
                    _licensingRepository.Add(licensing);
                }

                licensing.GSTNumber = model.Licensing.GSTNumber;
                licensing.PANNumber = model.Licensing.PANNumber;

                if (model.Licensing.Licenses != null)
                {
                    var incomingIds = model.Licensing.Licenses.Where(l => l.Id > 0).Select(l => l.Id).ToHashSet();
                    var toRemove = licensing.Licenses.Where(l => !incomingIds.Contains(l.Id)).ToList();
                    foreach (var rem in toRemove)
                    {
                        foreach (var doc in rem.AdditionalDocuments.ToList())
                        {
                            _additionalDocumentRepository.Remove(doc);
                        }
                        licensing.Licenses.Remove(rem);
                        _licenseRepository.Remove(rem);
                    }

                    foreach (var licVm in model.Licensing.Licenses)
                    {
                        var lic = licVm.Id > 0
                            ? licensing.Licenses.FirstOrDefault(l => l.Id == licVm.Id)
                            : null;

                        if (lic == null)
                        {
                            lic = new License();
                            licensing.Licenses.Add(lic);
                        }

                        lic.LicenseType = licVm.LicenseType;
                        lic.LicenseNumber = licVm.LicenseNumber;
                        lic.StartDate = licVm.StartDate;
                        lic.ExpiryDate = licVm.ExpiryDate;

                        if (licVm.LicenseDocument != null && (!string.IsNullOrWhiteSpace(licVm.LicenseDocument.FileUrl) || !string.IsNullOrWhiteSpace(licVm.LicenseDocument.FileName)))
                        {
                            if (lic.LicenseDocument == null)
                            {
                                lic.LicenseDocument = new LicenseDocument();
                            }
                            lic.LicenseDocument.FileName = licVm.LicenseDocument.FileName;
                            lic.LicenseDocument.FileUrl = licVm.LicenseDocument.FileUrl;
                        }
                        else if (licVm.LicenseDocument == null)
                        {
                            lic.LicenseDocument = null;
                        }

                        if (licVm.AdditionalDocuments != null)
                        {
                            foreach (var existingDoc in lic.AdditionalDocuments.ToList())
                            {
                                _additionalDocumentRepository.Remove(existingDoc);
                            }
                            lic.AdditionalDocuments.Clear();
                            foreach (var docVm in licVm.AdditionalDocuments)
                            {
                                if (string.IsNullOrWhiteSpace(docVm.FileUrl) && string.IsNullOrWhiteSpace(docVm.FileName))
                                {
                                    continue;
                                }
                                lic.AdditionalDocuments.Add(new AdditionalDocument
                                {
                                    DocumentType = docVm.DocumentType,
                                    FileName = docVm.FileName,
                                    FileUrl = docVm.FileUrl
                                });
                            }
                        }
                    }
                }

                await _licensingRepository.SaveChangesAsync();
            }

            if (model.Operational != null)
            {
                if (!model.Operational.YearsInBusiness.HasValue || model.Operational.YearsInBusiness.Value < 1)
                {
                    return BadRequest(new { error = "Years in Business must be at least 1." });
                }

                var operational = await _operationalRepository.Query()
                    .Include(x => x.ServiceAreas)
                    .Include(x => x.CompanyTieups)
                    .FirstOrDefaultAsync(x => x.SupplierProfileId == id);

                if (operational == null)
                {
                    operational = new OperationalDetails { SupplierProfileId = id };
                    _operationalRepository.Add(operational);
                }

                operational.YearsInBusiness = model.Operational.YearsInBusiness;
                operational.DeliveryServiceAvailable = model.Operational.DeliveryServiceAvailable;
                operational.AvgMonthlySalesVolume = string.IsNullOrWhiteSpace(model.Operational.AvgMonthlySalesVolume) ? null : model.Operational.AvgMonthlySalesVolume.Trim();

                if (model.Operational.ServiceAreas != null)
                {
                    foreach (var existingArea in operational.ServiceAreas.ToList())
                    {
                        _serviceAreaRepository.Remove(existingArea);
                    }
                    operational.ServiceAreas.Clear();
                    foreach (var area in model.Operational.ServiceAreas.Where(s => !string.IsNullOrWhiteSpace(s)))
                    {
                        operational.ServiceAreas.Add(new ServiceArea { PlaceName = area.Trim() });
                    }
                }

                if (model.Operational.CompanyTieups != null)
                {
                    foreach (var existingTieup in operational.CompanyTieups.ToList())
                    {
                        _companyTieupRepository.Remove(existingTieup);
                    }
                    operational.CompanyTieups.Clear();
                    foreach (var tieup in model.Operational.CompanyTieups.Where(c => !string.IsNullOrWhiteSpace(c)))
                    {
                        operational.CompanyTieups.Add(new CompanyTieup { Name = tieup.Trim() });
                    }
                }

                await _operationalRepository.SaveChangesAsync();
            }

            if (model.Financial != null)
            {
                var financial = await _financialRepository.Query()
                    .Include(x => x.BankDetails)
                    .FirstOrDefaultAsync(x => x.SupplierProfileId == id);

                if (financial == null)
                {
                    financial = new FinancialPayment { SupplierProfileId = id };
                    _financialRepository.Add(financial);
                }

                financial.UpiAvailable = model.Financial.UpiAvailable;
                financial.CreditFacility = model.Financial.CreditFacility;
                financial.SellingViaZiraat = model.Financial.SellingViaZiraat;

                if (model.Financial.BankDetails != null)
                {
                    foreach (var existingBank in financial.BankDetails.ToList())
                    {
                        _bankDetailsRepository.Remove(existingBank);
                    }
                    financial.BankDetails.Clear();
                    foreach (var bankVm in model.Financial.BankDetails)
                    {
                        if (string.IsNullOrWhiteSpace(bankVm.BankName) && string.IsNullOrWhiteSpace(bankVm.AccountNumber))
                        {
                            continue;
                        }
                        financial.BankDetails.Add(new BankDetails
                        {
                            BankName = bankVm.BankName,
                            AccountHolderName = bankVm.AccountHolderName,
                            AccountNumber = bankVm.AccountNumber,
                            IFSCCode = bankVm.IfscCode,
                            BranchName = bankVm.BranchName,
                            IsActive = bankVm.IsActive
                        });
                    }
                }

                await _financialRepository.SaveChangesAsync();
            }

            if (model.Support != null)
            {
                if (// !model.Support.DeliveryRange.HasValue || model.Support.DeliveryRange.Value < 1 ||
                    string.IsNullOrWhiteSpace(model.Support.AfterSalesService))
                {
                    await transaction.RollbackAsync();
                    return BadRequest(new { error = "After-Sales Service is required in Support Services." });
                }

                var support = await _supportRepository.Query()
                    .FirstOrDefaultAsync(x => x.SupplierProfileId == id);

                if (support == null)
                {
                    support = new SupportServices { SupplierProfileId = id };
                    _supportRepository.Add(support);
                }

                support.AdvisorySupport = model.Support.AdvisorySupport;
                support.FieldStaffAvailable = model.Support.FieldStaffAvailable;
                support.FieldStaffCount = model.Support.FieldStaffCount;
                support.DeliveryRange = model.Support.DeliveryRange;
                support.ComputerAvailable = model.Support.ComputerAvailable;
                support.AfterSalesService = model.Support.AfterSalesService.Trim();
                await _supportRepository.SaveChangesAsync();
            }

            await transaction.CommitAsync();
            return Ok(new { success = true });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { error = ex.InnerException?.Message ?? ex.Message ?? "Failed to update user details." });
            }
        }

        [Authorize(Roles = "admin")]
        [HttpGet("quick-search")]
        public async Task<IActionResult> QuickSearch(UserSearchOption searchOption)
        {
            var query = _userRepository.Query().Where(x => !x.IsDeleted);
            if (!string.IsNullOrWhiteSpace(searchOption.Name))
            {
                query = query.Where(x => x.FullName.Contains(searchOption.Name));
            }

            if (!string.IsNullOrWhiteSpace(searchOption.Email))
            {
                query = query.Where(x => x.Email.Contains(searchOption.Email));
            }

            var users = await query.Take(5).Select(x => new
            {
                x.Id,
                x.FullName,
                x.Email,
                x.PhoneNumber
            }).ToListAsync();

            return Ok(users);
        }

        [Authorize(Roles = "admin")]
        [HttpPost("grid")]
        public IActionResult List([FromBody] SmartTableParam param)
        {
            var query = _userRepository.Query()
                .Include(x => x.Roles)
                    .ThenInclude(x => x.Role)
                .Include(x => x.CustomerGroups)
                    .ThenInclude(x => x.CustomerGroup)
                .Where(x => !x.IsDeleted);

            if (param.Search.PredicateObject != null)
            {
                dynamic search = param.Search.PredicateObject;

                if (search.Email != null)
                {
                    string email = search.Email;
                    query = query.Where(x => x.Email.Contains(email));
                }

                if (search.FullName != null)
                {
                    string fullName = search.FullName;
                    query = query.Where(x => x.FullName.Contains(fullName));
                }

                if (search.PhoneNumber != null)
                {
                    string phoneNumber = search.PhoneNumber;
                    query = query.Where(x => x.PhoneNumber != null && x.PhoneNumber.Contains(phoneNumber));
                }

                if (search.RoleId != null)
                {
                    long roleId = search.RoleId;
                    query = query.Where(x => x.Roles.Any(r => r.RoleId == roleId));
                }

                if (search.CustomerGroupId != null)
                {
                    long customerGroupId = search.CustomerGroupId;
                    query = query.Where(x => x.CustomerGroups.Any(g => g.CustomerGroupId == customerGroupId));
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

            var users = query.ToSmartTableResultNoProjection(
                param,
                user => new
                {
                    user.Id,
                    user.Email,
                    user.PhoneNumber,
                    user.FullName,
                    user.CreatedOn,
                    Roles = user.Roles.Select(x => x.Role.Name),
                    CustomerGroups = user.CustomerGroups.Select(x => x.CustomerGroup.Name)
                });

            return new JsonResult(users);
        }

        [Authorize(Roles = "admin")]
        [HttpGet("{id}")]
        public async Task<IActionResult> Get(long id)
        {
            var user = await _userRepository.Query()
                .Include(x => x.Roles)
                .Include(x => x.CustomerGroups)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (user == null)
            {
                return NotFound();
            }

            var model = new UserForm
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                VendorId = user.VendorId,
                RoleIds = user.Roles.Select(x => x.RoleId).ToList(),
                CustomerGroupIds = user.CustomerGroups.Select(x => x.CustomerGroupId).ToList()
            };

            return new JsonResult(model);
        }

        [Authorize(Roles = "admin")]
        [HttpPost]
        public async Task<IActionResult> Post([FromBody] UserForm model)
        {
            if (ModelState.IsValid)
            {
                var user = new User
                {
                    UserName = model.Email,
                    Email = model.Email,
                    FullName = model.FullName,
                    PhoneNumber = model.PhoneNumber,
                    VendorId = model.VendorId
                };

                AddOrDeleteRoles(model, user);
                AddOrDeleteCustomerGroups(model, user);

                var result = await _userManager.CreateAsync(user, model.Password);
                if (result.Succeeded)
                {
                    return CreatedAtAction(nameof(Get), new { id = user.Id }, null);
                }

                AddErrors(result);
            }

            return BadRequest(ModelState);
        }

        [Authorize(Roles = "admin")]
        [HttpPut("{id}")]
        public async Task<IActionResult> Put(long id, [FromBody] UserForm model)
        {
            if (ModelState.IsValid)
            {
                var user = await _userRepository.Query()
                    .Include(x => x.Roles)
                    .Include(x => x.CustomerGroups)
                    .FirstOrDefaultAsync(x => x.Id == id);

                if (user == null)
                {
                    return NotFound();
                }

                user.Email = model.Email;
                user.UserName = model.Email;
                user.FullName = model.FullName;
                user.PhoneNumber = model.PhoneNumber;
                user.VendorId = model.VendorId;
                AddOrDeleteRoles(model, user);
                AddOrDeleteCustomerGroups(model, user);

                var result = await _userManager.UpdateAsync(user);

                if (result.Succeeded)
                {
                    return Accepted();
                }

                AddErrors(result);
            }

            return BadRequest(ModelState);
        }

        [Authorize(Roles = "admin, customer")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(long id)
        {
            var user = await _userRepository.Query().FirstOrDefaultAsync(x => x.Id == id);
            if (user == null)
            {
                return NotFound();
            }

            var deletedSuffix = $"_deleted_{user.Id}";
            user.IsDeleted = true;
            user.LockoutEnabled = true;
            user.LockoutEnd = DateTime.Now.AddYears(200);
            user.LatestUpdatedOn = DateTimeOffset.Now;
            if (!string.IsNullOrEmpty(user.UserName) && !user.UserName.EndsWith(deletedSuffix, StringComparison.OrdinalIgnoreCase))
            {
                user.UserName += deletedSuffix;
            }
            if (!string.IsNullOrEmpty(user.NormalizedUserName) && !user.NormalizedUserName.EndsWith(deletedSuffix.ToUpperInvariant(), StringComparison.Ordinal))
            {
                user.NormalizedUserName += deletedSuffix.ToUpperInvariant();
            }
            await _userRepository.SaveChangesAsync();

            if (user.VendorId.HasValue)
            {
                var vendorId = user.VendorId.Value;
                var hasOtherActiveUsers = await _userRepository.Query()
                    .AnyAsync(x => x.Id != user.Id && x.VendorId == vendorId && !x.IsDeleted);

                if (!hasOtherActiveUsers)
                {
                    var vendor = await _vendorRepository.Query()
                        .FirstOrDefaultAsync(x => x.Id == vendorId && !x.IsDeleted);
                    if (vendor != null)
                    {
                        vendor.IsDeleted = true;
                        vendor.IsActive = false;
                        vendor.LatestUpdatedOn = DateTimeOffset.Now;
                        await _entityService.Remove(vendor.Id, "Vendor");
                        await _vendorRepository.SaveChangesAsync();
                    }
                }
            }

            return NoContent();
        }

        private void AddOrDeleteRoles(UserForm model, User user)
        {
            foreach (var roleId in model.RoleIds)
            {
                if (user.Roles.Any(x => x.RoleId == roleId))
                {
                    continue;
                }

                var userRole = new UserRole
                {
                    RoleId = roleId,
                    User = user
                };

                user.Roles.Add(userRole);
            }

            var deletedUserRoles = user.Roles
                .Where(userRole => !model.RoleIds.Contains(userRole.RoleId))
                .ToList();

            foreach (var deletedUserRole in deletedUserRoles)
            {
                deletedUserRole.User = null;
                user.Roles.Remove(deletedUserRole);
            }
        }

        private void AddOrDeleteCustomerGroups(UserForm model, User user)
        {
            foreach (var customergroupId in model.CustomerGroupIds)
            {
                if (user.CustomerGroups.Any(x => x.CustomerGroupId == customergroupId))
                {
                    continue;
                }

                var userCustomerGroup = new CustomerGroupUser
                {
                    CustomerGroupId = customergroupId,
                    User = user
                };

                user.CustomerGroups.Add(userCustomerGroup);
            }

            var deletedUserCustomerGroups = user.CustomerGroups
                .Where(userCustomerGroup => !model.CustomerGroupIds.Contains(userCustomerGroup.CustomerGroupId))
                .ToList();

            foreach (var deletedUserCustomerGroup in deletedUserCustomerGroups)
            {
                deletedUserCustomerGroup.User = null;
                user.CustomerGroups.Remove(deletedUserCustomerGroup);
            }
        }

        private void AddErrors(IdentityResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }
    }

    public class AdminUpdateUserDetailsRequest
    {
        public AdminUserBasicDto User { get; set; }
        public AdminProfileDto Profile { get; set; }
        public AdminVendorDto Vendor { get; set; }
        public AdminBusinessDto Business { get; set; }
        public AdminLicensingDto Licensing { get; set; }
        public AdminOperationalDto Operational { get; set; }
        public AdminFinancialDto Financial { get; set; }
        public AdminSupportDto Support { get; set; }
    }

    public class AdminUserBasicDto
    {
        public string FullName { get; set; }
        public string Email { get; set; }
        public string PhoneNumber { get; set; }
        public long? VendorId { get; set; }
        public System.Collections.Generic.List<long> RoleIds { get; set; }
        public System.Collections.Generic.List<long> CustomerGroupIds { get; set; }
    }

    public class AdminProfileDto
    {
        public string FullName { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public int? Age { get; set; }
        public string Gender { get; set; }
        public string ProfilePic { get; set; }
    }

    public class AdminVendorDto
    {
        public string Name { get; set; }
        public string Email { get; set; }
        public string Status { get; set; }
        public string RejectionReason { get; set; }
    }

    public class AdminBusinessDto
    {
        public string ShopName { get; set; }
        public string OwnerName { get; set; }
        public string ContactNumberPrimary { get; set; }
        public string ContactNumberAlternate { get; set; }
        public string Email { get; set; }
        public string Village { get; set; }
        public string Tehsil { get; set; }
        public string District { get; set; }
        public string State { get; set; }
        public string Pincode { get; set; }
    }

    public class AdminLicensingDto
    {
        public string GSTNumber { get; set; }
        public string PANNumber { get; set; }
        public System.Collections.Generic.List<AdminLicenseItemDto> Licenses { get; set; }
    }

    public class AdminLicenseItemDto
    {
        public long Id { get; set; }
        public string LicenseType { get; set; }
        public string LicenseNumber { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public AdminDocDto LicenseDocument { get; set; }
        public System.Collections.Generic.List<AdminDocDto> AdditionalDocuments { get; set; }
    }

    public class AdminDocDto
    {
        public string DocumentType { get; set; }
        public string FileName { get; set; }
        public string FileUrl { get; set; }
    }

    public class AdminOperationalDto
    {
        public int? YearsInBusiness { get; set; }
        public bool DeliveryServiceAvailable { get; set; }
        public string AvgMonthlySalesVolume { get; set; }
        public System.Collections.Generic.List<string> ServiceAreas { get; set; }
        public System.Collections.Generic.List<string> CompanyTieups { get; set; }
    }

    public class AdminFinancialDto
    {
        public bool UpiAvailable { get; set; }
        public bool CreditFacility { get; set; }
        public bool SellingViaZiraat { get; set; }
        public System.Collections.Generic.List<AdminBankDto> BankDetails { get; set; }
    }

    public class AdminBankDto
    {
        public string BankName { get; set; }
        public string AccountHolderName { get; set; }
        public string AccountNumber { get; set; }
        public string IfscCode { get; set; }
        public string BranchName { get; set; }
        public bool IsActive { get; set; }
    }

    public class AdminSupportDto
    {
        public bool AdvisorySupport { get; set; }
        public bool FieldStaffAvailable { get; set; }
        public int? FieldStaffCount { get; set; }
        public int? DeliveryRange { get; set; }
        public bool ComputerAvailable { get; set; }
        public string AfterSalesService { get; set; }
    }
}
