## Context

`StealthEpubReader` 是一款以 .NET 10 Windows WPF + WinForms 建構的免安裝綠色版 EPUB 閱讀器，將使用者設定與書庫資料存放於程式執行目錄下的 `data/`（`data/settings.json`、`data/library.json`、`data/books/*.epub`），並透過 `Win32StealthService` 註冊低階鍵盤 Hook（`WH_KEYBOARD_LL`）、全域熱鍵（`RegisterHotKey`）與系統匣圖示（`NotifyIcon`）。

目前專案檔 `src/StealthEpubReader/StealthEpubReader.csproj` 已使用 `net10.0-windows` 且無 `Microsoft.Extensions.*` 依賴，但尚未定義預設 `<Version>`，也尚未配置 GitHub Actions 發布管線或程式內自動更新功能。遠端儲存庫為 `btomij/StealthEpubReader`。

## Goals / Non-Goals

**Goals:**
- 在 `.csproj` 設定預設 `<Version>1.0.0</Version>`，支援 CI 建置以 `-p:Version`、`-p:AssemblyVersion`、`-p:FileVersion` 覆寫版號。
- 建立 `.github/workflows/release.yml`，支援 `v*.*.*` Tag 推送與 `workflow_dispatch` 手動觸發，自動打包輕量免安裝版 `StealthEpubReader-v<version>-win-x64.zip` 並發布至 GitHub Releases。
- 新增零第三方相依的 `UpdateService.cs`，僅使用 `HttpClient`、`System.Text.Json`、`System.IO.Compression.ZipFile` 實作版本檢查、下載解壓與 PowerShell 安全覆蓋重啟。
- 整合啟動延遲背景靜默檢查與系統匣右鍵選單「檢查更新」，發現新版本時以詢問式對話框確認，覆蓋時保留 `appsettings.json` 與既有 `data/` 使用者設定檔，更新前正確釋放 Hook 與系統匣資源。

**Non-Goals:**
- 不引入任何第三方自動更新框架（如 Squirrel、Velopack、AutoUpdater.NET）。
- 不實作背景靜默強制更新（必須經過使用者確認）。
- 不做數位簽章或 MSI/MSIX 安裝包。

## Decisions

1. **零依賴 GitHub Releases API 檢查**
   - 直接呼叫 `https://api.github.com/repos/btomij/StealthEpubReader/releases/latest`，加上 `User-Agent: StealthEpubReader/<version>` 與 `Accept: application/vnd.github+json` Header。
   - 資產篩選優先符合名稱含 `win-x64` 且以 `.zip` 結尾的檔案，若無則退回第一個 `.zip` 資產。
   - 版本號解析去除前綴 `v` 與 `-prerelease` / `+metadata` 後綴後，以 `System.Version` 比對目前組件版本（優先取 `AssemblyInformationalVersion` 或 `FileVersion` / `Assembly.GetName().Version` 的主要三段版號）。

2. **PowerShell 外部腳本安全覆蓋與重啟**
   - Windows 執行中無法覆蓋自身 `.exe` 與載入中的 `.dll`，因此下載 `.zip` 至 `%TEMP%\StealthEpubReaderUpdate\<guid>` 並解壓至子目錄 `extracted`，再寫出 `apply-update.ps1` 以 `powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File ...` 啟動。
   - 腳本流程：`Wait-Process -Id <pid> -Timeout 15 -ErrorAction SilentlyContinue` → 遞迴複製解壓檔案至原程式目錄，若目標已存在 `appsettings.json` 或位於 `data\` 目錄下（包含 `data\settings.json`、`data\library.json`）則跳過覆蓋 → `Start-Process` 重新啟動 `StealthEpubReader.exe` → `Start-Sleep -Seconds 3` 後清理暫存更新目錄。
   - 主程式在啟動更新腳本後呼叫 `Close()`（觸發 `Window_Closing`，儲存閱讀進度並呼叫 `_win32Stealth.Dispose()` 解除 `WH_KEYBOARD_LL` Hook、取消註冊熱鍵、移除 Tray Icon 及釋放 `_epubEngine`），再透過 `Application.Current.Shutdown()` 確保行程快速完全退出。

3. **詢問式互動與防打擾設計**
   - 啟動檢查在 `MainWindow_Loaded` 末端以 `Task.Run` 延遲 2 秒執行；無網路、API 限流或尚未發布任何 Release（404）時靜默忽略。
   - 手動檢查入口設於系統匣右鍵選單「檢查更新」，觸發時若已有更新流程進行中則避免重複檢查；已是最新版或連線失敗時以對話框明確告知。
   - 發現新版本時先確保視窗可見（非隱藏/穿透狀態可操作）或直接以明確標題顯示更新詢問對話框（含目前版本、最新版本、精簡版更新說明摘要，並註明保留使用者設定與書庫資料）。
   - 下載或套用失敗時，提供 `Yes/No` 對話框讓使用者選擇直接開啟瀏覽器前往該 Release 的 `html_url`。

4. **CI/CD 輕量免安裝版發布策略**
   - 採用 `dotnet publish src/StealthEpubReader/StealthEpubReader.csproj -c Release -r win-x64 --no-self-contained -p:Version=<version> -p:AssemblyVersion=<asmVer> -p:FileVersion=<asmVer> -p:DebugType=None -p:DebugSymbols=false -o publish`。
   - 避免使用 `--self-contained`，保持壓縮包體積輕量（約數 MB）；同時關閉 PDB 符號檔輸出。
   - 若版號包含 `-`（例如 `1.0.1-beta.1`），自動將 `softprops/action-gh-release@v2` 的 `prerelease` 設為 `true`。

## Risks / Trade-offs

- [GitHub API 未驗證請求有 60 次/小時的 IP 速率限制] → 僅於啟動時檢查一次與使用者手動點擊時檢查，背景檢查失敗靜默略過，手動檢查失敗提供開啟瀏覽器前往 Release 頁面的備援。
- [使用者將程式放於需要系統管理員權限的目錄（如 `Program Files`）] → 免安裝綠色版通常置於一般使用者可寫目錄；若複製失敗，腳本不會破壞原檔案，且使用者仍可透過 GitHub Release 頁面手動下載覆蓋。
- [PowerShell 清理自身正在執行的暫存目錄可能留下腳本本身] → 清理步驟使用 `Remove-Item -Recurse -Force -ErrorAction SilentlyContinue`，即便腳本檔因鎖定殘留，下次重開機或磁碟清理時 `%TEMP%` 會自動回收，不影響程式目錄整潔。
