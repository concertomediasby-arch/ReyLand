# Concerto Dock

Notch di tepi atas layar dan dock dua baris di bawah untuk Windows 11. Dock-nya bisa menggantikan taskbar.

![Dock tema terang dan gelap](pratinjau/dock.png)
![Notch dan dock](pratinjau/desktop.png)
![Enam halaman notch](pratinjau/halaman.png)
![Jendela Pengaturan](pratinjau/pengaturan.png)
![Pengaturan tampilan terang](pratinjau/pengaturan-terang.png)

Gambar di atas diambil dari aplikasinya yang berjalan di Linux lewat Wine, dengan lagu contoh.

## Memasang

1. Pasang [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) dari Microsoft.
2. Jalankan `ConcertoDock.exe`. File ini belum ditandatangani, jadi Windows bisa menampilkan peringatan SmartScreen.
3. Saat pertama dibuka, pilih tema dan apakah dock menggantikan taskbar.

## Memakai

| Yang dilakukan | Hasilnya |
|---|---|
| Sentuh notch dengan kursor | Notch terbuka |
| Scroll di notch, atau klik titiknya | Ganti halaman: Beranda, Musik, Fokus, Tugas, Kalender, Kontrol |
| Tekan + di baris modul | Pilih kartunya: Jam, Musik, Baterai, CPU dan RAM, Fokus, Tugas |
| Klik titik sembilan di baris modul | Menu Start |
| Klik ikon di dock | Buka, pindah ke jendelanya, atau kecilkan |
| Shift + klik, atau klik tengah | Buka jendela baru |
| Klik kanan ikon | Daftar jendela, sematkan, geser, tutup |
| Klik kanan baris modul, atau tombol di sisi kanan dock | Pengaturan dan keluar |
| Seret aplikasi ke dock | Sematkan |
| Tombol panah di dock | Taskbar Windows muncul sebentar, untuk ikon tray |

Dock mengecil jadi satu baris saat jendela aktif menempati areanya, misalnya jendela yang dimaksimalkan, supaya isinya tidak tertutup. Ini bisa dimatikan di Pengaturan. Di sana juga ada tombol untuk menyematkan aplikasi bawaan Windows.

Notch menipis saat jendela memenuhi layar supaya tab browser tetap bisa diklik. Notch dan dock sembunyi saat ada aplikasi layar penuh.

## Pengaturan

Buka lewat tombol di kanan atas notch, atau klik kanan baris modul lalu pilih Pengaturan. Halamannya: Umum, Tampilan, Notch, Dock, Baris modul, Musik, Daftar tugas, Fokus, Pintasan, dan Tentang. Kolom **Cari pengaturan** (Ctrl + F) menyaring halaman menurut isinya. Tombol bulan mengganti tampilan gelap dan terang untuk jendela itu saja; tema dock ada di halaman Tampilan.

## Kalau taskbar Windows tidak kembali

Taskbar kembali sendiri saat dock ditutup. Kalau tidak, jalankan ini di folder aplikasinya, atau mulai ulang Windows Explorer lewat Task Manager:

```
ConcertoDock.exe --pulihkan
```

## Data

Pengaturan, sematan, dan tugas disimpan di `%AppData%\ConcertoDock\settings.json`. Aplikasi ini tidak mengirim apa pun ke internet.

## Membangun dari kode

Butuh .NET SDK 10.

```
dotnet test tests/ConcertoDock.Core.Tests
dotnet publish src/ConcertoDock -c Release -p:PublishSingleFile=true -p:DebugType=none -o out
```

- `src/ConcertoDock.Core`: logika tanpa tampilan (urutan aplikasi, bentuk dock, pembesaran ikon, angka titik, timer, kalender, pengaturan), diuji di `tests/`.
- `src/ConcertoDock`: tampilan WPF dan sambungan ke Windows.

`ConcertoDock.exe --contoh` menampilkan lagu contoh, untuk melihat tampilan tanpa memutar musik.

Kode di folder ini ditulis dari nol dan bukan bagian dari aplikasi ReyLand; lisensi di akar repo ini berlaku untuk ReyLand.
