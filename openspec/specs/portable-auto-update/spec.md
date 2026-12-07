# portable-auto-update Specification

## Purpose
定義 `StealthEpubReader` 零第三方相依的程式內版本檢查、詢問式更新提示、保留使用者設定與書庫資料之免安裝覆蓋與安全重啟機制。

## Requirements

### Requirement: Zero-dependency GitHub Release version check
`UpdateService` SHALL check for newer versions using only built-in .NET APIs (`HttpClient`, `System.Text.Json`, `System.IO.Compression.ZipFile`) against `https://api.github.com/repos/btomij/StealthEpubReader/releases/latest` with `User-Agent` and `Accept: application/vnd.github+json` headers.

#### Scenario: Newer release with win-x64 zip asset exists
- **WHEN** the latest GitHub Release has a `tag_name` whose parsed semantic version is greater than the running application version and includes a `.zip` asset
- **THEN** `UpdateService` SHALL report that an update is available, prefer the `.zip` asset matching `win-x64`, and return the latest version, release notes summary, download URL, and release page URL

#### Scenario: Running version is up to date
- **WHEN** the latest GitHub Release version is less than or equal to the running application version
- **THEN** `UpdateService` SHALL report that no update is available

### Requirement: Prompted update flow for startup and manual checks
The application SHALL support both silent background checks on startup and explicit manual checks from the system tray menu, always prompting the user before downloading or installing an update.

#### Scenario: Background check on startup fails or has no network
- **WHEN** the application starts and triggers the update check after approximately 2 seconds
- **AND** the network request fails or times out
- **THEN** the failure SHALL be silently ignored without showing any error dialog to the user

#### Scenario: Manual check from system tray menu
- **WHEN** the user selects "檢查更新" from the system tray context menu
- **THEN** the application SHALL check for updates and show an explicit message if already up to date or if the connection failed

#### Scenario: User prompted on new version discovery
- **WHEN** a newer version is found (either on startup or manual check)
- **THEN** the application SHALL display a confirmation dialog showing the current version, latest version, release notes summary, and a notice that user settings and library data will be preserved, asking whether to download and update immediately

### Requirement: Portable safe overwrite and restart preserving user data
When the user confirms an update, `UpdateService` SHALL download and extract the update package to `%TEMP%\StealthEpubReaderUpdate\<guid>` and launch a hidden PowerShell script (`apply-update.ps1`) to safely replace binaries and restart the application after the current process exits.

#### Scenario: Successful download, resource cleanup, and overwrite
- **WHEN** the user confirms the update dialog
- **THEN** the application SHALL download and extract the `.zip` archive to `%TEMP%\StealthEpubReaderUpdate\<guid>`
- **AND** launch `apply-update.ps1` with a hidden window that waits for the current process ID (`Wait-Process -Id <pid> -Timeout 15`), copies extracted files over the application directory while skipping existing `appsettings.json` and existing files under `data\` (such as `data\settings.json` and `data\library.json`), restarts `StealthEpubReader.exe`, and cleans up the temporary update folder after a short delay
- **AND** the application SHALL dispose global hooks, hotkeys, tray icon, and open file handles before exiting

#### Scenario: Update download or apply fails
- **WHEN** an error occurs during update download, extraction, or updater script launch
- **THEN** the application SHALL inform the user of the failure and offer to open the GitHub Release page in the default browser as a fallback
