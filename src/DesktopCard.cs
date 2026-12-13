using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace IpWallpaper
{
    internal sealed class DesktopCard : Control
    {
        private const int Transparent = 0x00000020;
        private const int Layered = 0x00080000;
        private const int NoActivate = 0x08000000;
        private const int ShowWithoutActivation = 0x0050;
        private const int NoOwnerZOrder = 0x0200;
        private static readonly Color Secondary = Color.FromArgb(181, 199, 217);
        private static readonly Color DownloadColor = Color.FromArgb(126, 225, 236);
        private static readonly Color UploadColor = Color.FromArgb(204, 185, 255);
        private static readonly string[] ByteUnits = { "B", "KB", "MB", "GB", "TB", "PB", "EB" };
        private readonly IntPtr desktop;
        private readonly NetworkActivity activity;
        private string address = "Checking...";
        private string status = "Waiting for public IP";
        private string providerLine = "Checking ISP...";
        private Color statusColor = Color.FromArgb(163, 185, 207);
        private float scale = 1;

        public DesktopCard(IntPtr desktop, NetworkActivity activity)
        {
            this.desktop = desktop;
            this.activity = activity;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
            TabStop = false;
            Text = "IP Wallpaper Desktop Card";
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.Parent = desktop;
                parameters.ExStyle |= Transparent | Layered | NoActivate;
                return parameters;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SetLayeredWindowAttributes(Handle, 0, 255, 2);
        }

        public void Place()
        {
            var handle = Handle;
            var dpi = GetDpiForWindow(handle);
            scale = dpi == 0 ? 1 : dpi / 96f;
            var work = Screen.PrimaryScreen.WorkingArea;
            int margin = Pixels(24);
            int width = Math.Min(Pixels(400), work.Width - 2 * margin);
            int height = Pixels(336);
            var origin = new Point(work.Right - margin - width, work.Top + margin);
            if (ScreenToClient(desktop, ref origin))
                SetWindowPos(handle, IntPtr.Zero, origin.X, origin.Y, width, height,
                    ShowWithoutActivation | NoOwnerZOrder);
        }

        public void ShowReading(string newAddress, string newStatus, Color newColor, string newProviderLine)
        {
            address = newAddress;
            status = newStatus;
            statusColor = newColor;
            providerLine = newProviderLine;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var graphics = e.Graphics;
            graphics.Clear(Color.FromArgb(19, 29, 42));
            using (var stripe = new SolidBrush(statusColor))
            using (var border = new Pen(Color.FromArgb(68, 84, 104)))
            {
                graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
                graphics.FillRectangle(stripe, 0, 0, Pixels(5), Height);
                graphics.FillEllipse(stripe, Pixels(25), Pixels(106), Pixels(9), Pixels(9));
            }

            DrawLine(graphics, "Public IPv4", 24, 15, 15, FontStyle.Regular, Secondary);
            DrawLine(graphics, address, 24, 36, 43, FontStyle.Bold, Color.White);
            DrawLine(graphics, status, 44, 99, 18, FontStyle.Bold, statusColor);
            DrawLine(graphics, providerLine, 24, 130, 17, FontStyle.Regular, Secondary);
            DrawActivity(graphics);
        }

        private void DrawActivity(Graphics graphics)
        {
            int columnWidth = ((int)(Width / scale) - 64) / 2;
            if (columnWidth <= 0)
                return;

            using (var rule = new Pen(Color.FromArgb(60, 79, 100)))
                graphics.DrawLine(rule, Pixels(24), Pixels(168), Width - Pixels(24), Pixels(168));

            double peak = 1000;
            for (int i = 0; i < NetworkActivity.HistoryLength; i++)
            {
                double download = activity.GetRate(i, false);
                double upload = activity.GetRate(i, true);
                if (download > peak) peak = download;
                if (upload > peak) peak = upload;
            }

            DrawDirection(graphics, 24, columnWidth, false, DownloadColor, peak);
            DrawDirection(graphics, 40 + columnWidth, columnWidth, true, UploadColor, peak);
            string footer = activity.HasAdapter
                ? "Past minute  \u00b7  Scale " + FormatBytes(peak) + "/s  \u00b7  Totals since launch"
                : "Network adapter unavailable  \u00b7  Totals since launch";
            DrawLine(graphics, footer, 24, 310, 13, FontStyle.Regular, Secondary);
        }

        private void DrawDirection(Graphics graphics, int x, int width, bool upload, Color color, double peak)
        {
            double rate = upload ? activity.UploadRate : activity.DownloadRate;
            long total = upload ? activity.UploadTotal : activity.DownloadTotal;
            DrawLine(graphics, upload ? "Upload" : "Download", x, 181, 15, FontStyle.Bold, Secondary, width);
            DrawLine(graphics, double.IsNaN(rate) ? "\u2014" : FormatBytes(rate) + "/s", x, 201, 22, FontStyle.Bold, color, width);
            DrawLine(graphics, FormatBytes(total) + " total", x, 283, 15, FontStyle.Regular, Secondary, width);

            var bounds = new Rectangle(Pixels(x), Pixels(233), Pixels(width), Pixels(42));
            using (var background = new SolidBrush(Color.FromArgb(12, 22, 34)))
            using (var grid = new Pen(Color.FromArgb(49, 64, 83)))
            using (var line = new Pen(color, Pixels(2)))
            {
                graphics.FillRectangle(background, bounds);
                int mid = bounds.Top + bounds.Height / 2;
                graphics.DrawLine(grid, bounds.Left, mid, bounds.Right - 1, mid);
                var original = graphics.SmoothingMode;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                PointF previous = PointF.Empty;
                for (int i = 0; i < NetworkActivity.HistoryLength; i++)
                {
                    double reading = activity.GetRate(i, upload);
                    if (double.IsNaN(reading))
                    {
                        previous = PointF.Empty;
                        continue;
                    }

                    var point = new PointF(
                        bounds.Left + i * (bounds.Width - 1f) / (NetworkActivity.HistoryLength - 1),
                        bounds.Bottom - Pixels(2) - (float)(reading / peak) * (bounds.Height - Pixels(4)));
                    if (!previous.IsEmpty)
                        graphics.DrawLine(line, previous, point);
                    previous = point;
                }
                graphics.SmoothingMode = original;
            }
        }

        private static string FormatBytes(double bytes)
        {
            int unit = 0;
            while (bytes >= 1000 && unit < ByteUnits.Length - 1)
            {
                bytes /= 1000;
                unit++;
            }
            return bytes.ToString(bytes < 10 && unit > 0 ? "0.0" : "0") + " " + ByteUnits[unit];
        }

        private void DrawLine(Graphics graphics, string value, int x, int y, int size, FontStyle style, Color color, int width = 0)
        {
            using (var font = new Font("Segoe UI", Pixels(size), style, GraphicsUnit.Pixel))
            {
                var bounds = new Rectangle(Pixels(x), Pixels(y), width > 0 ? Pixels(width) : Width - Pixels(x + 18), Height - Pixels(y));
                TextRenderer.DrawText(graphics, value, font, bounds, color,
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        private int Pixels(int value)
        {
            return (int)Math.Round(value * scale);
        }

        public static IntPtr FindDesktopView()
        {
            IntPtr view = IntPtr.Zero;
            EnumWindows(delegate(IntPtr window, IntPtr unused)
            {
                view = FindWindowEx(window, IntPtr.Zero, "SHELLDLL_DefView", null);
                return view == IntPtr.Zero;
            }, IntPtr.Zero);
            return view;
        }

        private delegate bool EnumWindowsCallback(IntPtr window, IntPtr state);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr state);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern bool ScreenToClient(IntPtr window, ref Point point);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, int flags);

        [DllImport("user32.dll")]
        private static extern bool SetLayeredWindowAttributes(IntPtr window, uint key, byte alpha, uint flags);
    }
}
