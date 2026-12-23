using System.Windows.Threading;

namespace ConcertoDock.Services;

/// <summary>Pekerjaan sesaat di thread sendiri, untuk bagian Windows dan WPF yang tidak bisa memakai thread biasa.</summary>
internal static class StaThread
{
    public static void Run(string name, Action work)
    {
        var thread = new Thread(() =>
        {
            try { work(); }
            finally { Dispatcher.FromThread(Thread.CurrentThread)?.InvokeShutdown(); } // WPF menyisakan jendela tersembunyi di tiap thread kalau tidak ditutup
        }) { IsBackground = true, Name = name };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }
}
