using MediaSphereWS.Infrastructure;
using Scalar.AspNetCore;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers().AddJsonOptions(options => {
    options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// --- Plugins ---
builder.Services.AutoRegister();
builder.Services.AddDynamicPlugins();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment()) {
   app.MapOpenApi();
   app.MapScalarApiReference(options => options.Theme = ScalarTheme.Saturn);
}

app.UseHttpsRedirection();

app.MapControllers();

await app.RunAsync();