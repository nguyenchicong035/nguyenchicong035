# CA05 Mã hóa – Mã hóa tệp đầu cuối

Phần mềm **mã hóa / giải mã tệp** cho Windows, viết bằng **C# (.NET 8, WinForms)**. Giao diện theo logo An ninh
mạng (navy – teal – vàng), có màn hình đăng nhập, quản lý tệp kiểu File Explorer, dọn dung lượng và báo cáo.

**Tác giả:** Nguyễn Chí Công · Hotline 0333532607 · nguyenchicong035@gmail.com

---

## Chức năng

| Trang | Chức năng |
|---|---|
| **Đăng nhập** | Mật khẩu đăng nhập đặt lần đầu, **gắn với máy** (DPAPI): chép phần mềm sang máy khác phải đặt lại. |
| **Tệp & Mã hóa** | Duyệt ổ/thư mục như File Explorer (hiện **dung lượng**), **sao chép / cắt / dán / đổi tên / xóa / tạo thư mục**; **mã hóa / giải mã** một hoặc nhiều tệp (đuôi `.ca05enc`), tùy chọn xóa tệp gốc. |
| **Dọn dung lượng** | Quét thư mục/ổ đĩa, **phân loại tệp theo dung lượng** và theo nhóm, **lọc theo định dạng** và mức dung lượng, đánh dấu **tệp rác** (tạm, bộ đệm, nhật ký, sao lưu) và **xóa để giải phóng chỗ**. |
| **Lịch sử & Báo cáo** | Danh sách **đã mã hóa tệp nào, lúc nào**, kết quả; **xuất báo cáo HTML / CSV**. |
| **Mật khẩu** | Tạo mật khẩu mạnh ngẫu nhiên; đổi mật khẩu đăng nhập; khóa màn hình. |

## Mã hóa

- **AES-256-GCM** theo từng khối (STREAM): xác thực chống sửa đổi, chống cắt cụt, chống đảo thứ tự; mã hóa được tệp lớn.
- Khóa dẫn xuất từ mật khẩu bằng **Argon2id** (chống dò mật khẩu).
- **Không có cửa hậu**: quên mật khẩu là không mở lại được tệp. Tệp mã hóa mở được trên mọi máy nếu đúng mật khẩu.
- Không kết nối mạng; không lưu mật khẩu hay nội dung tệp.

## Chống dịch ngược / sao chép

- Mã của phần mềm được **làm rối (Obfuscar)** khi đóng gói; biên dịch không kèm ký hiệu gỡ lỗi.
- Có **kiểm tra chống gỡ lỗi** khi khởi động (không can thiệp hệ thống người dùng).
- Mật khẩu đăng nhập gắn với máy + tài khoản Windows; sao chép cấu hình sang máy khác không dùng được.

## Cấu trúc mã nguồn

```
src/CA05.MaHoa.Core   Lõi mã hóa (AES-GCM, Argon2id), quét dung lượng, nhật ký, báo cáo – đa nền tảng, có kiểm thử
src/CA05.MaHoa.App    Giao diện WinForms (đăng nhập, quản lý tệp, dọn dung lượng, lịch sử)
tests                 36 bài kiểm thử tự động cho phần lõi
build/obfuscar.xml    Cấu hình làm rối mã
.github/workflows     Tự động kiểm thử, đóng gói, làm rối, tự kiểm tra trên Windows và phát hành
```

## Tự đóng gói

Trên máy Windows (có .NET 8 SDK):

```bash
dotnet test tests/CA05.MaHoa.Core.Tests/CA05.MaHoa.Core.Tests.csproj -c Release
```
```bash
dotnet publish src/CA05.MaHoa.App/CA05.MaHoa.App.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=false -o dist/CA05_MaHoa
```

Hoặc để GitHub Actions tự làm: **Releases → Draft a new release → tạo tag `v1.0.0`** (khớp `<Version>` trong
`src/CA05.MaHoa.App/CA05.MaHoa.App.csproj`). Actions sẽ kiểm thử, đóng gói, làm rối mã, **chạy thử trên Windows**
rồi gắn `CA05_MaHoa_v1.0.0.zip` vào bản phát hành.

## Cài đặt (người dùng)

Tải `CA05_MaHoa_v*.zip` ở mục **Releases**, giải nén, chạy `CA05_MaHoa.exe`. Xem thêm `HUONG_DAN.txt`.
