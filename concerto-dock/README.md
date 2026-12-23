# Concerto Dock

Notch di tepi atas layar dan dock dua baris di bawah untuk Windows 11. Dock-nya bisa menggantikan taskbar.

![Dock tema terang dan gelap](pratinjau/dock.png)
![Notch dan dock](pratinjau/desktop.png)
![Jadwal salat di notch dan di baris modul](pratinjau/salat.png)
![Enam halaman notch lainnya](pratinjau/halaman.png)
![Jendela Pengaturan](pratinjau/pengaturan.png)
![Pengaturan jadwal salat](pratinjau/pengaturan-salat.png)
![Pengaturan tampilan terang](pratinjau/pengaturan-terang.png)

Gambar di atas diambil dari aplikasinya yang berjalan di Linux lewat Wine, dengan lagu contoh. Volume, baterai, Wi-Fi, dan Bluetooth di halaman Kontrol juga contoh, karena Wine tidak punya.

## Memasang

1. Pasang [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) dari Microsoft.
2. Jalankan `ConcertoDock.exe`. File ini belum ditandatangani, jadi Windows bisa menampilkan peringatan SmartScreen.
3. Saat pertama dibuka, pilih tema dan apakah dock menggantikan taskbar.

## Memakai

| Yang dilakukan | Hasilnya |
|---|---|
| Sentuh notch dengan kursor | Notch terbuka |
| Klik ikon di bar bawah notch, klik panah di tepinya, atau scroll | Ganti halaman: Beranda, Musik, Fokus, Tugas, Kalender, Salat, Kontrol |
| Klik panah serong di kanan atas notch | Panelnya membesar atau kembali ringkas |
| Klik + atau pensil di halaman Tugas | Menambah tugas, atau mengubah nama dan menghapusnya |
| Klik **Fokus** di sebuah tugas | Timer fokus mulai untuk tugas itu |
| Tekan + di baris modul | Pilih kartunya: Jam, Musik, Baterai, CPU dan RAM, Fokus, Tugas, Jadwal salat |
| Klik titik sembilan di baris modul | Menu Start |
| Klik ikon di dock | Buka, pindah ke jendelanya, atau kecilkan |
| Shift + klik, atau klik tengah | Buka jendela baru |
| Klik kanan ikon | Daftar jendela, sematkan, geser, tutup |
| Klik kanan baris modul, atau tombol di sisi kanan dock | Pengaturan dan keluar |
| Seret aplikasi ke dock | Sematkan |
| Tombol panah di dock | Taskbar Windows muncul sebentar, untuk ikon tray |

Dock mengecil jadi satu baris saat jendela aktif menempati areanya, misalnya jendela yang dimaksimalkan, supaya isinya tidak tertutup. Ini bisa dimatikan di Pengaturan. Di sana juga ada tombol untuk menyematkan aplikasi bawaan Windows.

Notch menipis saat jendela memenuhi layar supaya tab browser tetap bisa diklik. Notch dan dock sembunyi saat ada aplikasi layar penuh.

## Jadwal salat

Buka halaman **Salat** di notch, tekan **Pilih kota**, lalu cari kota atau kabupatenmu. Pencarian juga mengenal ibu kota kabupaten dan sebutan sehari-hari, misalnya Purwokerto, Solo, atau Jogja. Setelah itu kartu Salat muncul di baris modul.

Saat waktunya masuk, notch terbuka sebentar dan Windows berbunyi. Pengingat 5, 10, atau 15 menit sebelumnya bisa dinyalakan di Pengaturan. Tidak ada suara azan.

Jadwalnya dihitung di laptop dari letak matahari, dengan kriteria Kemenag: Subuh 20° dan Isya 18° di bawah ufuk, Asar saat bayangan sama panjang dengan bendanya, ditambah pengaman 2 menit. Hasilnya dibandingkan dengan 152 waktu dari jadwal Kemenag untuk 23 kabupaten/kota yang dimuat media: 146 sama persis, 6 berselisih 1 menit. Datanya ada di `tests/ConcertoDock.Core.Tests/PrayerTests.cs`.

Kemenag menghitung Magrib lebih lambat dan Terbit lebih awal di dataran tinggi seperti Bandung dan Bogor. Aplikasi menebaknya dari ketinggian tiap daerah, dan tebakan itu bisa meleset. Kalau Magrib di sini berselisih sekitar 4 menit dari jadwal resmi kotamu, ubah **Hitung sebagai dataran tinggi** di Pengaturan.

## Pengaturan

Buka lewat ikon roda gigi di bar notch, atau klik kanan baris modul lalu pilih Pengaturan. Halamannya: Umum, Tampilan, Notch, Dock, Baris modul, Musik, Daftar tugas, Fokus, Jadwal salat, Pintasan, dan Tentang. Kolom **Cari pengaturan** (Ctrl + F) menyaring halaman menurut isinya. Tombol bulan mengganti tampilan gelap dan terang untuk jendela itu saja; tema dock ada di halaman Tampilan.

## Kalau taskbar Windows tidak kembali

Taskbar kembali sendiri saat dock ditutup. Kalau tidak, jalankan ini di folder aplikasinya, atau mulai ulang Windows Explorer lewat Task Manager:

```
ConcertoDock.exe --pulihkan
```

## Data

Pengaturan, sematan, tugas, dan kota disimpan di `%AppData%\ConcertoDock\settings.json`. Aplikasi ini tidak mengirim apa pun ke internet.

## Membangun dari kode

Butuh .NET SDK 10.

```
dotnet test tests/ConcertoDock.Core.Tests
dotnet publish src/ConcertoDock -c Release -p:PublishSingleFile=true -p:DebugType=none -o out
```

- `src/ConcertoDock.Core`: logika tanpa tampilan (urutan aplikasi, bentuk dock, pembesaran ikon, angka titik, timer, kalender, jadwal salat, daftar kota, pengaturan), diuji di `tests/`.
- `src/ConcertoDock`: tampilan WPF dan sambungan ke Windows.

`ConcertoDock.exe --contoh` menampilkan lagu contoh, untuk melihat tampilan tanpa memutar musik.

## Sumber data dan font

Letak dan ketinggian 514 kabupaten/kota di `src/ConcertoDock.Core/Data/kota.txt` diringkas dari paket [geografis](https://github.com/drizki/geografis) (lisensi MIT, penulisnya meminta datanya tidak diperjualbelikan). Letak Kota Tual dan Kabupaten Barito Utara dari [GeoNames](https://www.geonames.org/) (CC BY 4.0).

Tulisannya memakai font [Inter](https://github.com/rsms/inter) yang mirip font macOS, ditanam di `src/ConcertoDock/Fonts` dengan lisensi SIL Open Font License 1.1 (`OFL.txt` di folder yang sama).

Kode di folder ini ditulis dari nol dan bukan bagian dari aplikasi ReyLand; lisensi di akar repo ini berlaku untuk ReyLand.
