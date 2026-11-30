using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using ChatCommon;

namespace ChatServer;

/// <summary>
/// TcpListener ile istemci bağlantılarını kabul eden, mesajları dağıtan sunucu sınıfı.
/// Arayüzden bağımsızdır; olaylar (event) ile forma bilgi verir.
/// </summary>
public class ChatServerService
{
    private readonly ConcurrentDictionary<string, ClientInfo> _clients = new(StringComparer.OrdinalIgnoreCase);
    private TcpListener _listener;
    private CancellationTokenSource _cts;

    public bool IsRunning { get; private set; }
    public int Port { get; private set; }

    public IReadOnlyList<ClientInfo> Clients => _clients.Values.OrderBy(c => c.ConnectedAt).ToList();

    /// <summary>Sunucu günlüğüne yazılacak bir olay oluştuğunda tetiklenir.</summary>
    public event EventHandler<string> LogMessage;

    /// <summary>Bağlı istemci listesi değiştiğinde tetiklenir.</summary>
    public event EventHandler ClientsChanged;

    /// <summary>Sunucuyu başlatır. Port kullanımdaysa SocketException fırlatır.</summary>
    public void Start(int port)
    {
        if (IsRunning) return;

        _listener = new TcpListener(IPAddress.Any, port);
        _listener.Start();
        _cts = new CancellationTokenSource();
        Port = port;
        IsRunning = true;

        Log($"Sunucu {port} portunda başlatıldı.");
        _ = AcceptLoopAsync(_cts.Token);
    }

    public async Task StopAsync()
    {
        if (!IsRunning) return;
        IsRunning = false;

        _cts.Cancel();
        _listener.Stop();

        foreach (var client in _clients.Values)
        {
            try
            {
                await client.Connection.SendAsync(ChatMessage.SystemInfo("Sunucu kapatıldı.")).ConfigureAwait(false);
            }
            catch
            {
                // İstemci zaten kopmuş olabilir.
            }
            client.Connection.Dispose();
        }
        _clients.Clear();

        Log("Sunucu durduruldu.");
        ClientsChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task AcceptLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient tcpClient;
            try
            {
                tcpClient = await _listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
            {
                break;
            }
            catch (SocketException ex)
            {
                if (token.IsCancellationRequested) break;
                Log("Bağlantı kabul hatası: " + ex.Message);
                continue;
            }

            _ = HandleClientAsync(tcpClient, token);
        }
    }

    /// <summary>Tek bir istemcinin tüm yaşam döngüsünü yönetir.</summary>
    private async Task HandleClientAsync(TcpClient tcpClient, CancellationToken token)
    {
        var connection = new MessageConnection(tcpClient);
        ClientInfo info = null;

        try
        {
            // 1) İlk mesaj kullanıcı adıyla Join olmalı
            ChatMessage first = await connection.ReceiveAsync(token).ConfigureAwait(false);
            if (first == null || first.Type != MessageType.Join || string.IsNullOrWhiteSpace(first.Sender))
            {
                await connection.SendAsync(ChatMessage.Error("Önce kullanıcı adı ile bağlanmalısınız.")).ConfigureAwait(false);
                return;
            }

            string username = first.Sender.Trim();
            var candidate = new ClientInfo(username, connection);
            if (!_clients.TryAdd(username, candidate))
            {
                await connection.SendAsync(ChatMessage.Error($"'{username}' kullanıcı adı zaten kullanımda.")).ConfigureAwait(false);
                return;
            }
            info = candidate;

            await connection.SendAsync(ChatMessage.JoinAccepted(username)).ConfigureAwait(false);
            Log($"{username} bağlandı ({info.RemoteEndPoint}).");
            ClientsChanged?.Invoke(this, EventArgs.Empty);
            await BroadcastAsync(ChatMessage.SystemInfo($"{username} sohbete katıldı.")).ConfigureAwait(false);
            await BroadcastUserListAsync().ConfigureAwait(false);

            // 2) Mesaj döngüsü
            while (!token.IsCancellationRequested)
            {
                ChatMessage message = await connection.ReceiveAsync(token).ConfigureAwait(false);
                if (message == null || message.Type == MessageType.Leave) break;

                switch (message.Type)
                {
                    case MessageType.Chat:
                        var chat = ChatMessage.Chat(username, message.Text);
                        Log($"{username}: {message.Text}");
                        await BroadcastAsync(chat).ConfigureAwait(false);
                        break;

                    case MessageType.Private:
                        await SendPrivateAsync(info, message.Target, message.Text).ConfigureAwait(false);
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or OperationCanceledException)
        {
            // Bağlantı koptu veya sunucu durduruldu; temizlik finally bloğunda yapılır.
        }
        finally
        {
            connection.Dispose();

            if (info != null && _clients.TryRemove(info.Username, out _))
            {
                Log($"{info.Username} ayrıldı.");
                ClientsChanged?.Invoke(this, EventArgs.Empty);
                await BroadcastAsync(ChatMessage.SystemInfo($"{info.Username} sohbetten ayrıldı.")).ConfigureAwait(false);
                await BroadcastUserListAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task SendPrivateAsync(ClientInfo sender, string targetName, string text)
    {
        if (string.IsNullOrWhiteSpace(targetName) || !_clients.TryGetValue(targetName, out ClientInfo target))
        {
            await sender.Connection.SendAsync(ChatMessage.Error($"'{targetName}' adlı kullanıcı bulunamadı.")).ConfigureAwait(false);
            return;
        }

        var pm = ChatMessage.Private(sender.Username, target.Username, text);
        Log($"[Özel] {sender.Username} → {target.Username}: {text}");
        await TrySendAsync(target, pm).ConfigureAwait(false);
        if (!ReferenceEquals(target, sender))
        {
            await TrySendAsync(sender, pm).ConfigureAwait(false);   // Gönderen de kendi mesajını görsün
        }
    }

    private async Task BroadcastAsync(ChatMessage message)
    {
        foreach (var client in _clients.Values)
        {
            await TrySendAsync(client, message).ConfigureAwait(false);
        }
    }

    private Task BroadcastUserListAsync()
    {
        return BroadcastAsync(ChatMessage.UserList(Clients.Select(c => c.Username)));
    }

    private static async Task TrySendAsync(ClientInfo client, ChatMessage message)
    {
        try
        {
            await client.Connection.SendAsync(message).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            // Bu istemcinin bağlantısı kopmuş; kendi okuma döngüsü onu listeden çıkaracak.
        }
    }

    private void Log(string text)
    {
        LogMessage?.Invoke(this, $"[{DateTime.Now:HH:mm:ss}] {text}");
    }
}
