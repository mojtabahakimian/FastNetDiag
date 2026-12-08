using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace FastNetDiag.Services;

public static class AdminRelaunchService
{
    public static bool Restart()
    {
        using var process = Start([]);
        return process is not null;
    }

    public static async Task<int?> RunFixAsync(string action, string target, CancellationToken token)
    {
        using var process = Start(["--elevated-fix", action, "--target", target]);
        if (process is null)
            return null;
        await process.WaitForExitAsync(token).ConfigureAwait(false);
        return process.ExitCode;
    }

    private static Process? Start(string[] arguments)
    {
        var executable = Environment.ProcessPath ?? throw new InvalidOperationException("Executable path unavailable.");
        var start = new ProcessStartInfo(executable) { UseShellExecute = true, Verb = "runas" };
        if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "FastNetDiag.dll"));
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        try { return Process.Start(start) ?? throw new InvalidOperationException("Unable to launch elevated process."); }
        catch (Win32Exception exception) when (exception.NativeErrorCode == 1223)
        {
            return null;
        }
    }
}
