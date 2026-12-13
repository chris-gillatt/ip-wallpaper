using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace IpWallpaper
{
    internal sealed partial class NetworkProbe
    {
        private readonly HttpClient http;

        public NetworkProbe(HttpClient http)
        {
            this.http = http;
        }

        public async Task<string> ReadPublicAddressAsync()
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, "https://api.ipify.org/"))
            {
                request.Headers.ConnectionClose = true;
                request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
                using (var response = await http.SendAsync(request))
                {
                    response.EnsureSuccessStatusCode();
                    string address = NormalizeAddress(await response.Content.ReadAsStringAsync());
                    if (address == null)
                        throw new InvalidDataException("The public IP service returned an invalid IPv4 address.");
                    return address;
                }
            }
        }

        internal static string NormalizeAddress(string input)
        {
            string text = input.Trim();
            IPAddress address;
            if (IPAddress.TryParse(text, out address) &&
                address.AddressFamily == AddressFamily.InterNetwork && address.ToString() == text)
                return text;

            return null;
        }
    }
}
