using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ECommerce.Infrastructure.Data;
using ECommerce.Module.Core.Areas.Core.ViewModels;
using ECommerce.Module.Core.Data;
using ECommerce.Module.Core.Extensions;
using ECommerce.Module.Core.Models;
using ECommerce.Module.Core.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Module.Core.Areas.Core.Controllers
{
    [Area("Core")]
    [ApiController]
    [Route("api/core/vendor-coverage")]
    [Authorize(Roles = "admin, vendor, Vendor")]
    public class VendorCoverageController : ControllerBase
    {
        private static volatile bool _tableEnsured;
        private static readonly SemaphoreSlim _tableInitLock = new(1, 1);

        private readonly IRepository<VendorCoverageArea> _coverageRepository;
        private readonly IRepository<Vendor> _vendorRepository;
        private readonly IRepository<BusinessInformation> _businessInfoRepository;
        private readonly IWorkContext _workContext;
        private readonly SimplDbContext _dbContext;
        private readonly IVendorVerificationResetService _verificationResetService;

        public VendorCoverageController(
            IRepository<VendorCoverageArea> coverageRepository,
            IRepository<Vendor> vendorRepository,
            IRepository<BusinessInformation> businessInfoRepository,
            IWorkContext workContext,
            SimplDbContext dbContext,
            IVendorVerificationResetService verificationResetService)
        {
            _coverageRepository = coverageRepository;
            _vendorRepository = vendorRepository;
            _businessInfoRepository = businessInfoRepository;
            _workContext = workContext;
            _dbContext = dbContext;
            _verificationResetService = verificationResetService;
        }

        private async Task EnsureTableExistsAsync()
        {
            if (_tableEnsured) return;

            await _tableInitLock.WaitAsync();
            try
            {
                if (_tableEnsured) return;

                await _dbContext.Database.ExecuteSqlRawAsync(@"
IF OBJECT_ID(N'[Core_VendorCoverageArea]', N'U') IS NULL
BEGIN
    CREATE TABLE [Core_VendorCoverageArea](
        [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [VendorId] bigint NOT NULL,
        [OriginLatitude] decimal(10,7) NOT NULL,
        [OriginLongitude] decimal(10,7) NOT NULL,
        [OriginAddress] nvarchar(500) NOT NULL,
        [ProductDeliveryRadiusKm] decimal(10,2) NOT NULL,
        [ServiceCoverageRadiusKm] decimal(10,2) NOT NULL,
        [IsActive] bit NOT NULL CONSTRAINT [DF_Core_VendorCoverageArea_IsActive] DEFAULT 1,
        [CreatedOn] datetimeoffset NOT NULL,
        [LatestUpdatedOn] datetimeoffset NOT NULL,
        CONSTRAINT [FK_Core_VendorCoverageArea_Core_Vendor_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [Core_Vendor]([Id]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_Core_VendorCoverageArea_VendorId_IsActive] ON [Core_VendorCoverageArea]([VendorId], [IsActive]);
END");

                _tableEnsured = true;
            }
            finally
            {
                _tableInitLock.Release();
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetMyCoveragePoints()
        {
            var (vendorId, authError) = await ResolveAuthenticatedVendorId();
            if (authError != null) return authError;

            return await GetCoveragePointsForVendorAsync(vendorId);
        }

        [Authorize(Roles = "admin")]
        [HttpGet("vendor/{vendorId:long}")]
        public Task<IActionResult> GetVendorCoveragePoints(long vendorId)
        {
            return GetCoveragePointsForVendorAsync(vendorId);
        }

        [HttpPost]
        public async Task<IActionResult> CreateCoveragePoint([FromBody] VendorCoverageAreaRequestVm model)
        {
            var (vendorId, authError) = await ResolveAuthenticatedVendorId();
            if (authError != null) return authError;

            var result = await CreateCoveragePointForVendorAsync(vendorId, model);
            if (result is OkObjectResult)
            {
                await _verificationResetService.ResetByVendorIdAsync(vendorId);
            }
            return result;
        }

        [Authorize(Roles = "admin")]
        [HttpPost("vendor/{vendorId:long}")]
        public Task<IActionResult> CreateVendorCoveragePoint(long vendorId, [FromBody] VendorCoverageAreaRequestVm model)
        {
            return CreateCoveragePointForVendorAsync(vendorId, model);
        }

        [HttpPut("{id:long}")]
        public async Task<IActionResult> UpdateCoveragePoint(long id, [FromBody] VendorCoverageAreaRequestVm model)
        {
            var (vendorId, authError) = await ResolveAuthenticatedVendorId();
            if (authError != null) return authError;

            var result = await UpdateCoveragePointForVendorAsync(vendorId, id, model);
            if (result is OkObjectResult)
            {
                await _verificationResetService.ResetByVendorIdAsync(vendorId);
            }
            return result;
        }

        [Authorize(Roles = "admin")]
        [HttpPut("vendor/{vendorId:long}/{id:long}")]
        public Task<IActionResult> UpdateVendorCoveragePoint(long vendorId, long id, [FromBody] VendorCoverageAreaRequestVm model)
        {
            return UpdateCoveragePointForVendorAsync(vendorId, id, model);
        }

        [HttpPatch("{id:long}/status")]
        public async Task<IActionResult> UpdateCoveragePointStatus(long id, [FromBody] VendorCoverageStatusRequestVm model)
        {
            var (vendorId, authError) = await ResolveAuthenticatedVendorId();
            if (authError != null) return authError;

            var result = await UpdateCoveragePointStatusForVendorAsync(vendorId, id, model);
            if (result is OkObjectResult)
            {
                await _verificationResetService.ResetByVendorIdAsync(vendorId);
            }
            return result;
        }

        [Authorize(Roles = "admin")]
        [HttpPatch("vendor/{vendorId:long}/{id:long}/status")]
        public Task<IActionResult> UpdateVendorCoveragePointStatus(long vendorId, long id, [FromBody] VendorCoverageStatusRequestVm model)
        {
            return UpdateCoveragePointStatusForVendorAsync(vendorId, id, model);
        }

        [HttpDelete("{id:long}")]
        public async Task<IActionResult> DeleteCoveragePoint(long id)
        {
            var (vendorId, authError) = await ResolveAuthenticatedVendorId();
            if (authError != null) return authError;

            var result = await DeleteCoveragePointForVendorAsync(vendorId, id);
            if (result is OkObjectResult)
            {
                await _verificationResetService.ResetByVendorIdAsync(vendorId);
            }
            return result;
        }

        [Authorize(Roles = "admin")]
        [HttpDelete("vendor/{vendorId:long}/{id:long}")]
        public Task<IActionResult> DeleteVendorCoveragePoint(long vendorId, long id)
        {
            return DeleteCoveragePointForVendorAsync(vendorId, id);
        }

        private async Task<IActionResult> GetCoveragePointsForVendorAsync(long vendorId)
        {
            await EnsureTableExistsAsync();

            var items = await _coverageRepository.Query()
                .AsNoTracking()
                .Where(x => x.VendorId == vendorId)
                .OrderBy(x => x.CreatedOn)
                .ThenBy(x => x.Id)
                .ToListAsync();

            return Ok(new
            {
                items = items.Select(MapToVm).ToList()
            });
        }

        private async Task<IActionResult> CreateCoveragePointForVendorAsync(long vendorId, VendorCoverageAreaRequestVm model)
        {
            await EnsureTableExistsAsync();

            var validationError = ValidateRequest(model);
            if (validationError != null) return validationError;

            var vendorExists = await _vendorRepository.Query()
                .AnyAsync(v => v.Id == vendorId && !v.IsDeleted);
            if (!vendorExists)
            {
                return NotFound(new { message = "Vendor account not found." });
            }

            var now = DateTimeOffset.UtcNow;
            var entity = new VendorCoverageArea
            {
                VendorId = vendorId,
                OriginLatitude = model.OriginLatitude,
                OriginLongitude = model.OriginLongitude,
                OriginAddress = model.OriginAddress.Trim(),
                ProductDeliveryRadiusKm = model.ProductDeliveryRadiusKm,
                ServiceCoverageRadiusKm = model.ServiceCoverageRadiusKm,
                IsActive = model.IsActive ?? true,
                CreatedOn = now,
                LatestUpdatedOn = now,
            };

            _coverageRepository.Add(entity);
            await _coverageRepository.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                message = "Coverage point added successfully.",
                data = MapToVm(entity)
            });
        }

        private async Task<IActionResult> UpdateCoveragePointForVendorAsync(long vendorId, long id, VendorCoverageAreaRequestVm model)
        {
            await EnsureTableExistsAsync();

            var validationError = ValidateRequest(model);
            if (validationError != null) return validationError;

            var existing = await _coverageRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == id && x.VendorId == vendorId);

            if (existing == null)
            {
                return NotFound(new { message = "Coverage point not found." });
            }

            existing.OriginLatitude = model.OriginLatitude;
            existing.OriginLongitude = model.OriginLongitude;
            existing.OriginAddress = model.OriginAddress.Trim();
            existing.ProductDeliveryRadiusKm = model.ProductDeliveryRadiusKm;
            existing.ServiceCoverageRadiusKm = model.ServiceCoverageRadiusKm;
            if (model.IsActive.HasValue)
            {
                existing.IsActive = model.IsActive.Value;
            }
            existing.LatestUpdatedOn = DateTimeOffset.UtcNow;

            await _coverageRepository.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                message = "Coverage point updated successfully.",
                data = MapToVm(existing)
            });
        }

        private async Task<IActionResult> UpdateCoveragePointStatusForVendorAsync(long vendorId, long id, VendorCoverageStatusRequestVm model)
        {
            await EnsureTableExistsAsync();

            if (model == null)
            {
                return BadRequest(new { message = "Status payload is required." });
            }

            var existing = await _coverageRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == id && x.VendorId == vendorId);

            if (existing == null)
            {
                return NotFound(new { message = "Coverage point not found." });
            }

            existing.IsActive = model.IsActive;
            existing.LatestUpdatedOn = DateTimeOffset.UtcNow;

            await _coverageRepository.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                message = existing.IsActive
                    ? "Coverage point activated."
                    : "Coverage point deactivated.",
                data = MapToVm(existing)
            });
        }

        private async Task<IActionResult> DeleteCoveragePointForVendorAsync(long vendorId, long id)
        {
            await EnsureTableExistsAsync();

            var existing = await _coverageRepository.Query()
                .FirstOrDefaultAsync(x => x.Id == id && x.VendorId == vendorId);

            if (existing == null)
            {
                return NotFound(new { message = "Coverage point not found." });
            }

            _coverageRepository.Remove(existing);
            await _coverageRepository.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                message = "Coverage point deleted successfully.",
                id
            });
        }

        private async Task<(long vendorId, IActionResult error)> ResolveAuthenticatedVendorId()
        {
            var currentUser = await _workContext.GetCurrentUser();
            if (currentUser == null)
            {
                return (0, Unauthorized(new { message = "Authentication required." }));
            }

            if (currentUser.VendorId.HasValue)
            {
                return (currentUser.VendorId.Value, null);
            }

            var businessVendorId = await _businessInfoRepository.Query()
                .AsNoTracking()
                .Where(b => b.UserId == currentUser.Id && b.VendorId > 0)
                .Select(b => (long?)b.VendorId)
                .FirstOrDefaultAsync();

            if (businessVendorId.HasValue)
            {
                return (businessVendorId.Value, null);
            }

            return (0, StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Authenticated user is not associated with a vendor account."
            }));
        }

        private IActionResult ValidateRequest(VendorCoverageAreaRequestVm model)
        {
            if (model == null || !ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            if (string.IsNullOrWhiteSpace(model.OriginAddress))
            {
                return BadRequest(new { message = "Origin address is required." });
            }

            if (model.ProductDeliveryRadiusKm <= 0 || model.ServiceCoverageRadiusKm <= 0)
            {
                return BadRequest(new { message = "Both product delivery and service coverage radii must be positive values." });
            }

            return null;
        }

        private static VendorCoverageAreaResponseVm MapToVm(VendorCoverageArea entity) =>
            new VendorCoverageAreaResponseVm
            {
                Id = entity.Id,
                VendorId = entity.VendorId,
                OriginLatitude = entity.OriginLatitude,
                OriginLongitude = entity.OriginLongitude,
                OriginAddress = entity.OriginAddress,
                ProductDeliveryRadiusKm = entity.ProductDeliveryRadiusKm,
                ServiceCoverageRadiusKm = entity.ServiceCoverageRadiusKm,
                IsActive = entity.IsActive,
                CreatedOn = entity.CreatedOn.ToString("O"),
                LatestUpdatedOn = entity.LatestUpdatedOn.ToString("O")
            };
    }
}
