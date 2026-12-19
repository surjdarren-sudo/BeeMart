# BeeMart POS

Aplikasi Point of Sale berbasis web dengan role Admin dan Kasir.

## Fitur
- Login dan register dengan role Admin / Kasir (JWT)
- Transaksi baru: cari barang, keranjang, metode pembayaran, invoice otomatis
- Riwayat transaksi per tanggal dengan pagination (20 data per halaman)

## Teknologi
ASP.NET Core Web API (.NET 8), Entity Framework Core, SQL Server, HTML/CSS/JavaScript

## Cara menjalankan
1. Jalankan script SQL di folder `database` pada SQL Server.
2. Sesuaikan connection string di `BeeMart.Api/appsettings.json`.
3. Jalankan API: `cd BeeMart.Api` lalu `dotnet run --launch-profile https`
4. Jalankan WebClient: `cd BeeMart.WebClient` lalu `dotnet run --urls http://localhost:5200`
5. Buka `http://localhost:5200`

## Akun contoh
- Admin: `admin` / `Admin#12345`
- Kasir: `steven` / `Kasir#12345`
