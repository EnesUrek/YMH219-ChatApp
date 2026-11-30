using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChatCommon;

/// <summary>İstemci ile sunucu arasında taşınan mesaj türleri.</summary>
public enum MessageType
{
    Join,           // İstemci -> Sunucu : kullanıcı adı ile katılma isteği
    JoinAccepted,   // Sunucu -> İstemci : katılma kabul edildi
    Chat,           // Herkese açık mesaj
    Private,        // Özel mesaj
    Leave,          // İstemci ayrılıyor
    System,         // Sunucu bilgilendirmesi (katıldı/ayrıldı vb.)
    UserList,       // Çevrimiçi kullanıcı listesi
    Error           // Hata bildirimi
}

/// <summary>
/// Ağ üzerinden gönderilen mesaj. Her mesaj tek satırlık JSON olarak yazılır,
/// böylece satır satır okunarak kolayca ayrıştırılabilir.
/// </summary>
public class ChatMessage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public MessageType Type { get; set; }
    public string Sender { get; set; }
    public string Target { get; set; }
    public string Text { get; set; }
    public DateTime Time { get; set; } = DateTime.Now;
    public List<string> Users { get; set; }

    // ---------- Fabrika metotları ----------

    public static ChatMessage Join(string username) => new() { Type = MessageType.Join, Sender = username };
    public static ChatMessage JoinAccepted(string username) => new() { Type = MessageType.JoinAccepted, Sender = username };
    public static ChatMessage Chat(string sender, string text) => new() { Type = MessageType.Chat, Sender = sender, Text = text };
    public static ChatMessage Private(string sender, string target, string text) => new() { Type = MessageType.Private, Sender = sender, Target = target, Text = text };
    public static ChatMessage Leave(string username) => new() { Type = MessageType.Leave, Sender = username };
    public static ChatMessage SystemInfo(string text) => new() { Type = MessageType.System, Sender = "Sunucu", Text = text };
    public static ChatMessage UserList(IEnumerable<string> users) => new() { Type = MessageType.UserList, Users = users.ToList() };
    public static ChatMessage Error(string text) => new() { Type = MessageType.Error, Sender = "Sunucu", Text = text };

    // ---------- JSON dönüşümü ----------

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static ChatMessage FromJson(string json) => JsonSerializer.Deserialize<ChatMessage>(json, JsonOptions);

    /// <summary>Mesajın arayüzde / dosyada gösterilecek metin hali.</summary>
    public override string ToString()
    {
        string time = Time.ToString("HH:mm:ss");
        return Type switch
        {
            MessageType.Chat => $"[{time}] {Sender}: {Text}",
            MessageType.Private => $"[{time}] [Özel] {Sender} → {Target}: {Text}",
            MessageType.System => $"[{time}] *** {Text}",
            MessageType.Error => $"[{time}] HATA: {Text}",
            _ => $"[{time}] {Type} {Sender} {Text}"
        };
    }
}
