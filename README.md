# IP Wallpaper

IP Wallpaper shows your public IPv4 address in large type in the upper-right corner of the primary Windows desktop, along with VPN status and the reported ISP. The card sits on the desktop alongside the icons and leaves your wallpaper and Spotlight settings intact. Right-click the **IP Wallpaper** notification-area icon for controls.

## Try the app

Run `IpWallpaper.exe` on Windows 11 or Windows 10 22H2. The executable is the only file needed to run the app. It uses the .NET Framework included with Windows and requires no administrator rights. Choose **Exit** from the tray menu to close it.

If Smart App Control blocks the unsigned executable, build the app and double-click **Test in Windows Sandbox.wsb** beside it. The launcher maps that version's build folder read-only. Regenerate the launcher by rebuilding if you move the folder.

## Check VPN status

- **Known VPN exit** means the current public IPv4 matches the address you saved. To save a dedicated exit, connect to the VPN, verify the displayed IPv4 independently, then choose **Remember current IP as VPN exit**. This stores one address for your Windows user. Choose **Forget saved VPN exit** to remove it.
- **VPN exit detected** means ProxyCheck identifies the current public IPv4 as a VPN exit.
- **VPN not detected** or **VPN exit unrecognised** means the service did not classify the address as a VPN exit and it did not match any saved exit. Private or newly assigned exits may be absent from the service.
- **VPN status unavailable** means a classification could not be retrieved. If the public IP check itself fails, the card clears the address and shows **Public IP check failed**.

The result describes the public IPv4 route that reached ipify. When that route goes through a VPN, the ISP line can show the exit's hosting provider. VPN recognition is evidence about that exit and cannot verify other destinations, IPv6, or split-tunnel traffic. Windows Sandbox reports the public route it sees itself.

The app checks [ipify](https://www.ipify.org/) over HTTPS at launch and every 30 seconds. **Refresh now** runs an immediate check. [ProxyCheck](https://proxycheck.io/api/) receives the observed public IPv4 and supplies both the VPN classification and ISP. The app caches results by address for 15 minutes when a VPN is detected, 30 minutes when one is not detected, and 5 minutes when classification is unavailable. The app checks a changed address immediately, unless rate limited or a recent result for that address already exists.

## Network activity

The download and upload graphs show the past minute on a shared scale, with current rates and byte totals since the app started. They use Windows counters for the adapter on the public IPv4 route, which includes local traffic on that adapter. Sampling runs once per second and sends no network requests.

## Build

From the repository root, run the following command in Windows PowerShell. The in-box .NET Framework compiler builds the app without downloading packages. The execution-policy setting applies only to this build process.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

The default version comes from [VERSION](VERSION). The project uses [Semantic Versioning](https://semver.org/), with `0.0.1` as the first release. Each build puts the executable and a Windows Sandbox launcher in `build\<version>\`. The full version appears in the product metadata. Git ignores the generated files.

Use `-Version` for a one-off build.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Version 0.0.3-rc.1
```

For a release, update and commit `VERSION` with the source changes, build and test that version, then tag the commit as `v<version>`. Attach `build\<version>\IpWallpaper.exe` to the matching GitHub release so it can be downloaded on its own.
