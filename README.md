# Order Management API

REST API sederhana untuk pengelolaan order menggunakan ASP.NET Core (.NET 8) dan SQL Server.

## Struktur Folder

```text
OrderManagement.sln
├── OrderManagement.Api/
│   ├── Controllers/
│   │   └── OrdersController.cs
│   ├── Data/
│   │   └── AppDbContext.cs
│   ├── Database/
│   │   └── schema.sql
│   ├── Exceptions/
│   │   └── AppException.cs
│   ├── Interfaces/
│   │   └── IOrderRepository.cs
│   ├── Middleware/
│   │   ├── CorrelationIdMiddleware.cs
│   │   └── ExceptionMiddleware.cs
│   ├── Models/
│   │   ├── DTOs/
│   │   │   ├── ApiResponse.cs
│   │   │   ├── CreateOrderRequest.cs
│   │   │   ├── OrderItemRequest.cs
│   │   │   ├── OrderQueryParameters.cs
│   │   │   ├── OrderResponse.cs
│   │   │   ├── PagedResponse.cs
│   │   │   └── UpdateOrderStatusRequest.cs
│   │   ├── Entities/
│   │   │   ├── IdempotencyRecord.cs
│   │   │   ├── Order.cs
│   │   │   ├── OrderItem.cs
│   │   │   └── Product.cs
│   │   └── Enums/
│   │       └── OrderStatus.cs
│   ├── Repositories/
│   │   └── OrderRepository.cs
│   ├── appsettings.json
│   └── Program.cs
├── OrderManagement.Api.Tests/
│   └── ConcurrencyTests.cs
├── .gitignore
└── README.md
```

## Endpoint

- `POST /api/orders` — Buat order baru dan kurangi stok produk (bisa pakai header `Idempotency-Key`).
- `GET /api/orders/{id}` — Ambil detail order beserta item dan subtotal.
- `GET /api/orders` — List order dengan filter (`status`, `customerId`, `fromDate`, `toDate`) dan pagination (`page`, `pageSize`).
- `PATCH /api/orders/{id}/status` — Ubah status order (`Pending -> Confirmed | Cancelled`, `Confirmed -> Shipped | Cancelled`, `Shipped -> Delivered`). Kalau diubah ke `Cancelled`, stok produk dikembalikan.

Semua response (sukses `200` maupun error `400`, `404`, `409`, `422`, `500`) memakai format yang sama: `ApiResponse<T>` (`statusCode`, `message`, `data`).

## Alasan Pilih SQL Server

- Mendukung transaksi ACID dan level isolasi `Serializable` untuk menjaga stok dan status order saat ada request bersamaan.
- Mendukung `CHECK (StockQuantity >= 0)` dan `UNIQUE` constraint di database (`OrderManagement.Api/Database/schema.sql`) sebagai pengaman tambahan.
- Cocok langsung dengan `Microsoft.EntityFrameworkCore.SqlServer`.

## Strategi Idempotency

Untuk mencegah double order saat user klik submit berkali-kali:
- Client mengirim header opsional `Idempotency-Key` saat `POST /api/orders`.
- Payload request di-hash pakai SHA-256 (`RequestHash`), lalu disimpan bersama `IdempotencyKey` dan `OrderId` di tabel `IdempotencyRecords` yang punya `UNIQUE` constraint.
- Kalau key dan payload sama dikirim ulang -> langsung balas `200 OK` tanpa buat order baru dan tanpa potong stok lagi.
- Kalau key sama tapi payload beda -> balas `409 Conflict`.
- **Kenapa simpan di database:** lebih aman dibanding memory biasa karena tidak hilang saat server restart, dan tetap aman saat 2 request masuk bersamaan persis.

## Strategi Concurrency

Operasi `CreateOrderAsync` dan `UpdateOrderStatusAsync` dibungkus transaksi `IsolationLevel.Serializable`:
- **Rebutan stok (Skenario A):** kalau 2 request bersamaan memotong stok produk yang sama dan terjadi tabrakan (`SqlException` deadlock/constraint), transaksi yang kalah otomatis di-rollback dan dapat `409 Conflict`. Stok tidak pernah minus.
- **Update status bersamaan (Skenario B):** kalau 2 admin ubah status order yang sama bersamaan, hanya 1 transaksi yang berhasil; yang kalah di-rollback (batal ubah status & stok) dan dapat `409` atau `422`.
- **Idempotency bersamaan (Skenario C):** kalau 2 request dengan `Idempotency-Key` sama masuk bareng, yang kalah kena rollback lalu membaca hasil pemenang dan tetap balas `200 OK` dengan hanya 1 order tersimpan.

## Pencegahan Race Condition Lain

1. **Double cancel oleh 2 admin bersamaan:** tanpa isolasi transaksi, stok bisa dikembalikan 2 kali. Dengan transaksi `Serializable`, hanya 1 cancel yang berhasil mengembalikan stok, admin kedua mendapat error `409`/`422`.
2. **Cancel order bersamaan dengan order baru pada produk yang sama:** keduanya mengubah baris `Products` yang sama. Dengan transaksi `Serializable`, perubahan stok dilakukan berurutan/atomik sehingga tidak saling menimpa (*lost update*).

## Logging

- `CorrelationIdMiddleware` membaca header `X-Correlation-Id` (atau membuat baru jika kosong), mengembalikannya di response header, dan memasukkannya ke `_logger.BeginScope` (`IncludeScopes: true` di `appsettings.json`).

## Cara Menjalankan

1. Jalankan script `OrderManagement.Api/Database/schema.sql` di SQL Server / `(localdb)\MSSQLLocalDB`.
2. Jalankan API:
   ```powershell
   dotnet run --project OrderManagement.Api
   ```
3. Jalankan test concurrent (`ConcurrencyTests.cs`) di terminal lain saat API sudah aktif di `http://localhost:5016`:
   ```powershell
   dotnet test
   ```
