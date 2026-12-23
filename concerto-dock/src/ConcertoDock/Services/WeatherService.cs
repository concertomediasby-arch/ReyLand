using System.Net;
using System.Net.Http;
using ConcertoDock.Core;

namespace ConcertoDock.Services;

/// <summary>Mengambil cuaca kota yang dipilih dari Open-Meteo. Tidak ada permintaan ke internet selama kota kosong atau cuaca dimatikan.</summary>
internal sealed class WeatherService
{
    private readonly RefreshPlan _plan = new();
    private HttpClient? _http;
    private City? _city;
    private bool _busy, _sample;

    public WeatherReport? Report { get; private set; }

    /// <summary>Sebab percobaan terakhir gagal, atau null. Laporan lama, kalau ada, tetap dipakai.</summary>
    public string? Problem { get; private set; }

    public event Action? Changed;

    /// <summary>Cuaca contoh, untuk melihat tampilan tanpa internet.</summary>
    public void UseSample() => _sample = true;

    /// <summary>Dipanggil tiap detik di thread tampilan; hanya mengambil data kalau sudah waktunya.</summary>
    public async void Tick(City? city, bool enabled)
    {
        if (!enabled) city = null;
        if (city?.Latitude != _city?.Latitude || city?.Longitude != _city?.Longitude)
        {
            (_city, Report, Problem) = (city, null, null);
            _plan.Reset();
            Changed?.Invoke();
        }
        if (Report?.IsStale(DateTimeOffset.Now) == true)
        {
            Report = null;
            Changed?.Invoke();
        }
        if (_city is not { } wanted || _busy || !_plan.IsDue(DateTimeOffset.Now)) return;

        _busy = true;
        var (report, problem) = _sample ? (Sample(), null) : await FetchAsync(wanted);
        _busy = false;
        if (_city != wanted && (_city?.Latitude != wanted.Latitude || _city?.Longitude != wanted.Longitude)) return; // kotanya keburu diganti
        Problem = problem;
        if (report is null) _plan.Failed(DateTimeOffset.Now);
        else
        {
            Report = report;
            _plan.Succeeded(DateTimeOffset.Now);
        }
        Changed?.Invoke();
    }

    public void Retry() => _plan.Reset();

    private async Task<(WeatherReport?, string?)> FetchAsync(City city)
    {
        try
        {
            _http ??= new() { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 1 << 20 };
            using var response = await _http.GetAsync(WeatherReport.Address(city));
            // Jatah gratisnya dihitung per alamat internet, dan satu alamat bisa dipakai banyak pelanggan provider.
            if (response.StatusCode == HttpStatusCode.TooManyRequests) return (null, "Jatah gratis Open-Meteo di jaringan ini sedang habis.");
            if (!response.IsSuccessStatusCode) return (null, $"Open-Meteo sedang bermasalah (kode {(int)response.StatusCode}).");
            return WeatherReport.Parse(await response.Content.ReadAsStringAsync(), DateTimeOffset.Now) is { } report
                ? (report, null) : (null, "Jawaban dari internet tidak terbaca."); // misalnya halaman masuk Wi-Fi umum
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException) { return (null, "Periksa koneksi internet."); }
    }

    private static WeatherReport Sample()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        return new(27, 30, Sky.CerahBerawan, "Cerah berawan", DateTime.Now.Hour is >= 6 and < 18,
        [
            new(today, Sky.Hujan, "Hujan sedang", 22, 29, 80), new(today.AddDays(1), Sky.Petir, "Hujan petir", 21, 28, 90),
            new(today.AddDays(2), Sky.Berawan, "Berawan", 22, 30, 35), new(today.AddDays(3), Sky.Cerah, "Cerah", 22, 31, 10),
        ], DateTimeOffset.Now);
    }
}
