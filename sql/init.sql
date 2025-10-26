IF DB_ID('BuyMyHouse') IS NULL
BEGIN
  CREATE DATABASE BuyMyHouse;
END
GO

USE BuyMyHouse;
GO

IF OBJECT_ID('dbo.Listings','U') IS NULL
BEGIN
  CREATE TABLE dbo.Listings (
    ListingId UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    AddressLine1 NVARCHAR(200) NOT NULL,
    City NVARCHAR(100) NOT NULL,
    Price INT NOT NULL,
    Bedrooms INT NOT NULL,
    Bathrooms INT NOT NULL,
    ImageBlobName NVARCHAR(200) NULL,
    IsActive BIT NOT NULL DEFAULT 1
  );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Listings_City_Price' AND object_id=OBJECT_ID('dbo.Listings'))
  CREATE INDEX IX_Listings_City_Price ON dbo.Listings(City, Price);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Listings_Bed' AND object_id=OBJECT_ID('dbo.Listings'))
  CREATE INDEX IX_Listings_Bed ON dbo.Listings(Bedrooms);
GO

IF OBJECT_ID('dbo.ApplicationStatus','U') IS NULL
BEGIN
  CREATE TABLE dbo.ApplicationStatus (
    ApplicationId UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    ApplicantEmail NVARCHAR(200) NOT NULL,
    ListingId UNIQUEIDENTIFIER NOT NULL,
    Status NVARCHAR(50) NOT NULL,
    OfferBlobName NVARCHAR(200) NULL,
    LastUpdatedUtc DATETIME2 NOT NULL
  );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_AppStatus_Status' AND object_id=OBJECT_ID('dbo.ApplicationStatus'))
  CREATE INDEX IX_AppStatus_Status ON dbo.ApplicationStatus(Status);
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Listings WHERE ListingId='00000000-0000-0000-0000-000000000001')
BEGIN
  INSERT INTO dbo.Listings(ListingId,AddressLine1,City,Price,Bedrooms,Bathrooms,IsActive)
  VALUES ('00000000-0000-0000-0000-000000000001','12 Demo Street','Warsaw',750000,3,2,1);
END
GO
