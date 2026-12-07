## Why

`StealthEpubReader` 目前缺乏標準化的 CI/CD 自動發布管線與程式內版本更新機制，使用者每次升級皆須手動編譯或手動下載覆蓋，容易誤刪既有設定與書庫資料。建立 .NET 10 LTS 版號規範、GitHub Actions 自動發布流程與免安裝綠色版詢問式自動更新，可讓使用者一鍵安全升級並完整保留個人化設定與書籍資料。

## What Changes

- **專案檔與 .NET 10 LTS 版號設定**：確認 `src/StealthEpubReader/StealthEpubReader.csproj` 使用 `net10.0-windows` 並新增預設 `<Version>1.0.0</Version>`，讓 CI 發布時可透過 `-p:Version`、`-p:AssemblyVersion`、`-p:FileVersion` 覆寫組件版號。
- **GitHub Actions 自動發布（`.github/workflows/release.yml`）**：支援 `v*.*.*` Git Tag 推送與 `workflow_dispatch` 手動輸入版號觸發，於 `windows-latest` 使用 `.NET 10.0.x` 執行 `win-x64 --no-self-contained` 輕量免安裝版發布、壓縮為 `StealthEpubReader-v<version>-win-x64.zip`，並以 `softprops/action-gh-release@v2` 自動建立 GitHub Release。
- **零第三方依賴自動更新服務（`UpdateService.cs`）**：僅使用 .NET 內建 `HttpClient`、`System.Text.Json`、`System.IO.Compression.ZipFile` 查詢 `btomij/StealthEpubReader` 最新 Release，比對版號並支援下載、解壓與透過隱藏 PowerShell 腳本等待原行程結束後覆蓋檔案並重啟。
- **詢問式更新互動與設定保留**：
  - 啟動延遲約 2 秒於背景非同步靜默檢查更新；連線失敗不打擾使用者。
  - 系統匣右鍵選單新增「檢查更新」項目，手動觸發時明確回報已是最新版或連線失敗狀態。
  - 發現新版本時彈出詢問對話框顯示目前版本、最新版本與更新說明摘要，由使用者確認後執行更新，並於覆蓋階段保留 `appsettings.json` 及 `data\` 目錄下既有的使用者設定檔（`data\settings.json`、`data\library.json` 等）。
  - 更新下載或套用失敗時提供開啟瀏覽器前往 GitHub Release 頁面的備援選項。

## Capabilities

### New Capabilities
- `release-automation`: .NET 10 LTS 組件版號規範與 GitHub Actions 自動建置、輕量免安裝封裝及 GitHub Release 發布流程。
- `portable-auto-update`: 免安裝綠色版詢問式自動更新機制，包含背景/手動版本檢查、更新確認對話框、PowerShell 安全覆蓋（保留使用者設定與書庫資料）與資源釋放重啟。

### Modified Capabilities

## Impact

- 專案檔：`src/StealthEpubReader/StealthEpubReader.csproj`
- CI/CD 設定：`.github/workflows/release.yml`（新增）
- 應用程式服務與 UI：
  - `src/StealthEpubReader/Services/UpdateService.cs`（新增）
  - `src/StealthEpubReader/Services/Win32StealthService.cs`（系統匣選單新增「檢查更新」項目與事件）
  - `src/StealthEpubReader/MainWindow.xaml.cs`（整合啟動背景檢查、手動檢查更新、詢問對話框與安全釋放重啟）
- 無新增第三方 NuGet 套件依賴。
