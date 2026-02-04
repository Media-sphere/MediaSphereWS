using AllDebridPlugin;
using MediaSphereCore.Plugins.Debriders;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;
using MediaSphereWS.Infrastructure.Messaging;
using MediaSphereWS.Infrastructure.Workers;
using MediaSphereWS.Services;
using NyaaSourcePlugin;
using WawacitySourcePlugin;
using Scalar.AspNetCore;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers().AddJsonOptions(options => {
    options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// --- Infrastructure ---
builder.Services.AddSingleton<DownloadChannel>();
builder.Services.AddSingleton<DebridingChannel>();
builder.Services.AddHostedService<DownloadWorker>();
builder.Services.AddHostedService<DebridingWorker>();
builder.Services.AddHostedService<PluginInitializationService>();

// --- Services ---
builder.Services.AddSingleton<IHttpService, DefaultHttpService>();
builder.Services.AddSingleton<IPluginService, PluginService>();
builder.Services.AddTransient<IDownloadService, DownloadService>();
builder.Services.AddTransient<IVideoMediaInfoParserService, VideoMediaInfoParserService>();

// --- Plugins ---
// L'enregistrement sera dynamique à l'avenir, mais pour l'instant, on le fait manuellement.
builder.Services.AddSingleton<ISourcePlugin, Nyaa>();
builder.Services.AddSingleton<ISourcePlugin, Wawacity>();
builder.Services.AddSingleton<IDebriderPlugin, AllDebrid>();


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