<div align="center">

<img src="src/Nalix.Dashboard.Controls/wwwroot/brand/n12d-logo.svg" width="168" alt="N12D" />

# n12d

**Theo dõi server Nalix, trực tiếp.**

Dashboard cho server [Nalix](https://github.com/ppn-systems/nalix). Chạy ngay trên trình duyệt, cài được như ứng dụng,
và dùng luôn kết nối WebSocket mã hoá mà server đã có sẵn.

[English](README.md) · **Tiếng Việt**

[![CI](https://github.com/ppn-systems/n12d/actions/workflows/ci.yml/badge.svg?branch=master)](https://github.com/ppn-systems/n12d/actions/workflows/ci.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10-512bd4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com)
[![Nalix 14.4.5](https://img.shields.io/badge/Nalix-14.4.5-101415?style=flat-square)](https://github.com/ppn-systems/nalix)
[![License](https://img.shields.io/github/license/ppn-systems/n12d?style=flat-square)](LICENSE)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/overview-dark.png" />
  <img src="docs/images/overview.png" alt="Tổng quan: CPU, bộ nhớ, cấp phát, kết nối và lưu lượng trên cùng một trục thời gian" />
</picture>

</div>

## Có gì trong này

- **Chỉ cần thêm một extension.** Không agent, không endpoint HTTP, không cần database riêng cho số liệu.
- **Số nào cũng có biểu đồ.** Bấm vào một con số bất kỳ trong 13 báo cáo để xem nó thay đổi theo thời gian. Server có thêm
  trường mới thì dashboard tự hiển thị.
- **Tự chỉ ra vấn đề.** Quá tải kéo dài, lỗi lặp lại, rò rỉ bộ nhớ đều được phát hiện ngay trong trình duyệt và tóm gọn thành một kết luận. Tải tăng vọt trong chốc lát thì không báo động.
- **Tự đặt ngưỡng cảnh báo.** Chọn mức cao nhất hoặc thấp nhất cho một chỉ số và thời gian cho phép; vượt ngưỡng là dashboard báo ngay.
- **Có chuyện là báo.** Khi dashboard vẫn mở ở chế độ nền, bạn sẽ nhận thông báo nếu có vấn đề nghiêm trọng hoặc mất kết nối.
  Không cần dịch vụ push.
- **Xem lại nhiều ngày.** Đọc lịch sử server đã ghi, hoặc tự ghi một phiên rồi xuất ra CSV.
- **Mang dữ liệu đi phân tích.** Chọn chỉ số và số ngày rồi xuất ra Excel, CSV hoặc JSON, giữ từng mẫu hoặc lấy trung bình.
- **Tiếng Anh và tiếng Việt**, giao diện sáng và tối, đổi qua lại không mất dữ liệu đang xem.

## Trên điện thoại

Mở dashboard rồi chọn **Cài ứng dụng**. Trên iPhone hoặc iPad: Chia sẻ, rồi Thêm vào MH chính. Từ lần thứ hai, ứng dụng mở
thẳng từ máy, kể cả khi không có mạng. Số liệu trực tiếp thì vẫn cần kết nối tới server.

<p align="center">
  <img src="docs/images/phone-overview.png" width="31%" alt="Tổng quan trên điện thoại" />
  <img src="docs/images/phone-network.png" width="31%" alt="Kết nối trên điện thoại" />
  <img src="docs/images/phone-vi.png" width="31%" alt="Báo cáo tiến trình bằng tiếng Việt, giao diện tối" />
</p>

## Kết nối server của bạn

Thêm [`Nalix.Observability`](https://github.com/ppn-systems/nalix/tree/master/extensions/observability/src/Nalix.Observability)
và mở một listener WebSocket:

```csharp
NetworkApplication host = NetworkApplication.CreateBuilder()
    .UseObservability()
    .MapWebSocket<DefaultProtocol>()
        .OnPort(57207)
        .WithPath("/ws/")
        .Bind()
    .Build();
```

Lần chạy đầu tiên, server ghi khoá truy cập vào file `observability.private` trong thư mục cấu hình. Nhập khoá này cùng địa chỉ,
cổng và đường dẫn. Khoá chỉ mở được báo cáo, nhưng hãy giữ kín như mật khẩu.

![Màn hình kết nối](docs/images/connect.png)

## Xem kỹ từng chi tiết

Cả 13 báo cáo đều hiện đúng những gì server gửi về, trong các bảng bấm vào tên cột là sắp xếp. Bảng dài có ô tìm kiếm và vẫn
cuộn mượt với hàng trăm dòng. Rê chuột vào một kiểu để xem tên đầy đủ, bấm vào con số để mở biểu đồ.

![Object pool: bảng tất cả các pool, đang hiện tên đầy đủ của một kiểu](docs/images/pools.png)

## Xem lại lịch sử

![Lịch sử: chỉ số server đã ghi, có trung bình và lớn nhất](docs/images/history.png)

## Phát triển

[ARCHITECTURE.md](ARCHITECTURE.md) giải thích cách dashboard được xây dựng, kiểm thử, dịch và triển khai. [Thư viện
giao diện](src/Nalix.Dashboard.Controls/README.md) và [phần contracts đi kèm](library/README.md) có tài liệu riêng (tiếng Anh).

Pull request nào cũng được kiểm thử, kể cả trên trình duyệt thật, và có bản xem trước nếu có thay đổi trên web. Khi vào `master`,
web chỉ lên [n12d.pages.dev](https://n12d.pages.dev) sau khi test qua hết; chỉ sửa tài liệu hoặc test thì không deploy.
