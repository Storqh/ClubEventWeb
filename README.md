# ClubEventWeb — Website Quản Lý Sự Kiện Câu Lạc Bộ

Ứng dụng web xây dựng bằng **ASP.NET Core 10 MVC**, **Entity Framework Core 10**, **SQL Server** và **Bootstrap 5.3**, hỗ trợ quản lý vòng đời sự kiện câu lạc bộ: đăng ký trực tuyến, tự động xếp/đôn danh sách chờ (Waitlist), cấp mã QR SVG điểm danh tại quầy, gửi email thông báo tự động qua SMTP, bảng tin cộng đồng và hồ sơ thành viên.

---

## Thông tin đồ án

- **Môn học:** Lập trình Web và Ứng dụng (HK1 - Năm học 2026–2027)
- **Đơn vị:** Khoa Kỹ thuật & Khoa học Máy tính — Trường Đại học Tư thục Quốc tế Sài Gòn (SIU)
- **Giảng viên hướng dẫn:** ThS. Trương Bá Vĩnh
- **Nhóm thực hiện (Nhóm 3):**
  1. Trần Quốc Huy — `84802503708` — `25DPM`
  2. Trần Nguyễn Quốc Thắng — `34802503725` — `25DAI`
  3. Nguyễn Quang — `84802504185` — `25DPM`

---

## Tính năng chính & Công nghệ sử dụng

- **Quản lý sự kiện (Admin / CheckIn):** Tạo, sửa, xóa sự kiện; Dashboard thống kê; Lịch sự kiện theo tháng (42 ô ngày); Điểm danh bằng quét mã QR qua camera (`BarcodeDetector`), nhập mã token 32 ký tự hex hoặc bấm thủ công; Hủy đăng ký kèm tự động đôn người chờ đầu tiên (FIFO trong `IsolationLevel.Serializable`); Xuất danh sách CSV chuẩn UTF-8 BOM (chống CSV/Formula Injection).
- **Cổng sinh viên & Khách (Student / Guest):** Tìm kiếm, lọc sự kiện; Đăng ký sự kiện và tự vào Waitlist khi đủ sĩ số; Xem lại lịch sử đăng ký và mã QR cá nhân tại `/Attendee/MyEvents`.
- **Xác thực & Bảo mật:** ASP.NET Core Identity (Dual `DbContext`: `ClubEventDbContext` + `AuthDbContext`), phân quyền 3 vai trò (`Admin`, `CheckIn`, `Student`), ép đổi mật khẩu tạm lần đầu (`MustChangePassword`), mật khẩu tối thiểu 12 ký tự, khóa tài khoản 15 phút sau 5 lần nhập sai, Rate Limiting (`AuthPolicy` 5 lượt/phút, `QrPolicy` 30 lượt/phút), Anti-Forgery Token, kiểm tra Magic Bytes khi upload ảnh đại diện (JPG/PNG/WebP tối đa 2 MB).
- **Cộng đồng & Trải nghiệm UI:** Bảng tin câu lạc bộ phân trang 10 bài/trang kèm bình luận; Giao diện Glassmorphism trên nền Bootstrap 5.3 hỗ trợ chuyển đổi song ngữ Việt–Anh (`VIE`/`ENG`) và chế độ Sáng/Tối.
- **Vận hành & Kiểm thử:** Gửi email STARTTLS qua `MailKit 4.18.2`, sinh mã QR SVG bằng `QRCoder 1.8.1`, ghi log cấu trúc `Serilog`, Health Checks (`/health`, `/health/ready`), Docker multi-stage + `docker-compose.yml`, kiểm thử tự động `xUnit` / `Moq` / `FluentAssertions` / `Testcontainers`.

---

## Hướng dẫn cài đặt và chạy trên máy các thành viên

### Cách 1: Chạy trực tiếp bằng .NET 10 SDK (hoặc Visual Studio)

