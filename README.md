<div align="center">

# BatchIP

**Bulk Windows IP, Gateway, DNS & Network Adapter Optimizer**  
*Tool cấu hình IP card mạng hàng loạt cho Server, Phòng Net & PC cá nhân (C# WinForms • .NET Framework 4.8)*

[![Latest Release](https://img.shields.io/github/v/release/iloilee/BatchIP?style=flat-square&color=blue)](https://github.com/iloilee/BatchIP/releases/latest)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20%7C%20Server%202016--2022-0078D6?style=flat-square&logo=windows)](https://github.com/iloilee/BatchIP)
[![Runtime](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![Downloads](https://img.shields.io/github/downloads/iloilee/BatchIP/total?style=flat-square&color=brightgreen)](https://github.com/iloilee/BatchIP/releases)
[![Stars](https://img.shields.io/github/stars/iloilee/BatchIP?style=flat-square)](https://github.com/iloilee/BatchIP/stargazers)

[English](#english) | [Tiếng Việt](#tieng-viet)

<br />

<img src="docs/screenshot.jpg" alt="BatchIP UI" width="960" />

</div>

---

<a id="english"></a>

## English

**BatchIP** is a portable, single-file Windows desktop utility built with C# WinForms (`.NET Framework 4.8`) to bulk-configure multiple network adapters (IPs, Subnet, Gateways, Metrics, DNS, adapter names), detect IP conflicts, apply Server/PC network optimizations, export IP handoff reports, and safely roll back changes on Windows 10/11 and Windows Server 2016/2019/2022.

### Quick Download
- Download the standalone **`BatchIP.exe`** from [GitHub Releases (Latest)](https://github.com/iloilee/BatchIP/releases/latest).
- No installation required — run directly **as Administrator**.

### Key Features (`v2.6`)

1. **Modern Maximized UI, Bilingual (`VI | EN`) & Fast Parallel Scan**
   - Opens **maximized** with a compact 3-card top layout, expanded live CMD log, and **parallel adapter scanning** with Registry-first NetBIOS lookup.
   - Compact **`VI | EN`** language switcher (default `VI`, persisted in `BatchIP_Config.json`) and **`Server | PC`** optimization preset pill (`Server` disables NetBIOS, File Sharing, QoS, IPv6 & enables rename; `PC` keeps them safe for home/office machines).
   - High-DPI crisp Fluent blue checkboxes and **modern white flat Select Boxes** across cards and table rows.
   - **15-column grid with full borders & group divider**: splits Current State (`Sel`, `Current Name`, `Type`, `Status · Speed`, `Hardware`, **`MAC Address`**, `Current IP`, **`Current GW`**) from New Config (`New Name`, `New IP`, `Prefix`, `Gateway Role`, `New Gateway`, `Metric`, `New DNS`) so everything fits edge-to-edge on Full HD.

2. **Smart Adapter & NIC Teaming Detection**
   - Automatically displays **Windows Server NIC Teaming** (`Multiplexor`) adapters even when *Show virtual adapters* is unchecked, tagged with a blue **`NIC Team`** badge.
   - Prioritizes `Up` and high-speed links (`10 Gbps` / `1 Gbps`) with an orange warning for degraded `< 1 Gbps` links.
   - Refined **`ONBOARD`** detection (no longer falsely flags discrete Intel `82574L` cards) with right-click **Pin to top (Primary IP)**.
   - Right-click context menu: Pin to top, Blink port, Copy IP/MAC, Switch to DHCP, Enable/Disable adapter.

3. **Batch IP, 3 Gateway Modes, DNS Presets & Export**
   - Sequential IP generation with quick `.1` / `.254` subnet presets, ascending/descending presets (`.200, .201...` / `.253, .252...`), and 2-phase collision-safe adapter renaming with rotating prefix (`z` → `x` → `c`...).
   - **3 Gateway modes**: *All share 1 Gateway*, *First adapter gets Gateway 1 & DNS (rest IP + Subnet only)*, and *2 Gateways (assign per adapter in table)*.
   - **DNS Presets** dropdown: `Google DNS` (default), `Cloudflare`, `Google + CF`, `VNPT`, `Viettel`, `FPT`, `Quad9`, `Custom`.
   - **Export IP** toolbar menu: copy aligned IP table to **Clipboard** or save a UTF-8 **`.txt` report**.

4. **Safety Guardrails, Diagnostics & Full Rollback**
   - **Remote Session Warning**: detects active **RDP, UltraViewer, AnyDesk, RustDesk, TeamViewer, Parsec, Chrome Remote Desktop, Radmin, VNC, Sunshine** sessions and warns before applying IP changes.
   - Parallel **ARP (`SendARP`) + Ping** IP conflict detection (catches devices blocking ICMP).
   - Built-in **Test Ping** (Gateway & `8.8.8.8`) and optional **ICMPv4 Firewall** rule toggle.
   - Automatic pre-Apply JSON backup and timestamped **Rollback** restoring **primary + secondary IPs, prefixes, gateways, DNS, bindings, NetBIOS, and interface Metric**.

### Build from Source
1. Open `BatchIP.sln` in **Visual Studio** (`.NET Framework 4.8` Desktop Development workload).
2. Select **`Release`** (`Any CPU`) → **Build Solution (`Ctrl + Shift + B`)**.
3. Output binary: `BatchIP\bin\Release\BatchIP.exe`.

### Automated Releases (GitHub Actions)
Pushing a version tag matching `v*` (e.g. `git tag v2.6 && git push origin v2.6`) triggers `.github/workflows/release.yml` on `windows-latest` to build the `Release` binary and attach `BatchIP.exe` to GitHub Releases.

---

<a id="tieng-viet"></a>

## Tiếng Việt

**BatchIP** là công cụ giao diện trực quan dạng **1 file `.exe` duy nhất** (C# WinForms • `.NET Framework 4.8`) giúp cấu hình IP, Gateway, DNS và tối ưu card mạng hàng loạt cho **Server, Phòng Net & PC cá nhân** trên Windows 10/11 và Windows Server 2016/2019/2022.

### Tải nhanh (GitHub Releases)
- Tải file chạy đơn lẻ **`BatchIP.exe`** mới nhất tại trang [Releases](https://github.com/iloilee/BatchIP/releases/latest) (chạy trực tiếp với quyền **Administrator**, không cần cài đặt).

### Tính năng nổi bật (`v2.6`)

1. **Giao diện hiện đại toàn màn hình, Quét nhanh song song & Bảng 15 cột**
   - Tự động mở **full màn hình** với 3 khung cấu hình cân đối, vùng Log CMD tối rộng rãi và **quét card song song** (đọc NetBIOS trực tiếp từ Registry giúp mở app nhanh vượt trội).
   - Cụm nút gọn **`VI | EN`** (mặc định **`VI`**, tự lưu vào `BatchIP_Config.json`) và **`Server | PC`** trên góc phải Card 3.
   - **Bảng 15 cột trải kín ngang màn hình** có **viền đầy đủ & vách ngăn tách 2 nhóm**: vế *Hiện trạng* (`Chọn`, `Tên hiện tại`, `Loại card`, `Trạng thái · Tốc độ`, `Tên phần cứng`, **`MAC Address`**, `IP hiện tại`, **`GW hiện tại`**) và vế *Cấu hình mới* (`Tên mới`, `IP mới`, `Prefix`, `Chọn Gateway`, `Gateway mới`, `Metric`, `DNS mới`).
   - Đồng bộ nút tick xanh `#0066cc` và **Select Box nền trắng phẳng hiện đại** trên cả 3 ô chọn lẫn cột `Chọn Gateway` trong bảng.

2. **Nhận diện Card mạng & NIC Teaming thông minh**
   - Tự động hiển thị card **NIC Teaming** (`Multiplexor`) trên Windows Server kể cả khi tắt *Hiện cả card ảo*, gắn nhãn **`NIC Team`** màu xanh dương.
   - Ưu tiên card `Up` và tốc độ cao (`10 Gbps` / `1 Gbps`), cảnh báo màu cam khi card `Up` rớt xuống `< 1 Gbps` (`100 Mbps` / `10 Mbps`).
   - Tinh chỉnh nhận diện **`ONBOARD`** chính xác hơn (không tô vàng nhầm card rời Intel `82574L`), hỗ trợ chuột phải **Đưa lên đầu bảng (Nhận IP gốc)**.
   - Menu chuột phải tiện lợi: Đưa lên đầu, Nháy cổng mạng, Copy IP/MAC, Chuyển về DHCP, Bật/Tắt card.

3. **Đặt IP hàng loạt, 3 chế độ Gateway, DNS Preset & Xuất báo cáo**
   - Đặt nhanh dải `.1` / `.254`, preset tăng/giảm (`.200, .201...` / `.253, .252...`), đổi tên card 2 pha chống trùng tên kèm xoay vòng tiền tố (`z` → `x` → `c`...).
   - **3 chế độ Gateway gọn chuẩn**: *Tất cả dùng chung 1 Gateway*, *Chỉ card đầu có Gateway 1 & DNS (còn lại chỉ IP + Subnet)*, và *2 Gateway (tự chỉnh từng card trên bảng)*.
   - Chọn nhanh **DNS Preset**: `Google DNS` (mặc định), `Cloudflare`, `Google + CF`, `VNPT`, `Viettel`, `FPT`, `Quad9`, `Tùy chỉnh`.
   - Nút **`Xuất bảng IP`**: **Copy Clipboard** hoặc **Lưu file báo cáo `.txt`** bàn giao nhanh cho chủ phòng net / khách hàng.

4. **Cảnh báo Remote an toàn, Chẩn đoán & Rollback đầy đủ**
   - **Cảnh báo điều khiển từ xa**: tự phát hiện **RDP, UltraViewer, AnyDesk, RustDesk, TeamViewer, Parsec, Chrome Remote Desktop, Radmin, VNC, Sunshine** và hiện cảnh báo rõ ràng trước khi bấm `ÁP DỤNG`.
   - Kiểm tra trùng IP song song bằng **ARP (`SendARP`) + Ping** (phát hiện cả thiết bị chặn Ping).
   - Nút **Test Ping mạng** (`Gateway` & `8.8.8.8`) và tùy chọn **Mở Ping (`ICMPv4`) Windows Firewall**.
   - Tự động sao lưu trước khi Apply và **Rollback** theo mốc thời gian, khôi phục đủ **IP chính + IP phụ, Prefix, Gateway, DNS, Bindings, NetBIOS và Metric**.

### Build từ mã nguồn
- **Visual Studio** (`.NET Framework 4.8` Desktop Development).
- Mở `BatchIP.sln` → chọn cấu hình **`Release`** (`Any CPU`) → **Build Solution (`Ctrl + Shift + B`)**.
- File đầu ra: `BatchIP\bin\Release\BatchIP.exe`.

### Phát hành bản mới tự động (GitHub Actions)
Mỗi khi push tag dạng `v*` (ví dụ `git tag v2.6 && git push origin v2.6`), workflow `.github/workflows/release.yml` sẽ tự động build bản `Release` trên `windows-latest` và đính kèm `BatchIP.exe` lên GitHub Releases.
