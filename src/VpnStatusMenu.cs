using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace IpWallpaper
{
    internal sealed partial class WallpaperApp
    {
        private const string SettingsPath = @"Software\IpWallpaper";
        private const string KnownExitValue = "KnownVpnExit";
        private static readonly Color Green = Color.FromArgb(137, 239, 192);
        private ToolStripMenuItem remember;
        private ToolStripMenuItem forget;
        private string knownExit;
        private VpnStatus lastDetection;

        private void ConfigureVpnMenu()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(SettingsPath))
            {
                if (key != null)
                    knownExit = NetworkProbe.NormalizeAddress(key.GetValue(KnownExitValue, "") as string ?? "");
            }

            menu.Items.Add(new ToolStripSeparator());
            remember = (ToolStripMenuItem)menu.Items.Add("Remember current IP as VPN exit", null, RememberCurrentExit);
            forget = (ToolStripMenuItem)menu.Items.Add("Forget saved VPN exit", null, ForgetExit);
            menu.Items.Add(new ToolStripSeparator());
            UpdateVpnMenu();
        }

        private void UpdateVpnMenu()
        {
            remember.Enabled = !checking && address != null && address != knownExit;
            forget.Enabled = !checking && knownExit != null;
        }

        private void RememberCurrentExit(object sender, EventArgs args)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(SettingsPath))
                key.SetValue(KnownExitValue, address);
            knownExit = address;
            ShowVpnStatus();
            UpdateVpnMenu();
            Render();
        }

        private async void ForgetExit(object sender, EventArgs args)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(SettingsPath, true))
            {
                if (key != null)
                    key.DeleteValue(KnownExitValue, false);
            }
            knownExit = null;
            if (address != null)
            {
                status = "Checking VPN exit";
                statusColor = Neutral;
                Render();
            }

            await RefreshAsync();
        }

        private async Task CheckVpnAsync()
        {
            lastDetection = address == knownExit
                ? VpnStatus.Unavailable : await probe.ReadVpnStatusAsync(address);
            ShowVpnStatus();
        }

        private void ShowVpnStatus()
        {
            if (address == knownExit)
            {
                status = "Known VPN exit";
                statusColor = Green;
            }
            else if (lastDetection == VpnStatus.Detected)
            {
                status = "VPN exit detected";
                statusColor = Green;
            }
            else if (lastDetection == VpnStatus.NotDetected)
            {
                status = knownExit == null ? "VPN not detected" : "VPN exit unrecognised";
                statusColor = Amber;
            }
            else
            {
                status = "VPN status unavailable";
                statusColor = Amber;
            }
        }
    }
}
