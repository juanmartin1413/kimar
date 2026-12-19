using System.Text;
using KimarApi.Data;
using KimarApi.Data.Seed;
using KimarApi.Services;
using KimarApi.Services.Facturacion;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ── Database ──────────────────────────────────────────────────────────────────
var connectionString = Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? builder.Configuration.GetConnectionString("DefaultConnection")!;

// Railway provides postgres:// URI; Npgsql needs Host= style
if (connectionString.StartsWith("postgres://") || connectionString.StartsWith("postgresql://"))
{
    var uri = new Uri(connectionString);
    var userInfo = uri.UserInfo.Split(':');
    connectionString = $"Host={uri.Host};Port={uri.Port};Database={uri.AbsolutePath.TrimStart('/')};Username={userInfo[0]};Password={userInfo[1]};SSL Mode=Require;Trust Server Certificate=true";
}

builder.Services.AddDbContext<KimarDbContext>(opt =>
    opt.UseNpgsql(connectionString));

// ── JWT Auth ──────────────────────────────────────────────────────────────────
var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET")
    ?? builder.Configuration["Jwt:Secret"]!;
var jwtIssuer = builder.Configuration["Jwt:Issuer"]!;
var jwtAudience = builder.Configuration["Jwt:Audience"]!;

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.EventsType = typeof(UsuarioJwtEvents);
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddScoped<UsuarioJwtEvents>();

// ── Services ──────────────────────────────────────────────────────────────────
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<ComisionService>();
builder.Services.AddScoped<StockService>();
builder.Services.AddScoped<VentaService>();
builder.Services.AddScoped<AnulacionService>();
builder.Services.AddScoped<FormaPagoProveedorService>();
builder.Services.AddScoped<CompraService>();
builder.Services.AddScoped<AdjuntoService>();
builder.Services.AddScoped<EntregaService>();
builder.Services.AddScoped<FiscalConfig>();
builder.Services.AddScoped<ConfiguracionFiscalService>();
builder.Services.AddScoped<FacturacionService>();
builder.Services.AddScoped<FiscalProcessor>();
builder.Services.AddScoped<FiscalPdf>();
builder.Services.AddHttpClient<IArcaClient, ArcaClient>(client => client.Timeout = TimeSpan.FromSeconds(45));
builder.Services.AddHostedService<FiscalWorker>();
builder.Services.AddScoped<EnviosComprobantes>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpClient(nameof(ZohoMail)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton<ICorreoFiscal, ZohoMail>();
builder.Services.AddHostedService<CorreoFiscalWorker>();

// ── CORS ──────────────────────────────────────────────────────────────────────
var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:3000"];

builder.Services.AddCors(opt =>
    opt.AddDefaultPolicy(policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()));

// ── Swagger ───────────────────────────────────────────────────────────────────
builder.Services.AddControllers()
    .AddJsonOptions(o =>
        o.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "KIMAR API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            []
        }
    });
});

// ─────────────────────────────────────────────────────────────────────────────
var app = builder.Build();

// ── Auto-migrate + seed on startup ───────────────────────────────────────────
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<KimarDbContext>();
    db.Database.Migrate();
    await SeedData.InitializeAsync(db);
}

// ── Middleware ────────────────────────────────────────────────────────────────
// UseExceptionHandler clears response headers before regenerating the error response, so a plain
// unhandled exception would otherwise strip the CORS headers UseCors already set — the browser then
// reports a generic "Failed to fetch" instead of a readable error. Re-apply the CORS header here so
// the real error message reaches the frontend instead of looking like a network failure.
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    var origin = context.Request.Headers.Origin.ToString();
    if (!string.IsNullOrEmpty(origin) && allowedOrigins.Contains(origin))
        context.Response.Headers["Access-Control-Allow-Origin"] = origin;

    var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    if (error is DbUpdateConcurrencyException) {
        context.Response.StatusCode = 409;
        await context.Response.WriteAsJsonAsync(new { error = "La operación cambió. Actualizá la pantalla." });
        return;
    }
    if (error is ComisionException comisionError)
    {
        context.Response.StatusCode = comisionError.Status;
        await context.Response.WriteAsJsonAsync(new { error = comisionError.Message });
        return;
    }
    if (error is FiscalException fiscalError)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { error = fiscalError.Message });
        return;
    }
    Console.Error.WriteLine(error);

    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    context.Response.ContentType = "application/json";
    await context.Response.WriteAsync("""{"error":"Ocurrió un error interno. Intentá nuevamente."}""");
}));

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/health", () => Results.Ok(new { status = "ok", timestamp = DateTime.UtcNow }));

app.Run();
