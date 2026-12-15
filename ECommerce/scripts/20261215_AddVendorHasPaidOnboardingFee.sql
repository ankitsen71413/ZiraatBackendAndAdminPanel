IF COL_LENGTH(N'[Core_Vendor]', N'HasPaidOnboardingFee') IS NULL
BEGIN
    ALTER TABLE [Core_Vendor] ADD [HasPaidOnboardingFee] bit NOT NULL CONSTRAINT [DF_Core_Vendor_HasPaidOnboardingFee] DEFAULT (0);
END
GO

IF OBJECT_ID(N'[Core_VendorOnboardingPayment]', N'U') IS NOT NULL
BEGIN
    UPDATE v
    SET v.[HasPaidOnboardingFee] = 1
    FROM [Core_Vendor] v
    INNER JOIN [Core_VendorOnboardingPayment] p ON p.[VendorId] = v.[Id]
    WHERE p.[VerificationStatus] = N'Verified' AND p.[PaymentStatus] = N'Paid';
END
GO
