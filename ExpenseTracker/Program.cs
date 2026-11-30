using System.IO.Compression;
using ExpenseTracker.Data;
using ExpenseTracker.Middleware;
using ExpenseTracker.Models;
using ExpenseTracker.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("appsettings.Secrets.json", optional: true, reloadOnChange: true);

builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});

builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});

builder.Services.Configure<GzipCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});

ConfigureDataProtection(builder.Services, builder.Environment.ContentRootPath);

builder.Services.AddControllersWithViews(options =>
{
    options.ModelBinderProviders.Insert(0, new ExpenseTracker.Binders.InvariantDecimalModelBinderProvider());
});

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.Configure<GeminiSettings>(builder.Configuration.GetSection("Gemini"));
builder.Services.AddHttpClient<ReceiptScannerService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<PinSecurityService>();
builder.Services.AddHostedService<NotificationBackgroundService>();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(12);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
string? syncfusionLicenseKey = builder.Configuration["Syncfusion:LicenseKey"];
if (!string.IsNullOrWhiteSpace(syncfusionLicenseKey))
{
    Syncfusion.Licensing.SyncfusionLicenseProvider.RegisterLicense(syncfusionLicenseKey);
}

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    dbContext.Database.Migrate();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseResponseCompression();
app.UseHttpsRedirection();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        context.Context.Response.Headers.CacheControl = "public,max-age=604800";
    }
});

app.UseRouting();
app.UseSession();
app.UseMiddleware<PinLockMiddleware>();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

app.Run();

static void ConfigureDataProtection(IServiceCollection services, string contentRootPath)
{
    string keysDirectoryPath = Path.Combine(contentRootPath, "App_Data", "DataProtectionKeys");
    try
    {
        Directory.CreateDirectory(keysDirectoryPath);
        services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(keysDirectoryPath))
            .SetApplicationName("ExpenseTracker");
    }
    catch
    {
        services.AddDataProtection().SetApplicationName("ExpenseTracker");
    }
}