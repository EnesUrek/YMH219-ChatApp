using ChatCommon;

namespace ChatServer;

/// <summary>Sunucuya bağlı bir istemcinin temel bilgileri.</summary>
public class ClientInfo
{
    public string Username { get; }
    public string RemoteEndPoint { get; }
    public DateTime ConnectedAt { get; }
    public MessageConnection Connection { get; }

    public ClientInfo(string username, MessageConnection connection)
    {
        Username = username;
        Connection = connection;
        RemoteEndPoint = connection.RemoteEndPoint;
        ConnectedAt = DateTime.Now;
    }
}
