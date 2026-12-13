[日本語](README.ja.md)

# PiloSync

A Windows 11 tray app that replaces the stock HotSync Manager to install apps and back up multiple Palm OS devices.

Serial (USB-to-serial adapters), Palm USB, and Handspring USB cradles can stay connected at the same time. Calendar/contact conduits and photo imports are out of scope. The stock HotSync Manager stays installed—only its auto-start is disabled—so you can switch back anytime. The UI follows your Windows display language (English or Japanese).

## Install

1. Download the latest `PiloSync-Setup-*.exe` from [GitHub Releases](https://github.com/zeusu-sato/PiloSync/releases/latest) and run it. No administrator privileges or separate runtime installation are required.
2. If the stock HotSync Manager is currently running, exit it from its notification area icon.
3. After setup finishes, PiloSync runs in the notification area, starts automatically at sign-in, and updates itself from GitHub Releases.

To install `.prc`, `.pdb`, or `.pqa` files, right-click the PiloSync notification area icon and choose **Install to Device…**—or drop them into your account's `Install` folder as usual—then press the HotSync button on the cradle.

## Tested Devices

Requires 64-bit Windows 11. USB cradles use your existing Palm / Handspring USB driver.

### Verified by the Developer

- Palm: Z22, Vx, IIIc, m130, m515, Tungsten C
- Handspring: Visor Deluxe, Visor Platinum, Visor Prism

### Not Yet Verified

- Palm: m100

## Returning to Stock HotSync Manager

PiloSync never removes the stock HotSync Manager, your backups, or your accounts.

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
