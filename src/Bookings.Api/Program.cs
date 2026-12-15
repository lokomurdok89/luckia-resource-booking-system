using Bookings.Api;
using Bookings.Application;
using Bookings.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);
var database = builder.Configuration.GetConnectionString("Bookings")
    ?? throw new InvalidOperationException("ConnectionStrings:Bookings is required.");
var broker = new Uri(builder.Configuration.GetConnectionString("RabbitMq")
    ?? throw new InvalidOperationException("ConnectionStrings:RabbitMq is required."));

builder.Services.AddBookingsApplication().AddBookingsInfrastructure(database, broker);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICorrelationContext, HttpCorrelationContext>();
builder.Services.AddControllers().AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new OffsetDateJsonConverter()));
builder.Services.Configure<ApiBehaviorOptions>(options => options.InvalidModelStateResponseFactory = ApiProblems.FromModelState);
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    context.ProblemDetails.Extensions.TryAdd("code", "http.request_failed");
    context.ProblemDetails.Instance ??= context.HttpContext.Request.Path;
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration["Cors:Origin"] ?? "http://localhost:4200").AllowAnyHeader().AllowAnyMethod()
    .WithExposedHeaders("Location", HttpCorrelationContext.Header)));
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("postgresql", timeout: TimeSpan.FromSeconds(4))
    .AddCheck<RabbitHealthCheck>("rabbitmq", timeout: TimeSpan.FromSeconds(4));

var app = builder.Build();
app.UseMiddleware<CorrelationMiddleware>();
app.UseMiddleware<ApiErrorMiddleware>();
app.UseStatusCodePages();
app.UseCors();
app.UseSwagger();
app.UseSwaggerUI();
app.MapControllers();
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = (context, report) => context.Response.WriteAsJsonAsync(new
    {
        status = report.Status.ToString(),
        checks = report.Entries.ToDictionary(x => x.Key, x => x.Value.Status.ToString())
    }, cancellationToken: context.RequestAborted)
});
await using (var scope = app.Services.CreateAsyncScope())
{
    await BookingDatabase.InitializeAsync(scope.ServiceProvider.GetRequiredService<BookingsDbContext>(),
        app.Configuration.GetValue<bool>("Seed:Enabled"), scope.ServiceProvider.GetRequiredService<TimeProvider>(),
        app.Lifetime.ApplicationStopping);
}
await app.RunAsync();

public partial class Program;
