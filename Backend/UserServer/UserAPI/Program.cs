using Context;
using DTO;
using Entities;
using GrpcClient;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Repository;
using Serilog;
using Serilog.Events;
using Service;
using Service.Interface;
using UserAPI.ExceptionHandlers;
using WebApi.Authentication;

var builder = WebApplication.CreateBuilder(args);

var logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .CreateLogger();

builder.Services.AddSerilog(logger);

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState
                .Where(entry => entry.Value is { Errors.Count: > 0 })
                .ToDictionary(
                    entry => entry.Key,
                    entry => entry.Value!.Errors
                        .Select(error =>
                            error.ErrorMessage.StartsWith("validation.",
                                StringComparison.Ordinal)
                                ? error.ErrorMessage
                                : ErrorCodes.Invalid)
                        .Distinct()
                        .ToArray());

            return new BadRequestObjectResult(new ApiError(
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidationFailed,
                "The request contains invalid data",
                errors));
        };
    });


builder.Services.AddOpenApi();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IEventService, EventService>();
builder.Services.AddScoped<IParticipationService, ParticipationService>();
builder.Services.AddScoped<INotificationService, NotificationService>();

builder.Services.AddScoped<IEventGrpcClient, EventGrpcClient>();
builder.Services.AddScoped<IParticipationGrpcClient, ParticipationGrpcClient>();
builder.Services.AddScoped<INotificationGrpcClient, NotificationGrpcClient>();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<ITokenService, JwtTokenService>();

builder.Services
    .AddGrpcClient<Kin.Events.EventService.EventServiceClient>(options =>
    {
        options.Address = new Uri(
            builder.Configuration["Grpc:EventServer"]
            ?? throw new InvalidOperationException(
                "EventServer address is missing."));
    });

builder.Services
    .AddGrpcClient<Kin.Events.ParticipationService.ParticipationServiceClient>(
        options =>
        {
            options.Address = new Uri(
                builder.Configuration["Grpc:EventServer"]
                ?? throw new InvalidOperationException(
                    "EventServer address is missing."));
        });

builder.Services
    .AddGrpcClient<Kin.Events.NotificationService.NotificationServiceClient>(
        options =>
        {
            options.Address = new Uri(
                builder.Configuration["Grpc:EventServer"]
                ?? throw new InvalidOperationException(
                    "EventServer address is missing."));
        });

var jwtKey = builder.Configuration["Jwt:Key"]
             ?? throw new InvalidOperationException("JWT signing key is missing.");

var jwtIssuer = builder.Configuration["Jwt:Issuer"]
                ?? throw new InvalidOperationException("JWT issuer is missing.");

var jwtAudience = builder.Configuration["Jwt:Audience"]
                  ?? throw new InvalidOperationException("JWT audience is missing.");

var keyBytes = Convert.FromBase64String(jwtKey);

if (keyBytes.Length < 32)
{
    throw new InvalidOperationException("JWT signing key must be at least 32 bytes.");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.Events = new ApiJwtBearerEvents();

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,

            ValidateAudience = true,
            ValidAudience = jwtAudience,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(keyBytes),

            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,

            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options => { options.SwaggerEndpoint("/openapi/v1.json", "SEP3 User API"); });

    using var scope = app.Services.CreateScope();

    var dbContext = scope.ServiceProvider
        .GetRequiredService<AppDbContext>();

    await dbContext.Database.MigrateAsync();
}

if (!app.Environment.IsEnvironment("Testing"))
{
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var connected = await db.Database.CanConnectAsync();
        var connection = db.Database.GetDbConnection();
        if (connected)
        {
            app.Logger.LogInformation("Connected to database {Database} on {Host}", connection.Database,
                connection.DataSource);
        }
        else
        {
            app.Logger.LogCritical("Could not connect to database {Database} on {Host}", connection.Database,
                connection.DataSource);
        }
    }
}

app.UseHttpsRedirection();

// One summary line per request. Must come before UseExceptionHandler so it sees the final status code.
app.UseSerilogRequestLogging(options =>
{
    options.GetLevel = (ctx, _, ex) =>
        ex != null || ctx.Response.StatusCode >= 500
            ? LogEventLevel.Error
            : ctx.Request.Path.StartsWithSegments("/openapi") ||
              ctx.Request.Path.StartsWithSegments("/swagger")
                ? LogEventLevel.Debug
                : LogEventLevel.Information;
});

app.UseExceptionHandler();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program { }
