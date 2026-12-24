using GestionHotel;
using GestionHotel.Controllers;
using GestionHotel.Models;
using GestionHotel.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

var name="GestionHotelTest_"+Guid.NewGuid().ToString("N");
var opts=new DbContextOptionsBuilder<HotelContext>().UseSqlServer($@"Server=.\SQLEXPRESS;Database={name};Trusted_Connection=True;TrustServerCertificate=True").Options;
await using var db=new HotelContext(opts,new TenantZero());
var stripe=new Stripe.StripeClient("sk_test_mock", httpClient:new Stripe.SystemNetHttpClient(new HttpClient(new Fake())));
BookingPayments Service(HotelContext ctx)=>new(ctx,new ConfigurationBuilder().Build(),stripe);
try
{
    await db.Database.MigrateAsync();
    db.Tenants.Add(new Tenant{Name="Test",IsPublic=true});
    db.Customers.Add(new Customer{Email="test@example.com",FirstName="Test",LastName="Hotel",PasswordHash="unused"});
    await db.SaveChangesAsync();
    db.Rooms.Add(new Room{TenantId=1,RoomNumber="101",RoomType=new RoomType{TenantId=1,Name="Test",BasePrice=650}});
    await db.SaveChangesAsync();
    var s=new Search{Arrivee=DateTime.Today.AddDays(2),Depart=DateTime.Today.AddDays(4)};
    async Task<string> Book(){
        await using var ctx=new HotelContext(opts,new TenantZero());
        return await Service(ctx).Start(1,1,s,130000);
    }
    var results=await Task.WhenAll(Book(),Book());
    if(results.Count(x=>x!=null)!=1)throw new Exception("Room conflict");
    var p=Service(db);
    Fake.State="open";
    await p.Sync("cs_test_mock");
    if(await db.Payments.IgnoreQueryFilters().AnyAsync())throw new Exception("Unpaid");
    Fake.State="paid";
    await p.Sync("cs_test_mock");
    db.ChangeTracker.Clear();
    await p.Sync("cs_test_mock");
    if(await db.Payments.IgnoreQueryFilters().SumAsync(x=>x.Amount)!=390)throw new Exception("Deposit");
    if(await p.Cancel(1,2,null) || !await p.Cancel(1,1,null))throw new Exception("Ownership");
    await p.Reconcile();
    db.ChangeTracker.Clear();
    if(!await s.Available(db).AnyAsync() || (await db.Payments.IgnoreQueryFilters().SingleAsync()).Status!="Remboursé")throw new Exception("Refund");
    Fake.State="expired";
    if(await Book()==null)throw new Exception("New hold");
    await p.Sync("cs_test_next");
    if(!await s.Available(db).AnyAsync())throw new Exception("Expired hold");
    Console.WriteLine("OK: unpaid and expired holds, concurrency, deposit, duplicate event, ownership, refund and release");
}
finally { if(db.Database.GetDbConnection().Database==name)await db.Database.EnsureDeletedAsync(); }

class TenantZero:ITenantContext{public int TenantId=>0;}
class Fake:HttpMessageHandler
{
    public static string State="paid";
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
    {
        var response=request.RequestUri.AbsolutePath.Contains("refunds")
            ? """{"id":"re_test","object":"refund","status":"succeeded"}"""
            : """{"id":"cs_test_mock","object":"checkout.session","url":"https://example.com","client_reference_id":"1","payment_status":"paid","payment_intent":"pi_mock","currency":"mad","amount_total":39000}""";
        if(State=="expired")response="""{"id":"cs_test_next","object":"checkout.session","url":"https://example.com","client_reference_id":"2","status":"expired","payment_status":"unpaid","currency":"mad","amount_total":39000}""";
        if(State=="open")response=response.Replace("paid","unpaid");
        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK){Content=new StringContent(response)});
    }
}