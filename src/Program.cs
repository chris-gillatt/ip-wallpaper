using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace IpWallpaper
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool firstInstance;
            using (var instance = new Mutex(true, @"Local\IpWallpaper", out firstInstance))
            {
                if (!firstInstance)
                    return;

                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var app = new WallpaperApp())
                    Application.Run(app);
            }
        }
    }

    internal sealed partial class WallpaperApp : ApplicationContext
    {
        private static readonly Color Neutral = Color.FromArgb(181, 199, 217);
        private static readonly Color Amber = Color.FromArgb(255, 211, 133);
        private readonly HttpClient http;
        private readonly NetworkProbe probe;
        private readonly NotifyIcon tray;
        private readonly Icon trayIcon;
        private readonly ContextMenuStrip menu;
        private readonly ToolStripMenuItem refresh;
        private readonly Timer pollTimer;
        private readonly Timer desktopTimer;
        private readonly Timer activityTimer;
        private readonly NetworkActivity activity = new NetworkActivity();
        private DesktopCard card;
        private IntPtr desktop;
        private bool checking;
        private bool closing;
        private string address;
        private bool hasChecked;
        private IpDetails details;
        private string providerLine = "Checking ISP...";
        private string status = "Checking public IP";
        private Color statusColor = Neutral;

        public WallpaperApp()
        {
            http = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false });
            http.Timeout = TimeSpan.FromSeconds(8);
            probe = new NetworkProbe(http);

            menu = new ContextMenuStrip();
            refresh = (ToolStripMenuItem)menu.Items.Add("Refresh now", null, async delegate { await RefreshAsync(); });
            ConfigureVpnMenu();
            menu.Items.Add("Exit", null, delegate { ExitThread(); });

            trayIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            tray = new NotifyIcon { Icon = trayIcon ?? SystemIcons.Application, Text = "IP Wallpaper", ContextMenuStrip = menu, Visible = true };
            tray.DoubleClick += async delegate { await RefreshAsync(); };

            desktopTimer = new Timer { Interval = 2000 };
            desktopTimer.Tick += delegate { PlaceCard(); };
            desktopTimer.Start();

            activityTimer = new Timer { Interval = 1000 };
            activityTimer.Tick += delegate { RefreshActivity(); };
            activityTimer.Start();

            pollTimer = new Timer { Interval = 30000 };
            pollTimer.Tick += async delegate { await RefreshAsync(); };
            pollTimer.Start();

            // Begin the first check after WinForms starts pumping messages.
            Application.Idle += Start;
        }

        private async void Start(object sender, EventArgs args)
        {
            Application.Idle -= Start;
            PlaceCard();
            RefreshActivity();
            await RefreshAsync();
        }

        private void RefreshActivity()
        {
            activity.Sample();
            if (card != null)
                card.Invalidate();
        }

        private void PlaceCard()
        {
            IntPtr view = DesktopCard.FindDesktopView();
            if (view != desktop || (card != null && !card.IsHandleCreated))
            {
                if (card != null)
                    card.Dispose();
                desktop = view;
                card = view == IntPtr.Zero ? null : new DesktopCard(view, activity);
                Render();
            }

            if (card != null)
                card.Place();
        }

        private void Render()
        {
            if (card != null)
                card.ShowReading(address ?? (hasChecked ? "Unavailable" : "Checking..."), status, statusColor, providerLine);
        }

        private async Task RefreshAsync()
        {
            if (checking || closing)
                return;

            checking = true;
            refresh.Enabled = false;
            UpdateVpnMenu();
            try
            {
                string observed = await probe.ReadPublicAddressAsync();
                if (address != observed && !closing)
                {
                    address = observed;
                    details = default(IpDetails);
                    providerLine = "Checking ISP...";
                    status = "Checking VPN exit";
                    statusColor = Neutral;
                    if (address == knownExit)
                        ShowVpnStatus();
                    Render();
                }
                if (!closing)
                {
                    details = await probe.ReadIpDetailsAsync(address);
                    providerLine = details.Provider == null ? "ISP unavailable" : "ISP: " + details.Provider;
                    ShowVpnStatus();
                }
            }
            catch (HttpRequestException)
            {
                PublicCheckFailed();
            }
            catch (OperationCanceledException)
            {
                PublicCheckFailed();
            }
            catch (InvalidDataException)
            {
                PublicCheckFailed();
            }
            finally
            {
                hasChecked = true;
                checking = false;
                if (!closing)
                {
                    refresh.Enabled = true;
                    UpdateVpnMenu();
                    Render();
                }
            }
        }

        private void PublicCheckFailed()
        {
            address = null;
            details = default(IpDetails);
            providerLine = "ISP unavailable";
            status = "Public IP check failed";
            statusColor = Amber;
        }

        protected override void ExitThreadCore()
        {
            closing = true;
            Application.Idle -= Start;
            pollTimer.Dispose();
            desktopTimer.Dispose();
            activityTimer.Dispose();
            tray.Visible = false;
            tray.Dispose();
            if (trayIcon != null)
                trayIcon.Dispose();
            menu.Dispose();
            if (card != null)
                card.Dispose();
            http.Dispose();
            base.ExitThreadCore();
        }
    }
}
