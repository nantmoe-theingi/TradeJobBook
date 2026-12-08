using System.Diagnostics;
using TradeJobbook.Api.Authentication;
using TradeJobbook.Api.Commands;
using TradeJobbook.Api.ErrorHandling;
using TradeJobbook.Application.Accounts;
using TradeJobbook.Application.Costing;
using TradeJobbook.Application.Customers;
using TradeJobbook.Application.Properties;
using TradeJobbook.Application.Scheduling;
using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Application.Technicians;
using TradeJobbook.Application.WorkOrders;
using TradeJobbook.Application.Trades;
using TradeJobbook.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var runningCreateOwner = CreateOwnerCommand.IsRequested(args);
if (runningCreateOwner)
{
    // The command writes its own messages and errors to the terminal; framework logging (e.g. SQL) would only add noise.
    builder.Logging.ClearProviders();
}

// Add services to the container.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddTradeJobbookAuthentication(builder.Environment);
builder.Services.AddScoped<CustomerService>();
builder.Services.AddScoped<PropertyService>();
builder.Services.AddScoped<TradeCatalogService>();
builder.Services.AddScoped<ServiceRequestService>();
builder.Services.AddScoped<TechnicianService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<ServiceRequestReviewService>();
builder.Services.AddScoped<WorkOrderService>();
builder.Services.AddScoped<SchedulingService>();
builder.Services.AddScoped<MyJobsService>();
builder.Services.AddScoped<JobWorkService>();
builder.Services.AddScoped<CostRateService>();
builder.Services.AddScoped<JobCostingService>();
builder.Services.AddProblemDetails(options =>
{
    // A trace ID lets a client-reported error be matched to the server logs without exposing internals.
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions.TryAdd("traceId", Activity.Current?.Id ?? context.HttpContext.TraceIdentifier);
});
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddControllers(options =>
{
    // Every POST, PUT, PATCH, and DELETE must carry the antiforgery token (CSRF protection for the session cookie).
    options.Filters.Add(new ValidateAntiforgeryHeaderAttribute());
});
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// `dotnet run --project TradeJobbook.Api -- create-owner ...` runs the one-off command and exits
// without starting the web server.
if (runningCreateOwner)
{
    return await CreateOwnerCommand.RunAsync(app.Services, args[1..]);
}

// Configure the HTTP request pipeline.
// First, so exceptions from everything after it are converted to Problem Details by ApiExceptionHandler.
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        // Swagger "Try it out" works with cookie sign-in: sign in with POST /api/auth/login first, and this
        // fetches a fresh antiforgery token for every state-changing request (Development only).
        options.UseRequestInterceptor(SwaggerAntiforgery.RequestInterceptor);
    });
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
// Users with a temporary password can only change it (and sign out or read the current user) until they do.
app.UsePasswordChangeGate();
app.UseRateLimiter();

app.MapControllers();

await app.RunAsync();
return 0;

// Makes the API entry point visible to WebApplicationFactory<Program> in the integration tests.
public partial class Program { }
