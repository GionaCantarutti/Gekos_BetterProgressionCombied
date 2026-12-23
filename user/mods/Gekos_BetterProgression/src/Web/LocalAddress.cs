using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Spt.Config;

namespace GekosBetterProgression.Web;

/// <summary>
/// Browsers show a security warning on the normal address of the server because it makes its own certificate.
/// This adds a second address without encryption, which they accept because it can only be reached from the same PC
/// </summary>
[Injectable(InjectionType.Singleton)]
public class LocalAddress(IServer server, IHostApplicationLifetime lifetime, HttpConfig httpConfig, Context context) : IStartupFilter
{
    private const string PREFIX = "http://127.0.0.1:";

    //0 until the server has started
    public int Port { get; private set; }

    //Runs right before the server starts listening
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        var addresses = server.Features.Get<IServerAddressesFeature>()?.Addresses;

        if (addresses is not null && !addresses.IsReadOnly)
        {
            //The port after the one of the server makes for an address that stays the same. If something else is using it any free one will do
            int preferred = httpConfig.Port + 1;
            addresses.Add(PREFIX + (IsFree(preferred) ? preferred : 0));

            lifetime.ApplicationStarted.Register(() =>
            {
                string? address = addresses.FirstOrDefault(address => address.StartsWith(PREFIX));
                if (address is null) return;
                Port = new Uri(address).Port;
                context.logger?.Success($"Settings page: {address}{SettingsUi.PAGE}");
            });
        }

        return app =>
        {
            app.Use(async (http, following) =>
            {
                if (!http.Request.IsHttps && http.Connection.LocalPort == Port && !IsAllowed(http.Request))
                {
                    http.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }
                await following(http);
            });
            next(app);
        };
    }

    //Without the certificate in the way any website open in the browser could try to send requests here, only links to a page are fine
    public static bool IsAllowed(HttpRequest request)
    {
        if (request.Host.Host != "localhost" && !(IPAddress.TryParse(request.Host.Host, out var host) && IPAddress.IsLoopback(host))) return false;

        string origin = request.Headers.Origin.ToString();
        if (origin.Length > 0 && origin != $"http://{request.Host}") return false;

        string site = request.Headers["Sec-Fetch-Site"].ToString();
        return site is "" or "none" or "same-origin"
            || (HttpMethods.IsGet(request.Method) && request.Headers["Sec-Fetch-Mode"] == "navigate" && request.Headers["Sec-Fetch-Dest"] == "document");
    }

    private static bool IsFree(int port)
    {
        if (port > IPEndPoint.MaxPort) return false;
        try
        {
            using var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}
