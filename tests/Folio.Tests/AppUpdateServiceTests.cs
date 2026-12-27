using System.Net;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using Folio.Models;
using Folio.Services;
using Folio.ViewModels;

namespace Folio.Tests;

public sealed class AppUpdateServiceTests : IDisposable
{
    private const string Sha256A = "8ECB3092AE5BD6883F8A75BBEA03D9800251E0C23FDBE1BF4D91FD3A62565561";
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), "Folio.Tests", Guid.NewGuid().ToString("N"));
    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    private string PublicKey => Convert.ToBase64String(_key.ExportSubjectPublicKeyInfo());

    private string Sign(string version, string sha256, string? architecture = null) =>
        Convert.ToBase64String(_key.SignData(
            UpdateSignature.BuildPayload(
                version,
                architecture ?? AppUpdateService.CurrentInstallerArchitectureSuffix,
                sha256),
            HashAlgorithmName.SHA256));

    private AppUpdateManifest SignedManifest(string version, byte[] payload)
    {
        string sha256 = Convert.ToHexString(SHA256.HashData(payload));
        return new AppUpdateManifest
        {
            Version = version,
            DownloadUrl = "https://github.com/mrfost07/Folio/releases/download/" +
                $"v{version}/Folio_Setup_{version}_{AppUpdateService.CurrentInstallerArchitectureSuffix}.exe",
            Sha256 = sha256,
            Size = payload.Length,
            Signature = Sign(version, sha256)
        };
    }

    [Fact]
    public void InstallerAssetSelection_UsesTheCurrentProcessArchitecture()
    {
        Assert.Equal("x64", AppUpdateService.GetInstallerArchitectureSuffix(Architecture.X64));
        Assert.Equal("arm64", AppUpdateService.GetInstallerArchitectureSuffix(Architecture.Arm64));
        Assert.True(AppUpdateService.IsInstallerAssetName("Folio_Setup_1.2.4_x64.exe", "x64"));
        Assert.False(AppUpdateService.IsInstallerAssetName("Folio_Setup_1.2.4_arm64.exe", "x64"));
        Assert.True(AppUpdateService.IsInstallerAssetName("Folio_Setup_1.2.4_arm64.exe", "arm64"));
        Assert.True(AppUpdateService.IsInstallerAssetName("Folio_Setup_1.4.8_x64.exe", "x64"));
        Assert.True(AppUpdateService.IsInstallerAssetName("Folio_Setup_1.4.8_arm64.exe", "arm64"));
        Assert.False(AppUpdateService.IsInstallerAssetName("Folio_Setup_1.4.3_x64_Full.exe", "x64"));
        Assert.False(AppUpdateService.IsInstallerAssetName("Folio_Setup_1.4.3_arm64_Full.exe", "arm64"));
        Assert.True(AppUpdateService.IsInstallerDownloadCompatibleWithArchitecture(
            "https://deskbox.fun/Folio_Setup_1.2.4_arm64.exe",
            "arm64"));
        Assert.False(AppUpdateService.IsInstallerDownloadCompatibleWithArchitecture(
            "https://deskbox.fun/Folio_Setup_1.2.4_x64.exe",
            "arm64"));
        Assert.True(AppUpdateService.IsInstallerDownloadCompatibleWithArchitecture(
            "https://example.com/download/latest",
            "arm64"));
        Assert.Equal(
            $"Folio_Setup_1.2.4_{AppUpdateService.CurrentInstallerArchitectureSuffix}.exe",
            AppUpdateService.GetInstallerFileName(new Uri("https://example.com/download/latest"), "1.2.4"));
    }

    [Fact]
    public void ManifestInstallerSelection_UsesIndependentArm64Metadata()
    {
        var manifest = new AppUpdateManifest
        {
            Version = "1.3.8",
            DownloadUrl = "https://deskbox.fun/Folio_Setup_1.3.8_x64.exe",
            Sha256 = new string('A', 64),
            Size = 101,
            Arm64DownloadUrl = "https://deskbox.fun/Folio_Setup_1.3.8_arm64.exe",
            Arm64Sha256 = new string('B', 64),
            Arm64Size = 202
        };

        Assert.True(AppUpdateService.TrySelectInstallerForArchitecture(manifest, "arm64"));
        Assert.EndsWith("_arm64.exe", manifest.DownloadUrl, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(new string('B', 64), manifest.Sha256);
        Assert.Equal(202, manifest.Size);
    }

    [Fact]
    public void ManifestInstallerSelection_LeavesPrimaryMetadataForX64()
    {
        var manifest = new AppUpdateManifest
        {
            Version = "1.3.8",
            DownloadUrl = "https://deskbox.fun/Folio_Setup_1.3.8_x64.exe",
            Sha256 = new string('A', 64),
            Size = 101,
            Arm64DownloadUrl = "https://deskbox.fun/Folio_Setup_1.3.8_arm64.exe",
            Arm64Sha256 = new string('B', 64),
            Arm64Size = 202
        };

        Assert.True(AppUpdateService.TrySelectInstallerForArchitecture(manifest, "x64"));
        Assert.EndsWith("_x64.exe", manifest.DownloadUrl, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(new string('A', 64), manifest.Sha256);
        Assert.Equal(101, manifest.Size);
    }

    [Fact]
    public void LocalizedSummary_PrefersEnglishWhenLocaleIsMissing()
    {
        var manifest = new AppUpdateManifest
        {
            Summary =
            {
                ["zh-CN"] = "中文摘要",
                ["zh-TW"] = "繁體摘要",
                ["en-US"] = "English summary"
            }
        };

        Assert.Equal("English summary", manifest.GetLocalizedSummary("de-DE"));
        Assert.Equal("中文摘要", manifest.GetLocalizedSummary("zh-CN"));
        Assert.Equal("繁體摘要", manifest.GetLocalizedSummary("zh-TW"));
        Assert.Equal("繁體摘要", manifest.GetLocalizedSummary("zh-MO"));
    }

    [Theory]
    [InlineData("https://pan.quark.cn/s/version-specific", "https://mirror.example.com/deskbox")]
    [InlineData("javascript:alert('unsafe')", "http://mirror.example.com/deskbox")]
    [InlineData("", "")]
    public void ManualUpdateDownloadUrl_AlwaysOpensOfficialDownloadPage(string manualUrl, string mirrorUrl)
    {
        var manifest = new AppUpdateManifest
        {
            ManualDownloadUrl = manualUrl,
            MirrorUrl = mirrorUrl
        };

        Assert.Equal(
            "https://mrfost07.github.io/folio/download/",
            SettingsViewModel.GetManualUpdateDownloadUrl(manifest));
        Assert.Equal("https://mrfost07.github.io/folio/download/", SettingsViewModel.GetManualUpdateDownloadUrl(null));
    }

    [Theory]
    [InlineData("1.2.1", "1.2.2", true)]
    [InlineData("1.2.1", "v1.2.2", true)]
    [InlineData("1.2.1", "1.2.2-beta.1", true)]
    [InlineData("1.2.1", "1.2.1", false)]
    [InlineData("1.2.1", "1.2.0", false)]
    [InlineData("1.2.1", "not-a-version", false)]
    public void IsRemoteVersionNewer_ComparesSemanticVersionPrefix(string currentVersion, string remoteVersion, bool expected)
    {
        Assert.Equal(expected, AppUpdateService.IsRemoteVersionNewer(currentVersion, remoteVersion));
    }

    [Fact]
    public async Task CheckForUpdatesAsync_ReadsManifestAndDetectsUpdate()
    {
        string signature = Sign("1.2.2", Sha256A);
        using var httpClient = CreateHttpClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """
                {
                  "ScHeMaVeRsIoN": "1",
                  "version": "1.2.2",
                  "downloadUrl": "https://github.com/mrfost07/Folio/releases/download/v1.2.2/Folio_Setup_1.2.2_x64.exe",
                  "manualDownloadUrl": "https://pan.quark.cn/s/version-specific",
                  "sha256": "SHA",
                  "signature": "SIGNATURE",
                  "SiZe": "1234",
                  "summary": {
                    "zh-CN": "修复多屏定位"
                  },
                  "futureManifestField": { "ignored": true }
                }
                """.Replace("SHA", Sha256A).Replace("SIGNATURE", signature),
                Encoding.UTF8,
                "application/json")
        });

        var service = new AppUpdateService(
            httpClient,
            "https://deskbox.fun/update/stable.json",
            _tempRoot,
            updatePublicKey: PublicKey);

        var result = await service.CheckForUpdatesAsync("1.2.1");

        Assert.Equal(AppUpdateCheckStatus.UpdateAvailable, result.Status);
        Assert.NotNull(result.Manifest);
        Assert.Equal(1, result.Manifest.SchemaVersion);
        Assert.Equal("1.2.2", result.Manifest.Version);
        Assert.Equal(1234, result.Manifest.Size);
        Assert.Equal("https://pan.quark.cn/s/version-specific", result.Manifest.ManualDownloadUrl);
        Assert.Same(result, service.LastCheckResult);
    }

    [Fact]
    public async Task CheckForUpdatesAsync_FallsBackToGitHubReleaseWhenManifestUnavailable()
    {
        using var httpClient = CreateHttpClient(request =>
        {
            string url = request.RequestUri!.ToString();
            if (url.Contains("stable.json", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            if (url.EndsWith(".sig", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(Sign("1.2.4", Sha256A) + "\n")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """
                    {
                      "tag_name": "v1.2.4",
                      "html_url": "https://github.com/mrfost07/Folio/releases/tag/v1.2.4",
                      "body": "## Highlights\n- Improved update flow",
                      "assets": [
                        {
                          "name": "Folio_Setup_1.2.4_x64.exe.sig",
                          "browser_download_url": "https://github.com/mrfost07/Folio/releases/download/v1.2.4/Folio_Setup_1.2.4_x64.exe.sig",
                          "size": 88
                        },
                        {
                          "name": "Folio_Setup_1.2.4_x64.exe",
                          "browser_download_url": "https://github.com/mrfost07/Folio/releases/download/v1.2.4/Folio_Setup_1.2.4_x64.exe",
                          "size": 23423211,
                          "digest": "sha256:8ecb3092ae5bd6883f8a75bbea03d9800251e0c23fdbe1bf4d91fd3a62565561"
                        }
                      ]
                    }
                    """,
                    Encoding.UTF8,
                    "application/json")
            };
        });

        var service = new AppUpdateService(
            httpClient,
            "https://deskbox.fun/update/stable.json",
            _tempRoot,
            AppUpdateService.DefaultGitHubLatestReleaseApiUrl,
            PublicKey);

        var result = await service.CheckForUpdatesAsync("1.2.3");

        Assert.Equal(AppUpdateCheckStatus.UpdateAvailable, result.Status);
        Assert.NotNull(result.Manifest);
        Assert.Equal("1.2.4", result.Manifest.Version);
        Assert.Equal("https://github.com/mrfost07/Folio/releases/download/v1.2.4/Folio_Setup_1.2.4_x64.exe", result.Manifest.DownloadUrl);
        Assert.Equal("8ECB3092AE5BD6883F8A75BBEA03D9800251E0C23FDBE1BF4D91FD3A62565561", result.Manifest.Sha256);
        Assert.Equal(23423211, result.Manifest.Size);
        Assert.Equal("https://github.com/mrfost07/Folio/releases/tag/v1.2.4", result.Manifest.ReleaseNotesUrl);
        Assert.Equal("## Highlights\n- Improved update flow", result.Manifest.GetReleaseNotesForLocale("en-US"));
    }

    [Fact]
    public async Task CheckForUpdatesAsync_FallsBackToGitHubShaAssetWhenDigestMissing()
    {
        using var httpClient = CreateHttpClient(request =>
        {
            string url = request.RequestUri!.ToString();
            if (url.Contains("stable.json", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            if (url.EndsWith(".sig", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(Sign("1.2.4", Sha256A) + "\n")
                };
            }

            if (url.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        "8ECB3092AE5BD6883F8A75BBEA03D9800251E0C23FDBE1BF4D91FD3A62565561  Folio_Setup_1.2.4_x64.exe",
                        Encoding.UTF8,
                        "text/plain")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """
                    {
                      "tag_name": "v1.2.4",
                      "html_url": "https://github.com/mrfost07/Folio/releases/tag/v1.2.4",
                      "assets": [
                        {
                          "name": "Folio_Setup_1.2.4_x64.exe.sig",
                          "browser_download_url": "https://github.com/mrfost07/Folio/releases/download/v1.2.4/Folio_Setup_1.2.4_x64.exe.sig",
                          "size": 88
                        },
                        {
                          "name": "Folio_Setup_1.2.4_x64.exe",
                          "browser_download_url": "https://github.com/mrfost07/Folio/releases/download/v1.2.4/Folio_Setup_1.2.4_x64.exe",
                          "size": 23423211
                        },
                        {
                          "name": "Folio_Setup_1.2.4_x64.exe.sha256",
                          "browser_download_url": "https://github.com/mrfost07/Folio/releases/download/v1.2.4/Folio_Setup_1.2.4_x64.exe.sha256",
                          "size": 95
                        }
                      ]
                    }
                    """,
                    Encoding.UTF8,
                    "application/json")
            };
        });

        var service = new AppUpdateService(
            httpClient,
            "https://deskbox.fun/update/stable.json",
            _tempRoot,
            AppUpdateService.DefaultGitHubLatestReleaseApiUrl,
            PublicKey);

        var result = await service.CheckForUpdatesAsync("1.2.3");

        Assert.Equal(AppUpdateCheckStatus.UpdateAvailable, result.Status);
        Assert.NotNull(result.Manifest);
        Assert.Equal("8ECB3092AE5BD6883F8A75BBEA03D9800251E0C23FDBE1BF4D91FD3A62565561", result.Manifest.Sha256);
    }

    [Fact]
    public async Task DownloadUpdateAsync_RejectsInstallerWithoutHash()
    {
        using var httpClient = CreateHttpClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent([1, 2, 3])
        });
        var service = new AppUpdateService(httpClient, updateRootPath: _tempRoot);

        var result = await service.DownloadUpdateAsync(new AppUpdateManifest
        {
            Version = "1.2.2",
            DownloadUrl = "https://deskbox.fun/Folio_Setup_1.2.2_x64.exe"
        });

        Assert.False(result.Success);
        Assert.Equal(AppUpdateDownloadFailureKind.HashMissing, result.FailureKind);
    }

    [Fact]
    public async Task DownloadUpdateAsync_VerifiesSha256AndWritesInstaller()
    {
        byte[] payload = Encoding.UTF8.GetBytes("folio-installer");
        using var httpClient = CreateHttpClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(payload)
        });
        var service = new AppUpdateService(httpClient, updateRootPath: _tempRoot, updatePublicKey: PublicKey);

        var result = await service.DownloadUpdateAsync(SignedManifest("1.2.2", payload));

        Assert.True(result.Success, $"{result.FailureKind}: {result.ErrorMessage}");
        Assert.True(File.Exists(result.FilePath));
        Assert.Equal(payload, await File.ReadAllBytesAsync(result.FilePath!));
    }

    [Fact]
    public async Task DownloadUpdateAsync_RejectsAnotherFileThanTheSignedOne()
    {
        using var httpClient = CreateHttpClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(Encoding.UTF8.GetBytes("replaced"))
        });
        var service = new AppUpdateService(httpClient, updateRootPath: _tempRoot, updatePublicKey: PublicKey);

        var result = await service.DownloadUpdateAsync(
            SignedManifest("1.2.2", Encoding.UTF8.GetBytes("folio-installer")));

        Assert.Equal(AppUpdateDownloadFailureKind.HashMismatch, result.FailureKind);
        Assert.Null(service.LastDownloadedInstallerPath);
    }

    [Fact]
    public async Task DownloadUpdateAsync_UsesAnInstallerThatIsAlreadyHere()
    {
        byte[] payload = Encoding.UTF8.GetBytes("folio-installer");
        int requests = 0;
        AppUpdateService StartFolio() => new(
            CreateHttpClient(_ =>
            {
                requests++;
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) };
            }),
            updateRootPath: _tempRoot,
            updatePublicKey: PublicKey);
        AppUpdateManifest manifest = SignedManifest("999.0.0", payload);
        await StartFolio().DownloadUpdateAsync(manifest);

        // A restart: the sweep keeps the waiting version and nothing is
        // downloaded again.
        AppUpdateService restarted = StartFolio();
        restarted.PruneStaleInstallerDirectories();
        var result = await restarted.DownloadUpdateAsync(manifest);

        Assert.True(result.Success);
        Assert.Equal(1, requests);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("another key")]
    [InlineData("another version")]
    [InlineData("another architecture")]
    [InlineData("another file")]
    [InlineData("not base64")]
    public async Task ReleasesWithoutAValidSignature_AreNeitherOfferedNorDownloaded(string problem)
    {
        byte[] payload = Encoding.UTF8.GetBytes("folio-installer");
        AppUpdateManifest manifest = SignedManifest("1.2.2", payload);
        using ECDsa otherKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        manifest.Signature = problem switch
        {
            "missing" => string.Empty,
            "another key" => Convert.ToBase64String(otherKey.SignData(
                UpdateSignature.BuildPayload(
                    "1.2.2", AppUpdateService.CurrentInstallerArchitectureSuffix, manifest.Sha256),
                HashAlgorithmName.SHA256)),
            "another version" => Sign("1.2.1", manifest.Sha256),
            "another architecture" => Sign("1.2.2", manifest.Sha256, "arm"),
            "another file" => Sign("1.2.2", Sha256A),
            _ => "not a signature"
        };
        using var httpClient = CreateHttpClient(request =>
            request.RequestUri!.AbsolutePath.EndsWith("stable.json", StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(manifest))
                }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        var service = new AppUpdateService(
            httpClient,
            "https://deskbox.fun/update/stable.json",
            _tempRoot,
            updatePublicKey: PublicKey);

        Assert.Equal(
            AppUpdateCheckStatus.InvalidManifest,
            (await service.CheckForUpdatesAsync("1.2.1")).Status);
        Assert.Equal(
            AppUpdateDownloadFailureKind.InvalidManifest,
            (await service.DownloadUpdateAsync(manifest)).FailureKind);
        Assert.Equal(
            AppUpdateCheckStatus.UpToDate,
            (await service.CheckForUpdatesAsync("1.2.2")).Status);
    }

    [Fact]
    public async Task Install_RefusesAnInstallerThatChangedAfterItsDownload()
    {
        byte[] payload = Encoding.UTF8.GetBytes("folio-installer");
        using var httpClient = CreateHttpClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(payload)
        });
        var service = new AppUpdateService(httpClient, updateRootPath: _tempRoot, updatePublicKey: PublicKey);
        var download = await service.DownloadUpdateAsync(SignedManifest("1.2.2", payload));
        await File.AppendAllTextAsync(download.FilePath!, "changed");

        var result = service.StartInstallerHelper(download.FilePath!);

        Assert.False(result.Success);
        Assert.Contains("has changed", result.ErrorMessage, StringComparison.Ordinal);
        Assert.Null(service.LastDownloadedInstallerPath);
    }

    [Fact]
    public async Task UnattendedInstalls_OfOneVersionStopAfterThreeTries()
    {
        byte[] payload = Encoding.UTF8.GetBytes("folio-installer");
        using var httpClient = CreateHttpClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(payload)
        });
        var service = new AppUpdateService(httpClient, updateRootPath: _tempRoot, updatePublicKey: PublicKey);
        Assert.False(service.HasInstallAttemptsLeft());
        var download = await service.DownloadUpdateAsync(SignedManifest("1.2.2", payload));
        string attempts = Path.Combine(_tempRoot, "install-attempts.txt");

        await File.WriteAllTextAsync(attempts, "1.2.1 3");
        Assert.True(service.HasInstallAttemptsLeft());
        await File.WriteAllTextAsync(attempts, "1.2.2 2");
        Assert.True(service.HasInstallAttemptsLeft());

        // The changed file stops the third try before anything starts.
        await File.AppendAllTextAsync(download.FilePath!, "changed");
        Assert.False(service.StartUnattendedInstall(null).Success);
        Assert.Equal("1.2.2 3", await File.ReadAllTextAsync(attempts));

        await service.DownloadUpdateAsync(SignedManifest("1.2.2", payload));
        Assert.False(service.HasInstallAttemptsLeft());
    }

    [Fact]
    public void DevelopmentBuilds_NeverInstallUpdatesByThemselves() =>
        Assert.False(AppUpdateService.IsInstalledForCurrentUserOnly(AppContext.BaseDirectory));

    /// <summary>
    /// Every installed copy and the release script agree on this text. A
    /// change here would lock installed copies out of updates.
    /// </summary>
    [Fact]
    public void SignedText_KeepsItsPublishedFormat() =>
        Assert.Equal(
            "folio-update-v1\n1.6.0\nx64\nABCD",
            Encoding.UTF8.GetString(UpdateSignature.BuildPayload("1.6.0", "x64", "abcd")));

    [Fact]
    public async Task DownloadUpdateAsync_RejectsInstallerForAnotherArchitecture()
    {
        byte[] payload = Encoding.UTF8.GetBytes("folio-installer");
        string sha256 = Convert.ToHexString(SHA256.HashData(payload));
        string otherArchitecture = AppUpdateService.CurrentInstallerArchitectureSuffix == "arm64"
            ? "x64"
            : "arm64";
        using var httpClient = CreateHttpClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(payload)
        });
        var service = new AppUpdateService(httpClient, updateRootPath: _tempRoot);

        var result = await service.DownloadUpdateAsync(new AppUpdateManifest
        {
            Version = "1.2.2",
            DownloadUrl = $"https://deskbox.fun/Folio_Setup_1.2.2_{otherArchitecture}.exe",
            Sha256 = sha256,
            Size = payload.Length
        });

        Assert.False(result.Success);
        Assert.Equal(AppUpdateDownloadFailureKind.InvalidManifest, result.FailureKind);
    }

    [Fact]
    public async Task DownloadUpdateAsync_ReportsCallerCancellationSeparately()
    {
        using var httpClient = CreateHttpClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent([1, 2, 3])
        });
        var service = new AppUpdateService(httpClient, updateRootPath: _tempRoot, updatePublicKey: PublicKey);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var result = await service.DownloadUpdateAsync(
            SignedManifest("1.2.2", [1, 2, 3]),
            cancellationToken: cancellation.Token);

        Assert.False(result.Success);
        Assert.Equal(AppUpdateDownloadFailureKind.Cancelled, result.FailureKind);
    }

    [Fact]
    public async Task PrepareDetachedUpdaterHelper_CopiesUpdaterOutsideAppDirectory()
    {
        string appDirectory = Path.Combine(_tempRoot, "app");
        string updateRoot = Path.Combine(_tempRoot, "updates");
        Directory.CreateDirectory(appDirectory);

        string sourceExe = Path.Combine(appDirectory, "Folio.Updater.exe");
        string sourceRuntimeConfig = Path.Combine(appDirectory, "Folio.Updater.runtimeconfig.json");
        string nativeModule = Path.Combine(appDirectory, "folio_native.dll");
        await File.WriteAllTextAsync(sourceExe, "exe");
        await File.WriteAllTextAsync(sourceRuntimeConfig, "{}");
        await File.WriteAllTextAsync(nativeModule, "native");

        string detachedExe = AppUpdateService.PrepareDetachedUpdaterHelper(appDirectory, updateRoot);

        Assert.True(File.Exists(detachedExe));
        Assert.NotEqual(sourceExe, detachedExe);
        Assert.StartsWith(Path.Combine(updateRoot, "helper"), detachedExe, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("exe", await File.ReadAllTextAsync(detachedExe));
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(detachedExe)!, "Folio.Updater.runtimeconfig.json")));
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(detachedExe)!, "folio_native.dll")));
    }

    [Fact]
    public void TryGetInstallDirectory_ReturnsCurrentDeskBoxExecutableDirectory()
    {
        string installDirectory = Directory.CreateDirectory(Path.Combine(_tempRoot, "D-drive", "DeskBox")).FullName;
        string appPath = Path.Combine(installDirectory, "Folio.exe");
        File.WriteAllText(appPath, "exe");

        bool resolved = AppUpdateService.TryGetInstallDirectory(appPath, out string actualDirectory);

        Assert.True(resolved);
        Assert.Equal(installDirectory, actualDirectory, ignoreCase: true);
        Assert.False(AppUpdateService.TryGetInstallDirectory(
            Path.Combine(installDirectory, "OtherApp.exe"),
            out _));
    }

    [Fact]
    public async Task ContentManifestFetch_AcceptsNotesOnlyManifest_AndRejectsInstallerOnlyManifest()
    {
        // The Store channel's synthesized manifest carries a
        // ms-windowsstore:// download target; the display path must accept a
        // manifest that has notes but no installer link at all.
        string notesOnlyJson =
            """{"schemaVersion":1,"channel":"stable","version":"1.5.9","releaseNotesUrl":"https://github.com/mrfost07/Folio/releases/tag/v1.5.9"}""";
        string installerOnlyJson =
            """{"schemaVersion":1,"channel":"stable","version":"1.5.9","downloadUrl":"https://deskbox.fun/Folio_Setup.exe","sha256":"aa"}""";

        var notesClient = CreateHttpClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(notesOnlyJson, Encoding.UTF8, "application/json")
        });
        AppUpdateManifest? accepted = await AppUpdateService.FetchContentManifestAsync(
            "https://deskbox.fun/update/stable.json", notesClient, CancellationToken.None);
        Assert.NotNull(accepted);
        Assert.Equal("1.5.9", accepted!.Version);
        Assert.True(AppUpdateManifest.IsSafeReleaseNotesUrl(accepted.ReleaseNotesUrl));

        var installerClient = CreateHttpClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(installerOnlyJson, Encoding.UTF8, "application/json")
        });
        AppUpdateManifest? rejected = await AppUpdateService.FetchContentManifestAsync(
            "https://deskbox.fun/update/stable.json", installerClient, CancellationToken.None);
        Assert.Null(rejected);
    }

    [Fact]
    public void ReleaseNotesOnlyManifest_PointsAtGitHubTagForExactVersion()
    {
        AppUpdateManifest manifest = AppUpdateService.CreateReleaseNotesOnlyManifest("1.5.9");

        Assert.Equal("1.5.9", manifest.Version);
        Assert.Equal(
            "https://github.com/mrfost07/Folio/releases/tag/v1.5.9",
            manifest.ReleaseNotesUrl);
        Assert.True(AppUpdateManifest.IsSafeReleaseNotesUrl(manifest.ReleaseNotesUrl));
        Assert.True(manifest.HasReleaseNotesOrUrl);
        Assert.False(AppUpdateService.IsManifestUsable(manifest));
    }

    public void Dispose()
    {
        _key.Dispose();
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static HttpClient CreateHttpClient(Func<HttpRequestMessage, HttpResponseMessage> handler)
    {
        return new HttpClient(new StubHttpMessageHandler(handler));
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(_handler(request));
        }
    }

    [Theory]
    [InlineData("https://deskbox.fun/update/Folio_Setup.exe", true)]
    [InlineData("https://cdn.deskbox.fun/Folio_Setup.exe", true)]
    [InlineData("https://github.com/mrfost07/Folio/releases/download/v1.5.2/Folio_Setup.exe", true)]
    [InlineData("http://deskbox.fun/update/Folio_Setup.exe", false)]
    [InlineData("https://evil.example.com/Folio_Setup.exe", false)]
    [InlineData("https://deskbox.fun.evil.example.com/Folio_Setup.exe", false)]
    [InlineData("https://github.evil.example.com/Folio_Setup.exe", false)]
    [InlineData("https://github.com/attacker/evil/releases/download/v1.0.0/Folio_Setup.exe", false)]
    [InlineData("https://github.com/mrfost07/Folio/blob/main/Folio_Setup.exe", false)]
    [InlineData("https://objects.githubusercontent.com/some-asset-path", false)]
    public void IsManifestUsable_PinsTheInstallerOriginToTrustedHttpsHosts(
        string downloadUrl,
        bool expected)
    {
        var manifest = new AppUpdateManifest
        {
            Version = "1.5.2.0",
            DownloadUrl = downloadUrl
        };

        Assert.Equal(expected, AppUpdateService.IsManifestUsable(manifest));
    }

    [Fact]
    public void IsManifestUsable_RejectsAnUntrustedArm64DownloadUrl()
    {
        var manifest = new AppUpdateManifest
        {
            Version = "1.5.2.0",
            DownloadUrl = "https://deskbox.fun/update/Folio_Setup_x64.exe",
            Arm64DownloadUrl = "http://evil.example.com/Folio_Setup_arm64.exe"
        };

        Assert.False(AppUpdateService.IsManifestUsable(manifest));
    }

    public static TheoryData<string, string> AppCultureToInstallerLanguageCases => new()
    {
        { LocalizationService.LanguageChinese, "chinesesimplified" },
        { LocalizationService.LanguageChineseTraditional, "chinesetraditional" },
        { LocalizationService.LanguageEnglish, "english" },
        { LocalizationService.LanguageJapanese, "japanese" },
        { LocalizationService.LanguageGerman, "german" },
        { LocalizationService.LanguagePortuguese, "brazilianportuguese" },
        { LocalizationService.LanguageHindi, "hindi" },
        { LocalizationService.LanguageSpanish, "spanish" },
        { LocalizationService.LanguageFrench, "french" },
        { LocalizationService.LanguageArabic, "arabic" },
        { LocalizationService.LanguageBengali, "bengali" },
        { LocalizationService.LanguageRussian, "russian" },
        { LocalizationService.LanguageKorean, "korean" },
    };

    [Theory]
    [MemberData(nameof(AppCultureToInstallerLanguageCases))]
    public void InstallerLanguageMapping_CoversEveryAppLanguage(
        string appCultureName,
        string installerLanguage)
    {
        // Reverse of InstallLanguageCode in installer/Folio.iss (identical
        // [Languages] in Folio.arm64.iss) — extend both sides together.
        Assert.Equal(installerLanguage, AppUpdateService.MapAppCultureToInstallerLanguage(appCultureName));
    }

    [Fact]
    public void InstallerLanguageMapping_RejectsValuesOutsideTheAppLanguageDomain()
    {
        Assert.Null(AppUpdateService.MapAppCultureToInstallerLanguage(null));
        Assert.Null(AppUpdateService.MapAppCultureToInstallerLanguage(string.Empty));
        Assert.Null(AppUpdateService.MapAppCultureToInstallerLanguage(LocalizationService.LanguageSystem));
        Assert.Null(AppUpdateService.MapAppCultureToInstallerLanguage("zh-HK"));
        Assert.Null(AppUpdateService.MapAppCultureToInstallerLanguage("fr-CA"));
    }

    [Fact]
    public void InstallerLanguageMapping_AgreesWithTheUpdaterWhitelist()
    {
        // The app-side mapping and the updater-side whitelist are two halves
        // of one contract; every mapped name must survive the whitelist so
        // the /LANG pin can never be silently dropped for a shipped language.
        foreach (object?[] row in AppCultureToInstallerLanguageCases)
        {
            string installerLanguage = (string)row[1]!;
            Assert.Equal(
                installerLanguage,
                Folio.Updater.Program.ResolveInstallerLanguage(installerLanguage));
        }
    }
}
