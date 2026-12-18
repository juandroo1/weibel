using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

using Weibel.Core;
using Weibel.Web.Accounts;
using Weibel.Web.Health;
using Weibel.Web.Hosting;

if (args.Contains(HealthProbe.Argument, StringComparer.Ordinal))
{
    return await HealthProbe.RunAsync(new ConfigurationBuilder().AddEnvironmentVariables().Build());
}

var builder = WebApplication.CreateBuilder(args);
builder.AddWeibelWeb();
var app = builder.Build();

WebSettings settings;
try
{
    settings = app.Services.GetRequiredService<WebSettings>();
}
catch (WeibelConfigurationException exception)
{
    await Console.Error.WriteLineAsync($"Konfiguration ungültig:{Environment.NewLine}  {exception.Message.Replace(Environment.NewLine, Environment.NewLine + "  ", StringComparison.Ordinal)}");
    return 1;
}

// WEIBEL_WEB_URLS decides, not ASPNETCORE_URLS or the port of the container image. (The test server has no addresses.)
if (app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>() is { } addresses)
{
    addresses.Addresses.Clear();
    foreach (var url in settings.Web.UrlList)
    {
        addresses.Addresses.Add(url);
    }
}

if (settings.Auth == WebAuthMode.Accounts)
{
    await AccountStore.InitializeAsync(app.Services);
}

app.UseWeibelWeb();
await app.RunAsync();
return 0;

/// <summary>Entry point; internal, so that tests referencing the mocks see only their Program (the tests use WebSettings as marker).</summary>
internal partial class Program;
