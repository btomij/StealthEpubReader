## Context

`StealthEpubReader` 是一款基於 .NET 10 WPF 的極簡防抓包 EPUB 閱讀器，核心特性為無邊框透明視窗（`AllowsTransparency="True"`）、背景/文字雙層獨立透明度、滑鼠穿透幽靈模式、防截圖（`WDA_EXCLUDEFROMCAPTURE`）與極低記憶體佔用。

目前閱讀器透過 `EpubEngineService` 萃取純文字段落，並以 WPF `ScrollViewer` + `TextBlock` 進行橫式排版。由於 WPF 原生文字控制項不支援中文直書（`writing-mode: vertical-rl`），且引入 WebView2 會破壞透明背景、滑鼠穿透並大幅提高記憶體與 Runtime 依賴，本設計採用**純 WPF 自訂直排繪製元件（方案 A）**實作直式閱讀模式。

## Goals / Non-Goals

**Goals:**
- 自動偵測 EPUB 檔案是否為原生直排（OPF `page-progression-direction="rtl"` 與 CSS `writing-mode: vertical-rl`）。
- 實作輕量、高效能的純 WPF 直排繪製控制項 `VerticalTextView`，支援中文由上往下、由右往左排版、直排標點轉換、英數字旋轉，以及視窗高度改變時自動重排。
- 提供三種排版方向模式（`Auto` 自動偵測 / `Horizontal` 強制橫排 / `Vertical` 強制直排），允許強制將橫排書轉直排或將直排書轉橫排。
- 讓所有既有閱讀操作（滑鼠滾輪、左右鍵點擊翻頁、方向鍵、`Alt+J/K` 全域穿透滾動、`F5` 自動巡航、書籤跳轉、全書搜尋跳轉、進度記憶）在直排模式下運作一致。
- 維持 0 新增第三方套件、完全相容透明視窗與防抓包機制。

**Non-Goals:**
- 不實作完整 HTML/CSS 排版引擎（不支援浮動圖片、Ruby 注音標記、表格、複雜 CSS 樣式）。
- 不引入 WebView2 或 Chromium 渲染引擎。
- 不實作直排文字的滑鼠拖曳選取複製（閱讀器本身全視窗拖曳移動即佔用左鍵拖曳手勢）。

## Decisions

### Decision 1: 採用純 WPF 自訂 `FrameworkElement`（`VerticalTextView`）搭配可見區域虛擬化繪製
- **選擇**：新增 `Controls/VerticalTextView.cs` 繼承 `FrameworkElement`，於背景/佈局階段將文字切分為直排欄位清單（`List<VerticalColumn>`），並在 `OnRender(DrawingContext)` 時僅繪製位於目前 `ScrollViewer` 水平可視範圍內的直行。
- **替代方案**：
  - 使用多個 `StackPanel` + `TextBlock` 組合：單章數萬字會建立上萬個 WPF Visual 節點，導致嚴重的記憶體膨脹與 UI 凍結。
  - 引入 `WebView2`：與 `AllowsTransparency="True"` 衝突（airspace 問題），無法保留透明懸浮與點擊穿透特性。
- **理由**：直接透過 `DrawingContext` 繪製可見區間直行，兼顧 WPF 透明層合成相容性與長章節的毫秒級捲動效能。

### Decision 2: 統一 RTL 水平捲動與進度比例（`ScrollRatio`）映射
- **選擇**：在 `VerticalTextView` 中，將第 0 欄（文章開頭）放置於總寬度的最右側，往左依序遞增欄序；搭配 `ScrollViewer` 的水平捲動：
  - 章節開頭（`ScrollRatio = 0.0`）對應 `HorizontalOffset = ScrollableWidth`（最右側）。
  - 章節結尾（`ScrollRatio = 1.0`）對應 `HorizontalOffset = 0.0`（最左側）。
  - 進度換算：`ratio = ScrollableWidth > 0.5 ? 1.0 - (HorizontalOffset / ScrollableWidth) : 0.0`。
  - 往前閱讀（滾輪向下、左鍵單擊、自動巡航、`Alt+J`、`Left`、`Down`、`PageDown`、`Space`）均減少 `HorizontalOffset`（往左捲動）；抵達 `<= 0.5` 時無縫載入下一章開頭。
  - 往回閱讀（滾輪向上、右鍵單擊、`Alt+K`、`Right`、`Up`、`PageUp`）均增加 `HorizontalOffset`（往右捲動）；抵達 `>= ScrollableWidth - 0.5` 時無縫載入上一章結尾。
