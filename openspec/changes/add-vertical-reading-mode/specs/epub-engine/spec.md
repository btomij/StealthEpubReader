# epub-engine Specification (Delta)

## ADDED Requirements

### Requirement: EPUB 原生直橫排方向自動偵測
The system SHALL 在開啟 EPUB 檔案時自動解析封裝檔（OPF）的 `<spine page-progression-direction>` 屬性以及內嵌 CSS / 章節樣式中的 `writing-mode`（含 `-epub-writing-mode`、`-webkit-writing-mode`）宣告，判定該書原生是否為直排（`IsNativeVertical`），以提供閱讀器自動排版依據。

#### Scenario: 開啟原生直排 EPUB 書籍
- **WHEN** 使用者開啟 OPF 含有 `page-progression-direction="rtl"` 或 CSS 含有 `writing-mode: vertical-rl` 的 EPUB 檔案
- **THEN** `EpubEngineService` 將 `IsNativeVertical` 標記為 `true`，供閱讀器於自動偵測模式下直接以直排顯示

#### Scenario: 開啟原生橫排 EPUB 書籍
- **WHEN** 使用者開啟未宣告 `rtl` 翻頁方向且未宣告 `vertical-rl` 樣式的標準橫排 EPUB 檔案
- **THEN** `EpubEngineService` 將 `IsNativeVertical` 標記為 `false`，供閱讀器於自動偵測模式下維持橫排顯示
