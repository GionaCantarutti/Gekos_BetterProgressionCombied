using System;
using System.Net;
using System.Net.Sockets;

namespace gekos_api.Logic
{
    //Picks which address of the server to open a page at
    public static class PageAddress
    {
        private const int TIMEOUT = 500;

        //On the PC the server runs on there's an address that browsers don't show a security warning for.
        //Anywhere else, or if that one can't be reached, only the normal address is left
        public static string Of(string backend, string path, int localPort)
        {
            return localPort > 0 && IsThisPc(new Uri(backend).Host) && CanConnect(localPort)
                ? $"http://127.0.0.1:{localPort}{path}"
                : backend.TrimEnd('/') + path;
        }

        public static bool IsThisPc(string host)
        {
            if (host == "localhost") return true;
            if (!IPAddress.TryParse(host.Trim('[', ']'), out var address)) return false;
            if (IPAddress.IsLoopback(address)) return true;

            //Only the addresses of this PC can be listened on
            try
            {
                var listener = new TcpListener(address, 0);
                listener.Start();
                listener.Stop();
                return true;
            }
            catch (SocketException)
            {
                return false;
            }
        }

        private static bool CanConnect(int port)
        {
            try
            {
                using var client = new TcpClient();
                return client.ConnectAsync(IPAddress.Loopback, port).Wait(TIMEOUT) && client.Connected;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
