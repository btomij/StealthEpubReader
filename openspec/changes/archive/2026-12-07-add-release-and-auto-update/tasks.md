## 1. 專案 .NET 10 LTS 與版號配置

- [x] 1.1 在 `src/StealthEpubReader/StealthEpubReader.csproj` 確認 `TargetFramework` 為 `net10.0-windows` 並新增預設 `<Version>1.0.0</Version>`

## 2. GitHub Actions 自動發布管線

- [x] 2.1 建立 `.github/workflows/release.yml`，設定 `v*.*.*` Tag 推送與 `workflow_dispatch` 觸發條件、`contents: write` 權限、版號解析、`.NET 10.0.x` 輕量免安裝發布、ZIP 封裝與 `softprops/action-gh-release@v2` 自動發布

## 3. 免安裝綠色版詢問式自動更新服務與整合

- [x] 3.1 建立 `src/StealthEpubReader/Services/UpdateService.cs`，以零第三方依賴實作 GitHub Latest Release 查詢、版號比對、ZIP 資產選取、下載解壓與產生隱藏執行的 `apply-update.ps1`（等待原行程退出、保留既有 `appsettings.json` 與 `data\` 使用者設定檔、覆蓋更新後重啟並清理暫存目錄）
- [x] 3.2 在 `src/StealthEpubReader/Services/Win32StealthService.cs` 的系統匣右鍵選單新增「檢查更新」項目與 `TrayCheckUpdateRequested` 事件
- [x] 3.3 在 `src/StealthEpubReader/MainWindow.xaml.cs` 整合啟動延遲 2 秒背景靜默檢查更新、系統匣手動檢查更新、詢問式更新確認對話框、安全釋放資源退出重啟與失敗開啟 Release 頁面備援

## 4. 建置與發布驗證

- [x] 4.1 執行 `dotnet build` 驗證 `.NET 10` 編譯為 0 警告、0 錯誤
- [x] 4.2 本機模擬執行 `dotnet publish src/StealthEpubReader/StealthEpubReader.csproj -c Release -r win-x64 --no-self-contained -p:Version=1.2.3 -p:AssemblyVersion=1.2.3 -p:FileVersion=1.2.3 -p:DebugType=None -p:DebugSymbols=false -o publish`，驗證輸出體積輕量、產物完整且 `StealthEpubReader.exe` 的 `FileVersion` 正確寫入為 `1.2.3`，完成後清理本機模擬 `publish` 目錄
