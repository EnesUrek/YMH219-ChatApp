using System.Net.Sockets;
using ChatCommon;

namespace ChatClient;

/// <summary>
/// Sunucuya bağlanan, mesaj gönderen ve gelen mesajları olay (event) olarak
/// bildiren istemci sınıfı. Arayüzden bağımsızdır.
/// </summary>
public class ChatClientService
{
    private MessageConnection _connection;
    private CancellationTokenSource _cts;

    public string Username { get; private set; }
    public bool IsConnected { get; private set; }

    public event EventHandler<ChatMessage> MessageReceived;

    /// <summary>Bağlantı kapandığında nedeniyle birlikte tetiklenir.</summary>
    public event EventHandler<string> Disconnected;

    public async Task ConnectAsync(string host, int port, string username)
    {
        if (IsConnected) return;
        if (string.IsNullOrWhiteSpace(username))
            throw new ArgumentException("Kullanıcı adı boş olamaz.");

        var tcpClient = new TcpClient();
        using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
        {
            try
            {
                await tcpClient.ConnectAsync(host, port, timeout.Token);
            }
            catch (OperationCanceledException)
            {
                tcpClient.Dispose();
                throw new TimeoutException("Sunucuya bağlanılamadı (zaman aşımı). Adres ve portu kontrol edin.");
            }
            catch
            {
                tcpClient.Dispose();
                throw;
            }
        }

        var connection = new MessageConnection(tcpClient);
        try
        {
            await connection.SendAsync(ChatMessage.Join(username.Trim()));

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            ChatMessage reply = await connection.ReceiveAsync(timeout.Token);

            if (reply == null)
                throw new IOException("Sunucu bağlantıyı kapattı.");
            if (reply.Type == MessageType.Error)
                throw new InvalidOperationException(reply.Text);
            if (reply.Type != MessageType.JoinAccepted)
                throw new InvalidOperationException("Sunucudan beklenmeyen yanıt alındı.");
        }
        catch (OperationCanceledException)
        {
            connection.Dispose();
            throw new TimeoutException("Sunucu yanıt vermedi.");
        }
        catch
        {
            connection.Dispose();
            throw;
        }

        _connection = connection;
        Username = username.Trim();
        IsConnected = true;
        _cts = new CancellationTokenSource();
        _ = ReceiveLoopAsync(connection, _cts.Token);
    }

    private async Task ReceiveLoopAsync(MessageConnection connection, CancellationToken token)
    {
        string reason = "Sunucu bağlantıyı kapattı.";
        try
        {
            while (!token.IsCancellationRequested)
            {
                ChatMessage message = await connection.ReceiveAsync(token).ConfigureAwait(false);
                if (message == null) break;
                MessageReceived?.Invoke(this, message);
            }
        }
        catch (OperationCanceledException)
        {
            reason = "Bağlantı kullanıcı tarafından kesildi.";
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            reason = token.IsCancellationRequested
                ? "Bağlantı kullanıcı tarafından kesildi."
                : "Sunucu ile bağlantı koptu: " + ex.Message;
        }
        finally
        {
            connection.Dispose();
            if (ReferenceEquals(_connection, connection))   // Yeni bir bağlantı açılmadıysa
            {
                IsConnected = false;
            }
            Disconnected?.Invoke(this, reason);
        }
    }

    public Task SendChatAsync(string text)
    {
        EnsureConnected();
        return _connection.SendAsync(ChatMessage.Chat(Username, text));
    }

    public Task SendPrivateAsync(string target, string text)
    {
        EnsureConnected();
        return _connection.SendAsync(ChatMessage.Private(Username, target, text));
    }

    public async Task DisconnectAsync()
    {
        if (!IsConnected) return;
        try
        {
            await _connection.SendAsync(ChatMessage.Leave(Username));
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
        {
            // Bağlantı zaten kopmuş olabilir.
        }
        _cts.Cancel();
        _connection.Dispose();
    }

    private void EnsureConnected()
    {
        if (!IsConnected)
            throw new InvalidOperationException("Sunucuya bağlı değilsiniz.");
    }
}
