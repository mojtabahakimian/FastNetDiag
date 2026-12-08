using System.IO;
using System.Text.Json;
using FastNetDiag.Models;
using FastNetDiag.Resources;

namespace FastNetDiag.Services;

public sealed record ConfigLoadResult(AppConfig Config, string? Notice);

public sealed class ConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    private readonly string _portable;
    private readonly string _fallback;
    private string? _activePath;

    public ConfigService()
        : this(Path.Combine(AppContext.BaseDirectory, "appsettings.json"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "FastNetDiag", "appsettings.json"))
    {
    }

    internal ConfigService(string portable, string fallback)
    {
        _portable = portable;
        _fallback = fallback;
    }

    public async Task<ConfigLoadResult> LoadAsync(CancellationToken token)
    {
        _activePath = File.Exists(_fallback) ? _fallback : _portable;
        try
        {
            if (!File.Exists(_activePath))
            {
                await SaveAsync(new AppConfig(), token);
                return new(new AppConfig(), null);
            }

            await using var stream = File.OpenRead(_activePath);
            var config = await JsonSerializer.DeserializeAsync<AppConfig>(stream, JsonOptions, token);
            var errors = config?.Validate();
            return config is not null && errors is { Count: 0 }
                ? new(config, null)
                : new(new AppConfig(), Strings.T(
                    "تنظیمات فایل معتبر نیست. مقادیر پیش‌فرض برای این اجرا بارگذاری شد.\n",
                    "Configuration file is invalid. Default values were loaded for this run.\n") +
                    (errors is null ? "" : string.Join('\n', errors)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new(new AppConfig(), Strings.T(
                "خواندن یا ساخت فایل تنظیمات ممکن نبود. مقادیر پیش‌فرض برای این اجرا بارگذاری شد.",
                "Could not read or create the settings file. Default values were loaded for this run."));
        }
    }

    public async Task<string> SaveAsync(AppConfig config, CancellationToken token)
    {
        var errors = config.Validate();
        if (errors.Count > 0)
            throw new InvalidDataException(string.Join('\n', errors));

        var path = _activePath ?? _portable;
        try
        {
            await WriteAsync(path, config, token);
        }
        catch (Exception exception) when (path == _portable && exception is IOException or UnauthorizedAccessException)
        {
            path = _fallback;
            await WriteAsync(path, config, token);
        }
        _activePath = path;
        return path;
    }

    private static async Task WriteAsync(string path, AppConfig config, CancellationToken token)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 4096, FileOptions.Asynchronous))
            {
                await JsonSerializer.SerializeAsync(stream, config, JsonOptions, token);
            }
            token.ThrowIfCancellationRequested();
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }
}
