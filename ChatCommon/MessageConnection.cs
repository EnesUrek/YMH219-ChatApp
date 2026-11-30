using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace ChatCommon;

/// <summary>
/// Bir TcpClient bağlantısı üzerinden satır tabanlı (her satır bir JSON mesajı)
/// okuma ve yazma yapan yardımcı sınıf. Hem sunucu hem istemci tarafından kullanılır.
/// </summary>
public class MessageConnection : IDisposable
{
    private readonly TcpClient _client;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;
    private readonly SemaphoreSlim _writeLock = new(1, 1);   // Aynı anda iki yazmayı engeller
    private bool _disposed;

    public string RemoteEndPoint { get; }

    public MessageConnection(TcpClient client)
    {
        _client = client;
        NetworkStream stream = client.GetStream();
        var utf8 = new UTF8Encoding(false);
        _reader = new StreamReader(stream, utf8);
        _writer = new StreamWriter(stream, utf8) { AutoFlush = true, NewLine = "\n" };
        RemoteEndPoint = client.Client.RemoteEndPoint?.ToString() ?? "?";
    }

    public async Task SendAsync(ChatMessage message)
    {
        await _writeLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await _writer.WriteLineAsync(message.ToJson()).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>Bir sonraki mesajı okur. Bağlantı kapandıysa null döner.</summary>
    public async Task<ChatMessage> ReceiveAsync(CancellationToken token)
    {
        string line = await _reader.ReadLineAsync(token).ConfigureAwait(false);
        if (line == null) return null;

        try
        {
            return ChatMessage.FromJson(line);
        }
        catch (JsonException)
        {
            return ChatMessage.Error("Geçersiz biçimde mesaj alındı.");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _client.Close(); } catch { /* zaten kapalı olabilir */ }
    }
}
