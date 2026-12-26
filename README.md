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
- Chỉ kết nối mạng khi người dùng bấm **Cập nhật** để kiểm tra/tải bản phát hành từ GitHub; không gửi mật khẩu hay nội dung tệp.

## Chống dịch ngược / sao chép

- Mã của phần mềm được **làm rối (Obfuscar)** khi đóng gói; biên dịch không kèm ký hiệu gỡ lỗi.
- Có **kiểm tra chống gỡ lỗi** khi khởi động (không can thiệp hệ thống người dùng).
- Mật khẩu đăng nhập gắn với máy + tài khoản Windows; sao chép cấu hình sang máy khác không dùng được.

## Cấu trúc mã nguồn

```
src/CA05.MaHoa.Core   Lõi mã hóa (AES-GCM, Argon2id), quét dung lượng, nhật ký, báo cáo – đa nền tảng, có kiểm thử
src/CA05.MaHoa.App    Giao diện WinForms (đăng nhập, quản lý tệp, dọn dung lượng, lịch sử)
tests                 Bài kiểm thử tự động cho phần lõi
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

Hoặc để GitHub Actions tự làm: **Releases → Draft a new release → tạo tag `v1.2.0`** (khớp `<Version>` trong
`src/CA05.MaHoa.App/CA05.MaHoa.App.csproj`). Actions sẽ kiểm thử, đóng gói, làm rối mã, **chạy thử trên Windows**
rồi gắn `CA05_MaHoa_v1.2.0.zip` vào bản phát hành.

## Cài đặt (người dùng)

Tải `CA05_MaHoa_v*.zip` ở mục **Releases**, giải nén, chạy `CA05_MaHoa.exe`. Xem thêm `HUONG_DAN.txt`.


## v1.1.1 – Điều chỉnh giao diện Windows 11

Bản v1.1.1 được kiểm thử trước trên nhánh sửa lỗi. Khi hợp nhất vào main, GitHub Actions chỉ tạo bản phát hành v1.1.1 nếu các kiểm thử đạt và chưa có tag này; các phiên bản sau vẫn phát hành theo tag như trước.

- Dùng chế độ DPI PerMonitorV2, co giãn theo màn hình; các thanh công cụ tự xuống dòng.
- Hộp thoại đăng nhập, nhập mật khẩu và bàn phím ảo có bố cục co giãn. Cửa sổ nhỏ có vùng cuộn.
- Các logo và biểu đồ tự điều chỉnh theo DPI. Không thay đổi lõi mã hóa hoặc định dạng .ca05enc.
- Bản mới vẫn hoạt động ngoại tuyến; cập nhật thủ công qua mục Releases của kho này.

### Kiểm tra trước khi phát hành trên Windows 11

1. Trong Settings → System → Display, lần lượt thử Scale 100%, 125%, 150%, 175%, 200%.
2. Mở app, thử đặt mật khẩu lần đầu và đăng nhập; kiểm tra hiện/ẩn mật khẩu và bàn phím ảo.
3. Thu hẹp/phóng to cửa sổ, thử Snap và kéo sang màn hình có DPI khác. Kiểm tra các nút trên ba trang; cuộn khi cần.
4. Mở hộp thoại mã hóa/giải mã; kiểm tra chữ ở hai tùy chọn nén/xóa, nút Hủy và Mã hóa/Giải mã.
5. Mã hóa và giải mã một bản sao thử nghiệm (không xóa tệp gốc); so sánh kết quả với bản gốc.

### Cập nhật từ phiên bản cũ

Thoát CA05, tải gói phát hành mới ở Releases và giải nén vào thư mục mới, giữ bản cũ cho đến khi kiểm tra xong.
Cấu hình đăng nhập và nhật ký nằm trong `%LOCALAPPDATA%\CA05_MaHoa` nên không xóa thư mục đó.
Gói phải có tên phiên bản và tệp SHA-256 tương ứng. Không cần cài thêm .NET nếu dùng gói Windows tự chứa do GitHub Actions tạo.

## Cập nhật trong ứng dụng (từ v1.2.0)

Bấm **Cập nhật** trên thanh trên cùng. Ứng dụng chỉ kiểm tra GitHub Releases khi bạn bấm nút; nếu có bản mới, bấm **Tải bản mới** để lưu ZIP vào Downloads. Gói ZIP chỉ được giữ lại nếu mã SHA-256 khớp tệp `.sha256` của bản phát hành; tệp đã có trong Downloads không bị ghi đè. Nếu mất mạng, có thể mở **Trang phát hành** để tải thủ công.

Thoát ứng dụng, giải nén gói mới vào **thư mục mới** rồi chạy bản mới. Giữ thư mục cũ cho đến khi kiểm tra xong. Không xóa `%LOCALAPPDATA%\CA05_MaHoa` (mật khẩu đăng nhập và nhật ký). Ứng dụng không tự cài đặt/ghi đè tệp đang chạy hoặc sửa tệp mã hóa. Chỉ tải bản phát hành Windows x64 có đủ ZIP và checksum từ kho chính thức.

Trên Windows 10/11, thanh công cụ tự xuống dòng khi cửa sổ hẹp hoặc DPI cao; vùng trang có thể cuộn để các nút và danh sách vẫn sử dụng được.
