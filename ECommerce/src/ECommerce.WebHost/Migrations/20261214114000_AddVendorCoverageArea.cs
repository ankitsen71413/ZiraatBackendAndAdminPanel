using ECommerce.Module.Core.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ECommerce.WebHost.Migrations
{
    [DbContext(typeof(SimplDbContext))]
    [Migration("20261214114000_AddVendorCoverageArea")]
    public class AddVendorCoverageArea : Migration
    {
        protected override void Up(MigrationBuilder m) => m.Sql(@"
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
        [CreatedOn] datetimeoffset NOT NULL,
        [LatestUpdatedOn] datetimeoffset NOT NULL,
        CONSTRAINT [FK_Core_VendorCoverageArea_Core_Vendor_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [Core_Vendor]([Id]) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX [IX_Core_VendorCoverageArea_VendorId] ON [Core_VendorCoverageArea]([VendorId]);
END");

        protected override void Down(MigrationBuilder m) => m.Sql(@"
IF OBJECT_ID(N'[Core_VendorCoverageArea]', N'U') IS NOT NULL
BEGIN
    DROP TABLE [Core_VendorCoverageArea];
END");
    }
}
