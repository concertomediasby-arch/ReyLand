using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using ConcertoDock.Interop;
using Microsoft.Win32;
using Windows.Devices.Radios;

namespace ConcertoDock.Services;

internal enum NetworkKind { Offline, Wifi, Cable }

/// <summary>Baterai, jaringan, dan volume untuk sisi kanan dock.</summary>
internal static class SystemStatus
{
    /// <summary>Null kalau komputer tidak punya baterai.</summary>
    public static (int Percent, bool Charging)? Battery()
    {
        const byte noBattery = 128, unknown = 255;
        if (!Native.GetSystemPowerStatus(out var s) || s.BatteryFlag == unknown || (s.BatteryFlag & noBattery) != 0 || s.Percent > 100) return null;
        return (s.Percent, s.AcLine == 1);
    }

    private static readonly ConcertoDock.Core.CpuMeter Cpu = new();
    private static (int Cpu, int Ram) _load;
    private static long _loadAt = long.MinValue / 2;

    /// <summary>Pemakaian CPU dan memori dalam persen. Diukur paling sering tiap 1,5 detik, karena dipakai bersama oleh baris modul dan widget.</summary>
    public static (int Cpu, int Ram) Load()
    {
        if (Environment.TickCount64 - _loadAt < 1500) return _load;
        _loadAt = Environment.TickCount64;
        int cpu = Native.GetSystemTimes(out long idle, out long kernel, out long user) ? Cpu.Read(idle, kernel, user) : 0;
        var memory = new Native.MEMORYSTATUS { Length = (uint)Marshal.SizeOf<Native.MEMORYSTATUS>() };
        return _load = (cpu, Native.GlobalMemoryStatusEx(ref memory) ? (int)memory.LoadPercent : 0);
    }

    public static NetworkKind Network()
    {
        try
        {
            var up = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0)
                .Select(n => n.NetworkInterfaceType).ToList();
            return up.Contains(NetworkInterfaceType.Wireless80211) ? NetworkKind.Wifi
                : up.Count > 0 ? NetworkKind.Cable : NetworkKind.Offline;
        }
        catch (NetworkInformationException) { return NetworkKind.Offline; }
    }

    /// <summary>Null kalau tidak ada perangkat suara.</summary>
    public static (int Percent, bool Muted)? Volume() => WithVolume<(int, bool)?>(volume =>
        volume.GetMasterVolumeLevelScalar(out float level) != 0 || volume.GetMute(out bool muted) != 0
            ? null : ((int)Math.Round(level * 100), muted));

    public static void SetVolume(int percent) => WithVolume(v => v.SetMasterVolumeLevelScalar(Math.Clamp(percent, 0, 100) / 100f, Guid.Empty));

    public static void SetMuted(bool muted) => WithVolume(v => v.SetMute(muted, Guid.Empty));

    private static T? WithVolume<T>(Func<IAudioEndpointVolume, T> use)
    {
        object? enumerator = null, endpoint = null;
        IMMDevice? device = null;
        try
        {
            enumerator = new MMDeviceEnumerator();
            if (((IMMDeviceEnumerator)enumerator).GetDefaultAudioEndpoint(0, 1, out device) != 0 || device is null) return default;
            if (device.Activate(typeof(IAudioEndpointVolume).GUID, 23, 0, out endpoint) != 0) return default;
            return use((IAudioEndpointVolume)endpoint);
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { return default; }
        finally
        {
            foreach (object? com in (object?[])[endpoint, device, enumerator])
                if (com is not null) Marshal.ReleaseComObject(com);
        }
    }

    /// <summary>Apakah Wi-Fi dan Bluetooth menyala. Null kalau alatnya tidak ada atau Windows tidak memberi tahu.</summary>
    public static async Task<(bool? Wifi, bool? Bluetooth)> RadiosAsync()
    {
        try
        {
            var radios = await Radio.GetRadiosAsync();
            return (IsOn(RadioKind.WiFi), IsOn(RadioKind.Bluetooth));

            bool? IsOn(RadioKind kind) => radios.FirstOrDefault(r => r.Kind == kind) is { } radio ? radio.State == RadioState.On : null;
        }
        catch (Exception e) when (e is COMException or TypeLoadException or UnauthorizedAccessException or InvalidOperationException or NotImplementedException) { return (null, null); }
    }

    /// <summary>Ruang kosong di drive Windows dalam GB. Null kalau tidak terbaca.</summary>
    public static long? FreeSpace()
    {
        try { return new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!).AvailableFreeSpace / (1L << 30); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    public static void OpenStart() => Native.PressKeys(0x5B);
    public static void OpenSearch() => Native.PressKeys(0x5B, 0x53);
    public static void OpenQuickSettings() => Native.PressKeys(0x5B, 0x41);
    public static void OpenNotifications() => Native.PressKeys(0x5B, 0x4E);
    public static void TakeScreenshot() => Native.PressKeys(0x5B, 0xA0, 0x53);
    public static void OpenTaskManager() => Native.PressKeys(0xA2, 0xA0, 0x1B);
    public static void Lock() => Native.LockWorkStation();

    /// <summary>Membuka alamat Windows, misalnya "ms-settings:bluetooth" atau "shell:Downloads".</summary>
    public static void Open(string address)
    {
        try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true })?.Dispose(); }
        catch (Win32Exception) { } // halaman itu tidak ada di versi Windows ini
    }

    /// <summary>
    /// Kalau tidak ada aplikasi yang cocok, Windows sendiri yang memberi tahu. Dijalankan di thread
    /// sendiri supaya notch tidak ikut tertahan oleh pesan itu atau oleh drive jaringan yang lambat.
    /// </summary>
    public static void OpenFile(string path)
    {
        var thread = new Thread(() =>
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, ErrorDialog = true, WorkingDirectory = Path.GetDirectoryName(path) ?? "" })?.Dispose(); }
            catch (Win32Exception) { } // pesannya sudah ditampilkan Windows
        }) { IsBackground = true, Name = "Buka file" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    public static void ShowInFolder(string path)
    {
        try { Process.Start("explorer.exe", $"/select,\"{path}\"")?.Dispose(); }
        catch (Win32Exception e) { App.Log(e); }
    }

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "ConcertoDock";

    public static bool StartsWithWindows
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(RunName) is not null;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(RunName, $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue(RunName, throwOnMissingValue: false);
        }
    }
}
