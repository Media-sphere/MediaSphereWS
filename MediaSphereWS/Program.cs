using MediaSphereWS.Components;
using MediaSphereWS.Infrastructure;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddHttpClient();
builder.Services.AutoRegister();
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(AppContext.BaseDirectory, "Keys")))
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

await app.RunAsync();