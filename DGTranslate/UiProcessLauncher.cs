using System;
using System.Diagnostics;
using System.Reflection;
using System.Text;

namespace DGTranslate;

internal static class UiProcessLauncher
{
    public static void Launch(string? initialText)
    {
        Process.Start(BuildStartInfo(initialText));
    }

    public static ProcessStartInfo BuildStartInfo(string? initialText)
    {
        var processPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(processPath))
        {
            throw new InvalidOperationException("Unable to determine process path.");
        }

        var startInfo = new ProcessStartInfo(processPath)
        {
            UseShellExecute = false
        };

        if (processPath.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase))
        {
            var entryAssemblyPath = Assembly.GetEntryAssembly()?.Location;
            if (string.IsNullOrWhiteSpace(entryAssemblyPath))
            {
                throw new InvalidOperationException("Unable to determine entry assembly path for dotnet host.");
            }

            startInfo.ArgumentList.Add(entryAssemblyPath);
        }

        startInfo.ArgumentList.Add("--ui");

        if (!string.IsNullOrWhiteSpace(initialText))
        {
            var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(initialText));
            startInfo.ArgumentList.Add("--text64");
            startInfo.ArgumentList.Add(payload);
        }

        return startInfo;
    }
}
