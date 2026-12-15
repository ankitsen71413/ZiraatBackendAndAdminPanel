IF OBJECT_ID(N'[Core_VendorOnboardingPayment]', N'U') IS NULL
BEGIN
    CREATE TABLE [Core_VendorOnboardingPayment](
        [Id] bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [VendorId] bigint NOT NULL,
        [RazorpayOrderId] nvarchar(100) NOT NULL,
        [RazorpayPaymentId] nvarchar(100) NULL,
        [RazorpaySignature] nvarchar(256) NULL,
        [AmountPaise] bigint NOT NULL,
        [AmountInr] decimal(18,2) NOT NULL,
        [Currency] nvarchar(10) NOT NULL,
        [PaymentStatus] nvarchar(32) NOT NULL,
        [VerificationStatus] nvarchar(32) NOT NULL,
        [WebhookEventId] nvarchar(100) NULL,
        [WebhookPayload] nvarchar(max) NULL,
        [FailureReason] nvarchar(500) NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [PaidAt] datetimeoffset NULL,
        CONSTRAINT [FK_Core_VendorOnboardingPayment_Core_Vendor_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [Core_Vendor]([Id]) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX [IX_Core_VendorOnboardingPayment_RazorpayOrderId] ON [Core_VendorOnboardingPayment]([RazorpayOrderId]);
    CREATE INDEX [IX_Core_VendorOnboardingPayment_VendorId] ON [Core_VendorOnboardingPayment]([VendorId]);
END
GO
