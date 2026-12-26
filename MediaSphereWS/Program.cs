using System.Net;
using MediaSphereWS.Components;
using MediaSphereWS.Infrastructure;
using MediaSphereWS.Infrastructure.Storage;
using MediaSphereWS.Interfaces.Services;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

AppPaths.EnsureDirectoriesCreated();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddHttpClient("Downloader", client => {
   // Timeouts are handled per-read inside FileDownloader so large transfers never hit HttpClient.Timeout
   client.Timeout = Timeout.InfiniteTimeSpan;
}).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler {
   AutomaticDecompression = DecompressionMethods.None,
   PooledConnectionLifetime = TimeSpan.FromMinutes(2),
   MaxConnectionsPerServer = 64
});
builder.Services.AutoRegister();
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(AppPaths.KeysDir))
    .SetApplicationName("MediaSphere");
builder.Services.Configure<HostOptions>(options => {
   options.ShutdownTimeout = TimeSpan.FromSeconds(5);
});

builder.Services.AddDynamicPlugins();

var app = builder.Build();

app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Permet de lancer le chargement des plugins
app.Services.GetRequiredService<IPluginLifecycleService>();
// Lance la tâche de mise à jour de l'almanac
app.Services.GetRequiredService<IObservatoryService>();

await app.RunAsync();