- **理由**：重用 `BookItem.ScrollRatio`（`0.0` ~ `1.0`），書籤、搜尋結果跳轉、全書百分比計算以及橫/直排即時切換時的位置保留完全無需改動持久化資料格式。

### Decision 3: EPUB 原生直式偵測策略
- **選擇**：在 `EpubEngineService.OpenBookAsync` 中檢查以下任一條件即判定 `IsNativeVertical = true`：
  1. OPF `<spine>` 的 `page-progression-direction` 屬性為 `rtl`（透過 `VersOne.Epub` 的 `Schema.Package.Spine` 屬性或對應 metadata 讀取）。
  2. EPUB 內含的 CSS 樣式表（`Content.Css`）中出現 `writing-mode` 設定為 `vertical-rl`（含 `-epub-writing-mode`、`-webkit-writing-mode`）。
  3. 前 3 個非空章節 XHTML 原始內容的 `<style>` / `style="..."` 屬性出現 `vertical-rl` 宣告。
- **理由**：實務上不同出版社製作的台灣/日本 EPUB 有時只寫 OPF `rtl`，有時只寫 CSS `vertical-rl`，多條件偵測可確保高準確率，且僅在開書時執行一次，效能影響可忽略。

### Decision 4: 直排標點符號與英數字排版規則
- **選擇**：
  - 常見中文括號與引號映射為對應的 Unicode 直排呈現形式（Vertical Forms，例如 `「」`→`﹁﹂`、`『』`→`﹃﹄`、`（）`→`︵︶`、`《》`→`︽︾`、`〈〉`→`︿﹀`、`【】`→`︻︼`、`〔〕`→`︹︺`、`—`→`︱`、`…`→`⋮`、`～`→`︴`）。
  - 逗號、頓號、句號（`，`、`、`、`。`、`．`）於直排字格內向右上微調偏移，貼近傳統直書美感。
  - 連續半形 ASCII 字母、數字與常見半形符號（如 `a-z`、`A-Z`、`0-9`）採用順時針旋轉 90° 繪製，避免單字直立造成英文單詞難以辨識。
  - 換行段落結束時換至下一欄，並在段落間適度留白（如 0.4 欄距或空行），維持段落區隔。

### Decision 5: 老闆鍵假報錯與偽裝模式互動
- **選擇**：
  - 觸發老闆鍵「假報錯 StackTrace」畫面時，一律暫時強制以橫排 `TextBlock` 呈現，解除假報錯後恢復原本的直/橫排視圖。
  - 一般閱讀下的內文偽裝外殼（Log / C# / PowerShell）在直排模式仍可正常運作，文字同樣經由 `CamouflageService` 轉換後交由直排元件渲染（但使用者可隨時一鍵切回橫排）。

## Risks / Trade-offs

- **[Risk] 某些 Windows 字型缺少 Unicode 直排呈現形式字形（Vertical Forms）** → 透過 WPF 內建字型回退（Font Fallback）機制自動補齊，並優先採用廣泛支援的 Unicode 區段（U+FE10–U+FE4F）；對於 `—`、`…` 等符號若需旋轉亦可作為後備。
- **[Risk] 視窗縮放高度時，直排總欄數與寬度會立即改變，容易造成閱讀位置跳動** → 在 `SizeChanged` 時記錄目前 `ScrollRatio`，重排完成後立即依原 `ScrollRatio` 還原對應 `HorizontalOffset`。
- **[Risk] 單章超長文字（數萬字）初次排版可能消耗數十毫秒** → 僅在文字、字體大小、行距或可用高度變更時重建欄位佈局快取，捲動時僅觸發可見欄位的 `OnRender`，不重算佈局。
- **[Risk] 既有設定檔 `settings.json` 不含 `ReadingDirectionMode` 欄位** → `AppSettings.ReadingDirectionMode` 預設為 `"Auto"`，舊版設定檔反序列化時可無縫向下相容，無須資料遷移。
