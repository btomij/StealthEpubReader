## Why

台灣與日本出版的 EPUB 電子書多數採用傳統中文直式排版（由上往下、由右往左），但目前閱讀器僅以 WPF 原生 `TextBlock` 進行橫式純文字渲染，無法原汁原味呈現直排書籍，也無法讓習慣直書閱讀的使用者切換直排。採用純 WPF 自訂直排元件（方案 A），可在不引入 WebView2、完全保留透明背景、滑鼠穿透、防截圖與極低記憶體佔用的前提下，提供原生級的直式閱讀體驗。

## What Changes

- **EPUB 直/橫排自動偵測**：在 `EpubEngineService` 開啟書籍時解析 OPF 的 `page-progression-direction`（`rtl`）以及內嵌 CSS / 內聯樣式中的 `writing-mode: vertical-rl`（含 `-epub-writing-mode` / `-webkit-writing-mode`），自動判定該書原生排版方向。
- **純 WPF 自訂中文直排排版控制項 (`VerticalTextView`)**：新增輕量級 WPF 自訂繪製元件，依視窗高度自動折行、由上往下排字、由右往左推進直行，並支援：
  - 直排標點自動映射與調整（如 `「」`→`﹁﹂`、`『』`→`﹃﹄`、`（）`→`︵︶`、`《》`→`︽︾`、`——`、`……` 等直排表現）。
  - 連續英文字母與數字順時針旋轉 90° 排版，維持直書視覺一致性。
  - 與現有字型、字體大小、行距倍數（作為直排欄距）、文字顏色與雙層獨立透明度完全同步。
- **直排閱讀互動與既有功能無縫整合**：
  - 滑鼠滾輪、左鍵/右鍵翻頁、方向鍵、`Alt+J / Alt+K` 全域穿透滾動、自動巡航 (`F5`) 皆支援直排水平 RTL 捲動（往左前進閱讀，往右回溯，抵達最左端自動接下一章、最右端回上一章）。
  - 閱讀進度百分比 (`ScrollRatio`)、書籤跳轉、搜尋跳轉與視窗縮放重排在橫/直排模式間維持一致換算（0% = 章節開頭／最右側，100% = 章節結尾／最左側）。
  - 進入「假報錯 StackTrace」老闆鍵畫面時一律維持橫排顯示，確保偽裝逼真不穿幫。
- **閱讀方向設定與快速切換**：
  - 在 `AppSettings` 新增 `ReadingDirectionMode`（`Auto` 自動偵測 / `Horizontal` 強制橫排 / `Vertical` 強制直排），預設為 `Auto`。
  - 在設定抽屜與頂部微型控制列提供直/橫排切換按鈕與提示。

## Capabilities

### New Capabilities
- `vertical-reading-layout`: 純 WPF 中文直排渲染控制項與水平 RTL 閱讀互動（排字、直排標點轉換、捲動、翻頁、巡航與進度換算）。

### Modified Capabilities
- `epub-engine`: 新增解析 EPUB 封裝檔與 CSS 以自動偵測書籍原生直式/橫式排版方向的能力。
- `appearance-customization`: 新增閱讀排版方向模式（自動／橫排／直排）設定、UI 控制項與設定持久化。

## Impact

- `src/StealthEpubReader/Controls/VerticalTextView.cs`（新增）：純 WPF 自訂直排排版與繪製控制項。
- `src/StealthEpubReader/Services/EpubEngineService.cs`：新增原生直/橫排偵測邏輯，並公開書籍偵測結果。
- `src/StealthEpubReader/Models/AppSettings.cs`：新增 `ReadingDirectionMode` 設定屬性。
- `src/StealthEpubReader/MainWindow.xaml` 與 `MainWindow.xaml.cs`：整合橫/直排視圖切換、水平 RTL 捲動/翻頁/自動巡航、頂部快速切換鈕與設定面板選項。
- 無新增任何第三方 NuGet 套件或外部 Runtime 依賴，維持單檔可攜與極低記憶體佔用。
