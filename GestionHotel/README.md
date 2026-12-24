# Horizon — gestion hôtelière

Application ASP.NET Core MVC (.NET 10) avec Entity Framework Core et SQL Server. Le projet contient les opérations de réception et de gestion prévues, avec une base multi-hôtel isolée par `TenantId`.

## Soutenance du 25 décembre

Le profil **Soutenance** utilise la base locale **GestionHotelSoutenance** sur SQL Server Express. Le jeu initial contient 3 hôtels fictifs de Casablanca, 30 chambres, 48 séjours et leurs factures. Le catalogue, les photos et le paiement simulé fonctionnent localement. Le profil utilise sa propre session de connexion et sa propre clé de signature.

### Ouvrir la démonstration

Sur ce poste, la base est prête. Ouvrir [Horizon Soutenance](https://localhost:7390/). Si l’application est arrêtée, lancer depuis le dossier `GestionHotel` ou sélectionner le profil **Soutenance** dans Visual Studio.

```powershell
dotnet run -c Release --launch-profile Soutenance
```

| Accès | Identifiant à Maison Anfa |
|---|---|
| Voyageur | `salma.voyage@example.com` sur [Connexion client](https://localhost:7390/Voyage/Connexion) |
| Réception | `demo1.reception` sur [Accès personnel](https://localhost:7390/Compte/Connexion) |
| Administration | `demo1.admin` sur [Accès personnel](https://localhost:7390/Compte/Connexion) |

Sur ce poste, le mot de passe commun est enregistré dans les secrets utilisateur .NET. Le consulter avant de partager l’écran.

```powershell
dotnet user-secrets list | Select-String '^Soutenance:Password = '
```

### Déroulé de cinq minutes

1. **0:00–1:00 · Catalogue** — Ouvrir Maison Anfa depuis les hébergements. Choisir du 28 au 30 décembre et deux voyageurs. Montrer les photos, le tarif par nuit et le total.
2. **1:00–2:15 · Réservation** — Se connecter comme Salma, choisir **Deluxe Jardin** et la carte de test acceptée. Pour deux nuits à 890 MAD, afficher **1 780 MAD** au total, **534 MAD** d’acompte et **1 246 MAD** de solde. Relever la référence dans **Mes voyages**.
3. **2:15–3:30 · Réception** — Sur un autre profil de navigateur, ouvrir l’espace personnel avec `demo1.reception`. Retrouver la référence dans **Réservations**. Le 25 décembre, utiliser **Arrivées aujourd’hui** pour montrer l’arrivée de Mehdi Rami, puis **Départs aujourd’hui** pour ouvrir le séjour de Sofia Zahraoui et facturer son petit déjeuner au départ.
4. **3:30–5:00 · Vérification SQL** — Dans SSMS, exécuter [suivi-reservation.sql](suivi-reservation.sql) avec la référence relevée. Comparer le statut, l’acompte et le solde à la facture affichée côté réception.

**Réservation de repli** — Le compte Salma possède déjà un séjour confirmé à Maison Anfa, du 28 au 30 décembre, avec un acompte simulé. Ouvrir ce séjour dans **Mes voyages** et reprendre sa référence côté réception.

La répétition a aussi créé la réservation `RES-000049` à Rivage Corniche. Les actions d’arrivée et de départ ont été vérifiées dans cet hôtel pour garder les cas de Maison Anfa disponibles le jour de la soutenance.

### Cas d’utilisation — Réserver une chambre et vérifier l’acompte

**Acteurs** — Salma, voyageuse, et l’agent de réception de Maison Anfa.

**Déclencheur** — Salma souhaite réserver deux nuits pour deux personnes, du 28 au 30 décembre.

**Préconditions** — L’hôtel est public, une chambre est disponible aux dates choisies, Salma est connectée et le paiement simulé est activé sur le profil Soutenance.

| Étape | Action | Résultat attendu |
|---|---|---|
| 1 | Salma recherche à Maison Anfa pour les dates du séjour et choisit **Deluxe Jardin**. | Horizon affiche 890 MAD par nuit, soit 1 780 MAD pour deux nuits. |
| 2 | Elle choisit la carte de test acceptée et valide l’acompte. | Horizon confirme le séjour, enregistre 534 MAD d’acompte et affiche la référence dans **Mes voyages**. |
| 3 | La réception retrouve cette référence dans **Réservations** et ouvre la facture. | La facture est partiellement payée et le solde est de 1 246 MAD. |
| 4 | Dans SSMS, exécuter [suivi-reservation.sql](suivi-reservation.sql) avec la même référence. | Une seule ligne rapproche le séjour, ses chambres, la facture et les paiements confirmés. |

**Variante** — Avec la carte de test refusée, Horizon affiche le refus et conserve le récapitulatif. Aucune nouvelle réservation ni aucun paiement ne sont enregistrés.

**Exemple déjà disponible** — `RES-000016`, Maison Anfa, chambre 201, réservation confirmée. Le script ouvre `GestionHotelSoutenance` et contrôle cette référence par défaut. Pour une réservation créée en direct, remplacer `@Reference` par la référence affichée et comparer les montants à ceux du récapitulatif. La requête agrège les chambres et les règlements séparément, ce qui évite de compter un règlement plusieurs fois lorsqu’un séjour comporte plusieurs chambres.

### Réinstaller sur un autre poste

Avec SQL Server Express et le certificat HTTPS de développement, définir `Soutenance:Password` (10 caractères ou plus) et `Soutenance:SigningKey` (au moins 32 octets aléatoires) via les secrets utilisateur du projet. Depuis `GestionHotel`, préparer la base vide et charger le jeu initial.

```powershell
dotnet dev-certs https --trust
dotnet tool restore
dotnet build -c Release
$db = 'Server=.\SQLEXPRESS;Database=GestionHotelSoutenance;Trusted_Connection=True;TrustServerCertificate=True'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Soutenance__Enabled = 'true'
dotnet tool run dotnet-ef database update --configuration Release --no-build --connection $db
Remove-Item Env:ASPNETCORE_ENVIRONMENT, Env:Soutenance__Enabled
dotnet run -c Release --no-build --launch-profile Soutenance -- --seed-demo
dotnet run -c Release --no-build --launch-profile Soutenance
```

Le chargement s’effectue dans une transaction sur `GestionHotelSoutenance`. Les relances conservent les données déjà chargées. Les dates sont relatives au jour du premier chargement.

## Démarrage

1. Installer le SDK .NET 10 et SQL Server (LocalDB, SQL Server Express ou une instance SQL Server), puis ouvrir `GestionHotel.slnx`.
2. Dans `appsettings.json`, adapter `ConnectionStrings:HotelDb` au nom de serveur affiché dans SSMS. Par défaut, la connexion vise `localhost\SQLEXPRESS` et une base `GestionHotel`.
3. Depuis le dossier `GestionHotel`, appliquer la migration initiale et démarrer l’application :

   ```powershell
   dotnet user-secrets set "Jwt:SigningKey" "REMPLACEZ-PAR-UNE-CLE-SECRETE-ALEATOIRE-DE-32-OCTETS-MINIMUM"
   dotnet tool restore
   dotnet tool run dotnet-ef database update
   dotnet run --launch-profile https
   ```

4. Ouvrir l’adresse HTTPS indiquée par `dotnet run`, créer l’espace hôtel et le compte Admin. Dans SSMS, actualiser les bases pour voir `GestionHotel`.

La clé JWT ci-dessus est un exemple à remplacer par une valeur aléatoire propre à votre installation. En production, définir `Jwt__SigningKey` dans la configuration sécurisée du serveur. L'authentification nécessite HTTPS. Le catalogue public se trouve à `/Hotels` et n'affiche que les hôtels dont `IsPublic` vaut 1 ; les hôtels existants restent privés après migration.

Le jeu complet de démonstration est chargé par le profil **Soutenance**, décrit ci-dessus.

Pour une autre instance, par exemple SQL Server Express, remplacez le serveur dans la chaîne de connexion par le nom de l’instance utilisé dans SSMS, par exemple `localhost\SQLEXPRESS`. Les identifiants de connexion SQL ne doivent pas être enregistrés dans le dépôt; utilisez les secrets utilisateur .NET ou les variables d’environnement en cas d’authentification SQL.

## Voyageurs et paiement

Ouvrir https://localhost:7290/ avec le profil https. Le compte client utilise un e-mail. Le personnel utilise /Compte/Connexion et un nom utilisateur.
### Simulation locale

En Development, Payments:Simulate vaut true. Dans Réserver, choisir la carte fictive acceptée ou refusée. Seul le succès enregistre la réservation et son acompte de 30 %. Une annulation avant le jour d’arrivée rembourse le paiement simulé immédiatement. Les statistiques de démonstration incluent les paiements simulés confirmés.

Dans Mon hôtel, un administrateur peut publier son établissement et choisir sa photo. Dans Chambres > Types de chambre, il peut modifier le prix et la photo de chaque catégorie. Les fichiers JPG, PNG ou WebP (5 Mo, 24 mégapixels maximum) sont enregistrés sous wwwroot/uploads par hôtel. Ces photos sont accessibles par URL. Le personnel peut changer la disponibilité des chambres libres et gérer les séjours. Seuls les administrateurs voient les indicateurs financiers.

Voir [le schéma PlantUML](GestionHotel.puml) et [le guide](GUIDE_PROJET.txt).

### Stripe facultatif

Pour tester Stripe, définir Payments:Simulate à false dans les secrets utilisateur. Lancer Stripe CLI et laisser la commande active.

    stripe listen --forward-to https://localhost:7290/stripe/webhook --skip-verify

Dans les secrets utilisateur, définir Stripe:SecretKey (sk_test_…) et Stripe:WebhookSecret (whsec_… fourni par Stripe CLI). Si le port change, adapter aussi Stripe:Origin. Redémarrer et utiliser une carte de test. Sans configuration, le récapitulatif reste accessible et le paiement est désactivé. Une option abandonnée expire après 35 minutes. Le serveur vérifie les expirations et remboursements toutes les 30 secondes. Vérifier les échecs dans Stripe.

Test SQL Express avec Stripe simulé et base temporaire — `dotnet run --project ../HotelChecks -c Release`.

Dans SSMS pour suivre les séjours clients

    SELECT r.Id,r.TenantId,r.CustomerId,r.Status,r.Deposit,r.RefundStatus,p.Amount,p.Status
    FROM dbo.Reservations r JOIN dbo.Invoices i ON i.ReservationId=r.Id
    LEFT JOIN dbo.Payments p ON p.InvoiceId=i.Id WHERE r.CustomerId IS NOT NULL;

## Fonctions

### Données d'exemple

Après avoir appliqué la migration et créé votre compte hôtel dans l'application, ouvrez `sample-data.sql` dans SSMS connecté à la même instance et à la base `GestionHotel`. Remplacez `REPLACE_ME` par votre nom d'utilisateur de connexion, puis exécutez le script. Il ajoute deux chambres, deux clients, deux services et une réservation pour votre hôtel. Connectez-vous avec ce compte pour les voir et les modifier dans l'application ; actualisez les tables dans SSMS pour voir les changements. Le script refuse de s'exécuter si la chambre `DEMO-101` existe déjà pour cet hôtel et ne modifie pas les données existantes.

Pour vérifier les modifications, par exemple : `SELECT * FROM dbo.Guests;`. Si la base ne figure pas dans SSMS, vérifiez que le nom de serveur et la base correspondent à `ConnectionStrings:HotelDb` dans `appsettings.json` (ou à la configuration qui la remplace).

- Hôtels indépendants avec comptes `Admin` et `Personnel` et données filtrées par hôtel.
- Types et chambres, recherche de disponibilité et réservations multi-chambres.
- Clients, séjours, arrivée/départ et services facturés au départ.
- Factures en MAD, acomptes, paiements partiels et solde restant.
- Personnel avec fonction, date d’embauche et salaire; administration des comptes réservée à Admin.

Les tarifs sont enregistrés au moment de la réservation. La disponibilité est calculée par les dates de séjour et les réservations actives. Les factures n’ajoutent pas de taxe.

## Galeries et suivi des séjours

Appliquer la migration HotelGalleries avant de démarrer. Dans Mon hôtel ou Chambres > Types de chambre > Modifier les photos et les tarifs, sélectionner plusieurs fichiers locaux et enregistrer. Choisir la couverture parmi les photos enregistrées. Cocher Supprimer ou utiliser Remplacer puis enregistrer pour confirmer. Les images du dossier images partagées entre hôtels restent intactes. Sauvegarder wwwroot/uploads avec la base.

Dans Mes voyages, ouvrir la référence RES pour retrouver les paiements et le détail du séjour. La réception peut rechercher une fiche par nom, e-mail, téléphone ou CIN. Les réservations successives du même compte réutilisent la fiche du même hôtel.

Arrivée prévue et Départ prévu suivent la date locale du serveur. Une réservation confirmée sans arrivée passe à Non présentée dès le lendemain au démarrage ou lors de la vérification périodique toutes les 30 secondes. La chambre est libérée. Cette opération laisse les factures et les paiements intacts. Un séjour déjà commencé nécessite un départ manuel.
