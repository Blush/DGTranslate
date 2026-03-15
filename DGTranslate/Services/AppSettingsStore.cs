using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DGTranslate.Services;

public sealed class AppSettingsStore : IAppSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private readonly string _localSettingsPath;
    private readonly IConfiguration? _configuration;
    private readonly KeyboardOptions _liveKeyboardOptions;
    private readonly IHotkeyHandlerReloader _hotkeyHandlerReloader;
    private readonly ILogger<AppSettingsStore> _logger;

    public AppSettingsStore(
        IConfiguration configuration,
        IHostEnvironment environment,
        KeyboardOptions liveKeyboardOptions,
        IHotkeyHandlerReloader hotkeyHandlerReloader,
        ILogger<AppSettingsStore>? logger = null)
    {
        _configuration = configuration;
        _liveKeyboardOptions = liveKeyboardOptions;
        _hotkeyHandlerReloader = hotkeyHandlerReloader;
        _logger = logger ?? NullLogger<AppSettingsStore>.Instance;
        _localSettingsPath = ResolveLocalSettingsPath(environment);
    }

    public Task UpdateKeyboardOptionsAsync(KeyboardOptions options, CancellationToken ct = default)
        => UpdateSectionAsync("Keyboard", options, ct);

    public Task UpdateSectionAsync<T>(string sectionName, T value, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(sectionName))
            throw new ArgumentException("Section name is required.", nameof(sectionName));

        ct.ThrowIfCancellationRequested();

        try
        {
            JsonObject root = LoadRoot();
            root[sectionName] = JsonSerializer.SerializeToNode(value, JsonOptions);

            WriteAtomic(root);
            TryReloadConfiguration();

            if (sectionName.Equals("Keyboard", StringComparison.OrdinalIgnoreCase) && value is KeyboardOptions options)
            {
                CopyKeyboardOptions(_liveKeyboardOptions, options);
                _hotkeyHandlerReloader.ReloadHandlers();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "UpdateSectionAsync failed for section '{SectionName}'.", sectionName);
            throw;
        }

        return Task.CompletedTask;
    }

    private JsonObject LoadRoot()
    {
        if (!File.Exists(_localSettingsPath))
            return new JsonObject();

        string json = File.ReadAllText(_localSettingsPath, Utf8NoBom);
        var node = JsonNode.Parse(json);
        return node as JsonObject ?? new JsonObject();
    }

    private void WriteAtomic(JsonObject root)
    {
        string dir = Path.GetDirectoryName(_localSettingsPath) ?? AppContext.BaseDirectory;
        string tmp = Path.Combine(dir, Path.GetRandomFileName());
        string json = root.ToJsonString(JsonOptions);

        File.WriteAllText(tmp, json, Utf8NoBom);

        if (File.Exists(_localSettingsPath))
            ReplaceWithRetry(tmp, _localSettingsPath);
        else
            MoveWithRetry(tmp, _localSettingsPath);
    }

    private static void ReplaceWithRetry(string source, string destination)
    {
        const int maxAttempts = 5;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                File.Replace(source, destination, null);
                return;
            }
            catch (IOException) when (attempt < maxAttempts)
            {
                System.Threading.Thread.Sleep(50 * attempt);
            }
        }

        File.Replace(source, destination, null);
    }

    private static void MoveWithRetry(string source, string destination)
    {
        const int maxAttempts = 5;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                File.Move(source, destination);
                return;
            }
            catch (IOException) when (attempt < maxAttempts)
            {
                System.Threading.Thread.Sleep(50 * attempt);
            }
        }

        File.Move(source, destination);
    }

    private void TryReloadConfiguration()
    {
        if (_configuration is IConfigurationRoot root)
        {
            root.Reload();
        }
    }

    private static void CopyKeyboardOptions(KeyboardOptions target, KeyboardOptions source)
    {
        target.SwitchLanguageScheme = source.SwitchLanguageScheme;
        target.AllowQuickTranslate = source.AllowQuickTranslate;
        target.AllowSwitchLanguage = source.AllowSwitchLanguage;
        target.LeftKeyLanguage = source.LeftKeyLanguage;
        target.RightKeyLanguage = source.RightKeyLanguage;
        target.DoubleCtrlDelayMs = source.DoubleCtrlDelayMs;
    }

    private static string ResolveLocalSettingsPath(IHostEnvironment environment)
    {
        if (!string.IsNullOrWhiteSpace(environment.ContentRootPath))
            return Path.Combine(environment.ContentRootPath, "appsettings.Local.json");

        return Path.Combine(AppContext.BaseDirectory, "appsettings.Local.json");
    }
}
