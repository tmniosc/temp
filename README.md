# HUMAN FILM VISION

Chương trình kiểm tra in trên film bằng camera line-scan Hikrobot (C#, WPF, OpenCV), kèm hai chương trình lab để hiểu
thuật toán và trang note.

| Thư mục | Chứa gì |
| --- | --- |
| [`src/`](src) | Chương trình C#: `FilmVision.sln`, mã nguồn trong `FilmVision/`. Tài liệu cho người phát triển: [`src/CLAUDE.md`](src/CLAUDE.md) |
| [`Lab/`](Lab) | Lab: LineCameraLab, hai tab Teach và Inspect trong một cửa sổ (`LineCameraLab.sln`, C# WinForms) trên backend Python của phần kiểm tra, mỗi bước một stage có hình. Xem [`Lab/README.md`](Lab/README.md) |
| [`docs/`](docs) | Trang note HUMAN FILM VISION NOTES, mở [`docs/index.html`](docs/index.html) |
| [`samples/`](samples) | Ảnh cũ, không thuộc project này; lab không dùng |

## Build

Mở `src/FilmVision.sln` bằng Visual Studio, hoặc:

```bash
"C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" src/FilmVision.sln -restore -p:Configuration=Release -p:Platform=x64
```

Cần cài **MVS Client** của Hikrobot trên máy chạy chương trình (runtime của SDK camera).
