using ECommerce.Module.Core.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ECommerce.WebHost.Migrations
{
    [DbContext(typeof(SimplDbContext))]
    [Migration("20261214120000_UpgradeVendorCoverageToMultiPoint")]
    public class UpgradeVendorCoverageToMultiPoint : Migration
    {
        protected override void Up(MigrationBuilder m) => m.Sql(@"
IF OBJECT_ID(N'[Core_VendorCoverageArea]', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Core_VendorCoverageArea_VendorId' AND object_id = OBJECT_ID(N'[Core_VendorCoverageArea]'))
    BEGIN
        DROP INDEX [IX_Core_VendorCoverageArea_VendorId] ON [Core_VendorCoverageArea];
    END

    IF COL_LENGTH(N'Core_VendorCoverageArea', N'IsActive') IS NULL
    BEGIN
        ALTER TABLE [Core_VendorCoverageArea] ADD [IsActive] bit NOT NULL CONSTRAINT [DF_Core_VendorCoverageArea_IsActive] DEFAULT 1;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Core_VendorCoverageArea_VendorId_IsActive' AND object_id = OBJECT_ID(N'[Core_VendorCoverageArea]'))
    BEGIN
        CREATE INDEX [IX_Core_VendorCoverageArea_VendorId_IsActive] ON [Core_VendorCoverageArea]([VendorId], [IsActive]);
    END
END");

        protected override void Down(MigrationBuilder m) => m.Sql(@"
IF OBJECT_ID(N'[Core_VendorCoverageArea]', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Core_VendorCoverageArea_VendorId_IsActive' AND object_id = OBJECT_ID(N'[Core_VendorCoverageArea]'))
    BEGIN
        DROP INDEX [IX_Core_VendorCoverageArea_VendorId_IsActive] ON [Core_VendorCoverageArea];
    END
END");
    }
}
