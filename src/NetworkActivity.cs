using System;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace IpWallpaper
{
    internal sealed class NetworkActivity
    {
        public const int HistoryLength = 60;
        private readonly Rate[] history = new Rate[HistoryLength];
        private NetworkInterface adapter;
        private uint adapterIndex;
        private uint previousIndex;
        private double previousTime;
        private long previousReceived;
        private long previousSent;
        private int next;
        private int count;

        private struct Rate
        {
            public double Download;
            public double Upload;
        }

        public NetworkActivity()
        {
            DownloadRate = double.NaN;
            UploadRate = double.NaN;
        }

        public double DownloadRate { get; private set; }
        public double UploadRate { get; private set; }
        public long DownloadTotal { get; private set; }
        public long UploadTotal { get; private set; }
        public bool HasAdapter { get { return previousIndex != 0; } }

        public void Sample()
        {
            double time = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
            uint index;
            // Ask the local IPv4 routing table which adapter it would use. This sends no packets.
            if (GetBestInterface(0x01010101, out index) == 0)
            {
                try
                {
                    if (adapter == null || adapterIndex != index)
                    {
                        adapter = FindAdapter(index);
                        adapterIndex = index;
                    }

                    if (adapter != null)
                    {
                        var statistics = adapter.GetIPStatistics();
                        Record(index, statistics.BytesReceived, statistics.BytesSent, time);
                        return;
                    }
                }
                catch (NetworkInformationException)
                {
                    // Interfaces can disappear while Windows is changing routes.
                }
            }

            adapter = null;
            Record(0, 0, 0, time);
        }

        private static NetworkInterface FindAdapter(uint index)
        {
            foreach (var candidate in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (!candidate.Supports(NetworkInterfaceComponent.IPv4))
                    continue;

                var properties = candidate.GetIPProperties().GetIPv4Properties();
                if (properties != null && properties.Index == index)
                    return candidate;
            }
            return null;
        }

        internal void Record(uint index, long received, long sent, double time)
        {
            double elapsed = time - previousTime;
            DownloadRate = double.NaN;
            UploadRate = double.NaN;
            if (elapsed > 3)
                count = 0;

            if (index != 0 && index == previousIndex && elapsed > 0 &&
                received >= previousReceived && sent >= previousSent)
            {
                long downloaded = received - previousReceived;
                long uploaded = sent - previousSent;
                DownloadTotal += downloaded;
                UploadTotal += uploaded;
                if (elapsed <= 3)
                {
                    DownloadRate = downloaded / elapsed;
                    UploadRate = uploaded / elapsed;
                }
            }

            previousIndex = index;
            previousTime = time;
            previousReceived = received;
            previousSent = sent;
            history[next] = new Rate { Download = DownloadRate, Upload = UploadRate };
            next = (next + 1) % HistoryLength;
            count = Math.Min(count + 1, HistoryLength);
        }

        public double GetRate(int slot, bool upload)
        {
            if (slot < HistoryLength - count)
                return double.NaN;
            var reading = history[(next + slot) % HistoryLength];
            return upload ? reading.Upload : reading.Download;
        }

        [DllImport("iphlpapi.dll")]
        private static extern uint GetBestInterface(uint destinationAddress, out uint interfaceIndex);
    }
}
