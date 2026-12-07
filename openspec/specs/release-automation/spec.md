# release-automation Specification

## Purpose
定義 `StealthEpubReader` 的 .NET 10 LTS 組件版號配置與 GitHub Actions 自動建置、封裝免安裝綠色版 ZIP 與發布 GitHub Release 流程。

## Requirements

### Requirement: Project targets .NET 10 LTS with overridable version
The project file `src/StealthEpubReader/StealthEpubReader.csproj` SHALL target `net10.0-windows` and define a default `<Version>1.0.0</Version>` property so that CI builds can override `Version`, `AssemblyVersion`, and `FileVersion` via MSBuild `-p:` properties.

#### Scenario: Local or CI build overrides version properties
- **WHEN** `dotnet publish` is invoked with `-p:Version=1.2.3 -p:AssemblyVersion=1.2.3 -p:FileVersion=1.2.3`
- **THEN** the published `StealthEpubReader.exe` SHALL contain `1.2.3` as its file version and product version without build errors or warnings

### Requirement: Automated GitHub Actions release workflow
The repository SHALL include `.github/workflows/release.yml` that builds, packages, and publishes a portable `win-x64` release to GitHub Releases on `v*.*.*` tag pushes and `workflow_dispatch` manual runs.

#### Scenario: Tag push triggers automated release
- **WHEN** a Git tag matching `v*.*.*` (e.g., `v1.0.0` or `v1.0.1-beta.1`) is pushed
- **THEN** the workflow SHALL run on `windows-latest` with `.NET 10.0.x` and `contents: write` permission
- **AND** strip the leading `v` for `Version` and strip any `-prerelease` suffix for `AssemblyVersion` and `FileVersion`
- **AND** publish with `-c Release -r win-x64 --no-self-contained -p:DebugType=None -p:DebugSymbols=false`
- **AND** package the output into `StealthEpubReader-v<version>-win-x64.zip`
- **AND** publish a GitHub Release using `softprops/action-gh-release@v2` with `generate_release_notes: true` and `prerelease: true` when the version contains `-`

#### Scenario: Manual dispatch triggers release
- **WHEN** a maintainer runs the workflow via `workflow_dispatch` with a specified version input
- **THEN** the workflow SHALL normalize the version tag and execute the same build, zip packaging, and GitHub Release publication steps
