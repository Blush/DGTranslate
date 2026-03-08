using System;
using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;
using Core;

namespace DGTranslate.Services;

[SupportedOSPlatform("windows")]
public sealed class WinAutostartService : IAutostartService
{
    private const string AppName = "DGTranslate";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public bool IsAutostartEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(AppName) != null;
    }

    public void SetAutostart(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
        if (key == null) return;

        if (enabled)
        {
            var path = Process.GetCurrentProcess().MainModule?.FileName;
            if (!string.IsNullOrEmpty(path))
            {
                key.SetValue(AppName, path);
            }
        }
        else
        {
            key.DeleteValue(AppName, false);
        }
    }
}
