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

    internal sealed partial class NetworkProbe
    {
        private sealed class CachedDetection
        {
            public VpnStatus Status;
            public DateTimeOffset Expires;
        }

        private readonly Dictionary<string, CachedDetection> detections = new Dictionary<string, CachedDetection>();
        private DateTimeOffset retryAfter;

        public async Task<VpnStatus> ReadVpnStatusAsync(string address)
        {
            var now = DateTimeOffset.UtcNow;
            CachedDetection cached;
            if (detections.TryGetValue(address, out cached) && cached.Expires > now)
                return cached.Status;

            if (retryAfter > now)
                return VpnStatus.Unavailable;

            VpnStatus status = VpnStatus.Unavailable;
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
                        status = ParseDetection(await response.Content.ReadAsStringAsync(), address);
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

            var expires = now.AddMinutes(status == VpnStatus.Detected ? 15 : 30);
            if (status == VpnStatus.Unavailable)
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

            detections[address] = new CachedDetection { Status = status, Expires = expires };
            return status;
        }

        internal static VpnStatus ParseDetection(string json, string address)
        {
            try
            {
                var result = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                object status;
                if (result == null || !result.TryGetValue("status", out status) ||
                    (!Equals(status, "ok") && !Equals(status, "warning")))
                    return VpnStatus.Unavailable;

                var ip = ReadObject(result, address);
                var detections = ReadObject(ip, "detections");
                object value;
                if (detections == null || !detections.TryGetValue("vpn", out value) || !(value is bool))
                    return VpnStatus.Unavailable;

                return (bool)value ? VpnStatus.Detected : VpnStatus.NotDetected;
            }
            catch (ArgumentException)
            {
                return VpnStatus.Unavailable;
            }
            catch (InvalidOperationException)
            {
                return VpnStatus.Unavailable;
            }
        }

        private static Dictionary<string, object> ReadObject(Dictionary<string, object> parent, string key)
        {
            object value;
            return parent != null && parent.TryGetValue(key, out value)
                ? value as Dictionary<string, object> : null;
        }
    }
}
