using System;
using System.Drawing;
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
        private readonly IntPtr desktop;
        private string address = "Checking...";
        private string status = "Waiting for public IP";
        private string providerLine = "Checking ISP...";
        private Color statusColor = Color.FromArgb(163, 185, 207);
        private float scale = 1;

        public DesktopCard(IntPtr desktop)
        {
            this.desktop = desktop;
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
            int height = Pixels(166);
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

            DrawLine(graphics, "Public IPv4", 24, 15, 15, FontStyle.Regular, Color.FromArgb(181, 199, 217));
            DrawLine(graphics, address, 24, 36, 43, FontStyle.Bold, Color.White);
            DrawLine(graphics, status, 44, 99, 18, FontStyle.Bold, statusColor);
            DrawLine(graphics, providerLine, 24, 130, 17, FontStyle.Regular, Color.FromArgb(181, 199, 217));
        }

        private void DrawLine(Graphics graphics, string value, int x, int y, int size, FontStyle style, Color color)
        {
            using (var font = new Font("Segoe UI", Pixels(size), style, GraphicsUnit.Pixel))
            {
                var bounds = new Rectangle(Pixels(x), Pixels(y), Width - Pixels(x + 18), Height - Pixels(y));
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
