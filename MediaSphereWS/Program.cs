using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;
using MediaSphereWS.Services;
using NyaaSourcePlugin;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

builder.Services.AddScoped<IHttpService, DefaultHttpService>();
builder.Services.AddScoped<ISourcePlugin, NyaaSource>();


// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment()) {
   app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapControllers();

app.Run();