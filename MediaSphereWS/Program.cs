using MediaSphereWS.Infrastructure;
using MediaSphereWS.Components;
using MediaSphereWS.Infrastructure.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddSignalR();

// --- Plugins ---
builder.Services.AutoRegister();
builder.Services.AddDynamicPlugins();

var app = builder.Build();

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();

app.MapHub<DownloadHub>("/downloadHub");

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

await app.RunAsync();