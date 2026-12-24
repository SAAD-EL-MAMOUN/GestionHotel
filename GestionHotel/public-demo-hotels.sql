-- Catalogue fictif chargé par Demo.Seed après les migrations EF Core.
IF DB_NAME() <> N'GestionHotelSoutenance' OR @@TRANCOUNT = 0
    THROW 51000, N'Utiliser le profil Soutenance et la commande --seed-demo.', 1;

INSERT dbo.Tenants (Name, Address, Email, CreatedAt, IsPublic, ImageUrl, ExtraPhotos)
VALUES
    (N'Maison Anfa', N'Quartier Anfa, Casablanca', N'anfa@example.com',
        GETUTCDATE(), 1, N'/images/h0.jpg', N'["/images/h2.jpg","/images/h4.jpg"]'),
    (N'Rivage Corniche', N'Aïn Diab, Casablanca', N'rivage@example.com',
        GETUTCDATE(), 1, N'/images/h1.jpg', N'["/images/h3.jpg","/images/h4.jpg"]'),
    (N'Villa des Jardins', N'Quartier Racine, Casablanca', N'jardins@example.com',
        GETUTCDATE(), 1, N'/images/h4.jpg', N'["/images/h2.jpg","/images/h3.jpg"]');

INSERT dbo.RoomTypes (TenantId, Name, Description, BasePrice, Capacity, ImageUrl, Amenities)
SELECT t.Id, r.Name, r.Description, r.BasePrice + hotel.PriceOffset, r.Capacity, r.Photo, r.Amenities
FROM (VALUES (N'Maison Anfa', 0), (N'Rivage Corniche', 140), (N'Villa des Jardins', 70))
    AS hotel(Name, PriceOffset)
JOIN dbo.Tenants t ON t.Name = hotel.Name
CROSS JOIN (VALUES
    (N'Double Confort', N'Chambre calme avec lit queen-size et salle d’eau privative.',
        650, 2, N'/images/h3.jpg', N'Wi-Fi · Climatisation · Lit queen-size'),
    (N'Deluxe Jardin', N'Chambre lumineuse avec coin lecture et vue sur le jardin.',
        890, 2, N'/images/h2.jpg', N'Wi-Fi · Lit king-size · Coin lecture'),
    (N'Suite Terrasse', N'Suite avec salon séparé et espace pour quatre voyageurs.',
        1190, 4, N'/images/h4.jpg', N'Wi-Fi · Salon séparé · Terrasse')
) AS r(Name, Description, BasePrice, Capacity, Photo, Amenities);

INSERT dbo.Rooms (TenantId, RoomTypeId, RoomNumber, Floor, Status)
SELECT t.TenantId, t.Id, r.RoomNumber, r.Floor, N'Disponible'
FROM dbo.RoomTypes t
JOIN (VALUES
    (N'Double Confort', N'101', 1), (N'Double Confort', N'102', 1),
    (N'Double Confort', N'103', 1), (N'Double Confort', N'104', 1),
    (N'Deluxe Jardin', N'201', 2), (N'Deluxe Jardin', N'202', 2), (N'Deluxe Jardin', N'203', 2),
    (N'Suite Terrasse', N'301', 3), (N'Suite Terrasse', N'302', 3), (N'Suite Terrasse', N'303', 3)
) AS r(TypeName, RoomNumber, Floor) ON r.TypeName = t.Name;

INSERT dbo.Services (TenantId, Name, Description, Price, IsAvailable)
SELECT t.Id, s.Name, s.Description, s.Price, 1
FROM dbo.Tenants t
CROSS JOIN (VALUES
    (N'Petit déjeuner', N'Buffet marocain servi de 7 h à 10 h.', 95),
    (N'Parking', N'Place réservée pour la nuit.', 60),
    (N'Transfert aéroport', N'Trajet privé sur réservation.', 280)
) AS s(Name, Description, Price);
