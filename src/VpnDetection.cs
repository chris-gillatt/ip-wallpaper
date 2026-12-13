using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace IpWallpaper
{
    internal enum VpnStatus
    {
        Unavailable,
        NotDetected,
        Detected
    }

    internal struct IpDetails
    {
        public readonly VpnStatus Vpn;
        public readonly string Provider;

        public IpDetails(VpnStatus vpn, string provider)
        {
            Vpn = vpn;
            Provider = provider;
        }
    }

    internal sealed partial class NetworkProbe
    {
        private sealed class CachedDetection
        {
            public IpDetails Details;
            public DateTimeOffset Expires;
        }

        private readonly Dictionary<string, CachedDetection> detections = new Dictionary<string, CachedDetection>();
        private DateTimeOffset retryAfter;

        public async Task<IpDetails> ReadIpDetailsAsync(string address)
        {
            var now = DateTimeOffset.UtcNow;
            CachedDetection cached;
            if (detections.TryGetValue(address, out cached) && cached.Expires > now)
                return cached.Details;

            if (retryAfter > now)
                return default(IpDetails);

            IpDetails details = default(IpDetails);
            try
            {
                using (var response = await http.GetAsync("https://proxycheck.io/v3/" + address))
                {
                    // The public allowance is shared by requests from the same exit IP.
                    if ((int)response.StatusCode == 429)
                    {
                        var header = response.Headers.RetryAfter;
                        retryAfter = header == null ? now.AddHours(1) :
                            header.Date ?? (now + (header.Delta ?? TimeSpan.FromHours(1)));
                    }

                    if (response.IsSuccessStatusCode)
                        details = ParseIpDetails(await response.Content.ReadAsStringAsync(), address);
                }
            }
            catch (HttpRequestException)
            {
                // The address is still usable if classification is unavailable.
            }
            catch (OperationCanceledException)
            {
                // A timed-out lookup is also an unavailable classification.
            }

            var expires = now.AddMinutes(details.Vpn == VpnStatus.Detected ? 15 : 30);
            if (details.Vpn == VpnStatus.Unavailable)
                expires = now.AddMinutes(5);

            // Drop expired entries periodically without discarding a recent result when the IP flips.
            if (detections.Count >= 100)
            {
                var expired = new List<string>();
                foreach (var entry in detections)
                    if (entry.Value.Expires <= now)
                        expired.Add(entry.Key);
                foreach (string key in expired)
                    detections.Remove(key);
            }

            detections[address] = new CachedDetection { Details = details, Expires = expires };
            return details;
        }

        internal static IpDetails ParseIpDetails(string json, string address)
        {
            try
            {
                var result = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                object status;
                if (result == null || !result.TryGetValue("status", out status) ||
                    (!Equals(status, "ok") && !Equals(status, "warning")))
                    return default(IpDetails);

                var ip = ReadObject(result, address);
                var network = ReadObject(ip, "network");
                string provider = ReadName(network, "provider") ?? ReadName(network, "organisation");
                var detections = ReadObject(ip, "detections");
                object value;
                VpnStatus vpn = VpnStatus.Unavailable;
                if (detections != null && detections.TryGetValue("vpn", out value) && value is bool)
                    vpn = (bool)value ? VpnStatus.Detected : VpnStatus.NotDetected;
                return new IpDetails(vpn, provider);
            }
            catch (ArgumentException)
            {
                return default(IpDetails);
            }
            catch (InvalidOperationException)
            {
                return default(IpDetails);
            }
        }

        private static string ReadName(Dictionary<string, object> parent, string key)
        {
            object value;
            string name = parent != null && parent.TryGetValue(key, out value) ? value as string : null;
            return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        }

        private static Dictionary<string, object> ReadObject(Dictionary<string, object> parent, string key)
        {
            object value;
            return parent != null && parent.TryGetValue(key, out value)
                ? value as Dictionary<string, object> : null;
        }
    }
}
