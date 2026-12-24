# Concerto Dock

Notch di tepi atas layar dan dock dua baris di bawah untuk Windows 11. Dock-nya bisa menggantikan taskbar.

![Dock tema terang dan gelap](pratinjau/dock.png)
![Notch dan dock](pratinjau/desktop.png)
![Dock turun saat browser memenuhi layar, dan naik saat kursor di tepi bawah](pratinjau/sembunyi.png)
![Tiga belas widget di desktop](pratinjau/widget.png)
![Notch mengecil saat tidak dipakai, dan menampilkan notifikasi yang masuk](pratinjau/notifikasi.gif)
![Jadwal salat di notch dan di baris modul](pratinjau/salat.png)
![Cuaca di notch dan di baris modul](pratinjau/cuaca.png)
![Air minum: halamannya di notch, pengingatnya, dan kartunya di baris modul](pratinjau/air.png)
![Rak file di notch: saat file diseret masuk, dan setelah dilepas](pratinjau/rak.png)
![Riwayat clipboard di notch](pratinjau/clipboard.png)
![Bar ikon muncul saat didekati, dan geseran antarhalaman](pratinjau/geser.gif)
![Enam halaman notch lainnya](pratinjau/halaman.png)
![Jendela Pengaturan](pratinjau/pengaturan.png)
![Pengaturan jadwal salat](pratinjau/pengaturan-salat.png)
![Pengaturan clipboard, tampilan terang](pratinjau/pengaturan-terang.png)

Gambar di atas menampilkan bar ikon karena kursornya sedang di bagian bawah notch. Semuanya diambil dari aplikasinya yang berjalan di Linux lewat Wine, dengan lagu, cuaca, foto, catatan, dan salinan contoh. Sebagian gambar diambil sebelum ada Kwek. Volume, baterai, Wi-Fi, dan Bluetooth di halaman Kontrol juga contoh, karena Wine tidak punya.

## Memasang

1. Pasang [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) dari Microsoft.
2. Jalankan `ConcertoDock.exe`. File ini belum ditandatangani, jadi Windows bisa menampilkan peringatan SmartScreen.
3. Saat pertama dibuka, pilih tema dan apakah dock menggantikan taskbar.

## Memakai

| Yang dilakukan | Hasilnya |
|---|---|
| Sentuh notch dengan kursor | Notch terbuka |
| Arahkan kursor ke bagian bawah notch | Bar ikonnya muncul |
| Klik ikon di bar itu, klik panah di tepi notch, atau scroll | Ganti halaman: Beranda, Musik, Fokus, Air Minum, Tugas, Kalender, Salat, Cuaca, Rak, Clipboard, Kontrol |
| Klik panah serong di kanan atas notch | Panelnya membesar atau kembali ringkas |
| Klik + atau pensil di halaman Tugas | Menambah tugas, atau mengubah nama dan menghapusnya |
| Klik **Fokus** di sebuah tugas | Timer fokus mulai untuk tugas itu |
| Klik **+200 ml** di halaman Air Minum, atau + di kartunya | Mencatat satu kali minum |
| Klik notifikasi di notch | Membuka aplikasi pengirimnya. Klik silang untuk menutupnya |
| Seret file ke notch, lalu lepaskan | File dititipkan di halaman Rak |
| Seret kartu dari halaman Rak ke folder atau aplikasi | File disalin ke sana |
| Klik kartu di halaman Clipboard | Isinya disalin lagi, lalu tempel dengan Ctrl + V |
| Tekan + di baris modul | Pilih kartunya: Jam, Musik, Baterai, CPU dan RAM, Fokus, Tugas, Jadwal salat, Cuaca, Air minum |
| Tekan + di baris modul, lalu **Widget desktop…** | Pilih widget yang tampil di desktop |
| Seret widget | Memindahkannya ke petak lain |
| Klik widget | Membuka halamannya di notch, atau fotonya untuk widget Foto |
| Klik widget Catatan | Menulis langsung di desktop |
| Klik kanan widget | Mengubah ukuran atau menghapusnya |
| Klik Kwek di ujung kiri dock | Membuka Pengaturan. Klik lagi untuk mengecilkannya |
| Klik titik sembilan di baris modul | Menu Start |
| Klik ikon di dock | Buka, pindah ke jendelanya, atau kecilkan |
| Shift + klik, atau klik tengah | Buka jendela baru |
| Klik kanan ikon | Daftar jendela, sematkan, geser, tutup |
| Arahkan kursor ke tepi bawah layar, di tengah | Dock naik kalau sedang sembunyi |
| Klik kanan Kwek, baris modul, atau tombol di sisi kanan dock | Pengaturan dan keluar |
| Seret aplikasi ke dock | Sematkan |
| Tombol panah di dock | Taskbar Windows muncul sebentar, untuk ikon tray |

