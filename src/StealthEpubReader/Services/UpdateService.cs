using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace StealthEpubReader.Services;

public sealed record UpdateCheckResult(
    bool IsUpdateAvailable,
    string CurrentVersion,
    string LatestVersion,
    string ReleaseNotesSummary,
    string? DownloadUrl,
    string ReleasePageUrl,
    string? ErrorMessage = null)
{
    public bool IsError => !string.IsNullOrEmpty(ErrorMessage);
}

/// <summary>
/// 零第三方套件依賴的 GitHub Releases 免安裝綠色版自動更新服務
/// </summary>
public sealed class UpdateService
{
    public const string RepoOwner = "btomij";
    public const string RepoName = "StealthEpubReader";
    public const string AppName = "StealthEpubReader";
    public const string ExeName = "StealthEpubReader.exe";

    public const string LatestReleaseApiUrl = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
    public const string FallbackReleasesPageUrl = $"https://github.com/{RepoOwner}/{RepoName}/releases";

    private static readonly HttpClient SharedHttpClient = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(20)
        };
        return client;
    }

    public static string GetCurrentVersionString()
    {
        var asm = Assembly.GetExecutingAssembly();
        var infoVer = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(infoVer))
        {
            int plusIdx = infoVer.IndexOf('+');
            return plusIdx > 0 ? infoVer[..plusIdx] : infoVer;
        }

        var v = asm.GetName().Version;
        return v != null ? $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}" : "1.0.0";
    }

    public static Version ParseComparableVersion(string? rawVersion)
    {
        if (string.IsNullOrWhiteSpace(rawVersion))
        {
            return new Version(0, 0, 0);
        }

        string clean = rawVersion.Trim();
        if (clean.StartsWith('v') || clean.StartsWith('V'))
        {
            clean = clean[1..];
        }

        int dashIdx = clean.IndexOf('-');
        if (dashIdx >= 0)
        {
            clean = clean[..dashIdx];
        }

        int plusIdx = clean.IndexOf('+');
        if (plusIdx >= 0)
        {
            clean = clean[..plusIdx];
        }

        if (Version.TryParse(clean, out var parsed))
        {
            return new Version(
                Math.Max(0, parsed.Major),
                Math.Max(0, parsed.Minor),
                Math.Max(0, parsed.Build));
        }

        return new Version(0, 0, 0);
    }

    public async Task<UpdateCheckResult> CheckForUpdateAsync(CancellationToken cancellationToken = default)
    {
        string currentVersionText = GetCurrentVersionString();
        Version currentVersion = ParseComparableVersion(currentVersionText);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApiUrl);
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue(AppName, currentVersion.ToString()));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

            using var response = await SharedHttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(
                    IsUpdateAvailable: false,
                    CurrentVersion: currentVersionText,
                    LatestVersion: currentVersionText,
                    ReleaseNotesSummary: string.Empty,
                    DownloadUrl: null,
                    ReleasePageUrl: FallbackReleasesPageUrl,
                    ErrorMessage: $"無法取得最新版本資訊 (HTTP {(int)response.StatusCode})。");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var root = doc.RootElement;

            string tagName = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() ?? string.Empty : string.Empty;
            string htmlUrl = root.TryGetProperty("html_url", out var htmlEl) && !string.IsNullOrWhiteSpace(htmlEl.GetString())
                ? htmlEl.GetString()!
                : FallbackReleasesPageUrl;
            string body = root.TryGetProperty("body", out var bodyEl) ? bodyEl.GetString() ?? string.Empty : string.Empty;

            string latestVersionText = tagName.TrimStart('v', 'V');
            if (string.IsNullOrWhiteSpace(latestVersionText))
            {
                return new UpdateCheckResult(
                    IsUpdateAvailable: false,
                    CurrentVersion: currentVersionText,
                    LatestVersion: currentVersionText,
                    ReleaseNotesSummary: string.Empty,
                    DownloadUrl: null,
                    ReleasePageUrl: htmlUrl,
                    ErrorMessage: "GitHub Release 未包含有效的版本標籤。");
            }

            Version latestVersion = ParseComparableVersion(tagName);
            string? downloadUrl = FindPreferredZipAssetUrl(root);
            bool isNewer = latestVersion > currentVersion && !string.IsNullOrWhiteSpace(downloadUrl);

            return new UpdateCheckResult(
                IsUpdateAvailable: isNewer,
                CurrentVersion: currentVersionText,
                LatestVersion: latestVersionText,
                ReleaseNotesSummary: BuildSummary(body),
                DownloadUrl: downloadUrl,
                ReleasePageUrl: htmlUrl);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return new UpdateCheckResult(
                IsUpdateAvailable: false,
                CurrentVersion: currentVersionText,
                LatestVersion: currentVersionText,
                ReleaseNotesSummary: string.Empty,
                DownloadUrl: null,
                ReleasePageUrl: FallbackReleasesPageUrl,
                ErrorMessage: $"檢查更新時發生連線或解析錯誤：{ex.Message}");
        }
    }

    private static string? FindPreferredZipAssetUrl(JsonElement root)
    {
        if (!root.TryGetProperty("assets", out var assetsEl) || assetsEl.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        string? fallbackZipUrl = null;
        foreach (var asset in assetsEl.EnumerateArray())
        {
            string name = asset.TryGetProperty("name", out var nameEl) ? nameEl.GetString() ?? string.Empty : string.Empty;
            string url = asset.TryGetProperty("browser_download_url", out var urlEl) ? urlEl.GetString() ?? string.Empty : string.Empty;

            if (string.IsNullOrWhiteSpace(url) || !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (name.Contains("win-x64", StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }

            fallbackZipUrl ??= url;
        }

        return fallbackZipUrl;
    }

    private static string BuildSummary(string rawBody)
    {
        if (string.IsNullOrWhiteSpace(rawBody))
        {
            return "（此版本未提供更新說明）";
        }

        var lines = rawBody
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Take(8)
            .ToList();

        string summary = string.Join(Environment.NewLine, lines);
        const int maxChars = 420;
        if (summary.Length > maxChars)
        {
            summary = summary[..maxChars].TrimEnd() + "...";
        }

        return summary;
    }

    /// <summary>
    /// 下載並解壓新版 ZIP 至暫存資料夾，產生並啟動隱藏的 apply-update.ps1 腳本
    /// </summary>
    public async Task DownloadAndLaunchUpdaterAsync(UpdateCheckResult update, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(update.DownloadUrl))
        {
            throw new InvalidOperationException("找不到可供下載的更新壓縮檔網址。");
        }

        string tempRoot = Path.Combine(Path.GetTempPath(), $"{AppName}Update", Guid.NewGuid().ToString("N"));
        string zipPath = Path.Combine(tempRoot, "update.zip");
        string extractDir = Path.Combine(tempRoot, "extracted");
        Directory.CreateDirectory(tempRoot);

        // 1. 下載 ZIP
        using (var request = new HttpRequestMessage(HttpMethod.Get, update.DownloadUrl))
        {
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue(AppName, ParseComparableVersion(update.CurrentVersion).ToString()));
            using var response = await SharedHttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            await using var remoteStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var fileStream = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await remoteStream.CopyToAsync(fileStream, cancellationToken);
        }

        // 2. 解壓縮
        ZipFile.ExtractToDirectory(zipPath, extractDir, overwriteFiles: true);

        string sourceDir = ResolveExtractedContentRoot(extractDir);
        string targetDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string exePath = Path.Combine(targetDir, ExeName);
        int currentPid = Environment.ProcessId;

        // 3. 寫出 PowerShell 更新腳本（使用 UTF-8 BOM 確保 Windows PowerShell 5.1 正確解析中文路徑）
        string scriptPath = Path.Combine(tempRoot, "apply-update.ps1");
        string scriptContent = BuildApplyUpdateScript(currentPid, sourceDir, targetDir, exePath, tempRoot);
        await File.WriteAllTextAsync(scriptPath, scriptContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), cancellationToken);

        // 4. 以隱藏視窗啟動更新腳本
        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        var proc = Process.Start(psi);
        if (proc == null)
        {
            throw new InvalidOperationException("無法啟動背景更新腳本。");
        }
    }

    private static string ResolveExtractedContentRoot(string extractDir)
    {
        if (File.Exists(Path.Combine(extractDir, ExeName)))
        {
            return extractDir;
        }

        var subDirs = Directory.GetDirectories(extractDir);
        if (subDirs.Length == 1 && File.Exists(Path.Combine(subDirs[0], ExeName)))
        {
            return subDirs[0];
        }

        return extractDir;
    }

    private static string EscapePowerShellSingleQuoted(string value)
    {
        return value.Replace("'", "''");
    }

    private static string BuildApplyUpdateScript(int pid, string sourceDir, string targetDir, string exePath, string tempRoot)
    {
        string sSource = EscapePowerShellSingleQuoted(sourceDir);
        string sTarget = EscapePowerShellSingleQuoted(targetDir);
        string sExe = EscapePowerShellSingleQuoted(exePath);
        string sTemp = EscapePowerShellSingleQuoted(tempRoot);

        return $$"""
$ErrorActionPreference = 'SilentlyContinue'
$pidToWait = {{pid}}
$sourceDir = '{{sSource}}'
$targetDir = '{{sTarget}}'
$exePath = '{{sExe}}'
$tempRoot = '{{sTemp}}'

# 1. 等待原程式完全退出（避免單例鎖定、檔案佔用或全域 Hook 未釋放）
Wait-Process -Id $pidToWait -Timeout 15 -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400

# 2. 遞迴複製解壓後的檔案，並跳過已存在的使用者設定檔與書庫資料（appsettings.json 與 data\）
$sourcePrefix = $sourceDir.TrimEnd('\') + '\'
$files = Get-ChildItem -LiteralPath $sourceDir -Recurse -File
foreach ($file in $files) {
    $relPath = $file.FullName.Substring($sourcePrefix.Length)
    $destPath = Join-Path -Path $targetDir -ChildPath $relPath

    $isProtectedConfig = ($relPath -ieq 'appsettings.json') -or ($relPath -ilike 'data\*')
    if ($isProtectedConfig -and (Test-Path -LiteralPath $destPath)) {
        continue
    }

    $destParent = Split-Path -Path $destPath -Parent
    if (-not (Test-Path -LiteralPath $destParent)) {
        New-Item -ItemType Directory -Path $destParent -Force | Out-Null
    }

    Copy-Item -LiteralPath $file.FullName -Destination $destPath -Force
}

# 3. 重新啟動更新後的應用程式
if (Test-Path -LiteralPath $exePath) {
    Start-Process -FilePath $exePath -WorkingDirectory $targetDir
}

# 4. 數秒後清理暫存更新目錄
Start-Sleep -Seconds 3
Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
""";
    }

    public static void OpenReleasePage(string? url)
    {
        string target = string.IsNullOrWhiteSpace(url) ? FallbackReleasesPageUrl : url;
        try
        {
            Process.Start(new ProcessStartInfo(target)
            {
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore shell open failures
        }
    }
}
