# Thiết lập MediaPipe cho DMS5

Project dùng **MediaPipe Unity Plugin v0.16.3**. File package không được lưu trong Git; hãy tải file chính thức và đặt tại `ThirdParty/com.github.homuler.mediapipe-0.16.3.tgz` **trước khi mở project bằng Unity**. Chạy các lệnh dưới đây tại thư mục gốc `DMS5`.

Nguồn chính thức: [MediaPipe Unity Plugin v0.16.3](https://github.com/homuler/MediaPipeUnityPlugin/releases/tag/v0.16.3).

SHA-256 mong đợi:

```text
cc3e77a219e0b99618ae3be64c31a566197deedc69c1e136acf52d65d7cf2e79
```

## macOS

```sh
mkdir -p ThirdParty
curl -fL --retry 3 \
  -o ThirdParty/com.github.homuler.mediapipe-0.16.3.tgz \
  https://github.com/homuler/MediaPipeUnityPlugin/releases/download/v0.16.3/com.github.homuler.mediapipe-0.16.3.tgz
printf '%s  %s\n' \
  'cc3e77a219e0b99618ae3be64c31a566197deedc69c1e136acf52d65d7cf2e79' \
  'ThirdParty/com.github.homuler.mediapipe-0.16.3.tgz' | shasum -a 256 -c -
```

Kết quả phải là `OK`.

## Windows (PowerShell)

```powershell
New-Item -ItemType Directory -Force ThirdParty | Out-Null
$package = "ThirdParty/com.github.homuler.mediapipe-0.16.3.tgz"
$url = "https://github.com/homuler/MediaPipeUnityPlugin/releases/download/v0.16.3/com.github.homuler.mediapipe-0.16.3.tgz"
Invoke-WebRequest -Uri $url -OutFile $package
$expected = "cc3e77a219e0b99618ae3be64c31a566197deedc69c1e136acf52d65d7cf2e79"
$actual = (Get-FileHash -Path $package -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actual -ne $expected) { throw "SHA-256 không khớp: $actual" }
Write-Host "SHA-256 OK"
```

Nếu SHA-256 không khớp, không mở project bằng Unity; tải lại package từ bản phát hành chính thức. `Packages/manifest.json` dùng đường dẫn tương đối tới file này, nên tên và vị trí file phải đúng như trên.
