using System.Text.Json.Serialization;
using LoanPortal.API.Extensions;
using LoanPortal.API.Middleware;
using LoanPortal.Infrastructure;
using LoanPortal.Infrastructure.Persistence;
using LoanPortal.Infrastructure.Seeding;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddNeonDotEnv(builder.Environment.ContentRootPath);

// ---- Layers (Clean Architecture: API → Application → Domain, Infrastructure implements Application ports)
builder.Services.AddApplicationLayer(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);

// ---- Security
builder.Services.AddPortalSecurity(builder.Configuration);
builder.Services.AddPortalRateLimiting();
builder.Services.AddCors(o => o.AddPolicy("Frontend", p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>())
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

// ---- Web
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

var app = builder.Build();

// ---- Database bootstrap (Development only by default; production uses migrations)
if (app.Configuration.GetValue("Database:InitializeOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    try
    {
        await scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>().InitializeAsync(new DatabaseInitOptions(
            app.Configuration.GetValue<bool>("Database:SeedDemoData"),
            app.Configuration["Database:BootstrapAdmin:Email"],
            app.Configuration["Database:BootstrapAdmin:Password"]));
    }
    catch (Exception ex)
    {
        // Keep the API running so /api/v1/system/status can explain the problem to the UI.
        app.Logger.LogCritical(ex,
            "Database initialisation failed. Check DATABASE_URL / ConnectionStrings:DefaultConnection and that Neon PostgreSQL is reachable. " +
            "The site will show 'service unavailable' until the database is reachable.");
    }
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<SecurityHeadersMiddleware>();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Enable API documentation in production only when explicitly configured.
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "Harbor Bank Loan Portal API v1");
        o.RoutePrefix = "swagger";
    });
}

// Optional: serve the built React app (npm run build:api copies it into wwwroot).
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
app.Map("/api/{**path}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Not found", detail: "The API endpoint does not exist."))
   .AllowAnonymous();
app.MapFallbackToFile("index.html").AllowAnonymous();

app.Run();

/// <summary>Exposed for integration tests (WebApplicationFactory).</summary>
public partial class Program;