Dock sembunyi saat areanya ditempati jendela, misalnya browser yang dimaksimalkan, sehingga jendelanya bisa memakai layar sampai ke bawah. Arahkan kursor ke tepi bawah layar untuk menaikkannya, lengkap dengan baris modul; dock turun lagi setelah ditinggalkan. File yang diseret ke tepi bawah juga menaikkannya.

Kalau lebih suka dock yang selalu terlihat, buka Pengaturan, halaman **Dock**, lalu ganti **Saat areanya ditempati jendela**: **Mengecil** membuat dock jadi satu baris di ruang bekas taskbar, dan **Tetap besar** membiarkannya menutupi bagian bawah jendela. Pilihan **Sembunyi otomatis** juga ada di menu klik kanan Kwek. Di halaman yang sama ada tombol untuk menyematkan aplikasi bawaan Windows.

Bar ikon di notch sembunyi sampai kursor diarahkan ke bagian bawahnya. Kalau lebih suka bar yang selalu terlihat, matikan **Sembunyikan bar ikon** di Pengaturan, halaman **Notch**.

Selama notch terbuka dan kursor ada di atasnya, halamannya berganti sendiri tiap 8 detik. Klik, scroll, dan ketikan mengulang hitungannya, dan halaman tidak berganti saat tugas sedang ditulis, file sedang diseret, atau kursor sedang bergerak. Jedanya bisa diubah jadi 5 atau 15 detik, atau dimatikan, di Pengaturan, halaman **Notch**, pilihan **Ganti halaman otomatis**.

Saat tidak dipakai, notch mengecil jadi garis tipis setelah 5 detik. Kapsulnya muncul lagi saat disentuh kursor dan beberapa detik setelah lagu berganti, dan tetap utuh selama timer Fokus berjalan. Ini bisa dimatikan lewat **Mengecil saat tidak dipakai** di Pengaturan, halaman **Notch**.

Notch juga menipis saat jendela memenuhi layar supaya tab browser tetap bisa diklik. Notch dan dock sembunyi saat ada aplikasi layar penuh.

## Notifikasi

Notifikasi dari aplikasi lain, misalnya WhatsApp, Chrome, atau Mail, tampil sekitar 6 detik di notch. Kalau beberapa datang bersamaan, semuanya bergantian. Notifikasi menunggu selama notch sedang dibuka atau ada aplikasi layar penuh, dan dilewati kalau sudah tertahan lebih dari semenit. Semuanya tetap ada di pusat notifikasi Windows (Win + N).

Windows meminta izin untuk membaca notifikasi. Statusnya tertulis di Pengaturan, halaman **Notifikasi**, dengan tombol ke setelan Windows kalau izinnya belum menyala. Di halaman yang sama ada **Sembunyikan isi**, supaya hanya nama aplikasinya yang terlihat.

Concerto Dock tidak bisa menghilangkan notifikasi yang muncul di pojok layar. Kalau tidak mau melihatnya dua kali, nyalakan **Do not disturb** di Windows.

Notifikasi dibaca dari Windows tiap 2 detik, ditampilkan, lalu dilupakan. Isinya tidak disimpan atau dikirim ke mana pun. Untuk melihat contohnya, jalankan `ConcertoDock.exe --notifikasi`.

## Widget desktop

Widget adalah kartu di desktop, di belakang semua jendela. Pilihannya: Jam, Tanggal, Kalender, Cuaca, Jadwal salat, Musik, Tugas, Fokus, Air minum, Baterai, CPU dan RAM, Foto, serta Catatan. Tidak ada yang tampil sampai dipilih lewat tombol + di baris modul atau di Pengaturan, halaman Widget.

