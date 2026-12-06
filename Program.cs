// PostgreSQL DateTime uyumluluğu
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

// Session desteği
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(4);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// ViewComponent için gerekli
builder.Services.AddHttpContextAccessor();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseSession(); // Session middleware

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Project}/{action=Dashboard}/{id?}")
    .WithStaticAssets();

// Veritabanı erişilebilirse otomatik seed kontrolü
try
{
    using var c = new TaskManagerApp.Models.Context();
    if (c.Database.CanConnect())
    {
        TaskManagerApp.Services.DbSeeder.Seed(c);
    }
}
catch
{
    // Veritabanı henüz oluşturulmadıysa uygulama başlangıcını engelleme
}

app.Run();