#### 1. Chuẩn bị môi trường
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- **SQL Server 2022** hoặc **SQL Server Express LocalDB** (có sẵn khi cài Visual Studio)
- [Git](https://git-scm.com/)

#### 2. Tải mã nguồn về máy
```powershell
git clone https://github.com/Storqh/ClubEventWeb.git
cd ClubEventWeb
```

#### 3. Cấu hình chuỗi kết nối SQL Server & Secret cục bộ
> **Lưu ý quan trọng:** File `ClubEventWeb/appsettings.json` đang đặt sẵn `Server=ACER` theo máy phát triển ban đầu. Các thành viên nên dùng `dotnet user-secrets` (hoặc tạo file `ClubEventWeb/appsettings.Development.json` — file này đã được liệt kê trong `.gitignore` nên không bị đẩy lên GitHub).

Chạy các lệnh sau để cấu hình bằng **LocalDB** và khóa tạo Admin đầu tiên:

```powershell
dotnet user-secrets init --project ClubEventWeb/ClubEventWeb.csproj

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\\mssqllocaldb;Database=ClubEventDb;Trusted_Connection=True;TrustServerCertificate=True;" --project ClubEventWeb/ClubEventWeb.csproj

dotnet user-secrets set "Bootstrap:SetupKey" "ClubEvent-Setup-2026" --project ClubEventWeb/ClubEventWeb.csproj
```

*(Tùy chọn — nếu muốn test tính năng gửi email thật bằng Gmail App Password)*:

```powershell
dotnet user-secrets set "Email:Smtp:Host" "smtp.gmail.com" --project ClubEventWeb/ClubEventWeb.csproj
dotnet user-secrets set "Email:Smtp:Port" "587" --project ClubEventWeb/ClubEventWeb.csproj
dotnet user-secrets set "Email:Smtp:Username" "email-cua-ban@gmail.com" --project ClubEventWeb/ClubEventWeb.csproj
dotnet user-secrets set "Email:Smtp:AppPassword" "app-password-16-ky-tu" --project ClubEventWeb/ClubEventWeb.csproj
dotnet user-secrets set "Email:Smtp:FromAddress" "email-cua-ban@gmail.com" --project ClubEventWeb/ClubEventWeb.csproj
dotnet user-secrets set "Email:Smtp:FromName" "ClubEventWeb" --project ClubEventWeb/ClubEventWeb.csproj
dotnet user-secrets set "Email:Smtp:UseStartTls" "true" --project ClubEventWeb/ClubEventWeb.csproj
```

#### 4. Tạo cơ sở dữ liệu (EF Core Migrations)
Dự án dùng 2 `DbContext` tách biệt nên cần cập nhật cả hai:

```powershell
dotnet tool install --global dotnet-ef

dotnet ef database update --project ClubEventWeb/ClubEventWeb.csproj --context ClubEventDbContext
dotnet ef database update --project ClubEventWeb/ClubEventWeb.csproj --context AuthDbContext
```

#### 5. Chạy ứng dụng
```powershell
dotnet run --project ClubEventWeb/ClubEventWeb.csproj --launch-profile https
```
Hoặc mở giải pháp `ClubEventWeb` trong **Visual Studio** và nhấn `F5`:
- HTTPS: `https://localhost:7149`
- HTTP: `http://localhost:5152`

#### 6. Khởi tạo tài khoản Quản trị viên (Admin) lần đầu
1. Truy cập `/Account/SetupAdmin` (chỉ hoạt động khi hệ thống chưa có tài khoản nào và đã cấu hình `Bootstrap:SetupKey`).
2. Nhập Email, Mật khẩu (tối thiểu **12 ký tự**, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt) và nhập đúng `Bootstrap:SetupKey` đã cấu hình ở Bước 3.
3. Sau khi tạo Admin thành công, hệ thống tự đăng nhập và điều hướng về trang Quản lý `/Events`.

---

### Cách 2: Chạy bằng Docker Compose (Không cần cài SQL Server trên máy)

Yêu cầu đã bật **Docker Desktop**:

```powershell
git clone https://github.com/Storqh/ClubEventWeb.git
cd ClubEventWeb
docker compose up -d --build
```

Sau khi container `clubeventdb` và `clubeventweb` ở trạng thái khỏe (`healthy`):
- Mở trình duyệt truy cập: `http://localhost:8080`
- Kiểm tra Health Checks: `http://localhost:8080/health` và `http://localhost:8080/health/ready`
- Nếu cần đẩy Migration vào SQL Server trong Docker (`localhost:1433`):
  ```powershell
  dotnet ef database update --project ClubEventWeb/ClubEventWeb.csproj --context ClubEventDbContext --connection "Server=localhost,1433;Database=ClubEventDb;User=sa;Password=YourStrong@Passw0rd;TrustServerCertificate=True;"
  dotnet ef database update --project ClubEventWeb/ClubEventWeb.csproj --context AuthDbContext --connection "Server=localhost,1433;Database=ClubEventDb;User=sa;Password=YourStrong@Passw0rd;TrustServerCertificate=True;"
  ```

---

### Cách 3: Chia sẻ web từ máy đang chạy cho các thành viên khác xem

#### Từ xa qua Internet (có HTTPS để mở camera quét QR)
1. Terminal 1 — chạy web ở cổng HTTP `5152`:
   ```powershell
   dotnet run --project ClubEventWeb/ClubEventWeb.csproj --launch-profile http
   ```
2. Terminal 2 — bật Cloudflare Quick Tunnel (cài 1 lần bằng `winget install Cloudflare.cloudflared`):
   ```powershell
   cloudflared tunnel --url http://localhost:5152
   ```
3. Gửi đường dẫn `https://....trycloudflare.com` cho các thành viên mở trực tiếp. *(Hoặc trong Visual Studio: chọn **Dev Tunnels → Temporary Public Tunnel** cạnh nút Run.)*

#### Cùng mạng Wi-Fi (LAN)
1. Xem IPv4 máy chủ qua `ipconfig` (ví dụ `192.168.1.15`).
2. Mở cổng TCP `5152` trên Windows Firewall (PowerShell quyền Administrator):
   ```powershell
   New-NetFirewallRule -DisplayName "ClubEventWeb 5152" -Direction Inbound -Protocol TCP -LocalPort 5152 -Action Allow
   ```
3. Chạy web lắng nghe mọi địa chỉ mạng:
   ```powershell
   dotnet run --project ClubEventWeb/ClubEventWeb.csproj --urls "http://0.0.0.0:5152"
   ```
4. Các máy khác trong cùng Wi-Fi truy cập `http://192.168.1.15:5152`.

---

## Chạy kiểm thử tự động

```powershell
dotnet test ClubEventWeb.Tests/ClubEventWeb.Tests.csproj -c Release
```

---

## Cấu trúc thư mục dự án

```text
ClubEventWeb/
├── ClubEventWeb/
│   ├── Controllers/           # 7 Controllers: Account, Admin, Attendee, Community, Events, Home, Profile
│   ├── Data/
│   │   ├── AuthMigrations/    # EF Core Migrations cho AuthDbContext
│   │   └── EventMigrations/   # EF Core Migrations cho ClubEventDbContext
│   ├── HealthChecks/          # EmailConfigurationHealthCheck (/health, /health/ready)
│   ├── Models/                # Entities, DbContexts, ViewModels, AppRoles, ProfileClaims
│   ├── Options/               # EmailSmtpOptions (DataAnnotations validation)
│   ├── Services/              # IEventEmailService, SmtpEventEmailService
│   ├── Views/                 # Razor Views (Bootstrap 5.3 + Glassmorphism, VIE/ENG, Light/Dark)
│   ├── wwwroot/               # CSS, JS, uploads/avatars
│   └── Program.cs             # DI, RateLimiter, Identity, MustChangePassword middleware
├── ClubEventWeb.Tests/        # Unit Tests & Integration Tests (xUnit, Moq, FluentAssertions, Testcontainers)
├── docs/
│   ├── diagrams/              # 11 sơ đồ UML/kiến trúc gốc định dạng Draw.io XML (.drawio)
│   ├── Nhom_3.docx            # Báo cáo đồ án đầy đủ (Word)
│   ├── Nhom_3.pdf             # Báo cáo đồ án đầy đủ (PDF)
│   ├── architecture.md        # Tài liệu kiến trúc hệ thống
│   ├── api-endpoints.md       # Danh sách endpoint
│   ├── deployment.md          # Hướng dẫn triển khai
│   └── development.md         # Hướng dẫn phát triển
├── .github/workflows/         # GitHub Actions CI/CD
├── Dockerfile                 # Multi-stage Docker build (.NET 10)
└── docker-compose.yml         # Web + SQL Server 2022 stack
```

---

## Xử lý một số lỗi thường gặp

| Lỗi gặp phải | Nguyên nhân & Cách khắc phục |
| :--- | :--- |
| Không kết nối được SQL (`Server=ACER` not found) | Chuỗi kết nối mặc định trỏ tới máy tác giả; chạy lại lệnh `dotnet user-secrets set "ConnectionStrings:DefaultConnection" ...` ở Bước 3 theo tên SQL Server/LocalDB trên máy bạn. |
| Vào `/Account/SetupAdmin` báo `404 Not Found` | Chưa cấu hình `Bootstrap:SetupKey` hoặc trong CSDL đã tồn tại ít nhất 1 tài khoản. |
| Báo lỗi `429 Too Many Requests` khi test nhiều lần | `RateLimiter` đang giới hạn `AuthPolicy` tối đa 5 lượt/phút cho Đăng nhập và Đăng ký; chờ 1 phút rồi thử lại. |
| Không bật được camera quét QR qua IP LAN (`http://192.168.x.x`) | Trình duyệt chỉ cho phép dùng camera (`BarcodeDetector`) trên `https://` hoặc `localhost`. Hãy dùng Cloudflare Tunnel / Dev Tunnels hoặc nhập tay mã token 32 ký tự hex. |
| Lỗi `400/500` hoặc thiếu cấu hình khi gửi email | Kiểm tra Gmail đã bật xác minh 2 bước và dùng **App Password** 16 ký tự trong `Email:Smtp:AppPassword`. |
