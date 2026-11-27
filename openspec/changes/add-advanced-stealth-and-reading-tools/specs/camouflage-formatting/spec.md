## ADDED Requirements

### Requirement: 程式碼、系統 Log 與 PowerShell 偽裝外殼模式
The system SHALL 提供可即時切換的內文偽裝外殼格式（包含「無偽裝」、「系統執行 Log 偽裝模式」、「C# 程式碼註解偽裝模式」、「PowerShell 終端機偽裝模式」），自動將小說段落包裝於逼真的日誌時間戳記、程式碼結構或 PowerShell 命令列與 `VERBOSE:` 輸出中。

#### Scenario: 切換為系統 Log 偽裝外殼模式
- **WHEN** 使用者選擇「系統 Log 偽裝模式」（或按快捷鍵 `Ctrl+L` 循環切換偽裝格式）
- **THEN** 閱讀器內文每一段落自動加上如 `[17:10:05 INF] Worker[04]: ` 之日誌前綴，且切換過程保留當前章節閱讀位置

#### Scenario: 切換為 C# 程式碼註解偽裝外殼模式
- **WHEN** 使用者選擇「C# 程式碼註解偽裝模式」
- **THEN** 閱讀器內文自動穿插模擬的 C# 方法簽章並將小說段落轉為 `// ` 單行或區塊註解格式顯示

#### Scenario: 切換為 PowerShell 終端機偽裝外殼模式
- **WHEN** 使用者選擇「PowerShell 終端機偽裝模式」（或點選「PowerShell 經典深藍」保護色主題）
- **THEN** 閱讀器內文自動穿插逼真的 `PS C:\Users\...\workspace>` 指令提示字元、Cmdlet 參數與 `VERBOSE:` 執行輸出，將小說段落自然融入 PowerShell 終端機環境中
