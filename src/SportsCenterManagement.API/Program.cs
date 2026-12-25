using Microsoft.AspNetCore.HttpOverrides;
using SportsCenterManagement.API.Extensions;
using SportsCenterManagement.API.Middlewares;
using SportsCenterManagement.API.Realtime;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Infrastructure.Extensions;
using SportsCenterManagement.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// ── Services ─────────────────────────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddRbacAuthorization();
builder.Services.AddSwaggerWithJwt();

builder.Services.AddApplicationServices(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddBackgroundJobs();

// Chạy sau reverse proxy (Render/Cloud Run…) — lấy đúng scheme/HTTPS và IP client cho audit log.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

// ── Realtime (SignalR): mọi thay đổi dữ liệu được đẩy tới trình duyệt ─────────
builder.Services.AddSignalR();
builder.Services.AddSingleton<IRealtimePublisher, SignalRRealtimePublisher>();

builder.Services.AddCors(options =>
    options.AddPolicy("Frontend", policy => policy
        .WithOrigins(
            builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials()));

// ── Build ─────────────────────────────────────────────────────────────────────
var app = builder.Build();

app.UseForwardedHeaders();

// Google Sign-In popup dùng postMessage — COOP: same-origin sẽ chặn nó.
// Đặt unsafe-none để popup có thể giao tiếp với opener.
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["Cross-Origin-Opener-Policy"] = "unsafe-none";
    await next();
});

await ReceptionistSchemaInitializer.EnsureSchemaAsync(app.Services);

// Swagger luôn bật để chạy app là xem/test API được ngay
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Sports Center Management API v1");
    c.RoutePrefix = "swagger";
});

app.UseExceptionHandler();
app.UseStaticFiles();   // wwwroot/ — trang cổng thanh toán giả lập (/mock-gateway/pay.html)
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

// ── Health Check ─────────────────────────────────────────────────────────────
app.MapGet("/api/v1/health", () => Results.Ok(new
{
    status    = "healthy",
    service   = "SportsCenterManagement.API",
    version   = "1.0.0",
    timestamp = DateTimeOffset.UtcNow,
})).AllowAnonymous();

// Mở trang gốc là vào thẳng Swagger
app.MapGet("/", () => Results.Redirect("/swagger"));

app.MapControllers();
app.MapHub<RealtimeHub>(RealtimeHub.Path);
app.Run();
