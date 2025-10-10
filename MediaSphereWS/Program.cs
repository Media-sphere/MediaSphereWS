using MediaSphereCore.Plugins.Debriders;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;
using MediaSphereWS.Infrastructure.Messaging;
using MediaSphereWS.Infrastructure.Workers;
using MediaSphereWS.Services;
using NyaaSourcePlugin;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

// --- Infrastructure ---
builder.Services.AddSingleton<DownloadChannel>();
builder.Services.AddHostedService<DownloadWorker>();

// --- Services ---
builder.Services.AddScoped<IHttpService, DefaultHttpService>();
builder.Services.AddTransient<IDownloadService, DownloadService>();

// --- Plugins ---
// Register source plugins
builder.Services.AddScoped<ISourcePlugin, NyaaSource>();

// Register debrider plugins
// We add an empty list for now so the controller can be injected.
builder.Services.AddTransient<IEnumerable<IDebriderPlugin>>(sp => []);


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