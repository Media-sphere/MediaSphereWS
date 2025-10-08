using MediaSphereCore.Plugins.Debriders;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;
using MediaSphereWS.Services;
using NyaaSourcePlugin;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

// --- Services ---
builder.Services.AddScoped<IHttpService, DefaultHttpService>();
builder.Services.AddSingleton<IDownloadService, DownloadService>();
builder.Services.AddHostedService(sp => (DownloadService)sp.GetRequiredService<IDownloadService>());

// --- Plugins ---
// Register source plugins
builder.Services.AddScoped<ISourcePlugin, NyaaSource>();

// Register debrider plugins
// We add an empty list for now so the controller can be injected.
builder.Services.AddTransient<IEnumerable<IDebriderPlugin>>(sp => new List<IDebriderPlugin>());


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