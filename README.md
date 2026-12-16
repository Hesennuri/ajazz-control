# AJAZZ Control (Unofficial)

AJAZZ Control brings AJAZZ keyboards, mice, headsets and other accessories together in one Windows app. Find a connected device or search the catalog by model or product code. Depending on the device, you can adjust settings in the app, open a web panel or download a driver.

**[Windows x64 releases](https://github.com/Hesennuri/ajazz-control/releases)** · [Safety and privacy](SECURITY.md) · [Source license](LICENSE)

![First launch without a recognized device](docs/first-start.png)

## Getting started

1. Use Windows 10 or 11 x64 with .NET Framework 4.8 and the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).
2. Download the Windows ZIP and its SHA-256 file from the same release. Check the ZIP with PowerShell before extracting it. The executable is unsigned.
3. Extract the whole ZIP into its own folder. Close other device utilities and older copies before starting AjazzControl.exe. Administrator access is unnecessary.
4. Connect your accessory and open **My devices**. If no accessory is recognized, search by model or product code.
5. Choose your language from the globe menu. The interface supports Azerbaijani, Turkish, English, Simplified Chinese, Hindi, Spanish, Arabic and French.

~~~powershell
Get-FileHash .\AJAZZ-Control-v1.1.0-beta-win-x64.zip -Algorithm SHA256
~~~

## Find your accessory

- **Connected devices.** In 1.1.0 beta the home page shows detected accessories and a separate list of manually added entries. The app scans at startup and after Windows reports device changes. Use **Refresh** to retry. Find the full HID list under **Windows settings**.
- **Manual search.** Open **Drivers** and enter the model or product code. Filter by device type, check the exact variant and connection, then select **Add**. Starting from **Find driver** on a detected device associates the chosen entry with its USB vendor and product ID. Multiple devices with the same IDs share this shortcut. It never enables a new HID protocol. You can search before connecting a device.
- **Setup.** Choose **Configure** for built-in settings or **Find driver** to look up a web panel or download. The app does not automatically launch external panels or install drivers. For headsets and microphones, check **Audio** for active Windows endpoints.

## Compatibility

The app attempts to connect automatically to the two models with built-in controls listed below. Check your model and firmware and save a profile under **Overview** before editing settings.

| Device | Connection | Features and limits |
| --- | --- | --- |
| AK820 Max Ultra | USB, 0C45:8033, HID FF68 | Magnetic switch settings, RGB, remapping, profiles and key travel. Macro writing is experimental. |
| AJ139 V2 MC | 2.4 GHz receiver, A8A5:2255, HID FF01 | Six DPI stages, polling, lift-off distance and buttons. Lighting supports off, steady and breathing with a fixed color. |
| Other peripherals | Windows | System-wide pointer speed and key repeat, per-endpoint volume and mute. |
| Other catalog models | Browser | Links to external web panels and driver archives. Check model suffix, connection and OS. No automatic driver installation. |

The original development hardware used keyboard firmware 1.31 and mouse firmware 2.2.0. Other revisions can behave differently. USB IDs can be shared by multiple models. The illustrations are schematic.

The catalog snapshot contains 249 file entries and 109 web entries, including variants. Sources include the manufacturer's [downloads](https://www.a-jazz.com/en/col.jsp?id=159), [web drivers](https://www.a-jazz.com/en/h-col-160.html) and [hub](https://www.a-jazz.com/en/h-col-161.html). This project does not distribute manufacturer installers or firmware.

## Build from source

Use PowerShell from the repository root on Windows x64. The build downloads Microsoft.Web.WebView2 1.0.2903.40 from NuGet on first use and checks its SHA-256 before extracting it.

~~~powershell
./app/build.ps1
./app/bin/AjazzControl.exe
~~~

For UI tests, install Node.js 22 or newer, Edge and Playwright. Tests use simulated device replies and do not write to hardware.

~~~powershell
npm install --no-save --package-lock=false playwright
node tools/test.cjs
~~~

To refresh the catalog, run node tools/catalog.cjs and inspect all changed URLs and categories before rebuilding. The model hint generator accepts a separately obtained device description bundle as its argument. Neither step is needed for a normal build.

## Project status and rights

This is an independent community project. It is not affiliated with, endorsed by or sponsored by AJAZZ. Product names identify compatible devices. All marks belong to their respective owners.

The project code is available under GPL-3.0-only, without warranty. Microsoft WebView2 components have separate [license terms](notices/WebView2-LICENSE.txt) and [notices](notices/WebView2-NOTICE.txt). External downloads remain subject to their publishers’ terms.

Design guidance from [Unslop](https://github.com/heydamir/unslop) by Damir Sokolovsky, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

