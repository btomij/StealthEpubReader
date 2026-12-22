## 1. 設定模型與 EPUB 直排方向偵測

- [x] 1.1 在 `src/StealthEpubReader/Models/AppSettings.cs` 新增 `ReadingDirectionMode` 屬性（預設 `"Auto"`，支援 `"Auto"` / `"Horizontal"` / `"Vertical"`）
- [x] 1.2 在 `src/StealthEpubReader/Services/EpubEngineService.cs` 新增 `IsNativeVertical` 唯讀屬性，於 `OpenBookAsync` 時解析 OPF `page-progression-direction="rtl"`、EPUB 內嵌 CSS 及前 3 章節樣式中的 `writing-mode: vertical-rl` 宣告

## 2. 純 WPF 自訂中文直排控制項 (`VerticalTextView`)

- [x] 2.1 建立 `src/StealthEpubReader/Controls/VerticalTextView.cs`（繼承 `FrameworkElement`），定義 `Text`、`FontFamily`、`FontSize`、`LineHeightMultiplier`、`Foreground`、`Padding`、`ViewportHeight` 等相依屬性與欄位佈局資料結構
- [x] 2.2 實作直排文字佈局引擎：由上往下排字、由右往左換欄、段落分隔、直排標點符號映射（`「」`→`﹁﹂`、`（）`→`︵︶`、`《》`→`︽︾`、`—`→`︱`、`…`→`⋮` 等）、句逗頓號右上微調與連續半形英數字順時針旋轉 90°
- [x] 2.3 實作可見水平區間虛擬化繪製（`OnRender` 僅繪製可視區域內直行）與 `MeasureOverride` 總寬度計算，確保長章節零卡頓且相容透明背景

## 3. 主視窗整合：排版切換、RTL 捲動互動與既有功能相容

- [x] 3.1 在 `src/StealthEpubReader/MainWindow.xaml` 閱讀區加入 `VerticalTextView`，並於頂部微型控制列新增快速切換鈕（自動/橫/直）及於設定抽屜新增「閱讀排版方向」下拉選單
- [x] 3.2 在 `src/StealthEpubReader/MainWindow.xaml.cs` 實作有效排版方向判定邏輯（依 `ReadingDirectionMode` 與 `_epubEngine.IsNativeVertical` 決定，且假報錯模式強制橫排）與外觀屬性同步（字型、字級、行距、文字色、雙層透明度）
- [x] 3.3 整合直排 RTL 水平捲動互動：滑鼠滾輪、左鍵/右鍵點擊翻頁、鍵盤方向鍵（`Left`/`Right`/`Up`/`Down`/`PageUp`/`PageDown`/`Space`）、`Alt+J / Alt+K` 全域穿透捲動、`F5` 自動巡航，以及章節邊界無縫切換上下章
- [x] 3.4 整合橫/直排共用的 `ScrollRatio` 進度換算、書籤/搜尋跳轉定位、視窗縮放重排位置保留，以及老闆鍵假報錯切換與還原邏輯

## 4. 建置與驗證

- [x] 4.1 執行 `dotnet build` 確認零編譯錯誤與警告
- [x] 4.2 驗證橫/直排即時切換、直排標點與英數字渲染、RTL 捲動跨章、自動巡航、視窗縮放保留進度與假報錯保護皆符合規格
