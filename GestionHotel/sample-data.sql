-- Execute in SSMS against the same GestionHotel database used by the app.
-- Replace this value with the username you use to sign in to the app.
DECLARE @Username nvarchar(60) = N'REPLACE_ME';
DECLARE @TenantId int, @UserId int;
SELECT @TenantId = TenantId, @UserId = Id FROM dbo.Users WHERE Username = LOWER(LTRIM(RTRIM(@Username)));
IF @TenantId IS NULL
    THROW 50000, 'Set @Username to an existing application username before running this script.', 1;

SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;
    -- The reserved example room number prevents accidental duplicate imports.
    IF EXISTS (SELECT 1 FROM dbo.Rooms WITH (UPDLOCK, HOLDLOCK) WHERE TenantId = @TenantId AND RoomNumber = N'DEMO-101')
        THROW 50001, 'Example room DEMO-101 already exists for this hotel; no data was added.', 1;

    INSERT dbo.RoomTypes (TenantId, Name, Description, BasePrice, Capacity)
    VALUES (@TenantId, N'Demo - Double', N'Chambre double exemple', 650, 2);
    DECLARE @RoomTypeId int = SCOPE_IDENTITY();
    INSERT dbo.Rooms (TenantId, RoomTypeId, RoomNumber, Floor, Status)
    VALUES (@TenantId, @RoomTypeId, N'DEMO-101', 1, N'Disponible');
    DECLARE @RoomId int = SCOPE_IDENTITY();
    INSERT dbo.Rooms (TenantId, RoomTypeId, RoomNumber, Floor, Status)
    VALUES (@TenantId, @RoomTypeId, N'DEMO-102', 1, N'Disponible');

    INSERT dbo.Guests (TenantId, FirstName, LastName, Email, Phone, IdentityNumber)
    VALUES (@TenantId, N'Salma', N'Exemple', N'salma@example.com', N'0600000001', N'DEMO-001');
    DECLARE @GuestId int = SCOPE_IDENTITY();
    INSERT dbo.Guests (TenantId, FirstName, LastName, Email, Phone, IdentityNumber)
    VALUES (@TenantId, N'Youssef', N'Exemple', N'youssef@example.com', N'0600000002', N'DEMO-002');

    INSERT dbo.Services (TenantId, Name, Description, Price, IsAvailable)
    VALUES (@TenantId, N'Demo - Petit déjeuner', N'Petit déjeuner exemple', 80, 1),
           (@TenantId, N'Demo - Parking', N'Parking exemple', 40, 1);

    DECLARE @Start date = DATEADD(day, 7, CONVERT(date, GETDATE()));
    INSERT dbo.Reservations (TenantId, GuestId, UserId, ReservationDate, CheckInDate, CheckOutDate, ActualCheckIn, ActualCheckOut, Status, TotalAmount)
    VALUES (@TenantId, @GuestId, @UserId, GETUTCDATE(), @Start, DATEADD(day, 2, @Start), NULL, NULL, N'Confirmée', 1300);
    DECLARE @ReservationId int = SCOPE_IDENTITY();
    INSERT dbo.ReservationRooms (TenantId, ReservationId, RoomId, PricePerNight)
    VALUES (@TenantId, @ReservationId, @RoomId, 650);

    COMMIT TRANSACTION;
    PRINT 'Example data added for the selected hotel.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
