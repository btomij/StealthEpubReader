# appearance-customization Specification (Delta)

## ADDED Requirements

### Requirement: 閱讀排版方向模式切換與持久化
The system SHALL 提供「閱讀排版方向模式（`ReadingDirectionMode`）」設定，支援三種模式：`Auto`（自動依 EPUB 原檔偵測）、`Horizontal`（強制橫排）與 `Vertical`（強制直排），並於設定面板與頂部微型控制列提供即時切換入口且持久化儲存至 `settings.json`。

#### Scenario: 在設定面板切換排版方向模式
- **WHEN** 使用者在設定面板將排版方向由「自動偵測」切換為「強制直排」
- **THEN** 閱讀器立即將當前章節切換為直排顯示，保留當前閱讀進度比例，並將設定寫入 `settings.json`

#### Scenario: 透過頂部控制列快速循環切換排版方向
- **WHEN** 使用者點擊頂部微型控制列的排版方向按鈕
- **THEN** 系統依序循環切換「自動 / 橫排 / 直排」模式，即時更新按鈕狀態與閱讀區排版，且重啟程式後維持上次選擇的模式
