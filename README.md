# İstemci-Sunucu Chat Uygulaması

> Nesne Tabanlı Programlama (YMH 219) — Ek Uygulama Ödevi

TCP/IP üzerinden çalışan bir sunucu ve birden fazla istemciden oluşan sohbet uygulamasıdır. Sunucu `TcpListener`, istemci `TcpClient` kullanır; tüm ağ işlemleri `async/await` ile yapılır, böylece arayüz donmaz. Mesajlar satır başına bir JSON nesnesi olacak şekilde gönderilir.

## Kullanılan Teknolojiler

- C# / .NET 8, Windows Forms
- `TcpListener`, `TcpClient`, `NetworkStream`, `StreamReader` / `StreamWriter`
- `async` / `await`, `CancellationToken`, `SemaphoreSlim`
- `System.Text.Json` (mesaj biçimi)
- Harici NuGet paketi kullanılmamıştır

## Kurulum ve Çalıştırma

1. Depoyu klonlayın: `git clone https://github.com/EnesUrek/YMH219-ChatApp.git`
2. `ChatApp.sln` dosyasını Visual Studio ile açın (.NET 8 SDK gereklidir).
3. Solution'a sağ tıklayın > **Configure Startup Projects** > **Multiple startup projects** > `ChatServer` ve `ChatClient` için **Start** seçin, `F5` ile çalıştırın.
4. Sunucu penceresinde **Sunucuyu Başlat**'a basın (varsayılan port 5000).
5. İstemcide sunucu adresi (`127.0.0.1` veya sunucunun yerel ağ IP'si), port ve kullanıcı adını girip **Bağlan**'a basın.
6. İkinci bir istemci için `ChatClient\bin\Debug\net8.0-windows\ChatClient.exe` dosyasını tekrar çalıştırın. Komut satırı: `dotnet run --project ChatClient`

## Temel Özellikler

- İstemci kullanıcı adı ile bağlanır; aynı kullanıcı adı ikinci kez kullanılamaz
- Gönderilen ve alınan mesajlar saat bilgisiyle gösterilir (kendi mesajlarınız mavi)
- **Bağlan**, **Mesaj Gönder** (veya Enter), **Bağlantıyı Kes** işlevleri
- Bağlantı hataları uygulamayı kapatmadan kullanıcıya bildirilir (zaman aşımı, sunucu kapalı vb.)
- Sunucuda bağlı istemcilerin kullanıcı adı, IP:Port ve bağlanma zamanı listelenir
- Birden fazla istemci aynı odada sohbet edebilir; katılma/ayrılma bildirimleri
- Çevrimiçi kullanıcı listesi ve **özel mesaj**
- Sohbet geçmişini ve sunucu günlüğünü `.txt` olarak kaydetme
- Sunucu, yerel ağdan bağlanmak için kendi IP adreslerini gösterir

## Proje Yapısı (Sınıflar)

| Dosya / Sınıf | Görevi |
|---|---|
| `ChatCommon/ChatMessage.cs` | Mesaj türleri (`MessageType`), fabrika metotları ve JSON dönüşümü |
| `ChatCommon/MessageConnection.cs` | TCP bağlantısı üzerinde satır tabanlı mesaj okuma/yazma |
| `ChatServer/ChatServerService.cs` | Bağlantı kabulü, istemci yönetimi, yayın ve özel mesaj |
| `ChatServer/ClientInfo.cs` | Bağlı istemci bilgileri |
| `ChatServer/ServerForm.cs` | Sunucu arayüzü |
| `ChatClient/ChatClientService.cs` | Sunucuya bağlanma, mesaj gönderme/alma |
| `ChatClient/ClientForm.cs` | İstemci arayüzü |

## Ekran Görüntüleri

![Sunucu ve bağlı istemciler](screenshots/ekran1.png)

*Sunucu ve bağlı istemciler*

![İstemci penceresinde sohbet](screenshots/ekran2.png)

*İstemci penceresinde sohbet*

## Bilinen Sınırlamalar / Geliştirme Notları

- Mesajlar şifrelenmeden gönderilir; yalnızca yerel ağ / eğitim amaçlıdır.
- Farklı bilgisayardan bağlanırken Windows Güvenlik Duvarı'nın ilgili porta izin vermesi gerekebilir.
- Mesaj geçmişi sunucuda kalıcı olarak saklanmaz.

## Öğrenci

**Mahmut Enes Ürek** — Öğrenci No: **250541050**
