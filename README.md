# IP Wallpaper

IP Wallpaper shows your public IPv4 address in large type in the upper-right corner of the primary Windows desktop. The card sits on the desktop alongside the icons and leaves your wallpaper and Spotlight settings intact. Right-click the **IP Wallpaper** notification-area icon for controls.

## Try the app

Double-click **Test in Windows Sandbox.wsb** to run the built app in Windows Sandbox. It maps `C:\git\ip-wallpaper\bin` read-only. If the folder is missing, build the app first.

For the host desktop, run `bin\IpWallpaper.exe` once the build has a trusted signature. Smart App Control on this machine blocks the unsigned executable. IP Wallpaper requires no administrator rights, and it starts only when launched. Choose **Exit** from the tray menu to close it.

## Check VPN status

- **Known VPN exit** means the current public IPv4 matches the address you saved. To save a dedicated exit, connect to the VPN, verify the displayed IPv4 independently, then choose **Remember current IP as VPN exit**. This stores one address for your Windows user. Choose **Forget saved VPN exit** to remove it.
- **VPN exit detected** means ProxyCheck identifies the current public IPv4 as a VPN exit.
- **VPN not detected** or **VPN exit unrecognised** means the service did not classify the address as a VPN exit and it did not match any saved exit. Private or newly assigned exits may be absent from the service.
- **VPN status unavailable** means a classification could not be retrieved. If the public IP check itself fails, the card clears the address and shows **Public IP check failed**.

The result describes the public IPv4 route that reached ipify. VPN recognition is evidence about that exit and cannot verify other destinations, IPv6, or split-tunnel traffic. Windows Sandbox reports the public route it sees itself.

The app checks [ipify](https://www.ipify.org/) over HTTPS at launch and every 30 seconds. **Refresh now** runs an immediate check. [ProxyCheck](https://proxycheck.io/api/) receives the observed public IPv4 to classify it. The app reuses recent results for the same address for 15 minutes when a VPN is detected and 30 minutes otherwise, so it stays within the anonymous service's limits when the address is stable. The app checks a changed address immediately, unless rate limited or a recent result for that address already exists.

## Build

From the repository root, run the following command in Windows PowerShell. The in-box .NET Framework compiler builds the app without downloading packages. The execution-policy setting applies only to this build process.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```
