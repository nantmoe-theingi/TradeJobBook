using System.Diagnostics;
using TradeJobbook.Api.ErrorHandling;
using TradeJobbook.Application.Customers;
using TradeJobbook.Application.Properties;
using TradeJobbook.Application.ServiceRequests;
using TradeJobbook.Application.Trades;
using TradeJobbook.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<CustomerService>();
builder.Services.AddScoped<PropertyService>();
builder.Services.AddScoped<TradeCatalogService>();
builder.Services.AddScoped<ServiceRequestService>();
builder.Services.AddProblemDetails(options =>
{
    // A trace ID lets a client-reported error be matched to the server logs without exposing internals.
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions.TryAdd("traceId", Activity.Current?.Id ?? context.HttpContext.TraceIdentifier);
});
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Configure the HTTP request pipeline.
// First, so exceptions from everything after it are converted to Problem Details by ApiExceptionHandler.
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.MapControllers();

app.Run();

// Makes the API entry point visible to WebApplicationFactory<Program> in the integration tests.
public partial class Program { }
