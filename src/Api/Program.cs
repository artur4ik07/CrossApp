using System.Text.Json;
using Api.Endpoints;
using Api.Infrastructure;
using Api.Validation;
using Core;
using Core.Abstractions;
using FluentValidation;
using Infrastructure;
using Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});

builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = ctx =>
    {
        if (!builder.Environment.IsDevelopment())
        {
            ctx.ProblemDetails.Extensions.Remove("exception");
            ctx.ProblemDetails.Extensions.Remove("stackTrace");
        }
    };
});
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddValidatorsFromAssemblyContaining<SaveOrderRequestValidator>();

var webOrigin = builder.Configuration["Cors:WebOrigin"] ?? "http://localhost:5090";
builder.Services.AddCors(options =>
    options.AddPolicy("web", policy =>
        policy.WithOrigins(webOrigin)
              .AllowAnyHeader()
              .AllowAnyMethod()));

var rawConnectionString = builder.Configuration.GetConnectionString("AppDb") ?? "Data Source=../../data/app.db";
var csb = new SqliteConnectionStringBuilder(rawConnectionString);
if (!Path.IsPathRooted(csb.DataSource))
{
    var fullDbPath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, csb.DataSource));
    Directory.CreateDirectory(Path.GetDirectoryName(fullDbPath)!);
    csb.DataSource = fullDbPath;
}
else
{
    Directory.CreateDirectory(Path.GetDirectoryName(csb.DataSource)!);
}

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(csb.ConnectionString));
builder.Services.AddScoped<IOrderStore, EfOrderStore>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();

    var store = scope.ServiceProvider.GetRequiredService<IOrderStore>();
    if (store.List().Count == 0)
    {
        foreach (var order in SampleData.Orders())
            store.Add(order);
    }
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors("web");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapHealthChecks("/health");
app.MapOrders();

app.Run();

public partial class Program { }
