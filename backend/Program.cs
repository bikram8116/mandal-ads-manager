
using MandalAds.Api.Data;
using MandalAds.Api.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// The Meta token endpoint requires credentials in the query string.
builder.Logging.AddFilter(
    "System.Net.Http.HttpClient.IMetaAdsOAuthService",
    LogLevel.None);

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<AdsDbContext>(options =>
    options.UseSqlite("Data Source=mandal-ads.db"));
builder.Services.AddDataProtection();
builder.Services.AddHttpClient<IGoogleAdsOAuthService, GoogleAdsOAuthService>();
builder.Services.AddHttpClient<IGoogleAdsApiService, GoogleAdsApiService>();
builder.Services.AddHttpClient<IMetaAdsOAuthService, MetaAdsOAuthService>();
builder.Services.AddHttpClient<IMetaAdsApiService, MetaAdsApiService>();
builder.Services.AddHttpClient<ILinkedInAdsOAuthService, LinkedInAdsOAuthService>();
builder.Services.AddHttpClient<ILinkedInAdsApiService, LinkedInAdsApiService>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("ReactApp", policy =>
    {
        policy
            .WithOrigins("http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors("ReactApp");

app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<AdsDbContext>();

    db.Database.EnsureCreated();
    db.Database.ExecuteSqlRaw(
        """
        CREATE TABLE IF NOT EXISTS "GoogleAdsConnections" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_GoogleAdsConnections" PRIMARY KEY,
            "EncryptedRefreshToken" TEXT NOT NULL,
            "UpdatedAtUtc" TEXT NOT NULL
        );
        """);
    db.Database.ExecuteSqlRaw(
        """
        CREATE TABLE IF NOT EXISTS "MetaAdsConnections" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_MetaAdsConnections" PRIMARY KEY,
            "EncryptedAccessToken" TEXT NOT NULL,
            "ExpiresAtUtc" TEXT NULL,
            "UpdatedAtUtc" TEXT NOT NULL
        );
        """);
    db.Database.ExecuteSqlRaw(
        """
        CREATE TABLE IF NOT EXISTS "LinkedInAdsConnections" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_LinkedInAdsConnections" PRIMARY KEY,
            "EncryptedAccessToken" TEXT NOT NULL,
            "ExpiresAtUtc" TEXT NOT NULL,
            "UpdatedAtUtc" TEXT NOT NULL
        );
        """);
}

app.Run();
