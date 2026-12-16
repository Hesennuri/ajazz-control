# Safety and privacy

This Windows beta can write persistent settings to supported USB devices. Verify the exact hardware, keep a second input device available when remapping controls, and avoid disconnecting anything during a write. Do not run two copies or another configuration utility at the same time.

## Backups and limitations

- The desktop interface asks before loading a profile, calibrating, changing magnetic settings, remapping, writing macros or changing sensor settings. It reads device data and saves an auto-prefixed JSON snapshot before those operations. If the backup fails, the operation stops.
- Profile loading restores keyboard lighting, rapid trigger and game settings plus mouse configuration and button assignments where present. Keyboard mappings and macro data in automatic snapshots are for manual recovery only. Calibration cannot be undone by loading a profile. Lighting changes and onboard profile switching can take effect immediately.
- Macro writes have not been validated on physical hardware. The diagnostic command line bypasses UI confirmations and backups. Do not run commands you do not understand.
- Pointer speed and key repeat affect all devices on the Windows account. Audio controls change the selected Windows endpoint. These settings are outside the profile backup.

## Local data

Profiles, diagnostic logs and embedded browser data live under %LOCALAPPDATA%\AjazzControl. Macro backups may contain typed sequences. WebView2 startup errors may also be logged to %TEMP%\ajazz-error.txt. Keep these files private. External panels and downloads contact third-party sites when opened. Grant access only to the intended device and check downloaded files before use.

## Reporting

Document the application version, model, connection and firmware. Remove serial numbers, file paths, personal data and macro contents before sharing. For security issues use GitHub private vulnerability reporting if available. Otherwise open a minimal issue requesting a private channel without posting sensitive details.
