using System.Diagnostics;
using System.Security.Cryptography;
using Folio.Services;

namespace Folio.Tests;

/// <summary>
/// The release script signs in PowerShell and Folio verifies in .NET. If the
/// two ever disagree, installed copies stop receiving updates.
/// </summary>
public sealed class UpdateSigningScriptTests
{
    private static readonly string Sha256 = new('a', 64);

    [Fact]
    public void SignaturesFromTheReleaseScript_AreAcceptedByTheApp()
    {
        string[] output = RunPowerShell(
            $$"""
            $ErrorActionPreference = 'Stop'
            . '{{TestPaths.FromRepository("scripts/Folio.UpdateSigning.ps1")}}'
            $parameters = [Security.Cryptography.CngKeyCreationParameters]::new()
            $parameters.ExportPolicy = 'AllowPlaintextExport'
            $key = [Security.Cryptography.CngKey]::Create([Security.Cryptography.CngAlgorithm]::ECDsaP256, [NullString]::Value, $parameters)
            Get-FolioUpdatePublicKey $key
            Get-FolioUpdateSignature -Key $key -Version 1.6.0 -Architecture arm64 -Sha256 {{Sha256}}
            """);

        Assert.Equal(2, output.Length);
        Assert.True(UpdateSignature.IsValid("1.6.0", "arm64", Sha256, output[1], output[0]));
        Assert.False(UpdateSignature.IsValid("1.6.1", "arm64", Sha256, output[1], output[0]));
        Assert.False(UpdateSignature.IsValid("1.6.0", "x64", Sha256, output[1], output[0]));
    }

    /// <summary>A build without the key could never be updated again.</summary>
    [Fact]
    public void TheApp_ContainsAUsablePublicKey()
    {
        using ECDsa key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(UpdateSignature.PublicKey), out _);
        Assert.Equal(256, key.KeySize);
    }

    [Theory]
    [InlineData("scripts/Folio.UpdateSigning.ps1")]
    [InlineData("scripts/New-FolioUpdateKey.ps1")]
    [InlineData("scripts/Publish-FolioRelease.ps1")]
    [InlineData("scripts/Test-FolioInPlaceUpdate.ps1")]
    public void ReleaseScripts_ParseInWindowsPowerShell(string script) =>
        Assert.Empty(RunPowerShell(
            $$"""
            $errors = $null
            [void][Management.Automation.Language.Parser]::ParseFile('{{TestPaths.FromRepository(script)}}', [ref]$null, [ref]$errors)
            $errors | ForEach-Object Message
            """));

    private static string[] RunPowerShell(string script)
    {
        var startInfo = new ProcessStartInfo("powershell.exe")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (string argument in new[]
                 {
                     "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand",
                     Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(
                         "$ProgressPreference = 'SilentlyContinue'\n" + script))
                 })
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(startInfo)!;
        Task<string> error = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        Assert.True(process.WaitForExit(60_000));
        Assert.True(process.ExitCode == 0, error.Result);
        return output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
    }
}
