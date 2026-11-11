# ClubEventWeb

## Chức năng mới

- Tìm kiếm và lọc sự kiện theo từ khóa, ngày và trạng thái.
- Dashboard thống kê và lịch sự kiện dạng tháng.
- Đăng ký tự động vào danh sách chờ khi sự kiện hết chỗ; Admin có thể hủy đăng ký và chuyển người chờ đầu tiên vào danh sách tham dự.
- Mã QR check-in và hỗ trợ quét bằng camera trình duyệt (cần HTTPS hoặc localhost và trình duyệt hỗ trợ `BarcodeDetector`); có thể nhập mã thủ công.
- Xuất danh sách tham dự CSV, có xử lý giá trị để giảm rủi ro công thức bảng tính.
- Email xác nhận đăng ký/chuyển từ danh sách chờ qua Gmail SMTP.
- ASP.NET Identity với quyền Admin, Check-in và Student. Admin quản lý nhân viên tại trang Staff, tạo tài khoản sinh viên tại trang Students.
- Bảng tin chung cho khách xem; Admin, Check-in và Student có thể đăng bài/bình luận. Người đăng quản lý nội dung của mình, Admin quản lý tất cả.
- Danh bạ và hồ sơ thành viên được truy cập ngay trong Bảng tin; hồ sơ công khai tên hiển thị, giới thiệu và avatar, không công khai email, số điện thoại hay mã sinh viên. Mỗi người sửa hồ sơ của mình, Admin sửa được hồ sơ của mọi người. Avatar chỉ nhận JPG/PNG/WebP tối đa 2 MB.
- Tài khoản sinh viên được Admin cấp mật khẩu tạm ngẫu nhiên, buộc đổi mật khẩu ở lần đăng nhập đầu; Admin có thể sửa email hoặc xóa tài khoản, và sinh viên có trang My events để xem đăng ký, QR cùng mã check-in nhập tay.

## Cấu hình bí mật

Không ghi mật khẩu SMTP hoặc khóa khởi tạo Admin vào `appsettings.json` hay source control. Từ thư mục gốc solution, dùng User Secrets cho môi trường phát triển:

```powershell
dotnet user-secrets init --project .\ClubEventWeb\ClubEventWeb.csproj
dotnet user-secrets set "Bootstrap:SetupKey" "<chuoi-ngau-nhien-dai-va-kho-doan>" --project .\ClubEventWeb\ClubEventWeb.csproj
dotnet user-secrets set "Email:Smtp:Username" "<dia-chi-gmail>" --project .\ClubEventWeb\ClubEventWeb.csproj
dotnet user-secrets set "Email:Smtp:AppPassword" "<gmail-app-password-khong-co-khoang-trang>" --project .\ClubEventWeb\ClubEventWeb.csproj
dotnet user-secrets set "Email:Smtp:FromAddress" "<dia-chi-gmail-gui-di>" --project .\ClubEventWeb\ClubEventWeb.csproj
dotnet user-secrets set "Email:Smtp:FromName" "ClubEvent" --project .\ClubEventWeb\ClubEventWeb.csproj
```

Gmail cần bật xác minh 2 bước và tạo App Password. SMTP mặc định dùng `smtp.gmail.com:587` với STARTTLS. Sau khi tạo Admin lần đầu tại `/Account/SetupAdmin`, có thể xóa khóa khởi tạo:

```powershell
dotnet user-secrets remove "Bootstrap:SetupKey" --project .\ClubEventWeb\ClubEventWeb.csproj
```

Mật khẩu tài khoản có tối thiểu 12 ký tự và tuân theo chính sách Identity mặc định (chữ hoa, chữ thường, số và ký tự đặc biệt). Sau khi đăng nhập Admin, mở trang **Sinh viên / Students** để tạo tài khoản bằng email; mật khẩu tạm chỉ hiển thị ngay sau khi tạo và cần được gửi riêng cho sinh viên. Đăng ký của sinh viên được liên kết với email tài khoản để xuất hiện trong **Sự kiện của tôi / My events**; các đăng ký trước đây chỉ khớp nếu đã dùng cùng email.

Chức năng sinh viên sử dụng role và user claim trong các bảng ASP.NET Identity hiện có, không yêu cầu migration schema mới. Bảng tin sử dụng các bảng mới `ClubPosts` và `ClubPostComments` trong database sự kiện; cần tạo và tự áp dụng migration tương ứng trước khi sử dụng tính năng này.

## Migration database (chỉ xem và tự áp dụng)

Ứng dụng **không tự cập nhật schema** khi khởi động. Hãy sao lưu database và xem nội dung script trước khi chạy lệnh cập nhật. Từ thư mục gốc solution:

```powershell
dotnet ef migrations script --idempotent --context AuthDbContext --project .\ClubEventWeb\ClubEventWeb.csproj --output .\auth-migrations.sql
dotnet ef migrations script --idempotent --context ClubEventDbContext --project .\ClubEventWeb\ClubEventWeb.csproj --output .\event-migrations.sql
```

Áp dụng theo thứ tự sau khi đã kiểm tra script và xác nhận đúng database:

```powershell
dotnet ef database update --context AuthDbContext --project .\ClubEventWeb\ClubEventWeb.csproj
dotnet ef database update --context ClubEventDbContext --project .\ClubEventWeb\ClubEventWeb.csproj
```

Migration sự kiện chỉ bổ sung các cột trạng thái chờ/hủy, token QR và index vào bảng `dbo.Attendees` hiện có; nó dừng nếu không tìm thấy bảng. Không chạy nếu schema thực tế khác dự kiến. Migration Identity tạo các bảng `AspNet*` mới.
