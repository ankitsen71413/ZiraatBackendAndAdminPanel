using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ECommerce.Module.Core.Data;
using ECommerce.Module.Core.Models;
using ECommerce.Module.Tax.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ECommerce.WebHost.Data
{
    public static class StartupDbSeeder
    {
        public static async Task SeedAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var sp = scope.ServiceProvider;
            var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("StartupDbSeeder");

            try
            {
                var db = sp.GetRequiredService<SimplDbContext>();
                var roleManager = sp.GetRequiredService<RoleManager<Role>>();
                var userManager = sp.GetRequiredService<UserManager<User>>();

                await SeedRolesAsync(roleManager);
                await SeedAdminUserAsync(db, userManager);
                await SeedLocationsAsync(db);
                await SeedTaxesAsync(db);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error occurred while running StartupDbSeeder.");
            }
        }

        private static async Task SeedRolesAsync(RoleManager<Role> roleManager)
        {
            string[] roleNames = { "admin", "customer", "guest", "vendor" };
            foreach (var roleName in roleNames)
            {
                if (!await roleManager.RoleExistsAsync(roleName))
                {
                    await roleManager.CreateAsync(new Role { Name = roleName });
                }
            }
        }

        private static async Task SeedAdminUserAsync(SimplDbContext db, UserManager<User> userManager)
        {
            const string adminEmail = "admin@ECommerce.com";
            const string defaultPassword = "1qazZAQ!";

            // IgnoreQueryFilters / direct lookup in case NormalizedEmail was mixed-case from InitDb
            var admin = await db.Users
                .FirstOrDefaultAsync(u =>
                    u.NormalizedEmail == "ADMIN@ECOMMERCE.COM" ||
                    u.Email == adminEmail);

            if (admin == null)
            {
                admin = new User
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    FullName = "Shop Admin",
                    EmailConfirmed = true,
                    IsDeleted = false,
                    UserGuid = Guid.NewGuid(),
                    CreatedOn = DateTimeOffset.UtcNow,
                    LatestUpdatedOn = DateTimeOffset.UtcNow
                };

                var createResult = await userManager.CreateAsync(admin, defaultPassword);
                if (createResult.Succeeded)
                {
                    await userManager.AddToRoleAsync(admin, "admin");
                }
                return;
            }

            bool dirty = false;
            if (!string.Equals(admin.NormalizedEmail, "ADMIN@ECOMMERCE.COM", StringComparison.Ordinal))
            {
                admin.NormalizedEmail = "ADMIN@ECOMMERCE.COM";
                dirty = true;
            }
            if (!string.Equals(admin.NormalizedUserName, "ADMIN@ECOMMERCE.COM", StringComparison.Ordinal))
            {
                admin.NormalizedUserName = "ADMIN@ECOMMERCE.COM";
                dirty = true;
            }
            if (string.IsNullOrWhiteSpace(admin.SecurityStamp))
            {
                admin.SecurityStamp = Guid.NewGuid().ToString();
                dirty = true;
            }
            if (admin.IsDeleted)
            {
                admin.IsDeleted = false;
                dirty = true;
            }
            if (!admin.EmailConfirmed)
            {
                admin.EmailConfirmed = true;
                dirty = true;
            }
            if (string.IsNullOrWhiteSpace(admin.PasswordHash))
            {
                admin.PasswordHash = userManager.PasswordHasher.HashPassword(admin, defaultPassword);
                dirty = true;
            }

            if (dirty)
            {
                await db.SaveChangesAsync();
            }

            if (!await userManager.IsInRoleAsync(admin, "admin"))
            {
                await userManager.AddToRoleAsync(admin, "admin");
            }
        }

        private static async Task SeedLocationsAsync(SimplDbContext db)
        {
            var country = await db.Set<Country>().FirstOrDefaultAsync(c => c.Id == "IN");
            if (country == null)
            {
                country = new Country("IN")
                {
                    Name = "India",
                    Code3 = "IND",
                    IsBillingEnabled = true,
                    IsShippingEnabled = true,
                    IsCityEnabled = true,
                    IsZipCodeEnabled = true,
                    IsDistrictEnabled = true
                };
                db.Set<Country>().Add(country);
                await db.SaveChangesAsync();
            }

            var statesWithDistricts = new Dictionary<string, string[]>
            {
                ["Jammu and Kashmir"] = new[]
                {
                    "Ganderbal", "Samba", "Reasi", "Kupwara", "Ramban",
                    "Bandipora", "Baramullah", "Srinagar", "Budgam", "Pulwama",
                    "Anantnag", "Doda", "Udhampur", "Poonch", "Rajouri",
                    "Jammu", "Kathua", "Kulgam", "Shopian", "Kishtwar"
                },
                ["Ladakh"] = new[] { "Leh", "Kargil" }
            };

            foreach (var (stateName, districtNames) in statesWithDistricts)
            {
                var state = await db.Set<StateOrProvince>()
                    .FirstOrDefaultAsync(s => s.CountryId == "IN" && s.Name == stateName);

                if (state == null)
                {
                    state = new StateOrProvince
                    {
                        CountryId = "IN",
                        Name = stateName,
                        Type = "Union Territory"
                    };
                    db.Set<StateOrProvince>().Add(state);
                    await db.SaveChangesAsync();
                }

                var existingDistricts = await db.Set<District>()
                    .Where(d => d.StateOrProvinceId == state.Id)
                    .Select(d => d.Name)
                    .ToListAsync();

                var existingSet = new HashSet<string>(existingDistricts, StringComparer.OrdinalIgnoreCase);
                foreach (var districtName in districtNames)
                {
                    if (!existingSet.Contains(districtName))
                    {
                        db.Set<District>().Add(new District
                        {
                            StateOrProvinceId = state.Id,
                            Name = districtName
                        });
                    }
                }
                await db.SaveChangesAsync();
            }
        }

        private static async Task SeedTaxesAsync(SimplDbContext db)
        {
            var gstRates = new (string Name, decimal Rate)[]
            {
                ("GST 0%", 0m),
                ("GST 5%", 5m),
                ("GST 12%", 12m),
                ("GST 18%", 18m)
            };

            foreach (var (name, rate) in gstRates)
            {
                var taxClass = await db.Set<TaxClass>().FirstOrDefaultAsync(t => t.Name == name);
                if (taxClass == null)
                {
                    taxClass = new TaxClass { Name = name };
                    db.Set<TaxClass>().Add(taxClass);
                    await db.SaveChangesAsync();
                }

                var hasRate = await db.Set<TaxRate>()
                    .AnyAsync(r => r.TaxClassId == taxClass.Id && r.CountryId == "IN");

                if (!hasRate)
                {
                    db.Set<TaxRate>().Add(new TaxRate
                    {
                        TaxClassId = taxClass.Id,
                        CountryId = "IN",
                        Rate = rate
                    });
                    await db.SaveChangesAsync();
                }
            }
        }
    }
}
