using MediaSphereWS.Components;
using MediaSphereWS.Infrastructure;
using MediaSphereWS.Infrastructure.Messaging;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddSignalR();

// --- Plugins ---
builder.Services.AutoRegister();
builder.Services.AddDynamicPlugins();
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(AppContext.BaseDirectory, "Keys")))
    .SetApplicationName("MediaSphere");

var app = builder.Build();

app.UseStaticFiles();
app.UseAntiforgery();

app.MapHub<DownloadHub>("/downloadHub");

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

await app.RunAsync();