Beberapa widget punya tombol sendiri: putar dan jeda lagu, centang tugas, mulai fokus, dan catat minum. Klik di bagian lain membuka halamannya di notch. Kalender, Cuaca, Jadwal salat, Musik, Tugas, Air minum, dan Foto punya dua ukuran, sedangkan Catatan punya empat. Ukurannya dipilih lewat klik kanan.

Widget menempel ke petak, dihitung dari kanan layar. Kalau diseret ke petak yang terisi, isinya bergeser ke tempat lain. Yang tidak muat di layar tidak ditampilkan dan namanya tertulis di Pengaturan; pilih ukuran yang lebih kecil atau hapus widget lain supaya muncul.

Widget ikut tampil saat desktop dibuka dengan Win + D. Selama tertutup jendela yang dimaksimalkan atau aplikasi layar penuh, widget berhenti digambar ulang supaya tidak memakai prosesor. Widget hanya ada di layar utama, dan ikon desktop di bawahnya tertutup selama widgetnya di sana.

### Widget Foto

Widget ini menampilkan foto dari satu folder, termasuk subfoldernya, lalu berganti sendiri tiap 10 menit. Jaraknya bisa diubah jadi 1 menit, 1 jam, atau 1 hari di Pengaturan, halaman Widget. Urutannya diacak, dan semua foto tampil sekali dulu sebelum ada yang terulang. Klik widgetnya untuk membuka foto itu, atau klik kanan untuk pindah ke foto berikutnya dan memilih folder.

Fotonya hanya dibaca: tidak disalin, diubah, atau dikirim ke mana pun. Yang dimuat ke memori hanya satu foto seukuran kartunya. Foto baru di folder itu ikut tampil setelah semua foto lama mendapat giliran, setelah enam jam, atau saat foldernya dipilih lagi.

Foto di OneDrive yang belum terunduh ke laptop dilewati, supaya widget tidak diam-diam mengunduhnya. Foto HEIC dari iPhone hanya bisa dibuka kalau Windows punya pembacanya. Paling banyak 5.000 foto yang didaftar.

### Widget Catatan

Klik kartunya, lalu ketik. Baris pertama menjadi judul tebal, dan Enter turun ke isinya. Tekan Esc, klik tanda centang, atau klik di tempat lain kalau sudah selesai. Tulisannya tersimpan sendiri sekitar satu detik setelah berhenti mengetik.

Ada empat ukuran: Kecil, Sedang, Tinggi, dan Besar. Catatan yang lebih panjang dari kartunya memudar di baris terakhir dan bisa digulir. Klik kanan untuk menyalin seluruh isinya. Isinya tetap ada walau widgetnya dihapus dari desktop, dan muncul lagi saat widgetnya dipasang kembali.

Catatannya hanya satu, berisi teks biasa, paling banyak 10.000 huruf. Isinya disimpan tanpa kunci dan bisa dibaca siapa pun yang melihat layarmu, jadi jangan menaruh kata sandi di sana.

## Jadwal salat

Buka halaman **Salat** di notch, tekan **Pilih kota**, lalu cari kota atau kabupatenmu. Pencarian juga mengenal ibu kota kabupaten dan sebutan sehari-hari, misalnya Purwokerto, Solo, atau Jogja. Setelah itu kartu Salat muncul di baris modul.

Saat waktunya masuk, notch terbuka sebentar dan Windows berbunyi. Pengingat 5, 10, atau 15 menit sebelumnya bisa dinyalakan di Pengaturan. Tidak ada suara azan.

Jadwalnya dihitung di laptop dari letak matahari, dengan kriteria Kemenag: Subuh 20° dan Isya 18° di bawah ufuk, Asar saat bayangan sama panjang dengan bendanya, ditambah pengaman 2 menit. Hasilnya dibandingkan dengan 152 waktu dari jadwal Kemenag untuk 23 kabupaten/kota yang dimuat media: 146 sama persis, 6 berselisih 1 menit. Datanya ada di `tests/ConcertoDock.Core.Tests/PrayerTests.cs`.

