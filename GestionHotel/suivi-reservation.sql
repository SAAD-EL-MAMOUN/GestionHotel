-- Horizon | Soutenance | Vérifier une réservation et son paiement dans SSMS.
USE [GestionHotelSoutenance];
GO

SET NOCOUNT ON;

-- Remplacer cette référence par celle affichée dans « Mes voyages ».
DECLARE @Reference varchar(20) = 'RES-000016';
DECLARE @ReservationId int = TRY_CONVERT(int, SUBSTRING(@Reference, 5, 16));

IF LEFT(@Reference, 4) <> 'RES-' OR @ReservationId IS NULL OR @ReservationId <= 0
    THROW 50001, N'Saisir une référence Horizon valide, par exemple RES-000016.', 1;

SELECT
    CONCAT('RES-', FORMAT(r.Id, 'D6', 'en-US')) AS Reference,
    h.Name AS Hotel,
    CONCAT(g.FirstName, ' ', g.LastName) AS Voyageur,
    CAST(r.CheckInDate AS date) AS Arrivee,
    CAST(r.CheckOutDate AS date) AS Depart,
    chambres.Numeros AS Chambres,
    r.Status AS StatutReservation,
    f.Status AS StatutFacture,
    f.TotalAmount AS TotalFactureMAD,
    r.Deposit AS AcompteReservationMAD,
    COALESCE(p.Encaisse, 0) AS PaiementsConfirmesMAD,
    CASE
        WHEN f.Id IS NULL OR f.Status IN (N'Annulée', N'En attente')
            OR r.Status = N'Non présentée' THEN NULL
        WHEN f.TotalAmount > COALESCE(p.Encaisse, 0) THEN f.TotalAmount - COALESCE(p.Encaisse, 0)
        ELSE 0
    END AS SoldeMAD
FROM dbo.Reservations AS r
JOIN dbo.Tenants AS h ON h.Id = r.TenantId
JOIN dbo.Guests AS g ON g.Id = r.GuestId AND g.TenantId = r.TenantId
LEFT JOIN dbo.Invoices AS f ON f.ReservationId = r.Id AND f.TenantId = r.TenantId
OUTER APPLY (
    SELECT STRING_AGG(c.RoomNumber, N', ') WITHIN GROUP (ORDER BY c.RoomNumber) AS Numeros
    FROM dbo.ReservationRooms AS rc
    JOIN dbo.Rooms AS c ON c.Id = rc.RoomId AND c.TenantId = rc.TenantId
    WHERE rc.ReservationId = r.Id AND rc.TenantId = r.TenantId
) AS chambres
OUTER APPLY (
    SELECT SUM(paiement.Amount) AS Encaisse
    FROM dbo.Payments AS paiement
    WHERE paiement.InvoiceId = f.Id
        AND paiement.TenantId = r.TenantId
        AND paiement.Status = N'Confirmé'
) AS p
WHERE r.Id = @ReservationId;
