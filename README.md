[日本語](README.ja.md)

# PiloSync

A Windows 11 tray app that replaces the stock HotSync Manager to install apps and back up multiple Palm OS devices.

Serial (USB-to-serial adapters), Palm USB, and Handspring USB cradles can stay connected at the same time. Calendar/contact conduits and photo imports are out of scope. PiloSync works without the stock HotSync Manager. If it is installed, PiloSync leaves it in place and only disables its auto-start, so you can switch back anytime. The UI follows your Windows display language (English or Japanese).

## Install

1. Download the latest `PiloSync-Setup-*.exe` from [GitHub Releases](https://github.com/zeusu-sato/PiloSync/releases/latest) and run it. No administrator privileges or separate runtime installation are required.
2. If the stock HotSync Manager is currently running, exit it from its notification area icon.
3. After setup finishes, PiloSync runs in the notification area, starts automatically at sign-in, and updates itself from GitHub Releases.
4. For USB cradles, if the Palm USB driver is missing, Setup's last page and a notification offer to install it. See [USB Driver](#usb-driver).

To install `.prc`, `.pdb`, or `.pqa` files, right-click the PiloSync notification area icon and choose **Install to Device…**—or drop them into your account's `Install` folder as usual—then press the HotSync button on the cradle.

## Tested Devices

Requires 64-bit Windows 11. USB cradles need the Palm USB driver.

### Verified by the Developer

- Palm: Z22, Vx, IIIc, m130, m515, Tungsten C
- Handspring: Visor Deluxe, Visor Platinum, Visor Prism

### Not Yet Verified

- Palm: m100

## macOS

A macOS version for Apple silicon is in development. Only the command-line tool is available, and it has not been tested with a real device yet.

## USB Driver

Palm and Handspring USB cradles need ACEECA's 64-bit Palm USB driver, which is normally installed with Palm Desktop. Serial connections don't need it. When Windows memory integrity is on, this driver cannot load. PiloSync guides you to its settings.

If the driver is missing when you press the HotSync button, PiloSync shows a notification. Click it—or choose **Install USB Driver** from the tray menu—and click **Yes** in the Windows prompt. PiloSync downloads the driver from PalmDB, verifies it, and installs it. Then press the HotSync button again.

If the automatic install fails, download `DVR_WINX64_USB_GN4-GN5_20110322.zip` from [PalmDB](https://palmdb.net/aceeca-usb-drivers), extract it, right-click `AceecaUSBDx64.inf`, and choose **Show more options → Install**.

PiloSync doesn't bundle the driver because it is ACEECA's software.

## Returning to Stock HotSync Manager

If the stock HotSync Manager is installed, PiloSync never removes it. Your backups and accounts are kept too.

- **Switch back permanently**: Open Windows **Settings → Apps → Installed apps** and uninstall **PiloSync**. PiloSync restores the stock HotSync Manager auto-start it disabled. If you manually disabled an entry under **Startup apps** in Task Manager, re-enable it there.
- **Use stock HotSync Manager temporarily**: Right-click the PiloSync notification area icon, click **Pause** or **Exit**, and launch the stock HotSync Manager.

## Backup and Account Locations

Right-click the PiloSync notification area icon and choose **Open Data Folder** to open your data folder directly.

- **Existing Palm Desktop users**: PiloSync uses your existing data folder (`users.dat`, `Install`, and `Backup`) as-is.
- **New setups without Palm Desktop**: On first launch, PiloSync creates `%LOCALAPPDATA%\PiloSync\Palm OS Desktop` and stores `users.dat` along with each device's `Backup`, `Backup Archive`, and `Install` folders there.
- **Logs and settings**: Stored in `%LOCALAPPDATA%\PiloSync`. Logs are in `%LOCALAPPDATA%\PiloSync\Logs` and can also be opened from **Open Log** in the tray menu.

Uninstalling PiloSync does not delete your backups or accounts.

## License

[MIT License](LICENSE)