Kemenag menghitung Magrib lebih lambat dan Terbit lebih awal di dataran tinggi seperti Bandung dan Bogor. Aplikasi menebaknya dari ketinggian tiap daerah, dan tebakan itu bisa meleset. Kalau Magrib di sini berselisih sekitar 4 menit dari jadwal resmi kotamu, ubah **Hitung sebagai dataran tinggi** di Pengaturan.

## Cuaca

Halaman **Cuaca** di notch menampilkan suhu sekarang dan prakiraan empat hari, lengkap dengan peluang hujannya. Kotanya sama dengan yang dipakai jadwal salat. Kartu Cuaca untuk baris modul bisa ditambahkan lewat tombol +. Di Beranda, cuaca menggantikan lingkaran baterai selama datanya ada; baterai tetap terlihat di samping tanggal.

Datanya dari [Open-Meteo](https://open-meteo.com/), diambil tiap 30 menit. Yang dikirim hanya letak pusat kota yang dipilih. Suhu yang umurnya lebih dari tiga jam tidak ditampilkan lagi. Kalau tidak mau memakai internet, matikan **Ambil cuaca dari internet** di Pengaturan.

Layanan gratis Open-Meteo hanya untuk pemakaian non-komersial, dan jatahnya dihitung per alamat internet. Kalau aplikasi ini mau dijual atau diberi iklan, perlu [paket berbayar](https://open-meteo.com/en/pricing) dari mereka.

## Air minum

Halaman **Air Minum** di notch menampilkan jumlah minum hari ini, sisanya sampai target, dan minum tiap jam. Klik tombol **+200 ml** setiap habis minum, atau tombol + di kartu Air minum pada baris modul. Kalau salah klik, tombol panah berbalik membatalkan catatan terakhir. Hitungannya mulai lagi dari nol tiap hari.

Targetnya bisa 1,5 sampai 3 liter, dan sekali catat bisa 150 sampai 600 ml. Bawaannya 2 liter dan 200 ml; sesuaikan dengan kebutuhanmu.

Pengingat mati sampai dinyalakan lewat lonceng di halaman itu atau di Pengaturan. Pengingatnya satu baris di notch dengan tombol **Tunda** (10 menit) dan **Minum**, lalu hilang sendiri setelah 12 detik. Jaraknya 30 menit sampai 2 jam sejak minum terakhir, hanya di jam aktif, dan berhenti kalau target hari itu tercapai. Selama ada aplikasi layar penuh, pengingatnya menunggu.

## Rak file

Rak dipakai untuk menitipkan file sebentar, misalnya saat memindahkannya antarfolder atau melampirkannya ke beberapa aplikasi. Seret file atau folder ke notch, dan notch terbuka sendiri di halaman **Rak**. Setelah itu seret kartunya ke tempat tujuan, atau tahan **Seret semua** untuk membawa semuanya. Klik kartu kecil untuk melihatnya lebih besar, lengkap dengan tombol untuk membuka file atau foldernya.

Yang disimpan hanya letak filenya, paling banyak 50. File aslinya tidak pernah disalin ke tempat lain, dipindah, atau dihapus oleh rak; saat diseret keluar, tujuannya menerima salinan. Karena itu, file yang aslinya dihapus atau dipindah akan ditandai **Hilang**. Kalau mau file otomatis lepas dari rak setelah diseret keluar, nyalakan pilihannya di Pengaturan, halaman Notch.

Gambar yang diseret langsung dari halaman web belum bisa ditaruh di rak, karena belum berupa file di laptop.

## Clipboard

Riwayat clipboard mati sampai dinyalakan di halaman **Clipboard** pada notch atau di Pengaturan. Setelah itu teks, tautan, gambar, dan file yang disalin muncul sebagai kartu, yang terbaru di kiri. Klik kartunya untuk menyalin lagi, atau klik silang di pojoknya untuk menghapus. Teks disalin lagi tanpa huruf tebal, warna, dan format lainnya.

Yang disimpan 20 salinan, bisa diubah jadi 10 atau 50, dan semuanya dibatasi 40 MB. Isinya hanya ada di memori: tidak pernah ditulis ke disk atau dikirim ke internet, dan hilang saat aplikasi ditutup atau fiturnya dimatikan.

Salinan yang ditandai rahasia oleh aplikasi asalnya tidak dicatat (`ExcludeClipboardContentFromMonitorProcessing`, `CanIncludeInClipboardHistory` bernilai 0, atau `Clipboard Viewer Ignore`). Tidak semua aplikasi memberi tanda itu, jadi kata sandi yang disalin dari tempat lain bisa ikut tercatat.

## Pengaturan

Buka lewat Kwek di ujung kiri dock, ikon roda gigi di bar notch, atau klik kanan baris modul lalu pilih Pengaturan. Halamannya: Umum, Tampilan, Notch, Notifikasi, Dock, Baris modul, Widget, Musik, Daftar tugas, Fokus, Air minum, Jadwal salat, Cuaca, Clipboard, Pintasan, dan Tentang. Kolom **Cari pengaturan** (Ctrl + F) menyaring halaman menurut isinya. Tombol bulan mengganti tampilan gelap dan terang untuk jendela itu saja; tema dock ada di halaman Tampilan.

## Kalau taskbar Windows masih tampil di bawah dock

Klik kanan Kwek, lalu pilih **Gantikan taskbar Windows**. Dock turun ke tepi bawah layar. Klik pilihan yang sama untuk mengembalikan taskbar.

## Kalau taskbar Windows tidak kembali

Taskbar kembali sendiri saat dock ditutup. Kalau tidak, buka lalu tutup lagi Concerto Dock, atau jalankan ini di folder aplikasinya:

```
ConcertoDock.exe --pulihkan
```

Selama dock menggantikan taskbar dan sembunyi otomatis, setelan taskbar Windows ikut diubah jadi sembunyi otomatis, karena hanya itu yang membebaskan ruangnya. Setelan semula dikembalikan saat dock ditutup. Kalau taskbar tetap turun sendiri, matikan **Automatically hide the taskbar** di Settings Windows, bagian Personalization, Taskbar, Taskbar behaviors.

## Data

Pengaturan, sematan, susunan widget, isi widget Catatan, tugas, jumlah minum hari ini, kota, folder foto, dan letak file di rak disimpan di `%AppData%\ConcertoDock\settings.json`. Riwayat clipboard tidak ikut disimpan. Internet hanya dipakai untuk mengambil cuaca dari Open-Meteo, dengan mengirim letak pusat kota yang dipilih. Tanpa kota, atau kalau cuaca dimatikan, tidak ada yang dikirim.

## Membangun dari kode

Butuh .NET SDK 10.

```
dotnet test tests/ConcertoDock.Core.Tests
dotnet publish src/ConcertoDock -c Release -p:PublishSingleFile=true -p:DebugType=none -o out
```

- `src/ConcertoDock.Core`: logika tanpa tampilan (urutan aplikasi, bentuk dock, pembesaran ikon, angka titik, timer, kalender, jadwal salat, daftar kota, cuaca, air minum, rak file, riwayat clipboard, petak widget, urutan dan arah foto, catatan, pengaturan), diuji di `tests/`.
- `src/ConcertoDock`: tampilan WPF dan sambungan ke Windows.
- `gambar`: Kwek, maskot Concerto yang menjadi ikon aplikasi (SVG untuk ukuran besar, kecil, dan mini). Hasilnya ada di `src/ConcertoDock/app.ico`.

`ConcertoDock.exe --contoh` menampilkan lagu, cuaca, dan salinan contoh, untuk melihat tampilan tanpa musik dan internet.

## Sumber data dan font

Cuaca dari [Open-Meteo.com](https://open-meteo.com/) (CC BY 4.0).

Letak dan ketinggian 514 kabupaten/kota di `src/ConcertoDock.Core/Data/kota.txt` diringkas dari paket [geografis](https://github.com/drizki/geografis) (lisensi MIT, penulisnya meminta datanya tidak diperjualbelikan). Letak Kota Tual dan Kabupaten Barito Utara dari [GeoNames](https://www.geonames.org/) (CC BY 4.0).

Tulisannya memakai font [Inter](https://github.com/rsms/inter) yang mirip font macOS, ditanam di `src/ConcertoDock/Fonts` dengan lisensi SIL Open Font License 1.1 (`OFL.txt` di folder yang sama).

Kode di folder ini ditulis dari nol dan bukan bagian dari aplikasi ReyLand; lisensi di akar repo ini berlaku untuk ReyLand.
